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
using BillionCansFactory.Workers;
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
        // Pile layout (fix batch): heaps sit off to the sides/corners
        // so they no longer block spawn view, factory front or paths.
        // Main: west open ground. South: SE corner of its yard.
        // East: beyond the east gate. West: NW corner of its yard.
        [SerializeField] private Vector3 pilePosition = new Vector3(-11f, 0f, -3f);
        private static readonly Vector3 SouthPilePos = new Vector3(12f, 0f, 10.3f);
        private static readonly Vector3 EastPilePos = new Vector3(17.5f, 0f, 3f);
        private static readonly Vector3 WestPilePos = new Vector3(-12.5f, 0f, 10f);
        // Batch E North Yard: north-west, west of the factory shell
        // and north of the main heap — genuinely open ground (the
        // factory closes x -5..24 at z -10, main heap at (-11,-3),
        // billboard at (-16.5,-9), pine at (-15,-6)). Gate in a new
        // fence line at z = -7, reachable on foot from the main yard
        // without crossing any locked zone.
        private static readonly Vector3 NorthPilePos = new Vector3(-10.5f, 0f, -11f);
        private static readonly Vector3 NorthGatePos = new Vector3(-10f, 0f, -7f);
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
        private StatsPanel _statsPanel;
        private ZoneGate _southGate;
        private ZoneGate _eastGate;
        private ZoneGate _westGate;
        private ZoneGate _northGate;
        // Shared South/East border blocker (z = 4, x 15..20.4):
        // owned by both gates, on while either yard is locked.
        private Collider _southEastBorder;
        private CanWorldSpawner _pile;
        private CanWorldSpawner _southPile;
        private CanWorldSpawner _eastPile;
        private CanWorldSpawner _westPile;
        private CanWorldSpawner _northPile;
        private MachineUpgradePanel _machinePanel;
        private CompanyContracts _contracts;
        private MissionArrow _missionArrow;
        private Tutorial _tutorial;
        private int _realMachineIndex;
        private Light _sun;
        private Camera _mainCamera;
        private SorterMachine _sorter;
        private PackerMachine _packer;
        private TruckSystem _truck;
        private MobileSaveHandler _saveHandler;
        private WorkerManager _workers;
        private Transform _playerTransform;
        private SaveService _saveService;
        private FactoryGraph _factoryGraph;
        private readonly List<MachineBase> _factoryMachines = new List<MachineBase>();

        private void Awake()
        {
            GameSettings.LoadFromPlayerPrefs();
            GameSettings.ApplyFps();
            EnsureServices();
        }

        private void Start()
        {
            // Batch F: factory level baseline for a fresh game;
            // RestoreSaveIfRequested overwrites/seeds it on Continue.
            FactoryLevel.Reset();
            EnsureEventSystem();
            BuildAudio();
            BuildLighting();
            BuildGround();
            BuildRoad();
            BuildScenery();
            var pile = BuildPile();
            _pile = pile;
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
            BuildStatsPanel();
            BuildSouthYard();
            BuildEastYard();
            BuildWestYard();
            BuildNorthYard();
            BuildMapBoundary();
            BuildMachinePanel();
            BuildContracts();
            BuildWorkers();
            BuildTruckDock();
            BuildDayNightAndAmbience();
            BuildRound3Extras();
            BuildTutorial();
            BuildAutoSave();
            bool restored = RestoreSaveIfRequested();
            // Batch G: first-minute tutorial only on a brand-new
            // game that has never finished/skipped it. Continue with
            // an existing save never sees it; prestige (which does
            // not reload the scene) cannot retrigger it.
            if (!restored && !Tutorial.DoneFlag)
                _tutorial?.StartTutorial();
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

        private void BuildStatsPanel()
        {
            var statsGO = new GameObject("StatsPanel");
            _statsPanel = statsGO.AddComponent<StatsPanel>();
            _statsPanel.OnVisibilityChanged = open => _controller?.SetMovementEnabled(!open);
            if (_hud != null)
                _hud.OnStatsButtonPressed = () => _statsPanel.Toggle();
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

        private void BuildLighting()
        {
            // Warm afternoon sun with shadows. QualityManager owns the
            // on/off switch (QualitySettings.shadows per level: Low =
            // off, Medium = hard, High = all), so the light only needs
            // sensible shadow settings of its own.
            var sunGO = new GameObject("Sun");
            var sun = sunGO.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.92f, 0.78f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.4f;
            sunGO.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            _sun = sun;
            QualitySettings.shadowDistance = 45f;
            QualitySettings.shadowCascades = 2;

            // Hemisphere ambient: sky blue from above, warm ground
            // bounce from below — much less flat than the old flat grey.
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.68f, 0.85f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.62f, 0.55f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.36f, 0.26f);

            // Light haze so the hills sit back; colour matches the
            // camera background set in BuildPlayer (no skybox asset
            // exists in the generated scene, so the camera clears to
            // this sky colour and fog blends the horizon into it).
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = SkyColor;
            RenderSettings.fogStartDistance = 32f;
            RenderSettings.fogEndDistance = 95f;
        }

        private static readonly Color SkyColor = new Color(0.62f, 0.78f, 0.92f);

        private static void BuildGround()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            // Map-fix batch: one complete map. The ground now spans
            // the whole playable area and beyond (x -23..33,
            // z -21..19) — the old 40x40 m plane ended at x = 20,
            // short of the packer (x = 22) and the factory's east
            // end, so the map literally ran out. The invisible
            // boundary (BuildMapBoundary) confines the player well
            // inside this.
            ground.transform.position = new Vector3(5f, 0f, -1f);
            ground.transform.localScale = new Vector3(5.6f, 1f, 4f);
            // Round-3 graphics: procedural grass texture instead of
            // one flat colour.
            var groundRenderer = ground.GetComponent<MeshRenderer>();
            if (groundRenderer != null)
                groundRenderer.material = DefaultMaterial.Textured(
                    NoiseTexture("grass", new Color(0.36f, 0.52f, 0.26f),
                        new Color(0.5f, 0.62f, 0.32f), 1101),
                    Color.white, 22f);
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
            box.size = new Vector3(10f, 1f, 10f); // scaled -> 56 x 1 x 40 m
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
            pileGO.SetActive(false); // configure before Awake builds it
            var collider = pileGO.AddComponent<SphereCollider>();
            collider.center = new Vector3(0f, 0.7f, 0f);
            collider.radius = 3.05f;
            var spawner = pileGO.AddComponent<CanWorldSpawner>();
            spawner.ConfigurePile(2.6f, 1.15f, 16);
            DressPile(pileGO, 120, 20261211, 2.6f, 1.15f,
                new[] { 0.40f, 0.24f, 0.12f, 0.04f, 0.12f, 0.08f });
            pileGO.SetActive(true);
            return spawner;
        }

        private void BuildKiosk()
        {
            var kioskGO = new GameObject("SellKiosk");
            kioskGO.transform.position = kioskPosition;
            var collider = kioskGO.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 1.25f, 0f);
            collider.size = new Vector3(2.6f, 2.5f, 2f);
            kioskGO.AddComponent<SellPoint>();

            // Booth: green base, cream counter facing the yard (+Z),
            // four posts, slanted red canopy, sign board under the
            // SELL text (added in BuildFactoryShell at y 3).
            Vector3 p = kioskPosition;
            var green = new Color(0.15f, 0.55f, 0.25f);
            var cream = new Color(0.85f, 0.8f, 0.68f);
            var wood = new Color(0.45f, 0.32f, 0.18f);
            CreateBox("KioskBase", p + new Vector3(0f, 0.55f, 0f),
                new Vector3(2.4f, 1.1f, 1.6f), green, removeCollider: true);
            CreateBox("KioskBackPanel", p + new Vector3(0f, 1.7f, -0.72f),
                new Vector3(2.4f, 1.3f, 0.12f), cream, removeCollider: true);
            CreateBox("KioskCounter", p + new Vector3(0f, 1.12f, 0.85f),
                new Vector3(2.6f, 0.1f, 0.55f), wood, removeCollider: true);
            CreateBox("KioskCounterFront", p + new Vector3(0f, 0.6f, 1.05f),
                new Vector3(2.6f, 1.0f, 0.1f), cream, removeCollider: true);
            foreach (float sx in new[] { -1.15f, 1.15f })
                foreach (float sz in new[] { -0.75f, 0.95f })
                    CreateCyl("KioskPost", p + new Vector3(sx, 1.35f, sz),
                        0.06f, 2.7f, wood);
            // Canopy: slanted slab + front fascia stripe.
            CreatePrim("KioskCanopy", PrimitiveType.Cube,
                p + new Vector3(0f, 2.78f, 0.1f), new Vector3(3.1f, 0.12f, 2.5f),
                new Color(0.72f, 0.2f, 0.18f), new Vector3(7f, 0f, 0f));
            CreatePrim("KioskFascia", PrimitiveType.Cube,
                p + new Vector3(0f, 2.62f, 1.32f), new Vector3(3.1f, 0.34f, 0.08f),
                cream, new Vector3(7f, 0f, 0f));
            // Sign board behind the SELL text + two stubs to the canopy.
            CreateBox("KioskSignBoard", p + new Vector3(0f, 2.95f, -0.12f),
                new Vector3(1.5f, 0.62f, 0.08f), new Color(0.08f, 0.12f, 0.09f),
                removeCollider: true);
            // Crates + barrel cluster beside the booth.
            CreateBox("KioskCrate1", p + new Vector3(1.9f, 0.4f, 0.6f),
                new Vector3(0.8f, 0.8f, 0.8f), new Color(0.6f, 0.45f, 0.25f));
            CreateBox("KioskCrate2", p + new Vector3(1.85f, 1.15f, 0.55f),
                new Vector3(0.65f, 0.65f, 0.65f), new Color(0.55f, 0.4f, 0.22f));
            CreateBarrel(p + new Vector3(-1.9f, 0.5f, 0.7f));
            CreateBarrel(p + new Vector3(-2.5f, 0.5f, 0.1f));
        }

        // ---------- Factory (Phase C) ----------

        private void BuildFactoryShell()
        {
            // Open-front factory building around the machine line
            // (z = -10, x -2..16): back + side walls with window
            // strips, front pillars + header beam (the entrance faces
            // spawn), overhanging roof, chimney with smoke, big sign.
            // All dressing is collider-free so interaction raycasts and
            // walking are exactly as before.
            var wall = new Color(0.42f, 0.46f, 0.52f);
            var wallDark = new Color(0.3f, 0.33f, 0.4f);
            var trim = new Color(0.85f, 0.55f, 0.15f);
            var window = new Color(0.62f, 0.82f, 0.95f);

            CreateBox("FactoryBackWall", new Vector3(9.5f, 2.5f, -12.5f),
                new Vector3(29f, 5f, 0.4f), wall, removeCollider: true);
            CreateBox("FactoryLeftWall", new Vector3(-4.5f, 2.5f, -11f),
                new Vector3(0.4f, 5f, 3.5f), wall, removeCollider: true);
            CreateBox("FactoryRightWall", new Vector3(24f, 2.5f, -11f),
                new Vector3(0.4f, 5f, 3.5f), wall, removeCollider: true);
            // Skirting band along the back wall base.
            CreateBox("FactorySkirt", new Vector3(9.5f, 0.35f, -12.28f),
                new Vector3(29f, 0.7f, 0.06f), wallDark, removeCollider: true);

            // Window strips on the back wall (emissive-look panes with
            // mullions), below the sign board.
            for (int i = 0; i < 10; i++)
            {
                float x = -3f + i * 2.85f;
                CreatePrim("FactoryWindow", PrimitiveType.Cube,
                    new Vector3(x, 2.85f, -12.27f), new Vector3(2.1f, 0.95f, 0.06f),
                    window, emissive: true, castShadow: false);
                CreateBox("WindowMullion", new Vector3(x, 2.85f, -12.23f),
                    new Vector3(0.08f, 0.95f, 0.05f), wallDark, removeCollider: true);
                CreateBox("WindowSill", new Vector3(x, 2.32f, -12.24f),
                    new Vector3(2.2f, 0.09f, 0.08f), trim, removeCollider: true);
            }
            // Side wall windows.
            foreach (float sx in new[] { -4.27f, 23.77f })
                CreatePrim("FactorySideWindow", PrimitiveType.Cube,
                    new Vector3(sx, 2.85f, -11f), new Vector3(0.06f, 0.95f, 2.2f),
                    window, emissive: true, castShadow: false);

            // Roof with overhang + fascia trim + beams.
            CreateBox("FactoryRoof", new Vector3(9.5f, 5.25f, -10.9f),
                new Vector3(30f, 0.3f, 4.6f), new Color(0.36f, 0.3f, 0.28f),
                removeCollider: true);
            CreateBox("RoofFascia", new Vector3(9.5f, 5.02f, -8.66f),
                new Vector3(30f, 0.42f, 0.12f), trim, removeCollider: true);
            for (int i = 0; i < 7; i++)
                CreateBox("RoofBeam" + i, new Vector3(-3.5f + i * 4.2f, 4.92f, -10.9f),
                    new Vector3(0.25f, 0.25f, 4f), new Color(0.4f, 0.36f, 0.3f),
                    removeCollider: true);

            // Front pillars + header beam: the open entrance facing
            // spawn. Pillars sit between machines (x -3.5..17.5) so
            // they never visually block a machine front.
            foreach (float x in new[] { -4.2f, 2.5f, 8.5f, 14.5f, 20.5f, 23.7f })
            {
                CreateBox("FactoryPillar", new Vector3(x, 2.45f, -8.75f),
                    new Vector3(0.45f, 4.9f, 0.45f), wallDark, removeCollider: true);
                CreateBox("PillarCap", new Vector3(x, 4.72f, -8.75f),
                    new Vector3(0.65f, 0.22f, 0.65f), trim, removeCollider: true);
                CreateBox("PillarBase", new Vector3(x, 0.25f, -8.75f),
                    new Vector3(0.65f, 0.5f, 0.65f), wallDark, removeCollider: true);
            }
            CreateBox("FactoryHeader", new Vector3(9.5f, 4.55f, -8.75f),
                new Vector3(28.4f, 0.5f, 0.35f), wallDark, removeCollider: true);

            // Chimney behind the right end of the building + smoke.
            CreateCyl("Chimney", new Vector3(23.2f, 3.6f, -13.6f),
                0.55f, 7.2f, new Color(0.62f, 0.3f, 0.24f));
            CreateCyl("ChimneyBand", new Vector3(23.2f, 6.4f, -13.6f),
                0.6f, 0.35f, new Color(0.85f, 0.82f, 0.78f));
            CreateCyl("ChimneyCap", new Vector3(23.2f, 7.3f, -13.6f),
                0.68f, 0.25f, new Color(0.25f, 0.25f, 0.28f));
            BuildChimneySmoke(new Vector3(23.2f, 7.55f, -13.6f));

            // Sign board + 3D text on the back wall, facing the player.
            CreateBox("FactorySignBoard", new Vector3(9.5f, 4.1f, -12.25f),
                new Vector3(15f, 1.7f, 0.12f), new Color(0.08f, 0.1f, 0.13f), removeCollider: true);
            CreateBox("SignTrimTop", new Vector3(9.5f, 5.0f, -12.24f),
                new Vector3(15.2f, 0.12f, 0.1f), trim, removeCollider: true);
            CreateBox("SignTrimBottom", new Vector3(9.5f, 3.2f, -12.24f),
                new Vector3(15.2f, 0.12f, 0.1f), trim, removeCollider: true);
            AddSign("FactorySign", "BILLION CANS FACTORY",
                new Vector3(9.5f, 4.1f, -12.15f), 96, Color.yellow);
            // Kiosk sign (board + booth are in BuildKiosk).
            AddSign("KioskSign", "SELL", new Vector3(6f, 2.95f, -3.86f), 52, Color.green);
        }

        /// <summary>Looping grey smoke from the chimney (particles only,
        /// DefaultMaterial.Particles; hidden if no particle shader).</summary>
        private static void BuildChimneySmoke(Vector3 position)
        {
            var go = new GameObject("ChimneySmoke");
            go.transform.position = position;
            var particles = go.AddComponent<ParticleSystem>();

            var main = particles.main;
            main.loop = true;
            main.playOnAwake = true;
            main.duration = 4f;
            main.startLifetime = 3.6f;
            main.startSpeed = 0.55f;
            main.startSize = 0.55f;
            main.maxParticles = 42;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = particles.emission;
            emission.rateOverTime = 7f;

            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.32f;

            // Rise and drift sideways as the puff ages; grow + fade.
            var velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.y = new ParticleSystem.MinMaxCurve(1.15f);
            velocity.x = new ParticleSystem.MinMaxCurve(0.35f);

            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f,
                AnimationCurve.Linear(0f, 0.55f, 1f, 2.6f));

            var colour = particles.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.82f, 0.82f, 0.84f), 0f),
                    new GradientColorKey(new Color(0.9f, 0.9f, 0.92f), 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.38f, 0.18f),
                    new GradientAlphaKey(0f, 1f),
                });
            colour.color = new ParticleSystem.MinMaxGradient(gradient);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                var mat = DefaultMaterial.Particles(
                    new Color(0.85f, 0.85f, 0.87f, 0.4f));
                if (mat != null)
                {
                    renderer.material = mat;
                    renderer.shadowCastingMode =
                        UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                else
                {
                    renderer.enabled = false;
                }
            }
        }

        /// <summary>
        /// 3D sign text (legacy TextMesh, built-in font, no assets).
        /// Batch A fix (user: sign texts floated over everything):
        /// the built-in font material ignores depth, so text showed
        /// through walls. The renderer now uses DefaultMaterial.Text
        /// (depth-tested Unlit/Transparent clone), and a backing
        /// board is mounted just behind the text so it reads as a
        /// fixed sign, sized approximately to the text.
        /// </summary>
        private static TextMesh AddSign(string name, string text, Vector3 position, int fontSize, Color color,
            float yawDegrees = 180f)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            // Build #11 proved the legacy TextMesh reads mirrored from
            // the player side (its readable face points -Z). Turn it
            // 180° around Y so the text reads correctly from the front.
            go.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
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
            // Backing board behind the text (local +Z is behind the
            // readable face after the 180 yaw), contrast-picked.
            float width = Mathf.Max(0.8f, text.Length * fontSize * 0.0062f);
            float height = Mathf.Max(0.4f, fontSize * 0.011f);
            float luminance = 0.299f * color.r + 0.587f * color.g +
                0.114f * color.b;
            var boardColor = luminance < 0.35f
                ? new Color(0.85f, 0.7f, 0.2f)
                : new Color(0.08f, 0.1f, 0.13f);
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = name + "Board";
            board.transform.SetParent(go.transform, false);
            board.transform.localPosition = new Vector3(0f, 0f, 0.07f);
            board.transform.localScale = new Vector3(width, height, 0.06f);
            var boardCollider = board.GetComponent<Collider>();
            if (boardCollider != null) Destroy(boardCollider);
            var boardRenderer = board.GetComponent<MeshRenderer>();
            if (boardRenderer != null)
                boardRenderer.material = DefaultMaterial.Shared(boardColor);
            // Map-fix batch: yard gates swap the sign text when the
            // zone opens (price drops off).
            return tm;
        }

        private void BuildRoad()
        {
            // Dark strips: spawn -> factory, with branches to pile/kiosk.
            var asphalt = new Color(0.24f, 0.24f, 0.27f);
            var line = new Color(0.92f, 0.9f, 0.82f);
            var roadMain = CreateBox("RoadMain", new Vector3(0f, 0.02f, -1f),
                new Vector3(3f, 0.04f, 14f), asphalt, removeCollider: true);
            ApplyTexture(roadMain, "asphalt",
                new Color(0.2f, 0.2f, 0.23f), new Color(0.3f, 0.3f, 0.34f), 2202, 4f);
            CreateBox("RoadPile", new Vector3(-5.5f, 0.02f, -3f),
                new Vector3(11f, 0.04f, 2.5f), asphalt, removeCollider: true);
            CreateBox("RoadKiosk", new Vector3(3f, 0.02f, -4f),
                new Vector3(6f, 0.04f, 2.5f), asphalt, removeCollider: true);
            // Batch E: branch from the pile road to the North Yard gate.
            CreateBox("RoadNorth", new Vector3(-10f, 0.02f, -5f),
                new Vector3(2.5f, 0.04f, 4.5f), asphalt, removeCollider: true);
            // Map-fix batch: a road branch to every yard gate, so
            // the complete map reads connected whether a yard is
            // locked or not (south gate, west gate, east gate).
            CreateBox("RoadSouthGate", new Vector3(10f, 0.02f, 0f),
                new Vector3(2.5f, 0.04f, 8.5f), asphalt, removeCollider: true);
            CreateBox("RoadWestGate", new Vector3(-5f, 0.02f, 7f),
                new Vector3(8.5f, 0.04f, 2.5f), asphalt, removeCollider: true);
            CreateBox("RoadEastGate", new Vector3(11f, 0.02f, 0.5f),
                new Vector3(8.5f, 0.04f, 2.5f), asphalt, removeCollider: true);
            // Edge lines on the main road + centre dashes.
            foreach (float sx in new[] { -1.38f, 1.38f })
                CreateBox("RoadEdge", new Vector3(sx, 0.045f, -1f),
                    new Vector3(0.12f, 0.02f, 14f), line, removeCollider: true);
            for (int i = 0; i < 7; i++)
                CreateBox("RoadDash", new Vector3(0f, 0.045f, 5.2f - i * 2f),
                    new Vector3(0.14f, 0.02f, 0.9f),
                    new Color(0.95f, 0.8f, 0.25f), removeCollider: true);
            // Concrete apron in front of the factory line (extended
            // east to the packer in the map-fix batch).
            var apron = CreateBox("FactoryApron", new Vector3(9.5f, 0.015f, -9.6f),
                new Vector3(29f, 0.03f, 3.4f), new Color(0.58f, 0.58f, 0.56f),
                removeCollider: true);
            ApplyTexture(apron, "concrete",
                new Color(0.52f, 0.52f, 0.5f), new Color(0.64f, 0.64f, 0.62f), 3303, 10f);
        }

        // ---------- Procedural textures (round-3 graphics) ----------

        private static readonly System.Collections.Generic.Dictionary<string, Texture2D>
            TextureCache = new System.Collections.Generic.Dictionary<string, Texture2D>();

        /// <summary>Tileable value-noise texture between two colours,
        /// generated once and cached. Wrap-around sampling keeps the
        /// tiling seamless.</summary>
        private static Texture2D NoiseTexture(string name, Color a, Color b, int seed)
        {
            if (TextureCache.TryGetValue(name, out var cached) && cached != null)
                return cached;
            const int size = 128;
            var rng = new System.Random(seed);
            var grid = new float[17, 17];
            for (int y = 0; y < 17; y++)
                for (int x = 0; x < 17; x++)
                    grid[x, y] = (float)rng.NextDouble();
            for (int i = 0; i < 17; i++) { grid[16, i] = grid[0, i]; grid[i, 16] = grid[i, 0]; }
            var texture = new Texture2D(size, size, TextureFormat.RGB24, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float gx = x / (float)size * 16f;
                    float gy = y / (float)size * 16f;
                    int x0 = (int)gx, y0 = (int)gy;
                    float fx = gx - x0, fy = gy - y0;
                    float v = Mathf.Lerp(
                        Mathf.Lerp(grid[x0, y0], grid[x0 + 1, y0], fx),
                        Mathf.Lerp(grid[x0, y0 + 1], grid[x0 + 1, y0 + 1], fx), fy);
                    float speckle = ((x * 31 + y * 17 + seed) % 13) / 13f * 0.08f;
                    pixels[y * size + x] = Color.Lerp(a, b, v) *
                        (0.94f + speckle);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(true);
            TextureCache[name] = texture;
            return texture;
        }

        private static void ApplyTexture(GameObject go, string name,
            Color a, Color b, int seed, float tiling)
        {
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
                renderer.material = DefaultMaterial.Textured(
                    NoiseTexture(name, a, b, seed), Color.white, tiling);
        }

        private void BuildScenery()
        {
            // Hills on the horizon (natural boundary), two-tone.
            CreateHill(new Vector3(-18f, 0f, -14f), new Vector3(12f, 3f, 8f),
                new Color(0.3f, 0.48f, 0.27f));
            CreateHill(new Vector3(18f, 0f, -16f), new Vector3(12f, 3.5f, 8f),
                new Color(0.26f, 0.44f, 0.25f));
            CreateHill(new Vector3(-16f, 0f, 14f), new Vector3(12f, 2.5f, 8f),
                new Color(0.33f, 0.5f, 0.28f));
            CreateHill(new Vector3(16f, 0f, 15f), new Vector3(12f, 3f, 8f),
                new Color(0.28f, 0.46f, 0.26f));
            CreateHill(new Vector3(0f, 0f, -22f), new Vector3(20f, 4.5f, 9f),
                new Color(0.34f, 0.52f, 0.32f));

            // Round trees + pines, varied sizes/greens.
            CreateTree(new Vector3(-12f, 0f, 2f), 1.1f, 0);
            CreateTree(new Vector3(-4f, 0f, 10.5f), 0.95f, 1); // moved: East Yard pile sits at (11, 0.5)
            CreateTree(new Vector3(-14.5f, 0f, 0.5f), 1.25f, 2); // clear of main heap
            CreateTree(new Vector3(5.5f, 0f, 10.5f), 1.05f, 1); // clear of South heap
            CreateTree(new Vector3(-10f, 0f, 12f), 0.9f, 0);
            CreateTree(new Vector3(-16.5f, 0f, 11f), 1.15f, 2); // clear of West Yard pile
            CreateTree(new Vector3(3f, 0f, 11.5f), 1f, 0);
            CreatePine(new Vector3(-15f, 0f, -6f), 1.2f);
            CreatePine(new Vector3(15.5f, 0f, -5f), 1.05f);
            CreatePine(new Vector3(-8f, 0f, 12.5f), 1.1f);
            CreatePine(new Vector3(13f, 0f, 12f), 1.3f);
            CreatePine(new Vector3(-15.5f, 0f, 5f), 0.95f);

            // Lamp posts along the main road + by the kiosk/pile.
            CreateLamp(new Vector3(-2.2f, 0f, -2f));
            CreateLamp(new Vector3(2.2f, 0f, 2f));
            CreateLamp(new Vector3(-2.2f, 0f, -6f));
            CreateLamp(new Vector3(4.2f, 0f, -1.5f));
            CreateLamp(new Vector3(-7f, 0f, -1.2f)); // edge of pile road

            // Barrels + crate stacks near the factory ends.
            CreateBarrel(new Vector3(18f, 0.5f, -8f));
            CreateBarrel(new Vector3(18.6f, 0.5f, -7f));
            CreateBarrel(new Vector3(17.4f, 0.5f, -7.2f));
            CreateBox("CrateC", new Vector3(8.5f, 0.5f, -2f),
                new Vector3(1f, 1f, 1f), new Color(0.6f, 0.45f, 0.25f));
            CreateBox("FactoryCrate1", new Vector3(-3.6f, 0.45f, -7.6f),
                new Vector3(0.9f, 0.9f, 0.9f), new Color(0.6f, 0.45f, 0.25f));
            CreateBox("FactoryCrate2", new Vector3(-3.55f, 1.3f, -7.65f),
                new Vector3(0.7f, 0.7f, 0.7f), new Color(0.55f, 0.4f, 0.22f));
            CreateBox("Pallet", new Vector3(15.8f, 0.09f, -7.4f),
                new Vector3(1.6f, 0.18f, 1.4f), new Color(0.62f, 0.48f, 0.3f),
                removeCollider: true);
            CreateBox("PalletCrate", new Vector3(15.8f, 0.68f, -7.4f),
                new Vector3(1.1f, 1f, 1.1f), new Color(0.5f, 0.55f, 0.45f));

            // Ground patches for variation.
            CreateBox("PatchA", new Vector3(-8f, 0.01f, 8f),
                new Vector3(6f, 0.02f, 5f), new Color(0.45f, 0.58f, 0.3f), removeCollider: true);
            CreateBox("PatchB", new Vector3(10f, 0.01f, 10f),
                new Vector3(7f, 0.02f, 5f), new Color(0.48f, 0.6f, 0.32f), removeCollider: true);
            CreateBox("PatchC", new Vector3(-11f, 0.01f, -5f),
                new Vector3(5f, 0.02f, 4f), new Color(0.47f, 0.57f, 0.31f), removeCollider: true);
            CreateBox("PatchD", new Vector3(-2.5f, 0.01f, 9.5f),
                new Vector3(4.5f, 0.02f, 5f), new Color(0.44f, 0.56f, 0.3f), removeCollider: true);

            BuildPerimeterFence();
            ScatterRocksAndGrass();
            ScatterFlowers();
            BuildBillboards();
            BuildClouds();
        }

        /// <summary>Wooden post-and-rail fence + hedge around the
        /// whole map (map-fix batch: one complete map). Visual only —
        /// the invisible boundary in BuildMapBoundary does the
        /// confining, just outside these lines, so the edge reads as
        /// fence/hedge/treeline instead of a cage. Yard-internal
        /// fences are built by each Build*Yard.</summary>
        private static void BuildPerimeterFence()
        {
            // South run and west run (full length, north included).
            CreateFenceRun(new Vector2(-15.2f, 13.15f),
                new Vector2(20.4f, 13.15f));
            CreateFenceRun(new Vector2(-15.15f, -13.8f),
                new Vector2(-15.15f, 13.15f));
            // East run south of the truck road (the road leaves
            // through an exit arch; see BuildMapBoundary).
            CreateFenceRun(new Vector2(20.15f, -4.4f),
                new Vector2(20.15f, 13.15f));
            // North run behind the factory / north yard.
            CreateFenceRun(new Vector2(-15.15f, -13.85f),
                new Vector2(25f, -13.85f));
            CreateFenceRun(new Vector2(24.95f, -13.85f),
                new Vector2(24.95f, -7f));

            // Hedge inside the fence, in segments that keep clear
            // of heap spill rings and the truck road.
            CreateHedgeRun(new Vector2(-14.8f, -13.5f),
                new Vector2(-14.8f, 6.5f));
            CreateHedgeRun(new Vector2(-14.8f, 12.8f),
                new Vector2(7.5f, 12.8f));
            CreateHedgeRun(new Vector2(16.5f, 12.8f),
                new Vector2(19.9f, 12.8f));
            CreateHedgeRun(new Vector2(19.9f, -4.2f),
                new Vector2(19.9f, -0.5f));
            CreateHedgeRun(new Vector2(19.9f, 5f),
                new Vector2(19.9f, 12.8f));
            CreateHedgeRun(new Vector2(-14.8f, -13.55f),
                new Vector2(-14f, -13.55f));
        }

        /// <summary>Post-and-rail fence along an axis-aligned run
        /// (visual only, collider-free).</summary>
        private static void CreateFenceRun(Vector2 from, Vector2 to)
        {
            var post = new Color(0.42f, 0.3f, 0.17f);
            var rail = new Color(0.52f, 0.38f, 0.22f);
            float length = Vector2.Distance(from, to);
            if (length < 0.1f) return;
            Vector2 dir = (to - from) / length;
            int posts = Mathf.Max(2, Mathf.RoundToInt(length / 2.4f) + 1);
            for (int i = 0; i < posts; i++)
            {
                Vector2 p = Vector2.Lerp(from, to, i / (float)(posts - 1));
                CreateBox("FencePost", new Vector3(p.x, 0.55f, p.y),
                    new Vector3(0.16f, 1.1f, 0.16f), post,
                    removeCollider: true);
            }
            Vector2 mid = (from + to) * 0.5f;
            bool alongX = Mathf.Abs(dir.x) > Mathf.Abs(dir.y);
            foreach (float y in new[] { 0.45f, 0.9f })
                CreateBox("FenceRail", new Vector3(mid.x, y, mid.y),
                    alongX
                        ? new Vector3(length, 0.1f, 0.07f)
                        : new Vector3(0.07f, 0.1f, length),
                    rail, removeCollider: true);
        }

        /// <summary>Trimmed hedge along an axis-aligned run (visual
        /// only): dark body + lighter top, so the map edge reads
        /// natural where the invisible boundary runs.</summary>
        private static void CreateHedgeRun(Vector2 from, Vector2 to)
        {
            float length = Vector2.Distance(from, to);
            if (length < 0.1f) return;
            Vector2 mid = (from + to) * 0.5f;
            bool alongX = Mathf.Abs(to.x - from.x) >
                Mathf.Abs(to.y - from.y);
            CreateBox("Hedge", new Vector3(mid.x, 0.5f, mid.y),
                alongX
                    ? new Vector3(length, 1f, 0.7f)
                    : new Vector3(0.7f, 1f, length),
                new Color(0.18f, 0.42f, 0.2f), removeCollider: true);
            CreateBox("HedgeTop", new Vector3(mid.x, 1.02f, mid.y),
                alongX
                    ? new Vector3(length, 0.14f, 0.78f)
                    : new Vector3(0.78f, 0.14f, length),
                new Color(0.26f, 0.54f, 0.26f), removeCollider: true);
        }

        /// <summary>Paved yard floor (map-fix batch): every yard is
        /// finished ground from the start, locked or not.</summary>
        private static void CreateYardPad(Vector2 centre, Vector2 size)
        {
            var pad = CreateBox("YardPad",
                new Vector3(centre.x, 0.015f, centre.y),
                new Vector3(size.x, 0.03f, size.y),
                new Color(0.58f, 0.58f, 0.56f), removeCollider: true);
            ApplyTexture(pad, "concrete",
                new Color(0.52f, 0.52f, 0.5f),
                new Color(0.64f, 0.64f, 0.62f), 3303, 8f);
        }

        /// <summary>Asphalt strip inside a yard (gate to heap).</summary>
        private static void CreateYardRoad(Vector2 centre, Vector2 size)
        {
            CreateBox("YardRoad",
                new Vector3(centre.x, 0.035f, centre.y),
                new Vector3(size.x, 0.04f, size.y),
                new Color(0.24f, 0.24f, 0.27f), removeCollider: true);
        }

        /// <summary>Invisible boundary wall (map-fix batch): a tall
        /// collider with no renderer, so the character stays inside
        /// the game map and cannot jump out (6 m >> 1.2 m jump).
        /// Only the player is stopped: workers are collider-free
        /// straight-line movers and the truck drives by transform,
        /// so both pass through untouched. Returns the collider so
        /// yard enclosures can hand theirs to ZoneGate.</summary>
        private static Collider CreateInvisibleWall(string name,
            Vector2 centre, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.position = new Vector3(centre.x, 3f, centre.y);
            var collider = go.AddComponent<BoxCollider>();
            collider.size = new Vector3(size.x, 6f, size.y);
            return collider;
        }

        /// <summary>
        /// The invisible perimeter + factory-shell blockers
        /// (map-fix batch). Playable polygon: main rectangle
        /// x -15.4..20.4, z -14..13.1 plus the factory east block
        /// x 20.4..25.2, z -14..-7 (packer end). Every heap edge,
        /// gate, dock, monument, kiosk and machine front stays
        /// reachable; locked-yard enclosures are added by each
        /// Build*Yard and switched by ZoneGate.
        /// </summary>
        private static void BuildMapBoundary()
        {
            // Outer perimeter.
            CreateInvisibleWall("BoundaryWest",
                new Vector2(-15.4f, -0.45f), new Vector2(0.6f, 27.1f));
            CreateInvisibleWall("BoundarySouth",
                new Vector2(2.5f, 13.1f), new Vector2(36.4f, 0.6f));
            CreateInvisibleWall("BoundaryEast",
                new Vector2(20.4f, 3.05f), new Vector2(0.6f, 20.1f));
            CreateInvisibleWall("BoundaryEastStep",
                new Vector2(22.8f, -7f), new Vector2(4.8f, 0.6f));
            CreateInvisibleWall("BoundaryFactoryEast",
                new Vector2(25.2f, -10.5f), new Vector2(0.6f, 7f));
            CreateInvisibleWall("BoundaryNorth",
                new Vector2(4.9f, -14f), new Vector2(41.2f, 0.6f));

            // Factory shell: back/side walls and front pillars are
            // solid to the player (dressing was collider-free, so
            // the player could walk through the building and out
            // the back). The front stays open between pillars.
            CreateInvisibleWall("FactoryBackBlocker",
                new Vector2(9.75f, -12.5f), new Vector2(28.9f, 0.6f));
            CreateInvisibleWall("FactoryLeftBlocker",
                new Vector2(-4.5f, -10.6f), new Vector2(0.6f, 3.8f));
            CreateInvisibleWall("FactoryRightBlocker",
                new Vector2(24f, -10.6f), new Vector2(0.6f, 3.8f));
            foreach (float x in
                new[] { -4.2f, 2.5f, 8.5f, 14.5f, 20.5f, 23.7f })
                CreateInvisibleWall("FactoryPillarBlocker",
                    new Vector2(x, -8.75f), new Vector2(0.55f, 0.55f));

            // Truck-road exit arch where the road crosses the east
            // boundary: posts + beam the truck passes under, so the
            // invisible wall there reads as the factory exit.
            var post = new Color(0.42f, 0.3f, 0.17f);
            foreach (float sz in new[] { -7.9f, -4.1f })
            {
                CreateCyl("ExitArchPost", new Vector3(20.4f, 1.7f, sz),
                    0.14f, 3.4f, post);
                CreatePrim("ExitArchCap", PrimitiveType.Sphere,
                    new Vector3(20.4f, 3.46f, sz),
                    new Vector3(0.36f, 0.26f, 0.36f),
                    new Color(0.85f, 0.55f, 0.15f));
            }
            CreateBox("ExitArchBeam", new Vector3(20.4f, 3.35f, -6f),
                new Vector3(0.28f, 0.3f, 4.2f), post,
                removeCollider: true);
            AddSign("ExitSign", "EXIT",
                new Vector3(20.15f, 3.35f, -6f), 40, Color.white,
                yawDegrees: 90f);
        }

        /// <summary>Deterministic rocks + grass tufts, kept off roads,
        /// piles, kiosk and the factory apron.</summary>
        private static void ScatterRocksAndGrass()
        {
            var rng = new System.Random(424242);
            var rockGreys = new[]
            {
                new Color(0.5f, 0.5f, 0.52f),
                new Color(0.42f, 0.42f, 0.45f),
                new Color(0.58f, 0.56f, 0.52f),
            };
            var grassGreens = new[]
            {
                new Color(0.3f, 0.58f, 0.25f),
                new Color(0.36f, 0.64f, 0.28f),
                new Color(0.26f, 0.52f, 0.24f),
            };

            bool ClearOfGameplay(float x, float z)
            {
                if (z < -7.6f) return false;                       // factory
                if (Mathf.Abs(x) < 2.3f && z < 7.5f) return false; // main road
                if (z > -4.6f && z < -1.4f && x < 0.5f) return false; // pile road
                if (z > -5.6f && z < -2.4f && x > 0.5f) return false; // kiosk road
                if ((x + 11f) * (x + 11f) + (z + 3f) * (z + 3f) < 13f) return false; // main heap
                if ((x - 12f) * (x - 12f) + (z - 10.3f) * (z - 10.3f) < 12f) return false; // south heap
                if ((x - 6f) * (x - 6f) + (z + 4f) * (z + 4f) < 7f) return false; // kiosk
                if ((x + 12.5f) * (x + 12.5f) + (z - 10f) * (z - 10f) < 12f) return false; // west heap
                if ((x + 5.5f) * (x + 5.5f) + (z - 3f) * (z - 3f) < 5f) return false; // monument
                if ((x + 10.5f) * (x + 10.5f) + (z + 11f) * (z + 11f) < 12f) return false; // north heap
                if (z > -7.4f && z < -2.6f && x > -11.6f && x < -8.4f) return false; // north road
                // Map-fix batch: yards are paved/dressed on purpose;
                // no random rocks/tufts inside them.
                if (x > 5.8f && z > 3.8f) return false;   // south yard
                if (x < -8.8f && z > 3.3f) return false;  // west yard
                if (x > 14.8f) return false;              // east yard
                return true;
            }

            int placed = 0;
            for (int i = 0; i < 300 && placed < 34; i++)
            {
                float x = -14.5f + (float)rng.NextDouble() * 29f;
                float z = -7f + (float)rng.NextDouble() * 19.5f;
                if (!ClearOfGameplay(x, z)) continue;
                float s = 0.8f + (float)rng.NextDouble() * 0.7f;
                CreatePrim("GrassTuft", PrimitiveType.Capsule,
                    new Vector3(x, 0.22f * s, z),
                    new Vector3(0.22f * s, 0.42f * s, 0.22f * s),
                    grassGreens[rng.Next(grassGreens.Length)],
                    new Vector3((float)(rng.NextDouble() * 24.0 - 12.0), 0f,
                        (float)(rng.NextDouble() * 24.0 - 12.0)),
                    castShadow: false);
                placed++;
            }

            placed = 0;
            for (int i = 0; i < 200 && placed < 12; i++)
            {
                float x = -14.5f + (float)rng.NextDouble() * 29f;
                float z = -7f + (float)rng.NextDouble() * 19.5f;
                if (!ClearOfGameplay(x, z)) continue;
                float s = 0.35f + (float)rng.NextDouble() * 0.65f;
                CreatePrim("Rock", PrimitiveType.Sphere,
                    new Vector3(x, s * 0.32f, z),
                    new Vector3(s, s * 0.65f, s * 0.85f),
                    rockGreys[rng.Next(rockGreys.Length)],
                    new Vector3(0f, (float)(rng.NextDouble() * 360.0), 0f));
                placed++;
            }
        }

        /// <summary>Slow-drifting flattened-sphere cloud clusters.</summary>
        private static void BuildClouds()
        {
            var rng = new System.Random(13579);
            var cloudWhite = new Color(0.97f, 0.98f, 1f);
            for (int i = 0; i < 6; i++)
            {
                var cloudGO = new GameObject("Cloud");
                cloudGO.transform.position = new Vector3(
                    -26f + (float)rng.NextDouble() * 52f,
                    17f + (float)rng.NextDouble() * 7f,
                    -26f + (float)rng.NextDouble() * 34f);
                int puffs = 3 + rng.Next(2);
                for (int j = 0; j < puffs; j++)
                {
                    float s = 2.2f + (float)rng.NextDouble() * 2.4f;
                    CreatePrim("CloudPuff", PrimitiveType.Sphere,
                        new Vector3((j - puffs * 0.5f) * 1.7f,
                            (float)(rng.NextDouble() * 0.7 - 0.35), 0f),
                        new Vector3(s, s * 0.42f, s * 0.7f), cloudWhite,
                        parent: cloudGO.transform, castShadow: false);
                }
                var drift = cloudGO.AddComponent<AmbientAnimator>();
                drift.Scroll(0.35f + (float)rng.NextDouble() * 0.3f, -34f, 34f);
            }
        }

        private static void CreateHill(Vector3 position, Vector3 scale, Color color)
        {
            var hill = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            hill.name = "Hill";
            hill.transform.position = position;
            hill.transform.localScale = scale;
            SetColor(hill, color);
            var c = hill.GetComponent<Collider>();
            if (c != null) Destroy(c);
            var renderer = hill.GetComponent<MeshRenderer>();
            if (renderer != null)
                renderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static readonly Color[] LeafGreens =
        {
            new Color(0.2f, 0.52f, 0.22f),
            new Color(0.26f, 0.58f, 0.24f),
            new Color(0.16f, 0.46f, 0.26f),
        };

        private static void CreateTree(Vector3 position, float scale, int variant)
        {
            var trunkColor = new Color(0.42f, 0.29f, 0.16f);
            var trunk = CreateCyl("TreeTrunk", position + new Vector3(0f, 0.9f * scale, 0f),
                0.22f * scale, 1.8f * scale, trunkColor);
            var trunkSolid = trunk.AddComponent<CapsuleCollider>();
            trunkSolid.radius = 0.22f * scale;
            trunkSolid.height = 1.8f * scale;
            // Clustered canopy: one big sphere + two offset smaller.
            Color leaf = LeafGreens[variant % LeafGreens.Length];
            Color leafLight = LeafGreens[(variant + 1) % LeafGreens.Length];
            CreatePrim("TreeCanopy", PrimitiveType.Sphere,
                position + new Vector3(0f, 2.7f * scale, 0f),
                new Vector3(2.5f, 2.3f, 2.5f) * scale, leaf);
            CreatePrim("TreeCanopy", PrimitiveType.Sphere,
                position + new Vector3(0.85f * scale, 2.15f * scale, 0.3f * scale),
                new Vector3(1.6f, 1.5f, 1.6f) * scale, leafLight);
            CreatePrim("TreeCanopy", PrimitiveType.Sphere,
                position + new Vector3(-0.8f * scale, 2.3f * scale, -0.35f * scale),
                new Vector3(1.45f, 1.4f, 1.45f) * scale, leaf);
        }

        private static void CreatePine(Vector3 position, float scale)
        {
            var trunkColor = new Color(0.38f, 0.26f, 0.15f);
            var pine = new Color(0.14f, 0.42f, 0.24f);
            var pineLight = new Color(0.18f, 0.48f, 0.27f);
            var pineTrunk = CreateCyl("PineTrunk", position + new Vector3(0f, 0.6f * scale, 0f),
                0.16f * scale, 1.2f * scale, trunkColor);
            var pineSolid = pineTrunk.AddComponent<CapsuleCollider>();
            pineSolid.radius = 0.16f * scale;
            pineSolid.height = 1.2f * scale;
            // Layered squashed spheres read as pine tiers (no cone
            // primitive exists).
            CreatePrim("PineTier", PrimitiveType.Sphere,
                position + new Vector3(0f, 1.7f * scale, 0f),
                new Vector3(2.1f, 1.15f, 2.1f) * scale, pine);
            CreatePrim("PineTier", PrimitiveType.Sphere,
                position + new Vector3(0f, 2.6f * scale, 0f),
                new Vector3(1.55f, 1.05f, 1.55f) * scale, pineLight);
            CreatePrim("PineTier", PrimitiveType.Sphere,
                position + new Vector3(0f, 3.45f * scale, 0f),
                new Vector3(1f, 0.95f, 1f) * scale, pine);
        }

        /// <summary>Colourful flower dots on grassy edges (round 3).</summary>
        private static void ScatterFlowers()
        {
            var rng = new System.Random(777123);
            var petalColors = new[]
            {
                new Color(0.9f, 0.35f, 0.4f), new Color(0.95f, 0.8f, 0.3f),
                new Color(0.95f, 0.95f, 0.95f), new Color(0.65f, 0.45f, 0.9f),
            };
            for (int i = 0; i < 70; i++)
            {
                float x = -17f + (float)rng.NextDouble() * 34f;
                float z = -7f + (float)rng.NextDouble() * 20f;
                // Keep roads and the factory apron clear.
                if (Mathf.Abs(x) < 2.2f && z < 6f) continue;
                if (z < -7.5f) continue;
                // Map-fix batch: not inside the paved yards.
                if (x > 5.8f && z > 3.8f) continue;
                if (x < -8.8f && z > 3.3f) continue;
                if (x > 14.8f) continue;
                CreatePrim("FlowerStem", PrimitiveType.Cylinder,
                    new Vector3(x, 0.14f, z), new Vector3(0.035f, 0.14f, 0.035f),
                    new Color(0.25f, 0.5f, 0.22f), castShadow: false);
                CreatePrim("Flower", PrimitiveType.Sphere,
                    new Vector3(x, 0.3f, z), new Vector3(0.16f, 0.12f, 0.16f),
                    petalColors[rng.Next(petalColors.Length)], castShadow: false);
            }
        }


        /// <summary>
        /// Fixed advertising billboards (user request 2026-12-11:
        /// "make the advertising signs fixed and more realistic").
        /// Real structures: two steel poles on concrete footings, a
        /// framed board with a poster — headline, sub-line and a big
        /// banded can graphic — plus a top light bar. Three around
        /// the yard, all facing the play area.
        /// </summary>
        private static void BuildBillboards()
        {
            CreateBillboard(new Vector3(-7.5f, 0f, 13.5f), 180f,
                "BILLION CANS", "FACTORY 3D",
                new Color(0.08f, 0.3f, 0.55f), new Color(0.98f, 0.8f, 0.25f));
            CreateBillboard(new Vector3(13.5f, 0f, 13f), 180f,
                "RECYCLE!", "EVERY CAN COUNTS",
                new Color(0.1f, 0.45f, 0.25f), Color.white);
            CreateBillboard(new Vector3(-16.5f, 0f, -9f), 115f,
                "SELL CANS", "BEST PRICES HERE",
                new Color(0.55f, 0.16f, 0.14f), new Color(0.98f, 0.85f, 0.4f));
        }

        private static void CreateBillboard(Vector3 position, float yaw,
            string headline, string subline, Color poster, Color ink)
        {
            var root = new GameObject("Billboard").transform;
            root.position = position;
            root.rotation = Quaternion.Euler(0f, yaw, 0f);
            var steel = new Color(0.42f, 0.45f, 0.5f);
            var darkSteel = new Color(0.28f, 0.3f, 0.34f);
            var concrete = new Color(0.6f, 0.6f, 0.58f);

            // Concrete footings + twin steel poles + cross braces.
            foreach (float sx in new[] { -1.9f, 1.9f })
            {
                CreatePrim("BillboardFooting", PrimitiveType.Cube,
                    new Vector3(sx, 0.25f, 0f), new Vector3(0.9f, 0.5f, 0.9f),
                    concrete, parent: root);
                CreatePrim("BillboardPole", PrimitiveType.Cylinder,
                    new Vector3(sx, 2.1f, 0f), new Vector3(0.34f, 2.1f, 0.34f),
                    steel, parent: root);
            }
            CreatePrim("BillboardBrace", PrimitiveType.Cube,
                new Vector3(0f, 1.5f, -0.12f), new Vector3(4.1f, 0.14f, 0.14f),
                darkSteel, parent: root);
            CreatePrim("BillboardBrace", PrimitiveType.Cube,
                new Vector3(0f, 2.9f, -0.12f), new Vector3(4.1f, 0.14f, 0.14f),
                darkSteel, parent: root);

            // Framed board: dark frame, poster face, white inner border.
            CreatePrim("BillboardFrame", PrimitiveType.Cube,
                new Vector3(0f, 4.35f, 0f), new Vector3(5.6f, 2.9f, 0.18f),
                darkSteel, parent: root);
            CreatePrim("BillboardPoster", PrimitiveType.Cube,
                new Vector3(0f, 4.35f, 0.11f), new Vector3(5.3f, 2.6f, 0.05f),
                poster, parent: root);
            CreatePrim("BillboardBorderTop", PrimitiveType.Cube,
                new Vector3(0f, 5.52f, 0.15f), new Vector3(5.05f, 0.09f, 0.03f),
                Color.white, parent: root, castShadow: false);
            CreatePrim("BillboardBorderBottom", PrimitiveType.Cube,
                new Vector3(0f, 3.18f, 0.15f), new Vector3(5.05f, 0.09f, 0.03f),
                Color.white, parent: root, castShadow: false);
            // Top light bar with three lamp heads.
            CreatePrim("BillboardLightBar", PrimitiveType.Cube,
                new Vector3(0f, 5.95f, 0.35f), new Vector3(4.6f, 0.09f, 0.09f),
                darkSteel, parent: root);
            foreach (float sx in new[] { -1.8f, 0f, 1.8f })
            {
                CreatePrim("BillboardLampArm", PrimitiveType.Cube,
                    new Vector3(sx, 5.88f, 0.18f), new Vector3(0.07f, 0.07f, 0.4f),
                    darkSteel, parent: root);
                CreatePrim("BillboardLamp", PrimitiveType.Sphere,
                    new Vector3(sx, 5.82f, 0.38f), new Vector3(0.3f, 0.2f, 0.3f),
                    new Color(1f, 0.85f, 0.5f), parent: root, emissive: true,
                    castShadow: false);
            }

            // Big banded can graphic on the poster (right side).
            var canHolder = new GameObject("BillboardCan").transform;
            canHolder.SetParent(root, false);
            canHolder.localPosition = new Vector3(1.75f, 4.35f, 0.22f);
            canHolder.localRotation = Quaternion.Euler(0f, 0f, -12f);
            CreatePrim("BillboardCanBody", PrimitiveType.Cylinder,
                Vector3.zero, new Vector3(0.95f, 0.85f, 0.3f),
                new Color(0.8f, 0.82f, 0.86f), parent: canHolder);
            CreatePrim("BillboardCanBand", PrimitiveType.Cylinder,
                Vector3.zero, new Vector3(0.98f, 0.4f, 0.31f),
                new Color(0.85f, 0.3f, 0.22f), parent: canHolder);
            CreatePrim("BillboardCanTop", PrimitiveType.Cylinder,
                new Vector3(0f, 0.88f, 0f), new Vector3(0.8f, 0.06f, 0.26f),
                new Color(0.65f, 0.67f, 0.7f), parent: canHolder);

            // Poster text (left side). TextMesh readable face is -Z,
            // so each line is yawed 180 inside the root.
            BillboardText(root, headline, new Vector3(-0.85f, 4.85f, 0.2f),
                92, ink);
            BillboardText(root, subline, new Vector3(-0.85f, 4.05f, 0.2f),
                52, Color.white);
            BillboardText(root, "DAFTAR HIKAYAT", new Vector3(-0.85f, 3.5f, 0.2f),
                40, ink);
        }

        private static void BillboardText(Transform root, string text,
            Vector3 localPosition, int fontSize, Color color)
        {
            var go = new GameObject("BillboardText");
            go.transform.SetParent(root, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            tm.fontSize = fontSize;
            tm.characterSize = 0.1f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            // Batch A: depth-tested text material (see AddSign) so
            // poster text is occluded by objects in front of it.
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                var mat = DefaultMaterial.Text(tm.font, color);
                if (mat != null) renderer.material = mat;
                renderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static void CreateLamp(Vector3 position)
        {
            var poleColor = new Color(0.18f, 0.19f, 0.22f);
            CreateCyl("LampBase", position + new Vector3(0f, 0.18f, 0f),
                0.22f, 0.36f, poleColor);
            CreateCyl("LampPole", position + new Vector3(0f, 1.65f, 0f),
                0.07f, 3.3f, poleColor);
            // Cap + warm emissive globe + a real point light the
            // day/night cycle fades in at dusk (round 2). Intensity
            // starts at 0; DayNightCycle owns it from then on.
            CreatePrim("LampCap", PrimitiveType.Sphere,
                position + new Vector3(0f, 3.52f, 0f),
                new Vector3(0.72f, 0.34f, 0.72f), poleColor);
            CreatePrim("LampGlow", PrimitiveType.Sphere,
                position + new Vector3(0f, 3.28f, 0f),
                new Vector3(0.46f, 0.46f, 0.46f),
                new Color(1f, 0.82f, 0.42f), emissive: true, castShadow: false);
            var lampGO = new GameObject("LampLight");
            lampGO.transform.position = position + new Vector3(0f, 3.28f, 0f);
            var lamp = lampGO.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.78f, 0.45f);
            lamp.range = 10f;
            lamp.intensity = 0f;
            lamp.shadows = LightShadows.None;
            DayNightCycle.RegisterLamp(lamp);
        }

        private static void CreateBarrel(Vector3 position)
        {
            var barrelColor = new Color(0.72f, 0.42f, 0.16f);
            var bandColor = new Color(0.3f, 0.3f, 0.33f);
            var barrel = CreateCyl("Barrel", position, 0.4f, 1f, barrelColor);
            // Barrels were solid before the visual batch; keep them so.
            var solid = barrel.AddComponent<CapsuleCollider>();
            solid.radius = 0.4f;
            solid.height = 1f;
            CreateCyl("BarrelBand", position + new Vector3(0f, 0.3f, 0f),
                0.42f, 0.09f, bandColor);
            CreateCyl("BarrelBand", position + new Vector3(0f, -0.3f, 0f),
                0.42f, 0.09f, bandColor);
        }

        private void BuildFactory()
        {
            // Line (Batch C): sorter -> washer -> dryer -> crusher ->
            // recycle (Premium) -> packer, conveyor between each pair.
            // Stations every 2.55m west->east along z = -10; the
            // factory shell was extended east to fit dryer + recycle.
            var sorter = CreateMachine<SorterMachine>("sorter", "Sorter",
                new Vector3(-3.5f, 0f, -10f), new Vector3(2.2f, 1.6f, 1.6f),
                new Color(0.9f, 0.75f, 0.15f), 2f);
            var conv1 = CreateMachine<ConveyorMachine>("conveyor_1", "Conveyor",
                new Vector3(-0.95f, 0f, -10f), new Vector3(2.2f, 0.5f, 1.2f),
                new Color(0.5f, 0.5f, 0.55f), 1f);
            var washer = CreateMachine<WasherMachine>("washer", "Washer",
                new Vector3(1.6f, 0f, -10f), new Vector3(2.2f, 1.6f, 1.6f),
                new Color(0.2f, 0.5f, 0.9f), 3f);
            var conv2 = CreateMachine<ConveyorMachine>("conveyor_2", "Conveyor",
                new Vector3(4.15f, 0f, -10f), new Vector3(2.2f, 0.5f, 1.2f),
                new Color(0.5f, 0.5f, 0.55f), 1f);
            var dryer = CreateMachine<DryerMachine>("dryer", "Dryer",
                new Vector3(6.7f, 0f, -10f), new Vector3(2.2f, 1.6f, 1.6f),
                new Color(0.95f, 0.55f, 0.15f), 2f);
            var conv3 = CreateMachine<ConveyorMachine>("conveyor_3", "Conveyor",
                new Vector3(9.25f, 0f, -10f), new Vector3(2.2f, 0.5f, 1.2f),
                new Color(0.5f, 0.5f, 0.55f), 1f);
            var crusher = CreateMachine<CrusherMachine>("crusher", "Crusher",
                new Vector3(11.8f, 0f, -10f), new Vector3(2.2f, 1.6f, 1.6f),
                new Color(0.8f, 0.25f, 0.2f), 2f);
            var conv4 = CreateMachine<ConveyorMachine>("conveyor_4", "Conveyor",
                new Vector3(14.35f, 0f, -10f), new Vector3(2.2f, 0.5f, 1.2f),
                new Color(0.5f, 0.5f, 0.55f), 1f);
            var recycle = CreateMachine<RecycleMachine>("recycle", "Recycle",
                new Vector3(16.9f, 0f, -10f), new Vector3(2.2f, 1.6f, 1.6f),
                new Color(0.55f, 0.25f, 0.8f), 3f);
            var conv5 = CreateMachine<ConveyorMachine>("conveyor_5", "Conveyor",
                new Vector3(19.45f, 0f, -10f), new Vector3(2.2f, 0.5f, 1.2f),
                new Color(0.5f, 0.5f, 0.55f), 1f);
            var packer = CreateMachine<PackerMachine>("packer", "Packer",
                new Vector3(22f, 0f, -10f), new Vector3(2.2f, 1.6f, 1.6f),
                new Color(0.2f, 0.7f, 0.3f), 2f);

            _sorter = sorter;
            _packer = packer;
            var graphGO = new GameObject("FactoryGraph");
            _factoryGraph = graphGO.AddComponent<FactoryGraph>();
            _factoryGraph.Link(sorter, conv1);
            _factoryGraph.Link(conv1, washer);
            _factoryGraph.Link(washer, conv2);
            _factoryGraph.Link(conv2, dryer);
            _factoryGraph.Link(dryer, conv3);
            _factoryGraph.Link(conv3, crusher);
            _factoryGraph.Link(crusher, conv4);
            _factoryGraph.Link(conv4, recycle);
            _factoryGraph.Link(recycle, conv5);
            _factoryGraph.Link(conv5, packer);

            // Overhead pipes joining neighbouring machines.
            float[] lineX = { -3.5f, -0.95f, 1.6f, 4.15f, 6.7f, 9.25f,
                11.8f, 14.35f, 16.9f, 19.45f, 22f };
            var pipeColor = new Color(0.62f, 0.64f, 0.68f);
            for (int i = 0; i < lineX.Length - 1; i++)
            {
                float midX = (lineX[i] + lineX[i + 1]) * 0.5f;
                CreateCyl("LinePipe", new Vector3(midX, 2.05f, -10.45f),
                    0.09f, 2.55f, pipeColor, new Vector3(0f, 0f, 90f));
                CreatePrim("PipeJoint", PrimitiveType.Sphere,
                    new Vector3(lineX[i] + 0.9f, 2.05f, -10.45f),
                    new Vector3(0.26f, 0.26f, 0.26f), pipeColor);
            }
            CreatePrim("PipeJoint", PrimitiveType.Sphere,
                new Vector3(22.9f, 2.05f, -10.45f),
                new Vector3(0.26f, 0.26f, 0.26f), pipeColor);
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
            DressMachine(go, displayName, position, size, color);
            // Batch C: fixed name sign over every real machine so the
            // longer line (dryer/recycle) stays readable.
            if (displayName != "Conveyor")
            {
                AddSign(displayName + "Sign", displayName.ToUpperInvariant(),
                    position + new Vector3(0f, size.y + 0.85f, 0.55f),
                    44, Color.white);
                // Batch E: line position prices the per-machine
                // upgrade; five gold pips on an accent band across
                // the upper front light up one per level, so the
                // level reads at a glance. Collider-free dressing.
                machine.SetLineIndex(_realMachineIndex++);
                var band = CreateBox(displayName + "LevelBand",
                    position + new Vector3(0f, size.y - 0.2f,
                        size.z * 0.5f + 0.04f),
                    new Vector3(size.x * 0.82f, 0.3f, 0.05f),
                    new Color(0.1f, 0.1f, 0.12f), removeCollider: true);
                var pips = new List<GameObject>();
                for (int i = 0; i < MachineBase.MaxUpgradeLevel; i++)
                {
                    var pip = CreatePrim(displayName + "LevelPip" + i,
                        PrimitiveType.Sphere,
                        position + new Vector3(-0.44f + i * 0.22f,
                            size.y - 0.2f, size.z * 0.5f + 0.1f),
                        new Vector3(0.17f, 0.17f, 0.1f),
                        new Color(1f, 0.8f, 0.2f), emissive: true,
                        castShadow: false);
                    pips.Add(pip);
                }
                machine.SetLevelVisuals(pips, band);
            }

            // Status light on a short pole at the front-right corner:
            // green working, yellow idle, red blocked. (Was centred on
            // the roof; the dressed tops — hopper, press — live there.)
            var lightPos = position + new Vector3(
                size.x * 0.38f, size.y + 0.42f, size.z * 0.32f);
            CreateCyl(displayName + "LightPole",
                position + new Vector3(size.x * 0.38f, size.y + 0.12f, size.z * 0.32f),
                0.035f, 0.45f, new Color(0.2f, 0.2f, 0.22f));
            var lightGO = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lightGO.name = displayName + "Light";
            lightGO.transform.position = lightPos;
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

        /// <summary>
        /// Visual dressing per machine type (all collider-free, all
        /// DefaultMaterial). Animated parts are parented to the
        /// machine GO and driven by AmbientAnimator; static parts are
        /// placed in world space. Layout/interaction unchanged.
        /// </summary>
        private static void DressMachine(GameObject go, string displayName,
            Vector3 position, Vector3 size, Color color)
        {
            var concrete = new Color(0.55f, 0.55f, 0.53f);
            var steel = new Color(0.62f, 0.64f, 0.68f);
            var darkSteel = new Color(0.32f, 0.34f, 0.38f);
            Color darker = color * 0.72f;
            Color lighter = Color.Lerp(color, Color.white, 0.3f);

            // Base plinth + front panel stripe + corner feet.
            CreateBox(displayName + "Plinth", position + new Vector3(0f, 0.09f, 0f),
                new Vector3(size.x + 0.45f, 0.18f, size.z + 0.45f), concrete,
                removeCollider: true);
            if (displayName != "Conveyor")
            {
                CreateBox(displayName + "FrontPanel",
                    position + new Vector3(0f, size.y * 0.55f, size.z * 0.5f + 0.03f),
                    new Vector3(size.x * 0.72f, size.y * 0.5f, 0.06f), darker,
                    removeCollider: true);
                CreateBox(displayName + "TopTrim",
                    position + new Vector3(0f, size.y + 0.05f, 0f),
                    new Vector3(size.x + 0.14f, 0.1f, size.z + 0.14f), darkSteel,
                    removeCollider: true);
                // Round 3: hazard stripe + pressure gauge + buttons.
                for (int i = 0; i < 6; i++)
                    CreateBox(displayName + "Hazard",
                        position + new Vector3(
                            -size.x * 0.42f + i * size.x * 0.168f,
                            0.32f, size.z * 0.5f + 0.04f),
                        new Vector3(size.x * 0.085f, 0.16f, 0.03f),
                        i % 2 == 0 ? new Color(0.95f, 0.75f, 0.15f)
                                   : new Color(0.12f, 0.12f, 0.14f),
                        removeCollider: true);
                CreatePrim(displayName + "Gauge", PrimitiveType.Cylinder,
                    position + new Vector3(size.x * 0.3f, size.y * 0.72f,
                        size.z * 0.5f + 0.06f),
                    new Vector3(0.34f, 0.05f, 0.34f),
                    new Color(0.92f, 0.92f, 0.9f),
                    new Vector3(90f, 0f, 0f), castShadow: false);
                CreatePrim(displayName + "GaugeNeedle", PrimitiveType.Cube,
                    position + new Vector3(size.x * 0.3f, size.y * 0.72f,
                        size.z * 0.5f + 0.1f),
                    new Vector3(0.04f, 0.24f, 0.02f),
                    new Color(0.85f, 0.2f, 0.15f),
                    new Vector3(0f, 0f, 35f), castShadow: false);
                CreatePrim(displayName + "ButtonGreen", PrimitiveType.Sphere,
                    position + new Vector3(-size.x * 0.3f, size.y * 0.72f,
                        size.z * 0.5f + 0.07f),
                    new Vector3(0.17f, 0.17f, 0.17f),
                    new Color(0.2f, 0.8f, 0.3f), castShadow: false);
                CreatePrim(displayName + "ButtonRed", PrimitiveType.Sphere,
                    position + new Vector3(-size.x * 0.14f, size.y * 0.72f,
                        size.z * 0.5f + 0.07f),
                    new Vector3(0.17f, 0.17f, 0.17f),
                    new Color(0.85f, 0.2f, 0.18f), castShadow: false);
            }

            switch (displayName)
            {
                case "Sorter":
                {
                    // Funnel hopper (stacked cylinders) + spinning disc.
                    CreateCyl("SorterHopperRim", position + new Vector3(0f, 2.32f, 0f),
                        0.88f, 0.34f, lighter);
                    CreateCyl("SorterHopperMid", position + new Vector3(0f, 2.02f, 0f),
                        0.62f, 0.34f, color);
                    CreateCyl("SorterHopperNeck", position + new Vector3(0f, 1.78f, 0f),
                        0.38f, 0.3f, darker);
                    var disc = CreateCyl("SorterDisc", new Vector3(0f, 2.42f, 0f),
                        0.66f, 0.09f, steel, parent: go.transform);
                    // Marker dot so the spin reads.
                    CreatePrim("SorterDiscMark", PrimitiveType.Sphere,
                        new Vector3(0.45f, 0.07f, 0f), new Vector3(0.16f, 0.1f, 0.16f),
                        new Color(0.8f, 0.2f, 0.15f), parent: disc.transform);
                    disc.AddComponent<AmbientAnimator>().Spin(Vector3.up, 70f);
                    break;
                }
                case "Washer":
                {
                    // Front drum (axis toward player) that rotates,
                    // porthole ring + water-blue disc + top tank.
                    CreateCyl("WasherTank", position + new Vector3(-0.55f, 1.95f, -0.3f),
                        0.42f, 0.62f, lighter);
                    var drum = CreateCyl("WasherDrum", new Vector3(0.25f, 0.88f, 0.84f),
                        0.58f, 0.2f, steel, new Vector3(90f, 0f, 0f), go.transform);
                    CreateCyl("WasherDrumGlass", new Vector3(0f, 0.12f, 0f),
                        0.44f, 0.06f, new Color(0.35f, 0.65f, 0.9f),
                        parent: drum.transform);
                    CreatePrim("WasherDrumMark", PrimitiveType.Sphere,
                        new Vector3(0.34f, 0.16f, 0f), new Vector3(0.18f, 0.12f, 0.18f),
                        Color.white, parent: drum.transform);
                    drum.AddComponent<AmbientAnimator>().Spin(Vector3.up, 55f);
                    break;
                }
                case "Crusher":
                {
                    // Guide pillars + press block bobbing over the body.
                    foreach (float sx in new[] { -0.85f, 0.85f })
                        CreateCyl("CrusherGuide",
                            position + new Vector3(sx, 2.15f, 0f),
                            0.09f, 1.15f, steel);
                    CreateBox("CrusherBridge", position + new Vector3(0f, 2.78f, 0f),
                        new Vector3(2f, 0.28f, 1.1f), darker, removeCollider: true);
                    var press = CreatePrim("CrusherPress", PrimitiveType.Cube,
                        new Vector3(0f, 2.28f, 0f), new Vector3(1.5f, 0.42f, 1.25f),
                        darkSteel, parent: go.transform);
                    CreatePrim("CrusherPressFace", PrimitiveType.Cube,
                        new Vector3(0f, -0.26f, 0f), new Vector3(1.3f, 0.12f, 1.05f),
                        new Color(0.85f, 0.55f, 0.15f), parent: press.transform);
                    press.AddComponent<AmbientAnimator>().Bobbing(0.17f, 3.4f);
                    break;
                }
                case "Packer":
                {
                    // Rotating arm over a stack of packed boxes.
                    CreateCyl("PackerPost", position + new Vector3(-0.7f, 2.05f, -0.4f),
                        0.11f, 0.85f, steel);
                    var arm = new GameObject("PackerArm");
                    arm.transform.SetParent(go.transform, false);
                    arm.transform.localPosition = new Vector3(-0.7f, 2.5f, -0.4f);
                    CreatePrim("PackerArmBar", PrimitiveType.Cube,
                        new Vector3(0.55f, 0f, 0f), new Vector3(1.35f, 0.14f, 0.22f),
                        lighter, parent: arm.transform);
                    CreatePrim("PackerGrip", PrimitiveType.Cube,
                        new Vector3(1.15f, -0.22f, 0f), new Vector3(0.34f, 0.3f, 0.34f),
                        darkSteel, parent: arm.transform);
                    arm.AddComponent<AmbientAnimator>().Spin(Vector3.up, 38f);
                    // Packed-box stack at the front corner.
                    var packColor = new Color(0.72f, 0.6f, 0.4f);
                    CreateBox("PackedBox1", position + new Vector3(0.75f, 0.3f, 1.15f),
                        new Vector3(0.62f, 0.6f, 0.62f), packColor, removeCollider: true);
                    CreateBox("PackedBox2", position + new Vector3(0.78f, 0.88f, 1.12f),
                        new Vector3(0.55f, 0.55f, 0.55f), packColor * 0.92f,
                        removeCollider: true);
                    break;
                }
                case "Dryer":
                {
                    // Hot-air drum with spinning fan + heat vents.
                    var drum = CreateCyl("DryerDrum",
                        new Vector3(0f, 0.95f, 0.84f), 0.52f, 0.1f,
                        new Color(0.95f, 0.6f, 0.2f),
                        new Vector3(90f, 0f, 0f), parent: go.transform);
                    CreatePrim("DryerFanMark", PrimitiveType.Cube,
                        new Vector3(0f, 0.3f, 0.06f),
                        new Vector3(0.12f, 0.5f, 0.04f), darkSteel,
                        parent: drum.transform, castShadow: false);
                    drum.AddComponent<AmbientAnimator>()
                        .Spin(Vector3.up, 160f);
                    for (int i = 0; i < 3; i++)
                        CreateBox("DryerVent",
                            position + new Vector3(-0.6f + i * 0.6f, 1.95f, -0.3f),
                            new Vector3(0.4f, 0.35f, 0.5f), steel,
                            removeCollider: true);
                    break;
                }
                case "Recycle":
                {
                    // Premium press: gold cube stack + rotating ring.
                    var ring = CreatePrim("RecycleRing", PrimitiveType.Cylinder,
                        new Vector3(0f, 2.15f, 0f),
                        new Vector3(1.1f, 0.12f, 1.1f),
                        new Color(0.2f, 0.75f, 0.35f), parent: go.transform);
                    CreatePrim("RecycleRingMark", PrimitiveType.Sphere,
                        new Vector3(0.5f, 0.1f, 0f),
                        new Vector3(0.2f, 0.2f, 0.2f),
                        new Color(0.95f, 0.8f, 0.2f),
                        parent: ring.transform, castShadow: false);
                    ring.AddComponent<AmbientAnimator>().Spin(Vector3.up, 55f);
                    var gold = new Color(0.95f, 0.78f, 0.2f);
                    CreateBox("PremiumCube1",
                        position + new Vector3(0.75f, 0.28f, 1.15f),
                        new Vector3(0.55f, 0.55f, 0.55f), gold,
                        removeCollider: true);
                    CreateBox("PremiumCube2",
                        position + new Vector3(0.72f, 0.82f, 1.12f),
                        new Vector3(0.45f, 0.45f, 0.45f), gold * 0.92f,
                        removeCollider: true);
                    break;
                }
                case "Conveyor":
                {
                    // Legs, side rails, dark belt + scrolling stripes.
                    foreach (float sx in new[] { -0.95f, 0.95f })
                        foreach (float sz in new[] { -0.45f, 0.45f })
                            CreateBox("ConveyorLeg",
                                position + new Vector3(sx, 0.22f, sz),
                                new Vector3(0.12f, 0.44f, 0.12f), darkSteel,
                                removeCollider: true);
                    foreach (float sz in new[] { -0.58f, 0.58f })
                        CreateBox("ConveyorRail",
                            position + new Vector3(0f, 0.68f, sz),
                            new Vector3(2.3f, 0.16f, 0.07f), steel,
                            removeCollider: true);
                    CreateBox("ConveyorBelt", position + new Vector3(0f, 0.53f, 0f),
                        new Vector3(2.24f, 0.07f, 1.05f),
                        new Color(0.16f, 0.16f, 0.18f), removeCollider: true);
                    var stripeColor = new Color(0.9f, 0.75f, 0.2f);
                    for (int i = 0; i < 5; i++)
                    {
                        var stripe = CreatePrim("BeltStripe", PrimitiveType.Cube,
                            new Vector3(-1f + i * 0.5f, 0.585f, 0f),
                            new Vector3(0.16f, 0.03f, 0.95f), stripeColor,
                            parent: go.transform, castShadow: false);
                        stripe.AddComponent<AmbientAnimator>()
                            .Scroll(0.85f, -1.12f, 1.12f);
                    }
                    // End rollers.
                    foreach (float sx in new[] { -1.08f, 1.08f })
                        CreateCyl("ConveyorRoller",
                            position + new Vector3(sx, 0.5f, 0f),
                            0.14f, 1.05f, steel, new Vector3(90f, 0f, 0f));
                    break;
                }
            }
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
            // No skybox asset ships in the generated scene; clear to
            // the sky colour the fog blends into (see BuildLighting).
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = SkyColor;
            camera.farClipPlane = 160f;
            _mainCamera = camera;
            // Sound needs a listener in the scene (Phase E).
            cameraGO.AddComponent<AudioListener>();
            // FirstPersonCamera finds the PlayerInputReader via GetComponentInParent.
            _camera = cameraGO.AddComponent<FirstPersonCamera>();
            _camera.SetPlayerBody(playerGO.transform);
            _camera.SetSensitivity(GameSettings.TouchSensitivity);
            _camera.SetInvertY(GameSettings.InvertY);

            _controller = playerGO.AddComponent<PlayerController>();
            _controller.SetSpawnPoint(playerStart);
            // First-person interactive hands (batch 5): view-model
            // arms on the camera, driven by existing events/state.
            var hands = cameraGO.AddComponent<FirstPersonHands>();
            hands.Init(_controller, input, _inventory);
            var cartView = playerGO.AddComponent<CartView>();
            _cartView = cartView;
            playerGO.AddComponent<PlayerInteractor>();
            var dropHandler = playerGO.AddComponent<PlayerDropHandler>();
            dropHandler.SetPile(pile);

            // Store the reader for HUD wiring.
            _inputReader = input;
        }

        private PlayerInputReader _inputReader;
        private CartView _cartView;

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
            _applier.BindCart(_cartView);
            _applier.RegisterMachines(_factoryMachines);
        }

        private void BuildShop()
        {
            var shopGO = new GameObject("ShopPanel");
            _shopPanel = shopGO.AddComponent<ShopPanel>();
            _shopPanel.Bind(_applier);
            _shopPanel.OnPrestigeConfirmed = DoPrestige;
            // Opening the shop freezes movement until it closes.
            _shopPanel.OnVisibilityChanged = open => _controller?.SetMovementEnabled(!open);
            if (_hud != null)
                _hud.OnShopButtonPressed = () => _shopPanel.Toggle();
        }

        private void BuildSouthYard()
        {
            // Second, richer pile behind a locked gate. Map-fix
            // batch: the yard is complete from the start — paved
            // pad, road to the heap, lamp, tree, crates, full fence
            // and a VISIBLE heap. Locked means gate rails shut,
            // invisible enclosure on, heap not collectible
            // (SetZoneId); buying opens it in place.
            var pileGO = new GameObject("SouthCanPile");
            pileGO.transform.position = SouthPilePos;
            pileGO.SetActive(false); // configure before Awake builds it
            var pileCollider = pileGO.AddComponent<SphereCollider>();
            pileCollider.center = new Vector3(0f, 0.7f, 0f);
            pileCollider.radius = 2.85f;
            var spawner = pileGO.AddComponent<CanWorldSpawner>();
            _southPile = spawner;
            spawner.ConfigurePile(2.4f, 1.05f, 14);
            spawner.SetWeights(new[] { 0.60f, 0.16f, 0.06f, 0.02f, 0.10f, 0.06f });
            spawner.SetZoneId("south_yard");
            DressPile(pileGO, 100, 777001, 2.4f, 1.05f,
                new[] { 0.60f, 0.16f, 0.06f, 0.02f, 0.10f, 0.06f });
            pileGO.SetActive(true);

            // Yard rect x 6..20.4, z 4..13.1 (east strip shared
            // border with East Yard along z = 4).
            CreateYardPad(new Vector2(13.2f, 8.55f),
                new Vector2(14.2f, 8.9f));
            CreateYardRoad(new Vector2(10f, 7f), new Vector2(2.5f, 6f));
            CreateYardRoad(new Vector2(11f, 9.9f), new Vector2(4.5f, 2.2f));
            CreateLamp(new Vector3(7.2f, 0f, 11.8f));
            CreateTree(new Vector3(18.6f, 0f, 11.2f), 1.05f, 1);
            CreateBox("SouthYardCrate1", new Vector3(7f, 0.4f, 5.4f),
                new Vector3(0.8f, 0.8f, 0.8f), new Color(0.6f, 0.45f, 0.25f));
            CreateBarrel(new Vector3(7.9f, 0.5f, 5.2f));

            // Permanent fence: north line with gate gap, west line.
            CreateFenceRun(new Vector2(6f, 4f), new Vector2(9f, 4f));
            CreateFenceRun(new Vector2(11f, 4f), new Vector2(20.4f, 4f));
            CreateFenceRun(new Vector2(6f, 4f), new Vector2(6f, 13.1f));
            // Gate rails (hidden once bought).
            var gateFill = new GameObject("SouthGateFill");
            foreach (float y in new[] { 0.45f, 0.9f })
                CreateBox("SouthGateRail", new Vector3(10f, y, 4f),
                    new Vector3(2.2f, 0.1f, 0.07f),
                    new Color(0.55f, 0.4f, 0.2f),
                    removeCollider: true)
                    .transform.SetParent(gateFill.transform, true);

            var gateGO = new GameObject("SouthYardGate");
            gateGO.transform.position = new Vector3(10f, 0f, 4f);
            var gateCollider = gateGO.AddComponent<BoxCollider>();
            gateCollider.center = new Vector3(0f, 1f, 0f);
            gateCollider.size = new Vector3(2f, 2f, 0.6f);
            CreateBox("GateSign", new Vector3(10f, 1.85f, 4.12f), new Vector3(2.4f, 0.55f, 0.1f),
                new Color(0.85f, 0.7f, 0.2f), removeCollider: true);
            var sign = AddSign("SouthYardSign", "SOUTH YARD 300",
                new Vector3(10f, 1.85f, 3.95f), 44,
                new Color(0.16f, 0.12f, 0.05f));
            // Gate posts + top beam (stay after unlock; the fence
            // segments beside them are what ZoneGate hides).
            var gateWood = new Color(0.42f, 0.3f, 0.17f);
            foreach (float sx in new[] { -1.05f, 1.05f })
            {
                CreateCyl("GatePost", new Vector3(sx, 1.15f, 0f),
                    0.11f, 2.3f, gateWood, parent: gateGO.transform);
                CreatePrim("GatePostCap", PrimitiveType.Sphere,
                    new Vector3(sx, 2.36f, 0f), new Vector3(0.3f, 0.22f, 0.3f),
                    new Color(0.85f, 0.7f, 0.2f), parent: gateGO.transform);
            }
            CreatePrim("GateBeam", PrimitiveType.Cube, new Vector3(0f, 2.18f, 0f),
                new Vector3(2.5f, 0.2f, 0.24f), gateWood, parent: gateGO.transform);
            _southGate = gateGO.AddComponent<ZoneGate>();
            var requirement = new UnlockService.ZoneRequirement
            {
                ZoneId = "south_yard",
                DisplayName = "South Yard",
                CostMoney = 300,
                RequiredProcessed = 50,
                RequiredZoneId = string.Empty,
            };
            _southEastBorder = CreateInvisibleWall("SouthEastBorder",
                new Vector2(17.7f, 4f), new Vector2(5.4f, 0.6f));
            _southGate.Setup(requirement, gateFill, pileGO,
                new[]
                {
                    CreateInvisibleWall("SouthYardNorthWest",
                        new Vector2(7.5f, 4f), new Vector2(3f, 0.6f)),
                    CreateInvisibleWall("SouthYardNorthEast",
                        new Vector2(13f, 4f), new Vector2(4f, 0.6f)),
                    CreateInvisibleWall("SouthYardWest",
                        new Vector2(6f, 8.55f), new Vector2(0.6f, 9.1f)),
                    _southEastBorder,
                },
                sign, "SOUTH YARD 300", "SOUTH YARD");
        }

        private void BuildEastYard()
        {
            // Third zone: rich pile on the east side, gate in the
            // x = 15 fence line facing the yard. Map-fix batch:
            // complete dressed yard + visible heap from the start;
            // locked = gate rails shut + invisible enclosure +
            // heap not collectible. Yard rect x 15..20.4, z -7..4
            // (truck road crosses its north strip; the truck drives
            // by transform and passes the enclosure untouched).
            var pileGO = new GameObject("EastCanPile");
            pileGO.transform.position = EastPilePos;
            pileGO.SetActive(false); // configure before Awake builds it
            var pileCollider = pileGO.AddComponent<SphereCollider>();
            pileCollider.center = new Vector3(0f, 0.7f, 0f);
            pileCollider.radius = 2.65f;
            var spawner = pileGO.AddComponent<CanWorldSpawner>();
            _eastPile = spawner;
            spawner.ConfigurePile(2.2f, 0.95f, 12);
            spawner.SetWeights(new[] { 0.75f, 0.08f, 0.03f, 0.01f, 0.09f, 0.04f });
            spawner.SetZoneId("east_yard");
            DressPile(pileGO, 90, 555013, 2.2f, 0.95f,
                new[] { 0.75f, 0.08f, 0.03f, 0.01f, 0.09f, 0.04f });
            // Golden marker ring so the rich pile reads at a glance.
            CreatePrim("EastPileRing", PrimitiveType.Cylinder,
                new Vector3(0f, 0.03f, 0f), new Vector3(5f, 0.03f, 5f),
                new Color(0.85f, 0.68f, 0.2f), parent: pileGO.transform,
                castShadow: false);
            pileGO.SetActive(true);

            CreateYardPad(new Vector2(17.7f, -1.5f),
                new Vector2(5.2f, 10.8f));
            CreateYardRoad(new Vector2(16.4f, 0.5f),
                new Vector2(3.2f, 2.2f));
            CreateLamp(new Vector3(19.6f, 0f, -3.4f));
            CreateTree(new Vector3(19.4f, 0f, 3.4f), 0.95f, 2);
            CreateBox("EastYardCrate1", new Vector3(15.9f, 0.4f, -3.2f),
                new Vector3(0.8f, 0.8f, 0.8f), new Color(0.6f, 0.45f, 0.25f));
            CreateBarrel(new Vector3(16.8f, 0.5f, -3.4f));

            // Permanent fence: west line with gate gap, north line.
            CreateFenceRun(new Vector2(15f, -7f), new Vector2(15f, -0.8f));
            CreateFenceRun(new Vector2(15f, 1.8f), new Vector2(15f, 4f));
            CreateFenceRun(new Vector2(15f, -7f), new Vector2(20.4f, -7f));
            // Gate rails (hidden once bought).
            var gateFill = new GameObject("EastGateFill");
            var fenceWood = new Color(0.55f, 0.4f, 0.2f);
            foreach (float y in new[] { 0.45f, 0.9f })
                CreateBox("EastGateRail", new Vector3(15f, y, 0.5f),
                    new Vector3(0.07f, 0.1f, 2.6f), fenceWood,
                    removeCollider: true)
                    .transform.SetParent(gateFill.transform, true);

            var gateGO = new GameObject("EastYardGate");
            gateGO.transform.position = new Vector3(15f, 0f, 0.5f);
            var gateCollider = gateGO.AddComponent<BoxCollider>();
            gateCollider.center = new Vector3(0f, 1f, 0f);
            gateCollider.size = new Vector3(0.6f, 2f, 2.6f);
            // Sign board + text facing west into the yard (yaw 90 puts
            // the TextMesh readable face toward -X).
            CreateBox("EastGateSign", new Vector3(14.88f, 1.85f, 0.5f),
                new Vector3(0.1f, 0.55f, 2.2f), new Color(0.85f, 0.7f, 0.2f),
                removeCollider: true);
            var sign = AddSign("EastYardSign", "EAST YARD 1000",
                new Vector3(14.8f, 1.85f, 0.5f), 44,
                new Color(0.16f, 0.12f, 0.05f), yawDegrees: 90f);
            var gateWood = new Color(0.42f, 0.3f, 0.17f);
            foreach (float sz in new[] { -1.35f, 1.35f })
            {
                CreateCyl("EastGatePost", new Vector3(0f, 1.15f, sz),
                    0.11f, 2.3f, gateWood, parent: gateGO.transform);
                CreatePrim("EastGatePostCap", PrimitiveType.Sphere,
                    new Vector3(0f, 2.36f, sz), new Vector3(0.3f, 0.22f, 0.3f),
                    new Color(0.85f, 0.7f, 0.2f), parent: gateGO.transform);
            }
            CreatePrim("EastGateBeam", PrimitiveType.Cube, new Vector3(0f, 2.18f, 0f),
                new Vector3(0.24f, 0.2f, 3.1f), gateWood, parent: gateGO.transform);
            _eastGate = gateGO.AddComponent<ZoneGate>();
            var requirement = new UnlockService.ZoneRequirement
            {
                ZoneId = "east_yard",
                DisplayName = "East Yard",
                CostMoney = 1000,
                RequiredProcessed = 300,
                RequiredZoneId = string.Empty,
            };
            _eastGate.Setup(requirement, gateFill, pileGO,
                new[]
                {
                    CreateInvisibleWall("EastYardWestNorth",
                        new Vector2(15f, -3.9f), new Vector2(0.6f, 6.2f)),
                    CreateInvisibleWall("EastYardWestSouth",
                        new Vector2(15f, 2.9f), new Vector2(0.6f, 2.2f)),
                    CreateInvisibleWall("EastYardNorth",
                        new Vector2(17.7f, -7f), new Vector2(5.4f, 0.6f)),
                    _southEastBorder,
                },
                sign, "EAST YARD 1000", "EAST YARD");
        }


        private void BuildWestYard()
        {
            // Fourth zone: rich pile on the west side, behind the
            // East Yard in progression. Map-fix batch: complete
            // dressed yard + visible heap from the start; locked =
            // gate rails shut + invisible enclosure + heap not
            // collectible. Yard rect x -15.4..-9, z 3.5..13.1.
            var pileGO = new GameObject("WestCanPile");
            pileGO.transform.position = WestPilePos;
            pileGO.SetActive(false); // configure before Awake builds it
            var pileCollider = pileGO.AddComponent<SphereCollider>();
            pileCollider.center = new Vector3(0f, 0.7f, 0f);
            pileCollider.radius = 2.75f;
            var spawner = pileGO.AddComponent<CanWorldSpawner>();
            _westPile = spawner;
            spawner.ConfigurePile(2.3f, 1f, 12);
            spawner.SetWeights(new[] { 0.82f, 0.04f, 0.015f, 0.005f, 0.08f, 0.03f });
            spawner.SetZoneId("west_yard");
            DressPile(pileGO, 95, 999331, 2.3f, 1f,
                new[] { 0.82f, 0.04f, 0.015f, 0.005f, 0.08f, 0.03f });
            CreatePrim("WestPileRing", PrimitiveType.Cylinder,
                new Vector3(0f, 0.03f, 0f), new Vector3(5.2f, 0.03f, 5.2f),
                new Color(0.75f, 0.78f, 0.85f), parent: pileGO.transform,
                castShadow: false);
            pileGO.SetActive(true);

            CreateYardPad(new Vector2(-12.2f, 8.3f),
                new Vector2(6.2f, 9.4f));
            CreateYardRoad(new Vector2(-10.6f, 7.6f),
                new Vector2(3.4f, 2.2f));
            CreateLamp(new Vector3(-14.3f, 0f, 4.6f));
            CreateBox("WestYardCrate1", new Vector3(-14.2f, 0.4f, 12.2f),
                new Vector3(0.8f, 0.8f, 0.8f), new Color(0.6f, 0.45f, 0.25f));
            CreateBarrel(new Vector3(-13.3f, 0.5f, 12.4f));

            // Permanent fence: east line with gate gap, north line.
            CreateFenceRun(new Vector2(-9f, 3.5f), new Vector2(-9f, 5.7f));
            CreateFenceRun(new Vector2(-9f, 8.3f), new Vector2(-9f, 13.1f));
            CreateFenceRun(new Vector2(-15.4f, 3.5f),
                new Vector2(-9f, 3.5f));
            // Gate rails (hidden once bought).
            var gateFill = new GameObject("WestGateFill");
            var fenceWood = new Color(0.55f, 0.4f, 0.2f);
            foreach (float y in new[] { 0.45f, 0.9f })
                CreateBox("WestGateRail", new Vector3(-9f, y, 7f),
                    new Vector3(0.07f, 0.1f, 2.6f), fenceWood,
                    removeCollider: true)
                    .transform.SetParent(gateFill.transform, true);

            var gateGO = new GameObject("WestYardGate");
            gateGO.transform.position = new Vector3(-9f, 0f, 7f);
            var gateCollider = gateGO.AddComponent<BoxCollider>();
            gateCollider.center = new Vector3(0f, 1f, 0f);
            gateCollider.size = new Vector3(0.6f, 2f, 2.6f);
            CreateBox("WestGateSign", new Vector3(-8.88f, 1.85f, 7f),
                new Vector3(0.1f, 0.55f, 2.2f), new Color(0.85f, 0.7f, 0.2f),
                removeCollider: true);
            var sign = AddSign("WestYardSign", "WEST YARD 2500",
                new Vector3(-8.8f, 1.85f, 7f), 44,
                new Color(0.16f, 0.12f, 0.05f), yawDegrees: -90f);
            var gateWood = new Color(0.42f, 0.3f, 0.17f);
            foreach (float sz in new[] { -1.35f, 1.35f })
            {
                CreateCyl("WestGatePost", new Vector3(0f, 1.15f, sz),
                    0.11f, 2.3f, gateWood, parent: gateGO.transform);
                CreatePrim("WestGatePostCap", PrimitiveType.Sphere,
                    new Vector3(0f, 2.36f, sz), new Vector3(0.3f, 0.22f, 0.3f),
                    new Color(0.85f, 0.7f, 0.2f), parent: gateGO.transform);
            }
            CreatePrim("WestGateBeam", PrimitiveType.Cube, new Vector3(0f, 2.18f, 0f),
                new Vector3(0.24f, 0.2f, 3.1f), gateWood, parent: gateGO.transform);
            _westGate = gateGO.AddComponent<ZoneGate>();
            var requirement = new UnlockService.ZoneRequirement
            {
                ZoneId = "west_yard",
                DisplayName = "West Yard",
                CostMoney = 2500,
                RequiredProcessed = 800,
                RequiredZoneId = "east_yard",
            };
            _westGate.Setup(requirement, gateFill, pileGO,
                new[]
                {
                    CreateInvisibleWall("WestYardEastNorth",
                        new Vector2(-9f, 4.6f), new Vector2(0.6f, 2.2f)),
                    CreateInvisibleWall("WestYardEastSouth",
                        new Vector2(-9f, 10.7f), new Vector2(0.6f, 4.8f)),
                    CreateInvisibleWall("WestYardNorth",
                        new Vector2(-12.2f, 3.5f), new Vector2(6.4f, 0.6f)),
                },
                sign, "WEST YARD 2500", "WEST YARD");
        }

        private void BuildNorthYard()
        {
            // Fifth zone (Batch E): richest mix yet (more glass /
            // mixed / coloured, little damaged) in the open north-
            // west ground west of the factory shell. Fence line at
            // z = -7 from the west perimeter to the factory wall,
            // gate gap at x = -10 on the north road branch; the
            // heap sits well north of the gate so it never blocks
            // entry. Map-fix batch: complete dressed yard + visible
            // heap from the start; locked = gate rails shut +
            // invisible enclosure (incl. the factory-wall corner
            // gap) + heap not collectible. Yard rect
            // x -15.4..-4.5, z -14..-7.
            var pileGO = new GameObject("NorthCanPile");
            pileGO.transform.position = NorthPilePos;
            pileGO.SetActive(false); // configure before Awake builds it
            var pileCollider = pileGO.AddComponent<SphereCollider>();
            pileCollider.center = new Vector3(0f, 0.7f, 0f);
            pileCollider.radius = 2.85f;
            var spawner = pileGO.AddComponent<CanWorldSpawner>();
            _northPile = spawner;
            spawner.ConfigurePile(2.4f, 1.05f, 14);
            // Al 68 / Pl 10 / Gl 6 / Mixed 6 / Coloured 7 / Damaged 3
            spawner.SetWeights(new[] { 0.68f, 0.10f, 0.06f, 0.06f, 0.07f, 0.03f });
            spawner.SetZoneId("north_yard");
            DressPile(pileGO, 105, 424243, 2.4f, 1.05f,
                new[] { 0.68f, 0.10f, 0.06f, 0.06f, 0.07f, 0.03f });
            CreatePrim("NorthPileRing", PrimitiveType.Cylinder,
                new Vector3(0f, 0.03f, 0f), new Vector3(5.4f, 0.03f, 5.4f),
                new Color(0.35f, 0.75f, 0.85f), parent: pileGO.transform,
                castShadow: false);
            pileGO.SetActive(true);

            CreateYardPad(new Vector2(-9.95f, -10.5f),
                new Vector2(10.7f, 6.8f));
            CreateYardRoad(new Vector2(-10f, -8.2f),
                new Vector2(2.5f, 2.6f));
            CreateLamp(new Vector3(-14.3f, 0f, -12.9f));
            CreateTree(new Vector3(-6f, 0f, -12.9f), 0.95f, 0);
            CreateBox("NorthYardCrate1", new Vector3(-13.9f, 0.4f, -7.9f),
                new Vector3(0.8f, 0.8f, 0.8f), new Color(0.6f, 0.45f, 0.25f));
            CreateBarrel(new Vector3(-13f, 0.5f, -7.8f));

            // Permanent fence along z = -7 (west perimeter to the
            // factory wall) with the gate gap at x = -10.
            CreateFenceRun(new Vector2(-15.4f, -7f),
                new Vector2(-11.3f, -7f));
            CreateFenceRun(new Vector2(-8.7f, -7f),
                new Vector2(-4.5f, -7f));
            // Gate rails (hidden once bought).
            var gateFill = new GameObject("NorthGateFill");
            var fenceWood = new Color(0.55f, 0.4f, 0.2f);
            foreach (float y in new[] { 0.45f, 0.9f })
                CreateBox("NorthGateRail", new Vector3(-10f, y, -7f),
                    new Vector3(2.6f, 0.1f, 0.07f), fenceWood,
                    removeCollider: true)
                    .transform.SetParent(gateFill.transform, true);

            var gateGO = new GameObject("NorthYardGate");
            gateGO.transform.position = NorthGatePos;
            var gateCollider = gateGO.AddComponent<BoxCollider>();
            gateCollider.center = new Vector3(0f, 1f, 0f);
            gateCollider.size = new Vector3(2.6f, 2f, 0.6f);
            // Sign board + fixed depth-tested text facing south
            // toward the approaching player (yaw 180, like East/
            // West gate signs; AddSign mounts its own backing board,
            // this gold board frames it).
            CreateBox("NorthGateSign", new Vector3(-10f, 1.85f, -7.12f),
                new Vector3(2.4f, 0.55f, 0.1f), new Color(0.85f, 0.7f, 0.2f),
                removeCollider: true);
            var sign = AddSign("NorthYardSign", "NORTH YARD 6000",
                new Vector3(-10f, 1.85f, -6.95f), 44,
                new Color(0.16f, 0.12f, 0.05f));
            var gateWood = new Color(0.42f, 0.3f, 0.17f);
            foreach (float sx in new[] { -1.35f, 1.35f })
            {
                CreateCyl("NorthGatePost", new Vector3(sx, 1.15f, 0f),
                    0.11f, 2.3f, gateWood, parent: gateGO.transform);
                CreatePrim("NorthGatePostCap", PrimitiveType.Sphere,
                    new Vector3(sx, 2.36f, 0f), new Vector3(0.3f, 0.22f, 0.3f),
                    new Color(0.35f, 0.75f, 0.85f), parent: gateGO.transform);
            }
            CreatePrim("NorthGateBeam", PrimitiveType.Cube, new Vector3(0f, 2.18f, 0f),
                new Vector3(3.1f, 0.2f, 0.24f), gateWood, parent: gateGO.transform);
            _northGate = gateGO.AddComponent<ZoneGate>();
            var requirement = new UnlockService.ZoneRequirement
            {
                ZoneId = "north_yard",
                DisplayName = "North Yard",
                CostMoney = 6000,
                RequiredProcessed = 2000,
                RequiredZoneId = "west_yard",
            };
            _northGate.Setup(requirement, gateFill, pileGO,
                new[]
                {
                    CreateInvisibleWall("NorthYardSouthWest",
                        new Vector2(-13.35f, -7f), new Vector2(4.1f, 0.6f)),
                    CreateInvisibleWall("NorthYardSouthEast",
                        new Vector2(-6.6f, -7f), new Vector2(4.2f, 0.6f)),
                    // Corner gap between factory left wall front
                    // end and the fence line; opens with the yard
                    // as a side entrance to the factory west end.
                    CreateInvisibleWall("NorthYardEastGap",
                        new Vector2(-4.5f, -7.9f), new Vector2(0.6f, 1.8f)),
                },
                sign, "NORTH YARD 6000", "NORTH YARD");
        }

        private void BuildMachinePanel()
        {
            // Batch E per-machine upgrade panel; machines raise
            // OnUpgradePanelRequested when used with nothing to
            // feed/sell. Opening freezes movement like the shop.
            var panelGO = new GameObject("MachineUpgradePanel");
            _machinePanel = panelGO.AddComponent<MachineUpgradePanel>();
            _machinePanel.BindPlayer(_playerTransform);
            _machinePanel.OnVisibilityChanged =
                open => _controller?.SetMovementEnabled(!open);
            MachineBase.OnUpgradePanelRequested =
                machine => _machinePanel.Open(machine);
        }

        private void BuildContracts()
        {
            // Batch E company contracts (card top-right).
            var contractsGO = new GameObject("CompanyContracts");
            _contracts = contractsGO.AddComponent<CompanyContracts>();
        }

        private void BuildDayNightAndAmbience()
        {
            // Day/night cycle (round 2): sun arc + lamps at night.
            var cycleGO = new GameObject("DayNightCycle");
            var cycle = cycleGO.AddComponent<DayNightCycle>();
            cycle.Init(_sun, _mainCamera);

            // Machine ambience (map-fix batch): per-machine quiet
            // loops that sound only while that machine is actually
            // processing. Replaces the old always-on factory hum
            // (user: the sorter sound is annoying and never stops).
            var ambienceGO = new GameObject("MachineAmbience");
            ambienceGO.AddComponent<MachineAmbience>()
                .Bind(_factoryMachines);
        }

        /// <summary>Offline earnings (round 2): hired workers keep
        /// earning while the game is closed — 2 coins/min per worker
        /// (scaled by Worker Speed), absence capped at 8 hours,
        /// ignored under 5 minutes. Paid once on Continue.</summary>
        private void GrantOfflineEarnings(SaveData data)
        {
            if (data == null || data.savedAtUnixSeconds <= 0) return;
            var upgrades = ServiceRegistry.Get<UpgradeService>();
            int hired = upgrades?.GetLevelById("hire_worker") ?? 0;
            // Batch D: only carriers earn offline (operators boost
            // machines, which are idle while the game is closed);
            // prestige bonus applies like any other earnings.
            int workers = System.Math.Max(0, hired - data.operatorCount);
            if (workers <= 0) return;
            long now = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            long elapsed = now - data.savedAtUnixSeconds;
            if (elapsed < 300) return;
            double minutes = System.Math.Min(elapsed, 8 * 3600) / 60.0;
            float speedScale = 1f + 0.15f *
                (upgrades?.GetLevelById("worker_speed") ?? 0);
            long coins = (long)(workers * 2.0 * speedScale * minutes *
                (1f + 0.1f * data.prestigeLevel));
            if (coins <= 0) return;
            ServiceRegistry.Get<Wallet>()?.Add(coins);
            GameEvents.RaiseToast(Strings.OfflineEarnings(coins));
        }

        private void BuildRound3Extras()
        {
            var extrasGO = new GameObject("Round3Extras");
            extrasGO.AddComponent<Round3Extras>();
            var arrowGO = new GameObject("MissionArrow");
            var arrow = arrowGO.AddComponent<MissionArrow>();
            _missionArrow = arrow;
            var batchAGO = new GameObject("BatchAExtras");
            batchAGO.AddComponent<BatchAExtras>().Init(_playerTransform,
                new[]
                {
                    // Heap-edge spots (golden can stays reachable
                    // without walking into the pile).
                    pilePosition + new Vector3(2.9f, 0f, 0f),
                    SouthPilePos + new Vector3(-2.7f, 0f, 0f),
                    EastPilePos + new Vector3(-2f, 0f, -2f),
                    WestPilePos + new Vector3(2.2f, 0f, -1.65f),
                    NorthPilePos + new Vector3(0f, 0f, 2.9f),
                },
                new[] { "", "south_yard", "east_yard", "west_yard", "north_yard" });
            // Batch B: Billion Monument, special orders, daily quests.
            var batchBGO = new GameObject("BatchBExtras");
            batchBGO.AddComponent<BatchBExtras>();
            // Batch F: factory-level XP + level-up rewards.
            var batchFGO = new GameObject("BatchFExtras");
            batchFGO.AddComponent<BatchFExtras>();
            arrow.Init(_playerTransform, pilePosition, kioskPosition,
                new Vector3(-2f, 0f, -10f),
                new Vector3(10f, 0f, 4f),
                new Vector3(15f, 0f, 0.5f),
                new Vector3(-9f, 0f, 7f),
                NorthGatePos);
        }

        /// <summary>Batch G tutorial component + Settings replay
        /// hook. Started from Start() only for a fresh game;
        /// replayable any time from Settings.</summary>
        private void BuildTutorial()
        {
            var tutorialGO = new GameObject("Tutorial");
            _tutorial = tutorialGO.AddComponent<Tutorial>();
            _tutorial.Init(_playerTransform, _missionArrow, _inventory,
                pilePosition, kioskPosition,
                new Vector3(-2f, 0f, -10f));
            if (_settingsPanel != null)
                _settingsPanel.OnReplayTutorial = () =>
                {
                    _settingsPanel.Close();
                    _tutorial.StartTutorial();
                };
        }

        private void BuildWorkers()
        {
            // Hired crew (content batch): count/speed come from the
            // hire_worker / worker_speed upgrade levels via the
            // applier, on purchase and on save load alike.
            var workersGO = new GameObject("WorkerManager");
            var workers = workersGO.AddComponent<WorkerManager>();
            workers.Bind(_pile, _southPile, _eastPile, _westPile, _northPile, _sorter);
            // Batch D operators station at real machines in line
            // order (conveyors excluded).
            var realMachines = new List<MachineBase>();
            foreach (var machine in _factoryMachines)
                if (!(machine is ConveyorMachine)) realMachines.Add(machine);
            workers.BindMachines(realMachines);
            _workers = workers;
            _applier?.BindWorkers(workers);
        }

        private void BuildTruckDock()
        {
            // Batch D loading dock + pallet storage + sales truck.
            var dockGO = new GameObject("LoadingDockInteract");
            dockGO.transform.position = new Vector3(12.5f, 0f, -3.9f);
            var collider = dockGO.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 1.1f, 0f);
            collider.size = new Vector3(4.6f, 2.2f, 0.8f);
            _truck = dockGO.AddComponent<TruckSystem>();
            _truck.Bind(_packer);
        }

        /// <summary>Move the player to spawn without the
        /// CharacterController sweeping through walls on the way.</summary>
        private void TeleportPlayerToSpawn()
        {
            if (_playerTransform == null) return;
            if (_controller != null) _controller.enabled = false;
            _playerTransform.position = playerStart;
            if (_controller != null) _controller.enabled = true;
        }

        /// <summary>Is a position inside the playable map (map-fix
        /// batch boundary polygon) and not inside a locked yard or
        /// behind the factory walls? Used to sanitise restored
        /// save positions from before the boundary existed.</summary>
        private static bool IsInsidePlayable(Vector3 p)
        {
            bool inMain = p.x >= -15.4f && p.x <= 20.4f &&
                p.z >= -14f && p.z <= 13.1f;
            bool inFactoryEast = p.x > 20.4f && p.x <= 25.2f &&
                p.z >= -14f && p.z <= -7f;
            if (!inMain && !inFactoryEast) return false;
            // Behind the factory back wall / inside the shell walls.
            if (p.z < -12.5f && p.x > -4.5f) return false;
            var unlocks = ServiceRegistry.Get<UnlockService>();
            bool Locked(string zone) =>
                !(unlocks?.IsUnlocked(zone) ?? false);
            if (Locked("south_yard") && p.x > 6f && p.z > 4f)
                return false;
            if (Locked("east_yard") && p.x > 15f &&
                p.z > -7f && p.z <= 4f) return false;
            if (Locked("west_yard") && p.x < -9f && p.z > 3.5f)
                return false;
            if (Locked("north_yard") && p.x < -4.5f && p.z < -7f)
                return false;
            return true;
        }

        /// <summary>Batch D prestige (confirmed in the shop dialog):
        /// coins/upgrades/workers/zones/missions reset; the billion
        /// counter is LIFETIME and never resets — the requirement is
        /// 50,000 processed since the last prestige (Batch F), tracked by
        /// GameStats.ProcessedAtLastPrestige. Every can currently
        /// collected/in transit (bag, workers, machines, storage)
        /// returns to Remaining so the inventory equation holds.
        /// Lifetime stats, daily quests and achievements stay.</summary>
        private void DoPrestige()
        {
            var counter = ServiceRegistry.Get<CanCounterService>();
            var wallet = ServiceRegistry.Get<Wallet>();
            if (counter == null || wallet == null) return;
            long progress = counter.Processed -
                GameStats.ProcessedAtLastPrestige;
            if (progress < GameStats.PrestigeRequirement) return;

            _inventory?.TakeAll();
            _workers?.ForceResetAll();
            _truck?.ClearStorage();
            foreach (var machine in _factoryMachines)
                machine.RestoreBuffers(null, null);
            counter.RegisterReturnedToWorld(
                counter.Collected + counter.InTransit);

            wallet.Restore(0);
            ServiceRegistry.Get<UpgradeService>()?.RestoreLevels(
                new Dictionary<string, int>());
            ServiceRegistry.Get<UnlockService>()?.Restore(
                new HashSet<string>());
            _southGate?.RefreshState();
            _eastGate?.RefreshState();
            _westGate?.RefreshState();
            _northGate?.RefreshState();
            // Map-fix batch: zones just relocked with invisible
            // enclosures — never leave the player trapped inside
            // one. Prestige restarts at spawn.
            TeleportPlayerToSpawn();
            // Batch E: machine levels are upgrades — they reset too;
            // any company contract is dropped.
            foreach (var machine in _factoryMachines)
                machine.SetUpgradeLevel(0);
            _contracts?.ResetForPrestige();
            _machinePanel?.Close();
            _missionTracker?.RestoreFromSave(
                new Dictionary<string, long>(),
                new HashSet<string>(), string.Empty);
            _applier?.ApplyAll();

            GameStats.PrestigeLevel++;
            GameStats.ProcessedAtLastPrestige = counter.Processed;
            GameStats.OperatorCount = 0;
            GameEvents.RaiseToast(
                Strings.PrestigeDone(GameStats.PrestigeLevel));
            AudioManager.PlayVictory();
            Haptics.Play();
            _saveHandler?.TryAutoSave("prestige");
        }

        private void BuildAutoSave()
        {
            _saveService = ServiceRegistry.Get<SaveService>();
            var handlerGO = new GameObject("MobileSaveHandler");
            var handler = handlerGO.AddComponent<MobileSaveHandler>();
            handler.SaveDataProvider = BuildSaveData;
            _saveHandler = handler;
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
                workerCarriedCans = _workers != null ? _workers.CarriedCount : 0,
                totalEarned = GameStats.TotalEarned,
                totalCollected = GameStats.TotalCollected,
                playtimeSeconds = GameStats.PlaytimeSeconds,
                prestigeLevel = GameStats.PrestigeLevel,
                processedAtLastPrestige = GameStats.ProcessedAtLastPrestige,
                operatorCount = _workers != null
                    ? _workers.OperatorCount : GameStats.OperatorCount,
                // Batch F factory level (permanent, prestige-safe).
                factoryLevel = FactoryLevel.Level,
                factoryXp = FactoryLevel.Xp,
            };
            // Batch D pallet storage (already inside inTransit).
            if (_truck != null)
            {
                foreach (var batch in _truck.StorageSnapshot())
                {
                    data.storageBatches.Add(new SaveData.SaveMachineEntry
                    {
                        machineId = "storage",
                        material = (int)batch.Material,
                        state = (int)batch.State,
                        quantity = batch.Quantity,
                        quality = batch.Quality,
                        isInput = false,
                        counted = batch.Counted,
                    });
                }
            }

            // Batch E per-machine levels + company contract.
            foreach (var machine in _factoryMachines)
                if (machine.IsUpgradeable && machine.UpgradeLevel > 0)
                    data.machineUpgradeEntries.Add(
                        new SaveData.SaveUpgradeEntry
                        {
                            upgradeId = machine.MachineId,
                            level = machine.UpgradeLevel,
                        });
            if (_contracts != null)
            {
                _contracts.Snapshot(out int cState, out int cMaterial,
                    out long cTarget, out long cProgress,
                    out long cReward, out float cSeconds);
                data.contractState = cState;
                data.contractMaterial = cMaterial;
                data.contractTarget = cTarget;
                data.contractProgress = cProgress;
                data.contractReward = cReward;
                data.contractSecondsLeft = cSeconds;
            }

            // JsonUtility skips Dictionary fields: mirror upgrade
            // levels + mission progress into serializable entry lists
            // or they silently never persist (content batch find).
            foreach (var pair in data.upgradeLevels)
                data.upgradeLevelEntries.Add(new SaveData.SaveUpgradeEntry
                    { upgradeId = pair.Key, level = pair.Value });
            foreach (var pair in data.missionProgress)
                data.missionProgressEntries.Add(new SaveData.SaveMissionEntry
                    { missionId = pair.Key, progress = pair.Value });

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
                            counted = current.Counted,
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
                    counted = batch.Counted,
                });
            }
        }

        /// <summary>Upgrade levels from the serializable entry list,
        /// falling back to the (never-serialized) dictionary.</summary>
        private static Dictionary<string, int> ReadUpgradeLevels(SaveData data)
        {
            if (data.upgradeLevelEntries != null && data.upgradeLevelEntries.Count > 0)
            {
                var levels = new Dictionary<string, int>();
                foreach (var entry in data.upgradeLevelEntries)
                    if (!string.IsNullOrEmpty(entry.upgradeId))
                        levels[entry.upgradeId] = entry.level;
                return levels;
            }
            return data.upgradeLevels ?? new Dictionary<string, int>();
        }

        /// <summary>Mission progress from the serializable entry list,
        /// falling back to the (never-serialized) dictionary.</summary>
        private static Dictionary<string, long> ReadMissionProgress(SaveData data)
        {
            if (data.missionProgressEntries != null && data.missionProgressEntries.Count > 0)
            {
                var progress = new Dictionary<string, long>();
                foreach (var entry in data.missionProgressEntries)
                    if (!string.IsNullOrEmpty(entry.missionId))
                        progress[entry.missionId] = entry.progress;
                return progress;
            }
            return data.missionProgress ?? new Dictionary<string, long>();
        }

        /// <summary>Returns true when an existing save was restored
        /// (Continue), false for a brand-new game.</summary>
        private bool RestoreSaveIfRequested()
        {
            if (!MainMenuController.ContinueRequested) return false;
            MainMenuController.ResetContinueRequest();
            if (_saveService == null || !_saveService.TryLoad(out SaveData data) || data == null)
            {
                GameEvents.RaiseToast("Save file could not be loaded — starting fresh.");
                return false;
            }

            // Settings (Phase E): the save wins over PlayerPrefs, then apply.
            GameSettings.LoadFrom(data);
            _camera?.SetSensitivity(GameSettings.TouchSensitivity);
            _camera?.SetInvertY(GameSettings.InvertY);
            AudioManager.ApplyMute();
            QualityManager.ApplyLevel(GameSettings.QualityLevel);
            GameStats.Restore(data.totalEarned, data.totalCollected,
                data.playtimeSeconds);

            ServiceRegistry.Get<Wallet>()?.Restore(data.balance);
            var counterService = ServiceRegistry.Get<CanCounterService>();
            counterService?.Restore(
                data.totalGenerated, data.remaining, data.collected,
                data.processed, data.rejected, data.inTransit);
            // Cans that were in workers' hands return to the pile:
            // the fresh crew starts empty-handed, so nothing strands
            // inside inTransit after a load.
            if (data.workerCarriedCans > 0)
                counterService?.RegisterReturnedToWorld(data.workerCarriedCans);
            ServiceRegistry.Get<UpgradeService>()?.RestoreLevels(
                ReadUpgradeLevels(data));
            ServiceRegistry.Get<UnlockService>()?.Restore(
                new HashSet<string>(data.unlockedZones ?? new List<string>()));
            _missionTracker?.RestoreFromSave(
                ReadMissionProgress(data),
                new HashSet<string>(data.completedMissions ?? new List<string>()),
                data.activeMissionId);

            // Batch F factory level before ApplyAll so bag/speed
            // perks are included. Old saves (factoryLevel 0) seed
            // silently from lifetime processed — no coin dump.
            FactoryLevel.Restore(data.factoryLevel, data.factoryXp,
                data.processed);

            // Upgrades (Phase D): levels were restored above; apply them
            // now so speeds, capacity and prices match the save.
            _applier?.ApplyAll();

            // Batch D: prestige + operator roles + pallet storage.
            GameStats.PrestigeLevel = System.Math.Max(0, data.prestigeLevel);
            GameStats.ProcessedAtLastPrestige =
                System.Math.Max(0, data.processedAtLastPrestige);
            _workers?.SetOperatorCount(
                System.Math.Max(0, data.operatorCount));
            if (_truck != null && data.storageBatches != null)
            {
                var stored = new List<ProcessingBatch>();
                foreach (var entry in data.storageBatches)
                {
                    stored.Add(new ProcessingBatch(
                        (CanMaterial)entry.material, (CanState)entry.state,
                        entry.quantity, entry.quality)
                    { Counted = entry.counted });
                }
                _truck.RestoreStorage(stored);
            }

            // Batch E machine levels (old saves: none = level 0)
            // and the company contract as it was left.
            if (data.machineUpgradeEntries != null)
            {
                var levelById = new Dictionary<string, int>();
                foreach (var entry in data.machineUpgradeEntries)
                    if (!string.IsNullOrEmpty(entry.upgradeId))
                        levelById[entry.upgradeId] = entry.level;
                foreach (var machine in _factoryMachines)
                    if (levelById.TryGetValue(machine.MachineId,
                            out int lvl))
                        machine.SetUpgradeLevel(lvl);
            }
            _contracts?.Restore(data.contractState,
                data.contractMaterial, data.contractTarget,
                data.contractProgress, data.contractReward,
                data.contractSecondsLeft);

            // Yard gates: match the restored unlock state.
            _southGate?.RefreshState();
            _eastGate?.RefreshState();
            _westGate?.RefreshState();
            _northGate?.RefreshState();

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
                        entry.quantity, entry.quality)
                    { Counted = entry.counted };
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
                // Map-fix batch: a save from before the invisible
                // boundary may sit outside the map or inside a yard
                // that is locked in this save — spawn instead of
                // trapping the player.
                _playerTransform.position =
                    saved.y < -0.5f || !IsInsidePlayable(saved)
                        ? playerStart : saved;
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
            // After the save toast so the earnings message wins.
            GrantOfflineEarnings(data);
            return true;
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

        /// <summary>
        /// One visual-upgrade primitive part. Always collider-free
        /// (dressing must never swallow interaction raycasts or block
        /// the player), always a DefaultMaterial (shared by colour, or
        /// emissive-look for windows/glow). Parent + local transform
        /// when parent is given (animated machine parts), world
        /// transform otherwise.
        /// </summary>
        private static GameObject CreatePrim(string name, PrimitiveType type,
            Vector3 position, Vector3 scale, Color color,
            Vector3 eulerAngles = default, Transform parent = null,
            bool emissive = false, bool castShadow = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(eulerAngles);
            go.transform.localScale = scale;
            var collider = go.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.material = emissive
                    ? DefaultMaterial.Emissive(color)
                    : DefaultMaterial.Shared(color);
                if (!castShadow)
                    renderer.shadowCastingMode =
                        UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go;
        }

        private static GameObject CreateCyl(string name, Vector3 position,
            float radius, float height, Color color,
            Vector3 eulerAngles = default, Transform parent = null)
        {
            // Primitive cylinder: radius 0.5, height 2 in local units.
            return CreatePrim(name, PrimitiveType.Cylinder, position,
                new Vector3(radius * 2f, height * 0.5f, radius * 2f),
                color, eulerAngles, parent);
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
            // Shared() is the cached variant for static dressing;
            // anything re-tinted at runtime swaps in its own Tinted()
            // material first (MachineBase status lights do).
            renderer.material = DefaultMaterial.Shared(color);
        }

        // Heap-can colours by material (definitions order: aluminum,
        // plastic, glass, mixed, coloured, damaged), three brightness
        // variants each so the heap does not look stamped out. All
        // shared/cached via DefaultMaterial.Metallic.
        private static readonly Color[][] HeapCanColors =
        {
            new[] { new Color(0.78f, 0.8f, 0.84f), new Color(0.68f, 0.7f, 0.74f),
                    new Color(0.86f, 0.87f, 0.9f) },                    // aluminum
            new[] { new Color(0.55f, 0.75f, 0.9f), new Color(0.45f, 0.65f, 0.82f),
                    new Color(0.65f, 0.82f, 0.94f) },                   // plastic
            new[] { new Color(0.45f, 0.75f, 0.45f), new Color(0.36f, 0.64f, 0.38f),
                    new Color(0.54f, 0.83f, 0.52f) },                   // glass
            new[] { new Color(0.6f, 0.5f, 0.35f), new Color(0.52f, 0.43f, 0.3f),
                    new Color(0.68f, 0.57f, 0.41f) },                   // mixed
            new[] { new Color(0.9f, 0.25f, 0.75f), new Color(0.8f, 0.2f, 0.66f),
                    new Color(0.95f, 0.38f, 0.8f) },                    // coloured
            new[] { new Color(0.35f, 0.3f, 0.25f), new Color(0.28f, 0.24f, 0.2f),
                    new Color(0.43f, 0.37f, 0.3f) },                    // damaged
        };
        private static readonly Color HeapLidColor =
            new Color(0.82f, 0.84f, 0.88f);

        /// <summary>
        /// Dress a pile as a realistic heap (fix batch, user: make it
        /// a realistic pile, change the cans' shape/placement). The
        /// low wide mound (CanWorldSpawner) gives the volume; small
        /// realistic cans (0.30-0.38 m tall, narrower lid disc) are
        /// layered over its slope, densest/highest at the centre and
        /// tapering to a scattered spill of single cans at the base
        /// edge. Random yaw/tilt, most on their sides, some partly
        /// sunk, colours rolled from the pile's own material mix.
        /// Everything stays inside pileRadius (+ spill to +0.35 m) so
        /// the heap edge is clear and workers stand visibly outside.
        /// Deterministic (seeded System.Random). Parented to the pile
        /// GO so locked-yard heaps hide/show with the zone. Capped
        /// counts + shared materials keep it cheap on mobile.
        /// </summary>
        private static void DressPile(GameObject pileGO, int canCount,
            int seed, float pileRadius, float moundHeight, float[] weights)
        {
            var rng = new System.Random(seed);
            for (int i = 0; i < canCount; i++)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                // Centre-biased radius: dense core, thinning edge.
                float r = pileRadius * 0.96f *
                    Mathf.Pow((float)rng.NextDouble(), 0.75f);
                float dome = Mathf.Sqrt(Mathf.Max(0f,
                    1f - (r / pileRadius) * (r / pileRadius)));
                float surfaceY = moundHeight * dome;
                HeapCan(pileGO.transform,
                    new Vector3(Mathf.Cos(angle) * r, surfaceY,
                        Mathf.Sin(angle) * r),
                    rng, weights, sunk: 0.02f + (float)rng.NextDouble() * 0.07f);
            }
            // Scattered spill of single cans around the base edge.
            int spill = canCount / 5;
            for (int i = 0; i < spill; i++)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = pileRadius + 0.05f +
                    (float)rng.NextDouble() * 0.3f;
                HeapCan(pileGO.transform,
                    new Vector3(Mathf.Cos(angle) * r, 0f,
                        Mathf.Sin(angle) * r),
                    rng, weights, sunk: 0.01f);
            }
        }

        /// <summary>One small realistic heap can: body + narrower lid
        /// disc, colour from the pile mix. `groundY` is the mound
        /// surface (or ground for spill); the can rests on it, partly
        /// sunk. ~30% upright-ish, the rest on their sides.</summary>
        private static void HeapCan(Transform parent, Vector3 groundPos,
            System.Random rng, float[] weights, float sunk)
        {
            float height = 0.3f + (float)rng.NextDouble() * 0.08f;
            float diameter = 0.14f + (float)rng.NextDouble() * 0.03f;
            bool upright = rng.NextDouble() < 0.3;
            float yaw = (float)rng.NextDouble() * 360f;
            Vector3 tilt = upright
                ? new Vector3((float)rng.NextDouble() * 24f - 12f, yaw,
                      (float)rng.NextDouble() * 24f - 12f)
                : new Vector3(90f + (float)rng.NextDouble() * 30f - 15f,
                      yaw, (float)rng.NextDouble() * 30f - 15f);
            float restY = upright ? height * 0.5f : diameter * 0.5f;
            var holder = new GameObject("HeapCan").transform;
            holder.SetParent(parent, false);
            holder.localPosition = groundPos +
                new Vector3(0f, restY - sunk, 0f);
            holder.localRotation = Quaternion.Euler(tilt);

            Color body = PickHeapColor(rng, weights);
            var bodyGO = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bodyGO.transform.SetParent(holder, false);
            bodyGO.transform.localScale =
                new Vector3(diameter, height * 0.5f, diameter);
            var bodyCollider = bodyGO.GetComponent<Collider>();
            if (bodyCollider != null) Destroy(bodyCollider);
            var bodyRenderer = bodyGO.GetComponent<MeshRenderer>();
            if (bodyRenderer != null)
            {
                bodyRenderer.material = DefaultMaterial.Metallic(body);
                bodyRenderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // Slightly narrower silver lid/rim disc on top.
            var lidGO = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            lidGO.transform.SetParent(holder, false);
            lidGO.transform.localPosition =
                new Vector3(0f, height * 0.5f, 0f);
            lidGO.transform.localScale =
                new Vector3(diameter * 0.82f, 0.012f, diameter * 0.82f);
            var lidCollider = lidGO.GetComponent<Collider>();
            if (lidCollider != null) Destroy(lidCollider);
            var lidRenderer = lidGO.GetComponent<MeshRenderer>();
            if (lidRenderer != null)
            {
                lidRenderer.material = DefaultMaterial.Metallic(HeapLidColor);
                lidRenderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static Color PickHeapColor(System.Random rng, float[] weights)
        {
            float roll = (float)rng.NextDouble();
            float acc = 0f;
            int material = HeapCanColors.Length - 1;
            for (int i = 0; i < weights.Length && i < HeapCanColors.Length; i++)
            {
                acc += weights[i];
                if (roll <= acc) { material = i; break; }
            }
            var variants = HeapCanColors[material];
            return variants[rng.Next(variants.Length)];
        }

    }
}
