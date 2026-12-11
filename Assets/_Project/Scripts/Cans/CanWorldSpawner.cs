using System.Collections;
using System.Collections.Generic;
using BillionCansFactory.Audio;
using BillionCansFactory.Core;
using BillionCansFactory.Player;
using BillionCansFactory.Progression;
using UnityEngine;

namespace BillionCansFactory.Cans
{
    /// <summary>
    /// The can pile in the starting area (guide sections 6, 8, 9).
    /// The pile is ONE logical count (CanCounterService.Remaining) plus
    /// one big visual mound and a few dozen pooled near cans — never one
    /// GameObject per can. The mound shrinks as Remaining falls.
    ///
    /// The pile is the interactable: the player looks at it and taps
    /// Interact to pick up one logical can (Dirty state, mixed material
    /// by weight). Pickup is refused with a clear reason when the bag
    /// is full (guide section 10).
    ///
    /// Placeholder art (Phase B): mound = squashed sphere, near cans =
    /// pooled CanViews. Replace the mound with a real pile model in
    /// Phase E; the counts and the interaction stay the same.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class CanWorldSpawner : MonoBehaviour, IInteractable
    {
        [Header("Pile")]
        [SerializeField] private float pileRadius = 4f;
        [SerializeField] private float moundHeight = 2.2f;
        [SerializeField] private int nearCanCount = 24;

        [Header("Can types (leave empty for built-in defaults)")]
        [SerializeField] private List<CanDefinition> definitions;

        public string InteractionLabel => "Pick up can";

        /// <summary>Heap footprint radius (worker stands/push-out and
        /// dressing all key off this so nobody stands in the pile).</summary>
        public float PileRadius => pileRadius;

        private CanCounterService _counter;
        private CanPool _pool;
        private Transform _mound;
        private readonly List<CanView> _nearViews = new List<CanView>();
        private Vector3 _moundBaseScale;

        // Material mix weights, in definitions order (Aluminum, Plastic,
        // Glass, Mixed, Coloured, Damaged — Batch C). Public so the
        // automated self-test can assert every heap mix sums to 1.
        public static readonly float[] MainMix =
            { 0.40f, 0.24f, 0.12f, 0.04f, 0.12f, 0.08f };
        public static readonly float[] SouthMix =
            { 0.60f, 0.16f, 0.06f, 0.02f, 0.10f, 0.06f };
        public static readonly float[] EastMix =
            { 0.75f, 0.08f, 0.03f, 0.01f, 0.09f, 0.04f };
        public static readonly float[] WestMix =
            { 0.83f, 0.04f, 0.015f, 0.005f, 0.08f, 0.03f };
        public static readonly float[] NorthMix =
            { 0.68f, 0.10f, 0.06f, 0.06f, 0.07f, 0.03f };

        private float[] _weights = MainMix;

        /// <summary>Replace the material mix weights (must match definitions order).</summary>
        public void SetWeights(float[] weights)
        {
            if (weights == null || weights.Length == 0) return;
            _weights = weights;
        }

        // Map-fix batch: yard heaps are VISIBLE while their zone is
        // locked (the map reads complete from the start), so the
        // lock can no longer be "pile inactive". A zone heap refuses
        // collection — player and worker alike — until its zone is
        // bought. Empty zone id = always open (main heap).
        private string _zoneId = string.Empty;

        public void SetZoneId(string zoneId) =>
            _zoneId = zoneId ?? string.Empty;

        public bool IsZoneLocked =>
            !string.IsNullOrEmpty(_zoneId) &&
            !(ServiceRegistry.Get<UnlockService>()
                ?.IsUnlocked(_zoneId) ?? false);

        /// <summary>Size the mound before the pile first activates
        /// (East Yard fits a smaller pile inside the fence). Call while
        /// the GameObject is inactive so Awake builds at this size.</summary>
        public void ConfigurePile(float radius, float height, int nearCans)
        {
            pileRadius = Mathf.Max(0.5f, radius);
            moundHeight = Mathf.Max(0.3f, height);
            nearCanCount = Mathf.Max(0, nearCans);
        }

        /// <summary>
        /// Worker pickup (content batch): take up to `maxCount` cans
        /// from the logical pile into a preallocated buffer, through
        /// the same counter path as the player's Interact pickup —
        /// Remaining is respected and can never go negative. Returns
        /// how many cans were taken (0 when the pile is empty).
        /// </summary>
        public int TryCollectForWorker(int maxCount, CanInstanceData[] into)
        {
            if (_counter == null || into == null || maxCount <= 0) return 0;
            if (IsZoneLocked) return 0;
            long take = System.Math.Min(
                System.Math.Min((long)maxCount, _counter.Remaining), into.Length);
            if (take <= 0) return 0;
            for (int i = 0; i < take; i++)
                into[i] = new CanInstanceData(PickDefinition(), CanState.Dirty);
            _counter.RegisterCollected(take);
            ReleaseOneNearView();
            return (int)take;
        }

        private void Awake()
        {
            _counter = ServiceRegistry.Get<CanCounterService>();
            if (definitions == null || definitions.Count == 0)
                definitions = CreateDefaultDefinitions();
            _pool = new CanPool(transform);
            BuildMoundVisual();
        }

        private void Start()
        {
            ScatterNearCans();
            RefreshMoundScale();
            if (_counter != null)
                _counter.OnCountersChanged += RefreshMoundScale;
        }

        private void OnDestroy()
        {
            if (_counter != null)
                _counter.OnCountersChanged -= RefreshMoundScale;
        }

        public bool CanInteract(PlayerInventory inventory) =>
            _counter != null && _counter.Remaining > 0 && !IsZoneLocked;

        public void Interact(PlayerInventory inventory)
        {
            if (inventory == null || _counter == null) return;
            if (IsZoneLocked) return;
            if (inventory.IsFull)
            {
                GameEvents.RaiseToast("Bag is full — sell your cans first.");
                return;
            }
            if (_counter.Remaining <= 0)
            {
                GameEvents.RaiseToast("The pile is empty.");
                return;
            }

            CanDefinition def = PickDefinition();
            var can = new CanInstanceData(def, CanState.Dirty);
            if (!inventory.TryAdd(can, out string reason))
            {
                GameEvents.RaiseToast(reason ?? "Can't pick that up.");
                return;
            }
            _counter.RegisterCollected(1);
            AudioManager.PlayPickup();
            Haptics.Play();
            ReleaseOneNearView();
        }

        /// <summary>Drop one carried can back into the world (Drop button).</summary>
        public bool DropOneAt(PlayerInventory inventory, Vector3 position)
        {
            if (inventory == null || _counter == null || inventory.CarriedCount <= 0) return false;
            if (!inventory.TryRemoveAt(inventory.CarriedCount - 1, out _)) return false;
            _counter.RegisterReturnedToWorld(1);

            var view = _pool.Get(position, Quaternion.Euler(Random.Range(0f, 360f), 0f, 90f));
            if (view != null)
            {
                view.ApplyTint(Color.gray);
                StartCoroutine(ReleaseAfter(view, 1.2f));
            }
            return true;
        }

        private IEnumerator ReleaseAfter(CanView view, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            _pool.Release(view);
        }

        private void BuildMoundVisual()
        {
            var mound = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            mound.name = "PileMound";
            mound.transform.SetParent(transform, false);
            // Low wide heap: sphere centre at ground level, so the
            // visible footprint is the full pileRadius and the top is
            // moundHeight — cans layered on the slope (DressPile) and
            // workers at radius + margin are clearly outside it.
            mound.transform.localPosition = Vector3.zero;
            mound.transform.localScale = new Vector3(
                pileRadius * 2f, moundHeight * 2f, pileRadius * 2f);
            _mound = mound.transform;
            _moundBaseScale = _mound.localScale;

            var renderer = mound.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                // Resources-template material (builds #11-#13: the
                // primitive's own material uses the error shader
                // because Standard is stripped from the player).
                // Round 3: the mound read as a plain grey heap.
                // Dark crushed-can brown-grey under the big coloured
                // dressing cans (GameplayBootstrap.DressPile).
                renderer.material = DefaultMaterial.Tinted(
                    new Color(0.34f, 0.31f, 0.27f));
            }
            // The sphere's own collider would block the raycast target;
            // the root collider (set up by GameplayBootstrap) is the
            // interactable surface, so remove this one.
            var moundCollider = mound.GetComponent<Collider>();
            if (moundCollider != null) Destroy(moundCollider);
        }

        private void ScatterNearCans()
        {
            for (int i = 0; i < nearCanCount; i++)
            {
                Vector3 pos = RandomPointOnMound();
                var view = _pool.Get(pos, Random.rotation);
                if (view == null) break;
                view.ApplyVisual(PickDefinition(), CanState.Dirty);
                _nearViews.Add(view);
            }
        }

        private Vector3 RandomPointOnMound()
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float r = pileRadius * Mathf.Sqrt(Random.Range(0.1f, 0.95f));
            float dome = Mathf.Sqrt(Mathf.Max(0f, 1f - (r / pileRadius) * (r / pileRadius)));
            float y = moundHeight * dome + 0.05f;
            return transform.TransformPoint(new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r));
        }

        private void ReleaseOneNearView()
        {
            if (_nearViews.Count == 0) return;
            var view = _nearViews[_nearViews.Count - 1];
            _nearViews.RemoveAt(_nearViews.Count - 1);
            _pool.Release(view);
        }

        private void RefreshMoundScale()
        {
            if (_mound == null || _counter == null || _counter.TotalGenerated <= 0) return;
            float fraction = (float)_counter.Remaining / _counter.TotalGenerated;
            // Never vanish entirely while cans remain; shrink visibly.
            float s = 0.3f + 0.7f * fraction;
            _mound.localScale = _moundBaseScale * s;
        }

        private CanDefinition PickDefinition()
        {
            // Weights follow definitions order: Aluminum, Plastic, Glass, Mixed.
            float roll = Random.value;
            float acc = 0f;
            for (int i = 0; i < definitions.Count && i < _weights.Length; i++)
            {
                acc += _weights[i];
                if (roll <= acc) return definitions[i];
            }
            return definitions[definitions.Count - 1];
        }

        private static List<CanDefinition> CreateDefaultDefinitions()
        {
            var list = new List<CanDefinition>
            {
                CreateDefinition("Aluminum Can", CanMaterial.Aluminum, 0.015f, 0.5f, 1, new Color(0.75f, 0.77f, 0.8f)),
                CreateDefinition("Plastic Bottle", CanMaterial.Plastic, 0.02f, 0.6f, 1, new Color(0.55f, 0.75f, 0.9f)),
                CreateDefinition("Glass Bottle", CanMaterial.Glass, 0.2f, 0.4f, 1, new Color(0.45f, 0.75f, 0.45f)),
                CreateDefinition("Mixed Container", CanMaterial.Mixed, 0.05f, 0.8f, 0, new Color(0.6f, 0.5f, 0.35f)),
                CreateDefinition("Coloured Can", CanMaterial.Coloured, 0.015f, 0.55f, 1, new Color(0.9f, 0.25f, 0.75f)),
                CreateDefinition("Damaged Can", CanMaterial.Damaged, 0.015f, 0.85f, 1, new Color(0.35f, 0.3f, 0.25f)),
            };
            return list;
        }

        private static CanDefinition CreateDefinition(string name, CanMaterial material,
            float massKg, float contamination, long baseValue, Color tint)
        {
            var def = ScriptableObject.CreateInstance<CanDefinition>();
            def.displayName = name;
            def.material = material;
            def.massKg = massKg;
            def.contamination = contamination;
            def.baseSellValue = baseValue;
            def.tint = tint;
            def.canBeCrushed = material != CanMaterial.Glass;
            return def;
        }
    }
}
