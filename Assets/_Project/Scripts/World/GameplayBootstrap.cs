using System.Collections.Generic;
using BillionCansFactory.Audio;
using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Economy;
using BillionCansFactory.Factory;
using BillionCansFactory.Machines;
using BillionCansFactory.Player;
using BillionCansFactory.Progression;
using BillionCansFactory.Save;
using BillionCansFactory.UI;
using BillionCansFactory.VFX;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace BillionCansFactory.World
{
    /// <summary>
    /// Builds the playable starting level from code (guide sections 5,
    /// 6, 7, 10, 14, 16, 19, 25). Add this component to an EMPTY
    /// 02_Gameplay scene and press Play — no Inspector wiring, no
    /// authored prefabs, no .unity authoring needed yet:
    ///
    ///   ground + sunlight, can pile (west), sell kiosk (east), factory
    ///   line (north), South Yard (locked, south-east), first-person
    ///   player with touch controls, TouchHUD, shop, settings, tutorial
    ///   missions, and auto-save on background / focus loss.
    ///
    /// Placeholder art: primitives with flat colours (real models belong
    /// to Phase E polish / an artist pass). All gameplay logic lives in
    /// the systems (counter, economy, missions); this class only places things.
    ///
    /// Services: if the scene is opened directly (without 00_Bootstrap),
    /// missing services are registered with guide defaults so the scene
    /// still runs standalone.
    /// </summary>
    public class GameplayBootstrap : MonoBehaviour
    {
        [Header("Layout (guide defaults)")]
        [SerializeField] private Vector3 pilePosition = new Vector3(-6f, 0f, -6f);
        [SerializeField] private Vector3 kioskPosition = new Vector3(6f, 0f, -4f);
        [SerializeField] private Vector3 playerStart = new Vector3(0f, 1f, 6f);

        private PlayerInventory _inventory;
        private PlayerController _controller;
        private FirstPersonCamera _camera;
        private MissionTracker _missionTracker;
        private TouchHUD _hud;
        private UpgradeApplier _applier;
        private ShopPanel _shopPanel;
        private SettingsPanel _settingsPanel;
        private ZoneGate _southGate;
        private Transform _playerTransform;
        private SaveService _saveService;
        private FactoryGraph _factoryGraph;
        private readonly List<MachineBase> _factoryMachines = new List<MachineBase>();

        private void Awake()
        {
            GameSettings.LoadFromPlayerPrefs();
            EnsureServices();
        }

        private void Start()
        {
            EnsureEventSystem();
            BuildAudio();
            BuildLighting();
            BuildGround();
            BuildRoad();
            BuildScenery();
            var pile = BuildPile();
            BuildKiosk();
            BuildFactory();
            BuildFactoryShell();
            BuildPlayer(pile);
            BuildHUD();
            BuildMissions();
            BuildUpgrades();
            BuildShop();
            BuildQuality();
            BuildSettingsPanel();
            BuildSouthYard();
            BuildAutoSave();
            RestoreSaveIfRequested();
            GameEvents.RaiseGameStateChanged(GameState.Playing);
        }

        // ---------- Services ----------

        private static void EnsureServices()
        {
            if (!ServiceRegistry.IsRegistered<CanCounterService>())
                ServiceRegistry.Register(new CanCounterService(1_000_000_000L));
            if (!ServiceRegistry.IsRegistered<Wallet>())
                ServiceRegistry.Register(new Wallet(0));
            if (!ServiceRegistry.IsRegistered<EconomyService>())
                ServiceRegistry.Register(new EconomyService(
                    ServiceRegistry.Get<Wallet>(), ServiceRegistry.Get<CanCounterService>()));
            if (!ServiceRegistry.IsRegistered<UpgradeService>())
                ServiceRegistry.Register(new UpgradeService(ServiceRegistry.Get<Wallet>()));
            if (!ServiceRegistry.IsRegistered<MissionService>())
                ServiceRegistry.Register(new MissionService());
            if (!ServiceRegistry.IsRegistered<UnlockService>())
                ServiceRegistry.Register(new UnlockService());
            if (!ServiceRegistry.IsRegistered<SaveService>())
                ServiceRegistry.Register(new SaveService());
        }

        private static void EnsureEventSystem()
        {
            if (FindObjectOfType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

        // ---------- Audio & quality (Phase E) ----------

        private static void BuildAudio()
        {
            var audioGO = new GameObject("AudioManager");
            audioGO.AddComponent<AudioManager>();
        }

        private static void BuildQuality()
        {
            var qualityGO = new GameObject("QualityManager");
            qualityGO.AddComponent<QualityManager>();
        }

        private void BuildSettingsPanel()
        {
            var settingsGO = new GameObject("SettingsPanel");
            _settingsPanel = settingsGO.AddComponent<SettingsPanel>();
            // Opening settings freezes movement until it closes.
            _settingsPanel.OnVisibilityChanged = open => _controller?.SetMovementEnabled(!open);
            if (_hud != null)
                _hud.OnSettingsButtonPressed = () => _settingsPanel.Toggle();
        }

        // ---------- World ----------

        private static void BuildLighting()
        {
            var sunGO = new GameObject("Sun");
            var sun = sunGO.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sunGO.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.6f, 0.65f, 0.7f);
        }

        private static void BuildGround()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(4f, 1f, 4f); // 40 x 40 m
            SetColor(ground, new Color(0.55f, 0.48f, 0.35f));
            // Build #11: the player fell straight through the ground on
            // the first frames and never came back (the factory appeared
            // above, the world vanished). A Plane's MeshCollider is
            // infinitely thin: a CharacterController that spawns exactly
            // on it, or that moves down fast in one frame (a loading
            // hitch gives a huge first deltaTime), tunnels through it.
            // Replace it with a 1 m thick box (top at y = 0) that no
            // single frame can tunnel through.
            var meshCollider = ground.GetComponent<MeshCollider>();
            if (meshCollider != null) Destroy(meshCollider);
            var box = ground.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, -0.5f, 0f);
            box.size = new Vector3(10f, 1f, 10f); // scaled x4 -> 40 x 1 x 40 m
            // A few crates for cover / orientation.
            CreateBox("CrateA", new Vector3(-2f, 0.5f, 2f), new Vector3(1f, 1f, 1f),
                new Color(0.6f, 0.45f, 0.25f));
            CreateBox("CrateB", new Vector3(3f, 0.4f, 3f), new Vector3(0.8f, 0.8f, 0.8f),
                new Color(0.5f, 0.5f, 0.45f));
        }

        private CanWorldSpawner BuildPile()
        {
            var pileGO = new GameObject("CanPile");
            pileGO.transform.position = pilePosition;
            var collider = pileGO.AddComponent<SphereCollider>();
            collider.center = new Vector3(0f, 1.2f, 0f);
            collider.radius = 4.5f;
            return pileGO.AddComponent<CanWorldSpawner>();
        }

        private void BuildKiosk()
        {
            var kioskGO = new GameObject("SellKiosk");
            kioskGO.transform.position = kioskPosition;
            var collider = kioskGO.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 1.25f, 0f);
            collider.size = new Vector3(2.6f, 2.5f, 2f);
            kioskGO.AddComponent<SellPoint>();
            CreateBox("KioskBase", kioskPosition + new Vector3(0f, 0.6f, 0f),
                new Vector3(2.4f, 1.2f, 1.6f), new Color(0.15f, 0.55f, 0.25f), removeCollider: true);
            CreateBox("KioskRoof", kioskPosition + new Vector3(0f, 2.2f, 0f),
                new Vector3(2.8f, 0.15f, 2f), new Color(0.7f, 0.2f, 0.2f), removeCollider: true);
            CreateBox("KioskCounter", kioskPosition + new Vector3(0f, 1.05f, 0.9f),
                new Vector3(2.4f, 0.9f, 0.3f), new Color(0.75f, 0.7f, 0.6f), removeCollider: true);
        }

        // ---------- Factory (Phase C) ----------

        private void BuildFactoryShell()
        {
            // Open-front factory building around the machine line
            // (z = -10, x -2..16): back + side walls, roof slab and a big
            // sign, so the line reads as a factory, not floating boxes.
            // Build #9 had no shell at all — from spawn the line was a
            // row of small coloured boxes on an empty plain.
            CreateBox("FactoryBackWall", new Vector3(7f, 2.5f, -12.5f),
                new Vector3(24f, 5f, 0.4f), new Color(0.22f, 0.25f, 0.32f), removeCollider: true);
            CreateBox("FactoryLeftWall", new Vector3(-4.5f, 2.5f, -11f),
                new Vector3(0.4f, 5f, 3.5f), new Color(0.22f, 0.25f, 0.32f), removeCollider: true);
            CreateBox("FactoryRightWall", new Vector3(18.5f, 2.5f, -11f),
                new Vector3(0.4f, 5f, 3.5f), new Color(0.22f, 0.25f, 0.32f), removeCollider: true);
            CreateBox("FactoryRoof", new Vector3(7f, 5.2f, -11f),
                new Vector3(24f, 0.3f, 4f), new Color(0.3f, 0.3f, 0.36f), removeCollider: true);
            for (int i = 0; i < 5; i++)
                CreateBox("RoofBeam" + i, new Vector3(-2f + i * 4.5f, 4.95f, -11f),
                    new Vector3(0.25f, 0.25f, 3.6f), new Color(0.5f, 0.45f, 0.3f), removeCollider: true);
            // Sign board + 3D text on the back wall, facing the player.
            CreateBox("FactorySignBoard", new Vector3(7f, 4.1f, -12.25f),
                new Vector3(15f, 1.7f, 0.12f), new Color(0.08f, 0.1f, 0.13f), removeCollider: true);
            AddSign("FactorySign", "BILLION CANS FACTORY",
                new Vector3(7f, 4.1f, -12.15f), 96, Color.yellow);
            // Kiosk sign.
            AddSign("KioskSign", "SELL", new Vector3(6f, 3f, -4f), 72, Color.green);
        }

        /// <summary>3D sign text (legacy TextMesh, built-in font, no assets).</summary>
        private static void AddSign(string name, string text, Vector3 position, int fontSize, Color color)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            tm.fontSize = fontSize;
            tm.characterSize = 0.1f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            // Build #11 proved the legacy TextMesh reads mirrored from
            // the player side (its readable face points -Z). Turn it
            // 180° around Y so the text reads correctly from the front.
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        }

        private void BuildRoad()
        {
            // Dark strips: spawn -> factory, with branches to pile/kiosk.
            CreateBox("RoadMain", new Vector3(0f, 0.02f, -1f),
                new Vector3(3f, 0.04f, 14f), new Color(0.25f, 0.25f, 0.28f), removeCollider: true);
            CreateBox("RoadPile", new Vector3(-3f, 0.02f, -6f),
                new Vector3(6f, 0.04f, 2.5f), new Color(0.25f, 0.25f, 0.28f), removeCollider: true);
            CreateBox("RoadKiosk", new Vector3(3f, 0.02f, -4f),
                new Vector3(6f, 0.04f, 2.5f), new Color(0.25f, 0.25f, 0.28f), removeCollider: true);
        }

        private void BuildScenery()
        {
            // Hills on the horizon (natural boundary).
            CreateHill(new Vector3(-18f, 0f, -14f), new Vector3(12f, 3f, 8f));
            CreateHill(new Vector3(18f, 0f, -16f), new Vector3(12f, 3.5f, 8f));
            CreateHill(new Vector3(-16f, 0f, 14f), new Vector3(12f, 2.5f, 8f));
            CreateHill(new Vector3(16f, 0f, 15f), new Vector3(12f, 3f, 8f));
            // Trees.
            CreateTree(new Vector3(-12f, 0f, 2f));
            CreateTree(new Vector3(12f, 0f, 0f));
            CreateTree(new Vector3(-14f, 0f, -2f));
            CreateTree(new Vector3(14f, 0f, 10f));
            CreateTree(new Vector3(-10f, 0f, 12f));
            // Lamp posts along the main road.
            CreateLamp(new Vector3(-2.2f, 0f, -2f));
            CreateLamp(new Vector3(2.2f, 0f, 2f));
            CreateLamp(new Vector3(-2.2f, 0f, -6f));
            // Barrels near the factory + a crate near the kiosk.
            CreateBarrel(new Vector3(18f, 0.5f, -8f));
            CreateBarrel(new Vector3(18.6f, 0.5f, -7f));
            CreateBarrel(new Vector3(17.4f, 0.5f, -7.2f));
            CreateBox("CrateC", new Vector3(8.5f, 0.5f, -2f),
                new Vector3(1f, 1f, 1f), new Color(0.6f, 0.45f, 0.25f));
            // Ground patches for variation.
            CreateBox("PatchA", new Vector3(-8f, 0.01f, 8f),
                new Vector3(6f, 0.02f, 5f), new Color(0.45f, 0.55f, 0.3f), removeCollider: true);
            CreateBox("PatchB", new Vector3(10f, 0.01f, 10f),
                new Vector3(7f, 0.02f, 5f), new Color(0.5f, 0.42f, 0.3f), removeCollider: true);
        }

        private static void CreateHill(Vector3 position, Vector3 scale)
        {
            var hill = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            hill.name = "Hill";
            hill.transform.position = position;
            hill.transform.localScale = scale;
            SetColor(hill, new Color(0.28f, 0.45f, 0.25f));
            var c = hill.GetComponent<Collider>();
            if (c != null) Destroy(c);
        }

        private static void CreateTree(Vector3 position)
        {
            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "TreeTrunk";
            trunk.transform.position = position + new Vector3(0f, 1f, 0f);
            trunk.transform.localScale = new Vector3(0.5f, 2f, 0.5f);
            SetColor(trunk, new Color(0.4f, 0.28f, 0.15f));
            var canopy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            canopy.name = "TreeCanopy";
            canopy.transform.position = position + new Vector3(0f, 2.8f, 0f);
            canopy.transform.localScale = new Vector3(2.4f, 2.4f, 2.4f);
            SetColor(canopy, new Color(0.2f, 0.5f, 0.2f));
            var c = canopy.GetComponent<Collider>();
            if (c != null) Destroy(c);
        }

        private static void CreateLamp(Vector3 position)
        {
            CreateBox("LampPole", position + new Vector3(0f, 1.5f, 0f),
                new Vector3(0.15f, 3f, 0.15f), new Color(0.2f, 0.2f, 0.22f), removeCollider: true);
            var glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            glow.name = "LampGlow";
            glow.transform.position = position + new Vector3(0f, 3.1f, 0f);
            glow.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);
            SetColor(glow, new Color(1f, 0.85f, 0.4f));
            var c = glow.GetComponent<Collider>();
            if (c != null) Destroy(c);
        }

        private static void CreateBarrel(Vector3 position)
        {
            var barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            barrel.name = "Barrel";
            barrel.transform.position = position;
            barrel.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
            SetColor(barrel, new Color(0.7f, 0.4f, 0.15f));
        }

        private void BuildFactory()
        {
            // Line (guide sections 11, 12): sorter -> washer -> crusher
            // -> packer, with a conveyor between each pair. The dryer is
            // merged into the washer for Phase C (the guide allows this).
            // Positions run west->east along z = -10, facing the player.
            var sorter = CreateMachine<SorterMachine>("sorter", "Sorter",
                new Vector3(-2f, 0f, -10f), new Vector3(2.2f, 1.6f, 1.6f),
                new Color(0.9f, 0.75f, 0.15f), 2f);
            var conv1 = CreateMachine<ConveyorMachine>("conveyor_1", "Conveyor",
                new Vector3(1f, 0f, -10f), new Vector3(2.2f, 0.5f, 1.2f),
                new Color(0.5f, 0.5f, 0.55f), 1f);
            var washer = CreateMachine<WasherMachine>("washer", "Washer",
                new Vector3(4f, 0f, -10f), new Vector3(2.2f, 1.6f, 1.6f),
                new Color(0.2f, 0.5f, 0.9f), 3f);
            var conv2 = CreateMachine<ConveyorMachine>("conveyor_2", "Conveyor",
                new Vector3(7f, 0f, -10f), new Vector3(2.2f, 0.5f, 1.2f),
                new Color(0.5f, 0.5f, 0.55f), 1f);
            var crusher = CreateMachine<CrusherMachine>("crusher", "Crusher",
                new Vector3(10f, 0f, -10f), new Vector3(2.2f, 1.6f, 1.6f),
                new Color(0.8f, 0.25f, 0.2f), 2f);
            var conv3 = CreateMachine<ConveyorMachine>("conveyor_3", "Conveyor",
                new Vector3(13f, 0f, -10f), new Vector3(2.2f, 0.5f, 1.2f),
                new Color(0.5f, 0.5f, 0.55f), 1f);
            var packer = CreateMachine<PackerMachine>("packer", "Packer",
                new Vector3(16f, 0f, -10f), new Vector3(2.2f, 1.6f, 1.6f),
                new Color(0.2f, 0.7f, 0.3f), 2f);

            var graphGO = new GameObject("FactoryGraph");
            _factoryGraph = graphGO.AddComponent<FactoryGraph>();
            _factoryGraph.Link(sorter, conv1);
            _factoryGraph.Link(conv1, washer);
            _factoryGraph.Link(washer, conv2);
            _factoryGraph.Link(conv2, crusher);
            _factoryGraph.Link(crusher, conv3);
            _factoryGraph.Link(conv3, packer);
        }

        private T CreateMachine<T>(string id, string displayName, Vector3 position,
            Vector3 size, Color color, float processingTime) where T : MachineBase
        {
            var go = new GameObject(displayName);
            go.transform.position = position;
            var collider = go.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, size.y / 2f, 0f);
            collider.size = size;
            var machine = go.AddComponent<T>();
            machine.Configure(id, displayName, processingTime);

            // Visual body (placeholder). Its collider is removed: the
            // machine's own BoxCollider is the raycast target, and a
            // visual collider overlapping it would swallow the raycast
            // and break interaction (same fix as the kiosk visuals).
            CreateBox(displayName + "Body", position + new Vector3(0f, size.y / 2f, 0f),
                size, color, removeCollider: true);

            // Status light on top: green working, yellow idle, red blocked.
            var lightGO = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lightGO.name = displayName + "Light";
            lightGO.transform.position = position + new Vector3(0f, size.y + 0.25f, 0f);
            lightGO.transform.localScale = new Vector3(0.35f, 0.35f, 0.35f);
            var lightCollider = lightGO.GetComponent<Collider>();
            if (lightCollider != null) Destroy(lightCollider);
            SetColor(lightGO, Color.yellow);
            machine.SetStatusLight(lightGO.GetComponent<MeshRenderer>());

            // Working particles + pulse while the machine runs (Phase E).
            var vfx = go.AddComponent<MachineVFX>();
            vfx.Setup(machine, color);

            _factoryMachines.Add(machine);
            return machine;
        }

        // ---------- Player ----------

        private void BuildPlayer(CanWorldSpawner pile)
        {
            var playerGO = new GameObject("Player");
            playerGO.transform.position = playerStart;
            // Face -Z (yaw 180): the can pile is ahead-left, the kiosk
            // ahead-right and the factory line straight ahead. Yaw 0 faces
            // +Z (empty south ground) — build #9 shipped that way and the
            // player saw nothing but ground and sky at spawn.
            playerGO.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            _playerTransform = playerGO.transform;

            // Add order matters: each Awake() runs immediately on
            // AddComponent, so every dependency must already exist.
            var controller = playerGO.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.4f;
            controller.center = new Vector3(0f, 0.9f, 0f);

            var input = playerGO.AddComponent<PlayerInputReader>();
            _inventory = playerGO.AddComponent<PlayerInventory>();

            var cameraGO = new GameObject("FirstPersonCamera");
            cameraGO.transform.SetParent(playerGO.transform, false);
            cameraGO.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var camera = cameraGO.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            // Sound needs a listener in the scene (Phase E).
            cameraGO.AddComponent<AudioListener>();
            // FirstPersonCamera finds the PlayerInputReader via GetComponentInParent.
            _camera = cameraGO.AddComponent<FirstPersonCamera>();
            _camera.SetPlayerBody(playerGO.transform);
            _camera.SetSensitivity(GameSettings.TouchSensitivity);
            _camera.SetInvertY(GameSettings.InvertY);

            _controller = playerGO.AddComponent<PlayerController>();
            _controller.SetSpawnPoint(playerStart);
            playerGO.AddComponent<PlayerInteractor>();
            var dropHandler = playerGO.AddComponent<PlayerDropHandler>();
            dropHandler.SetPile(pile);

            // Store the reader for HUD wiring.
            _inputReader = input;
        }

        private PlayerInputReader _inputReader;

        private void BuildHUD()
        {
            var hudGO = new GameObject("TouchHUD");
            var hud = hudGO.AddComponent<TouchHUD>();
            _hud = hud;
            hud.SetInputReader(_inputReader);
            _inputReader.SetTouchControls(hud.Joystick, hud.LookArea);
        }

        private void BuildMissions()
        {
            var trackerGO = new GameObject("MissionTracker");
            _missionTracker = trackerGO.AddComponent<MissionTracker>();
        }

        // ---------- Progression (Phase D) ----------

        private void BuildUpgrades()
        {
            var applierGO = new GameObject("UpgradeApplier");
            _applier = applierGO.AddComponent<UpgradeApplier>();
            _applier.BindPlayer(_inventory, _controller);
            _applier.RegisterMachines(_factoryMachines);
        }

        private void BuildShop()
        {
            var shopGO = new GameObject("ShopPanel");
            _shopPanel = shopGO.AddComponent<ShopPanel>();
            _shopPanel.Bind(_applier);
            // Opening the shop freezes movement until it closes.
            _shopPanel.OnVisibilityChanged = open => _controller?.SetMovementEnabled(!open);
            if (_hud != null)
                _hud.OnShopButtonPressed = () => _shopPanel.Toggle();
        }

        private void BuildSouthYard()
        {
            // Second, richer pile (70% aluminum) behind a locked gate.
            // The pile stays inactive until the zone is unlocked; the
            // fence is only a visual cue — the inactive pile is the lock.
            var pileGO = new GameObject("SouthCanPile");
            pileGO.transform.position = new Vector3(10f, 0f, 8f);
            var pileCollider = pileGO.AddComponent<SphereCollider>();
            pileCollider.center = new Vector3(0f, 1.2f, 0f);
            pileCollider.radius = 4.5f;
            var spawner = pileGO.AddComponent<CanWorldSpawner>();
            spawner.SetWeights(new[] { 0.70f, 0.20f, 0.08f, 0.02f });

            var fenceGO = new GameObject("SouthYardFence");
            CreateBox("FenceLeft", new Vector3(7.5f, 0.75f, 4f), new Vector3(3f, 1.5f, 0.4f),
                new Color(0.55f, 0.4f, 0.2f)).transform.SetParent(fenceGO.transform, true);
            CreateBox("FenceRight", new Vector3(12.5f, 0.75f, 4f), new Vector3(3f, 1.5f, 0.4f),
                new Color(0.55f, 0.4f, 0.2f)).transform.SetParent(fenceGO.transform, true);

            var gateGO = new GameObject("SouthYardGate");
            gateGO.transform.position = new Vector3(10f, 0f, 4f);
            var gateCollider = gateGO.AddComponent<BoxCollider>();
            gateCollider.center = new Vector3(0f, 1f, 0f);
            gateCollider.size = new Vector3(2f, 2f, 0.6f);
            CreateBox("GateSign", new Vector3(10f, 1.7f, 4f), new Vector3(2f, 0.5f, 0.2f),
                new Color(0.85f, 0.7f, 0.2f), removeCollider: true).transform.SetParent(gateGO.transform, true);
            _southGate = gateGO.AddComponent<ZoneGate>();
            var requirement = new UnlockService.ZoneRequirement
            {
                ZoneId = "south_yard",
                DisplayName = "South Yard",
                CostMoney = 300,
                RequiredProcessed = 50,
                RequiredZoneId = string.Empty,
            };
            _southGate.Setup(requirement, fenceGO, pileGO);
        }

        private void BuildAutoSave()
        {
            _saveService = ServiceRegistry.Get<SaveService>();
            var handlerGO = new GameObject("MobileSaveHandler");
            var handler = handlerGO.AddComponent<MobileSaveHandler>();
            handler.SaveDataProvider = BuildSaveData;
        }

        // ---------- Save / load ----------

        private SaveData BuildSaveData()
        {
            var wallet = ServiceRegistry.Get<Wallet>();
            var counter = ServiceRegistry.Get<CanCounterService>();
            var upgrades = ServiceRegistry.Get<UpgradeService>();
            var unlocks = ServiceRegistry.Get<UnlockService>();
            var missions = ServiceRegistry.Get<MissionService>();

            var data = new SaveData
            {
                balance = wallet != null ? wallet.Balance : 0,
                totalGenerated = counter != null ? counter.TotalGenerated : 1_000_000_000L,
                remaining = counter != null ? counter.Remaining : 0,
                collected = counter != null ? counter.Collected : 0,
                processed = counter != null ? counter.Processed : 0,
                rejected = counter != null ? counter.Rejected : 0,
                inTransit = counter != null ? counter.InTransit : 0,
                upgradeLevels = upgrades != null ? upgrades.SnapshotLevels() : new Dictionary<string, int>(),
                unlockedZones = unlocks != null
                    ? new List<string>(unlocks.SnapshotUnlocked())
                    : new List<string> { "start_area" },
                missionProgress = missions != null
                    ? missions.SnapshotProgress()
                    : new Dictionary<string, long>(),
                completedMissions = missions != null
                    ? new List<string>(missions.SnapshotCompleted())
                    : new List<string>(),
                activeMissionId = missions?.ActiveMission?.missionId ?? string.Empty,
            };

            // Settings (Phase E): the live GameSettings are the source.
            GameSettings.WriteTo(data);

            if (_playerTransform != null)
            {
                Vector3 p = _playerTransform.position;
                // Never save a below-ground position: a save made while
                // falling would drop the player into the void on load.
                if (p.y < 0f) p = playerStart;
                data.playerPosition = new float[3] { p.x, p.y, p.z };
            }
            if (_inventory != null)
            {
                foreach (var can in _inventory.Carried)
                {
                    data.carriedCans.Add(new SaveData.SaveCanEntry
                    {
                        material = (int)can.Material,
                        state = (int)can.State,
                        contamination = can.Contamination,
                    });
                }
            }

            // Machine buffers (Phase C): a mid-cycle batch is saved as an
            // input entry and re-processed from scratch on load.
            if (_factoryMachines != null)
            {
                foreach (var machine in _factoryMachines)
                {
                    AddMachineEntries(data, machine, machine.GetInputSnapshot(), isInput: true);
                    AddMachineEntries(data, machine, machine.GetOutputSnapshot(), isInput: false);
                    if (machine.TryGetCurrentBatch(out var current))
                    {
                        data.machineBuffers.Add(new SaveData.SaveMachineEntry
                        {
                            machineId = machine.MachineId,
                            material = (int)current.Material,
                            state = (int)current.State,
                            quantity = current.Quantity,
                            quality = current.Quality,
                            isInput = true,
                        });
                    }
                }
            }
            return data;
        }

        private static void AddMachineEntries(SaveData data, MachineBase machine,
            List<ProcessingBatch> batches, bool isInput)
        {
            if (batches == null) return;
            foreach (var batch in batches)
            {
                data.machineBuffers.Add(new SaveData.SaveMachineEntry
                {
                    machineId = machine.MachineId,
                    material = (int)batch.Material,
                    state = (int)batch.State,
                    quantity = batch.Quantity,
                    quality = batch.Quality,
                    isInput = isInput,
                });
            }
        }

        private void RestoreSaveIfRequested()
        {
            if (!MainMenuController.ContinueRequested) return;
            MainMenuController.ResetContinueRequest();
            if (_saveService == null || !_saveService.TryLoad(out SaveData data) || data == null)
            {
                GameEvents.RaiseToast("Save file could not be loaded — starting fresh.");
                return;
            }

            // Settings (Phase E): the save wins over PlayerPrefs, then apply.
            GameSettings.LoadFrom(data);
            _camera?.SetSensitivity(GameSettings.TouchSensitivity);
            _camera?.SetInvertY(GameSettings.InvertY);
            AudioManager.ApplyMute();
            QualityManager.ApplyLevel(GameSettings.QualityLevel);

            ServiceRegistry.Get<Wallet>()?.Restore(data.balance);
            ServiceRegistry.Get<CanCounterService>()?.Restore(
                data.totalGenerated, data.remaining, data.collected,
                data.processed, data.rejected, data.inTransit);
            ServiceRegistry.Get<UpgradeService>()?.RestoreLevels(data.upgradeLevels);
            ServiceRegistry.Get<UnlockService>()?.Restore(
                new HashSet<string>(data.unlockedZones ?? new List<string>()));
            _missionTracker?.RestoreFromSave(
                data.missionProgress ?? new Dictionary<string, long>(),
                new HashSet<string>(data.completedMissions ?? new List<string>()),
                data.activeMissionId);

            // Upgrades (Phase D): levels were restored above; apply them
            // now so speeds, capacity and prices match the save.
            _applier?.ApplyAll();

            // South Yard gate (Phase D): match the restored unlock state.
            _southGate?.RefreshState();

            // Machine buffers (Phase C): restore each machine's input and
            // output queues by id. Unknown ids (older saves) are skipped.
            if (data.machineBuffers != null && _factoryMachines != null)
            {
                var byId = new Dictionary<string, MachineBase>();
                foreach (var machine in _factoryMachines) byId[machine.MachineId] = machine;
                var inputById = new Dictionary<string, List<ProcessingBatch>>();
                var outputById = new Dictionary<string, List<ProcessingBatch>>();
                foreach (var entry in data.machineBuffers)
                {
                    if (!byId.ContainsKey(entry.machineId)) continue;
                    var batch = new ProcessingBatch(
                        (CanMaterial)entry.material, (CanState)entry.state,
                        entry.quantity, entry.quality);
                    var dict = entry.isInput ? inputById : outputById;
                    if (!dict.TryGetValue(entry.machineId, out var list))
                    {
                        list = new List<ProcessingBatch>();
                        dict[entry.machineId] = list;
                    }
                    list.Add(batch);
                }
                foreach (var pair in byId)
                {
                    inputById.TryGetValue(pair.Key, out var input);
                    outputById.TryGetValue(pair.Key, out var output);
                    pair.Value.RestoreBuffers(input, output);
                }
            }

            if (_playerTransform != null && data.playerPosition != null && data.playerPosition.Length == 3)
            {
                // A save made while falling must not drop the player
                // into the void on load: below-ground positions reset
                // to the spawn point.
                Vector3 saved = new Vector3(
                    data.playerPosition[0], data.playerPosition[1], data.playerPosition[2]);
                // A standing player saves y = 0; only a clearly
                // below-ground position is a fall — reset those to spawn.
                _playerTransform.position = saved.y < -0.5f ? playerStart : saved;
            }
            if (_inventory != null)
            {
                foreach (var entry in data.carriedCans ?? new List<SaveData.SaveCanEntry>())
                {
                    var can = new CanInstanceData
                    {
                        Material = (CanMaterial)entry.material,
                        State = (CanState)entry.state,
                        MassKg = 0.015f,
                        SellValue = 1,
                        Contamination = entry.contamination,
                    };
                    _inventory.TryAdd(can, out _);
                }
            }
            GameEvents.RaiseToast("Save loaded.");
        }

        // ---------- Placeholder art helpers ----------

        private static GameObject CreateBox(string name, Vector3 position, Vector3 size, Color color,
            bool removeCollider = false)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.position = position;
            box.transform.localScale = size;
            SetColor(box, color);
            if (removeCollider)
            {
                // Visual-only box overlapping an interactable's collider:
                // its own collider would swallow the interaction raycast.
                var collider = box.GetComponent<Collider>();
                if (collider != null) Destroy(collider);
            }
            return box;
        }

        private static void SetColor(GameObject go, Color color)
        {
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer == null) return;
            // Builds #11-#13: the whole world rendered magenta. The
            // scenes are generated at build time with no materials, so
            // Unity strips the built-in Standard shader from the
            // player and every runtime primitive gets the error
            // shader — tinting the primitive's own material (build
            // #13) changed nothing, the ground went magenta too.
            // DefaultMaterial clones a Resources template whose
            // shader is guaranteed shipped (see DefaultMaterial.cs).
            renderer.material = DefaultMaterial.Tinted(color);
        }
    }
}
