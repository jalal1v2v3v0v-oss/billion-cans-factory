using System.Collections.Generic;
using BillionCansFactory.Audio;
using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Economy;
using BillionCansFactory.Factory;
using BillionCansFactory.Machines;
using BillionCansFactory.Player;
using BillionCansFactory.UI;
using BillionCansFactory.VFX;
using UnityEngine;

namespace BillionCansFactory.World
{
    /// <summary>
    /// Batch D: loading dock + pallet storage + sales truck
    /// (V2.1 doc: pallet = fixed 50 cans; truck every ~2 minutes,
    /// manual kiosk/packer selling stays instant).
    ///
    /// Flow: interact with the dock to move the packer's packed /
    /// premium output into storage. Every full 50 stored cans form
    /// one pallet (visual stack on the pad + count sign). The truck
    /// drives in automatically every 120 s when at least one pallet
    /// is ready — or immediately when the player interacts with the
    /// dock again with a pallet ready — loads for a few seconds,
    /// buys ALL full pallets at +25% over the direct-sale price,
    /// and drives out. The partial remainder stays in storage.
    ///
    /// Accounting: stored cans stay inside InTransit exactly as they
    /// did in the packer output buffer, so the inventory equation
    /// never moves on store/restore. The truck sale funnels through
    /// EconomyService.SellBatch (processed counted once there;
    /// Premium was already counted at manufacture and its Counted
    /// flag travels with the stored batch), then the +25% bonus is
    /// credited separately. Storage persists additively in
    /// SaveData.storageBatches.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class TruckSystem : MonoBehaviour, IInteractable
    {
        public const long CansPerPallet = 50;
        public const float TruckBonusFraction = 0.25f;
        public const float AutoTruckInterval = 120f;

        public static TruckSystem Instance { get; private set; }

        private enum TruckState { Away, Arriving, Loading, Departing }

        private readonly List<ProcessingBatch> _storage =
            new List<ProcessingBatch>();
        private PackerMachine _packer;
        private TruckState _state = TruckState.Away;
        private float _autoTimer = AutoTruckInterval;
        private float _loadTimer;
        private float _clatterTimer;
        private long _knownPallets = -1; // Batch G pallet thunk

        private Transform _truck;
        private readonly List<Transform> _wheels = new List<Transform>();
        private readonly List<GameObject> _palletTopLayers =
            new List<GameObject>();
        private readonly List<GameObject> _palletVisuals =
            new List<GameObject>();
        private TextMesh _palletSign;

        // Dock pad south-east of the factory front, clear of the
        // kiosk (6,-4), east pile (11,0.5) and south fence (z=4).
        // The truck parks east of the pad and drives in/out along
        // z = -6 from beyond the ground edge (fog covers the spawn).
        private static readonly Vector3 PadCenter = new Vector3(12.5f, 0f, -6f);
        private static readonly Vector3 TruckPark = new Vector3(17.5f, 0f, -6f);
        private static readonly Vector3 TruckAway = new Vector3(34f, 0f, -6f);

        public long StoredCans
        {
            get
            {
                long total = 0;
                foreach (var batch in _storage) total += batch.Quantity;
                return total;
            }
        }

        public long FullPallets => StoredCans / CansPerPallet;
        public bool TruckPresent => _state != TruckState.Away;

        public string InteractionLabel =>
            FullPallets > 0 && _state == TruckState.Away &&
            (_packer == null || _packer.OutputCount == 0)
                ? "Call sales truck"
                : "Store packed cans";

        private void Awake() => Instance = this;

        public void Bind(PackerMachine packer)
        {
            _packer = packer;
            BuildDock();
            _knownPallets = FullPallets;
            RefreshVisuals();
        }

        public bool CanInteract(PlayerInventory inventory) => true;

        public void Interact(PlayerInventory inventory)
        {
            long moved = StorePackerOutput();
            if (moved > 0)
            {
                GameEvents.RaiseToast(Strings.StoredCans(
                    moved, FullPallets, StoredCans));
                AudioManager.PlayClick();
                Haptics.Play();
            }
            if (FullPallets > 0 && _state == TruckState.Away)
            {
                CallTruck();
            }
            else if (moved == 0)
            {
                GameEvents.RaiseToast(Strings.NothingToStore(
                    StoredCans, CansPerPallet));
                AudioManager.PlayError();
            }
        }

        /// <summary>Move every packer output batch into storage.</summary>
        public long StorePackerOutput()
        {
            if (_packer == null) return 0;
            long moved = 0;
            while (_packer.TryDequeue(out ProcessingBatch batch))
            {
                if (!batch.IsValid) continue;
                _storage.Add(batch);
                moved += batch.Quantity;
            }
            if (moved > 0) RefreshVisuals();
            return moved;
        }

        public void CallTruck()
        {
            if (_state != TruckState.Away || FullPallets <= 0) return;
            _state = TruckState.Arriving;
            if (_truck != null)
            {
                _truck.position = TruckAway;
                _truck.gameObject.SetActive(true);
            }
            GameEvents.RaiseToast(Strings.TruckCalled);
            // Batch G: distant horn as it sets off (spatial).
            AudioManager.PlayTruckHorn(TruckAway);
        }

        // ---------- Save / prestige ----------

        public List<ProcessingBatch> StorageSnapshot() =>
            new List<ProcessingBatch>(_storage);

        public void RestoreStorage(IEnumerable<ProcessingBatch> batches)
        {
            _storage.Clear();
            if (batches != null)
                foreach (var batch in batches)
                    if (batch.IsValid) _storage.Add(batch);
            _knownPallets = FullPallets; // no thunk for restored pallets
            RefreshVisuals();
        }

        /// <summary>Prestige: storage empties (cans return to the pile
        /// through the counter in GameplayBootstrap).</summary>
        public void ClearStorage()
        {
            _storage.Clear();
            _knownPallets = 0;
            _state = TruckState.Away;
            _autoTimer = AutoTruckInterval;
            if (_truck != null) _truck.gameObject.SetActive(false);
            RefreshVisuals();
        }

        // ---------- Truck cycle ----------

        private void Update()
        {
            float dt = Time.deltaTime;
            switch (_state)
            {
                case TruckState.Away:
                    _autoTimer -= dt;
                    if (_autoTimer <= 0f)
                    {
                        _autoTimer = AutoTruckInterval;
                        if (FullPallets > 0) CallTruck();
                    }
                    break;
                case TruckState.Arriving:
                    if (DriveTowards(TruckPark, 6.5f, dt))
                    {
                        _state = TruckState.Loading;
                        _loadTimer = 4f;
                        _clatterTimer = 0f;
                        GameEvents.RaiseToast(
                            Strings.TruckArrived(FullPallets));
                        AudioManager.PlayTruckHorn(TruckPark);
                    }
                    break;
                case TruckState.Loading:
                    // Batch G: loading clatter + dust puffs at the pad.
                    _clatterTimer -= dt;
                    if (_clatterTimer <= 0f)
                    {
                        _clatterTimer = 0.85f;
                        AudioManager.PlayTruckClatter(TruckPark);
                        PolishFx.Burst(
                            PadCenter + new Vector3(2.6f, 0.5f, 0f),
                            new Color(0.78f, 0.72f, 0.62f),
                            10, 1.1f, 0.3f, 0.8f, 0.15f);
                    }
                    _loadTimer -= dt;
                    if (_loadTimer <= 0f)
                    {
                        SellPalletsToTruck();
                        _state = TruckState.Departing;
                    }
                    break;
                case TruckState.Departing:
                    if (DriveTowards(TruckAway, 7.5f, dt))
                    {
                        _state = TruckState.Away;
                        _autoTimer = AutoTruckInterval;
                        if (_truck != null)
                            _truck.gameObject.SetActive(false);
                    }
                    break;
            }
        }

        private bool DriveTowards(Vector3 target, float speed, float dt)
        {
            if (_truck == null) return true;
            Vector3 to = target - _truck.position;
            to.y = 0f;
            float distance = to.magnitude;
            float step = speed * dt;
            // Ease in/out near the ends so it does not stop dead.
            float eased = Mathf.Min(step,
                Mathf.Max(0.02f, distance * dt * 1.6f));
            if (distance <= 0.05f)
            {
                _truck.position = target;
                return true;
            }
            Vector3 move = to / distance * Mathf.Min(distance, eased);
            _truck.position += move;
            // Cab faces travel direction (truck model faces -X).
            float yaw = move.x < 0f ? 0f : 180f;
            _truck.rotation = Quaternion.Slerp(_truck.rotation,
                Quaternion.Euler(0f, yaw, 0f), Mathf.Min(1f, dt * 3f));
            foreach (var wheel in _wheels)
                if (wheel != null)
                    wheel.Rotate(Vector3.right,
                        move.magnitude / 0.42f * Mathf.Rad2Deg *
                        (move.x < 0f ? 1f : -1f), Space.Self);
            return false;
        }

        /// <summary>Sell every full pallet FIFO; the partial remainder
        /// (including a split batch) stays in storage.</summary>
        private void SellPalletsToTruck()
        {
            var economy = ServiceRegistry.Get<EconomyService>();
            var wallet = ServiceRegistry.Get<Wallet>();
            long pallets = FullPallets;
            if (economy == null || wallet == null || pallets <= 0)
                return;
            long toSell = pallets * CansPerPallet;
            long sold = 0;
            long earned = 0;
            while (toSell > 0 && _storage.Count > 0)
            {
                var batch = _storage[0];
                long take = System.Math.Min(toSell, batch.Quantity);
                var chunk = new ProcessingBatch(batch.Material,
                    batch.State, take, batch.Quality)
                { Counted = batch.Counted };
                earned += economy.SellBatch(chunk);
                sold += take;
                toSell -= take;
                if (take >= batch.Quantity)
                {
                    _storage.RemoveAt(0);
                }
                else
                {
                    batch.Quantity -= take;
                    _storage[0] = batch;
                }
            }
            long bonus = (long)(earned * TruckBonusFraction);
            if (bonus > 0) wallet.Add(bonus);
            RefreshVisuals();
            GameEvents.RaiseToast(Strings.TruckSold(
                pallets, sold, earned + bonus, bonus));
            AudioManager.PlayCoin();
            Haptics.Play();
        }

        // ---------- Visuals (DefaultMaterial only, collider-free) ----------

        private void BuildDock()
        {
            var root = new GameObject("LoadingDock");
            // Concrete pad + painted edge + dock platform.
            Part(root.transform, PrimitiveType.Cube,
                PadCenter + new Vector3(0f, 0.03f, 0f),
                new Vector3(6.4f, 0.06f, 4.2f),
                new Color(0.55f, 0.55f, 0.53f));
            Part(root.transform, PrimitiveType.Cube,
                PadCenter + new Vector3(0f, 0.07f, 2.02f),
                new Vector3(6.4f, 0.05f, 0.16f),
                new Color(0.95f, 0.8f, 0.25f));
            Part(root.transform, PrimitiveType.Cube,
                PadCenter + new Vector3(3.6f, 0.35f, 0f),
                new Vector3(0.8f, 0.7f, 3.4f),
                new Color(0.45f, 0.46f, 0.48f));
            // Road strip the truck uses.
            Part(root.transform, PrimitiveType.Cube,
                new Vector3(24f, 0.02f, -6f),
                new Vector3(26f, 0.04f, 3.2f),
                new Color(0.24f, 0.24f, 0.27f));

            // Pallet slots: 4 x 3 grid on the pad.
            var wood = new Color(0.62f, 0.47f, 0.28f);
            var stackColors = new[]
            {
                new Color(0.78f, 0.8f, 0.84f), new Color(0.75f, 0.25f, 0.2f),
                new Color(0.2f, 0.45f, 0.8f), new Color(0.25f, 0.7f, 0.35f),
                new Color(0.85f, 0.4f, 0.75f), new Color(0.95f, 0.6f, 0.15f),
            };
            for (int i = 0; i < 12; i++)
            {
                float x = PadCenter.x - 2.25f + (i % 4) * 1.5f;
                float z = PadCenter.z - 1.25f + (i / 4) * 1.25f;
                var slot = new GameObject("PalletSlot" + i);
                slot.transform.SetParent(root.transform, false);
                slot.transform.position = new Vector3(x, 0f, z);
                // Wooden pallet base (3 slats read as one slab).
                Part(slot.transform, PrimitiveType.Cube,
                    new Vector3(0f, 0.09f, 0f),
                    new Vector3(1.15f, 0.18f, 1.15f), wood);
                // Neat aligned rows of the same small realistic cans
                // as the heaps (fix batch): 4x4 bottom layer, 3x3 top
                // layer, upright with silver lids.
                PalletCanLayer(slot.transform, 4, 0.18f,
                    stackColors[i % stackColors.Length]);
                var topLayer = new GameObject("PalletTopLayer");
                topLayer.transform.SetParent(slot.transform, false);
                PalletCanLayer(topLayer.transform, 3, 0.52f,
                    stackColors[(i + 3) % stackColors.Length]);
                _palletTopLayers.Add(topLayer);
                slot.SetActive(false);
                _palletVisuals.Add(slot);
            }

            // Signs on posts at the pad's south edge, facing spawn
            // (+Z, yaw 180, backing board, depth-tested text).
            foreach (float sx in new[] { -1.6f, 1.6f })
                Part(root.transform, PrimitiveType.Cylinder,
                    PadCenter + new Vector3(sx, 1.1f, 2.35f),
                    new Vector3(0.09f, 2.2f, 0.09f),
                    new Color(0.3f, 0.3f, 0.33f));
            Sign(root.transform, "STORAGE  +25%",
                PadCenter + new Vector3(0f, 2.55f, 2.35f), 52,
                new Color(0.45f, 0.95f, 0.55f));
            _palletSign = Sign(root.transform, "PALLETS: 0",
                PadCenter + new Vector3(0f, 1.85f, 2.35f), 52,
                Color.white);

            BuildTruck(root.transform);
        }

        /// <summary>One neat layer of upright small cans on a pallet
        /// (grid x grid, 0.34 m tall, silver lid discs).</summary>
        private static void PalletCanLayer(Transform parent, int grid,
            float baseY, Color color)
        {
            float spacing = 0.24f;
            float offset = (grid - 1) * spacing * 0.5f;
            for (int gx = 0; gx < grid; gx++)
            for (int gz = 0; gz < grid; gz++)
            {
                float x = gx * spacing - offset;
                float z = gz * spacing - offset;
                Part(parent, PrimitiveType.Cylinder,
                    new Vector3(x, baseY + 0.17f, z),
                    new Vector3(0.16f, 0.17f, 0.16f), color,
                    castShadow: false);
                Part(parent, PrimitiveType.Cylinder,
                    new Vector3(x, baseY + 0.345f, z),
                    new Vector3(0.13f, 0.012f, 0.13f),
                    new Color(0.82f, 0.84f, 0.88f),
                    castShadow: false);
            }
        }

        private void BuildTruck(Transform parent)
        {
            var truck = new GameObject("SalesTruck");
            truck.transform.SetParent(parent, false);
            truck.transform.position = TruckAway;
            _truck = truck.transform;

            var cabColor = new Color(0.15f, 0.5f, 0.75f);
            var boxColor = new Color(0.92f, 0.92f, 0.9f);
            var dark = new Color(0.16f, 0.16f, 0.18f);
            // Model faces -X (cab at the west end).
            // Cargo box + green stripe + roof.
            Part(truck.transform, PrimitiveType.Cube,
                new Vector3(0.9f, 1.75f, 0f),
                new Vector3(3.6f, 2.1f, 2.0f), boxColor);
            Part(truck.transform, PrimitiveType.Cube,
                new Vector3(0.9f, 1.15f, 0f),
                new Vector3(3.65f, 0.4f, 2.05f),
                new Color(0.2f, 0.65f, 0.3f));
            Part(truck.transform, PrimitiveType.Cube,
                new Vector3(0.9f, 2.88f, 0f),
                new Vector3(3.7f, 0.16f, 2.1f),
                new Color(0.7f, 0.72f, 0.75f));
            // Cab + windshield + bumper + headlights.
            Part(truck.transform, PrimitiveType.Cube,
                new Vector3(-1.75f, 1.15f, 0f),
                new Vector3(1.5f, 1.5f, 1.9f), cabColor);
            Part(truck.transform, PrimitiveType.Cube,
                new Vector3(-2.35f, 1.55f, 0f),
                new Vector3(0.35f, 0.7f, 1.7f),
                new Color(0.55f, 0.8f, 0.95f), emissive: true);
            Part(truck.transform, PrimitiveType.Cube,
                new Vector3(-2.55f, 0.55f, 0f),
                new Vector3(0.25f, 0.4f, 1.95f), dark);
            foreach (float sz in new[] { -0.65f, 0.65f })
                Part(truck.transform, PrimitiveType.Sphere,
                    new Vector3(-2.62f, 0.95f, sz),
                    new Vector3(0.22f, 0.22f, 0.22f),
                    new Color(1f, 0.9f, 0.55f), emissive: true);
            // Chassis.
            Part(truck.transform, PrimitiveType.Cube,
                new Vector3(0f, 0.55f, 0f),
                new Vector3(5.4f, 0.3f, 1.7f), dark);
            // Wheels (rotate while driving).
            foreach (float wx in new[] { -1.8f, 1.6f, 2.4f })
            foreach (float wz in new[] { -0.95f, 0.95f })
            {
                var wheel = Part(truck.transform, PrimitiveType.Cylinder,
                    new Vector3(wx, 0.42f, wz),
                    new Vector3(0.84f, 0.3f, 0.84f), dark);
                wheel.transform.localRotation =
                    Quaternion.Euler(90f, 0f, 0f);
                _wheels.Add(wheel.transform);
                Part(wheel.transform, PrimitiveType.Cylinder,
                    Vector3.zero, new Vector3(0.45f, 1.05f, 0.45f),
                    new Color(0.75f, 0.77f, 0.8f));
            }
            // Side sign facing the yard (+Z when parked facing -X:
            // readable face toward +Z needs yaw 180 like other signs).
            Sign(truck.transform, "RECYCLE",
                new Vector3(0.9f, 2.05f, 1.06f), 64,
                new Color(0.15f, 0.55f, 0.25f));
            truck.SetActive(false);
        }

        private void RefreshVisuals()
        {
            long pallets = FullPallets;
            // Batch G: a pallet just completed (50th can stored).
            if (_knownPallets >= 0 && pallets > _knownPallets)
                AudioManager.PlayPalletThunk();
            _knownPallets = pallets;
            long remainder = StoredCans % CansPerPallet;
            for (int i = 0; i < _palletVisuals.Count; i++)
            {
                bool full = i < pallets;
                bool partial = !full && i == pallets && remainder > 0;
                var slot = _palletVisuals[i];
                if (slot.activeSelf != (full || partial))
                    slot.SetActive(full || partial);
                // Partial pallet: bottom layer first, top layer
                // appears past half full (no squashed cans).
                if (i < _palletTopLayers.Count)
                    _palletTopLayers[i].SetActive(
                        full || remainder > CansPerPallet / 2);
            }
            if (_palletSign != null)
                _palletSign.text = $"PALLETS: {pallets}";
        }

        private static GameObject Part(Transform parent, PrimitiveType type,
            Vector3 localPos, Vector3 scale, Color color,
            bool emissive = false, bool castShadow = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var collider = go.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.material = emissive
                    ? DefaultMaterial.Emissive(color, 0.7f)
                    : DefaultMaterial.Shared(color);
                if (!castShadow)
                    renderer.shadowCastingMode =
                        UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go;
        }

        /// <summary>Fixed sign: backing board + depth-tested text,
        /// readable from +Z (yaw 180), same pattern as AddSign.</summary>
        private static TextMesh Sign(Transform parent, string text,
            Vector3 localPos, int fontSize, Color color)
        {
            var go = new GameObject("DockSign");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            tm.fontSize = fontSize;
            tm.characterSize = 0.1f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                var mat = DefaultMaterial.Text(tm.font, color);
                if (mat != null) renderer.material = mat;
                renderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            float width = Mathf.Max(1.6f, text.Length * fontSize * 0.0062f);
            float height = Mathf.Max(0.45f, fontSize * 0.011f);
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.transform.SetParent(go.transform, false);
            board.transform.localPosition = new Vector3(0f, 0f, 0.07f);
            board.transform.localScale = new Vector3(width, height, 0.06f);
            var boardCollider = board.GetComponent<Collider>();
            if (boardCollider != null) Destroy(boardCollider);
            var boardRenderer = board.GetComponent<MeshRenderer>();
            if (boardRenderer != null)
                boardRenderer.material =
                    DefaultMaterial.Shared(new Color(0.08f, 0.1f, 0.13f));
            return tm;
        }
    }
}
