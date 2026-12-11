using System;
using BillionCansFactory.Audio;
using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Economy;
using BillionCansFactory.Factory;
using BillionCansFactory.Progression;
using BillionCansFactory.UI;
using UnityEngine;
using UnityEngine.UI;

namespace BillionCansFactory.World
{
    /// <summary>
    /// Round-3 extras that need no save-format change (PlayerPrefs):
    /// a daily login reward with streak, and achievements that pay
    /// coins once each. Checked on scene start and every two seconds
    /// for achievements; toasts are bilingual through Strings.
    ///
    /// Batch F: achievement set expanded (100k/1M processed, 25k
    /// coins held, first prestige, a maxed machine, factory level
    /// 10/25) with rewards scaled to difficulty, coin sound +
    /// haptics on unlock, and a summary line for the stats panel.
    /// Claimed state stays in PlayerPrefs (one key per id), so
    /// already-unlocked achievements are never retro-paid; the new
    /// ones pay once when first seen earned.
    /// </summary>
    public class Round3Extras : MonoBehaviour
    {
        private float _checkTimer;

        private void Start()
        {
            GrantDailyReward();
        }

        private void Update()
        {
            _checkTimer -= Time.deltaTime;
            if (_checkTimer > 0f) return;
            _checkTimer = 2f;
            CheckAchievements();
        }

        private static void GrantDailyReward()
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            string last = PlayerPrefs.GetString("bcf_daily_last", "");
            if (last == today) return;
            int streak = PlayerPrefs.GetInt("bcf_daily_streak", 0);
            string yesterday = DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd");
            streak = last == yesterday ? streak + 1 : 1;
            PlayerPrefs.SetString("bcf_daily_last", today);
            PlayerPrefs.SetInt("bcf_daily_streak", streak);
            PlayerPrefs.Save();
            long reward = Math.Min(50 + (streak - 1) * 25, 200);
            ServiceRegistry.Get<Wallet>()?.Add(reward);
            GameEvents.RaiseToast(Strings.DailyReward(reward, streak));
        }

        /// <summary>Every achievement id + one-time coin reward
        /// (Batch F table; stats panel summary reads this).</summary>
        private static readonly (string id, long reward)[] Achievements =
        {
            ("ach_process_100", 100),
            ("ach_process_1000", 300),
            ("ach_process_10000", 1000),
            ("ach_process_100000", 5000),
            ("ach_process_1000000", 25000),
            ("ach_worker_1", 100),
            ("ach_worker_5", 500),
            ("ach_all_yards", 750),
            ("ach_rich", 500),
            ("ach_rich_25000", 2500),
            ("ach_prestige_1", 2000),
            ("ach_machine_max", 1500),
            ("ach_factory_10", 1000),
            ("ach_factory_25", 5000),
        };

        /// <summary>Unlocked count / total / coins earned from
        /// achievements, for the stats panel.</summary>
        public static (int unlocked, int total, long coins) AchievementSummary()
        {
            int unlocked = 0;
            long coins = 0;
            foreach (var (id, reward) in Achievements)
                if (PlayerPrefs.GetInt(id, 0) != 0)
                {
                    unlocked++;
                    coins += reward;
                }
            return (unlocked, Achievements.Length, coins);
        }

        private static void CheckAchievements()
        {
            var counter = ServiceRegistry.Get<CanCounterService>();
            var wallet = ServiceRegistry.Get<Wallet>();
            var upgrades = ServiceRegistry.Get<UpgradeService>();
            var unlocks = ServiceRegistry.Get<UnlockService>();
            if (counter == null || wallet == null) return;

            bool Earned(string id) => id switch
            {
                "ach_process_100" => counter.Processed >= 100,
                "ach_process_1000" => counter.Processed >= 1000,
                "ach_process_10000" => counter.Processed >= 10000,
                "ach_process_100000" => counter.Processed >= 100000,
                "ach_process_1000000" => counter.Processed >= 1000000,
                "ach_worker_1" =>
                    (upgrades?.GetLevelById("hire_worker") ?? 0) >= 1,
                "ach_worker_5" =>
                    (upgrades?.GetLevelById("hire_worker") ?? 0) >= 5,
                "ach_all_yards" => unlocks != null
                    && unlocks.IsUnlocked("south_yard")
                    && unlocks.IsUnlocked("east_yard")
                    && unlocks.IsUnlocked("west_yard")
                    && unlocks.IsUnlocked("north_yard"),
                "ach_rich" => wallet.Balance >= 5000,
                "ach_rich_25000" => wallet.Balance >= 25000,
                "ach_prestige_1" => GameStats.PrestigeLevel >= 1,
                "ach_machine_max" => AnyMachineMaxed(),
                "ach_factory_10" => FactoryLevel.Level >= 10,
                "ach_factory_25" => FactoryLevel.Level >= 25,
                _ => false,
            };

            foreach (var (id, reward) in Achievements)
                TryAward(id, Earned(id), reward);
        }

        // Batch G: cached once — FindObjectsOfType every 2 s until
        // the achievement is claimed was a needless scene scan.
        private static MachineBase[] _machinesCache;

        private static bool AnyMachineMaxed()
        {
            if (PlayerPrefs.GetInt("ach_machine_max", 0) != 0) return true;
            if (_machinesCache == null)
                _machinesCache = FindObjectsOfType<MachineBase>();
            foreach (var machine in _machinesCache)
                if (machine != null && machine.IsUpgradeable &&
                    machine.IsMaxUpgrade)
                    return true;
            return false;
        }

        private static void TryAward(string id, bool earned, long reward)
        {
            if (!earned || PlayerPrefs.GetInt(id, 0) != 0) return;
            PlayerPrefs.SetInt(id, 1);
            PlayerPrefs.Save();
            ServiceRegistry.Get<Wallet>()?.Add(reward);
            GameEvents.RaiseToast(Strings.Achievement(
                Strings.AchievementName(id), reward));
            AudioManager.PlayCoin();
            Haptics.Play();
        }
    }

    /// <summary>
    /// HUD guide arrow: a small 2D arrow under the mission line
    /// at top-centre, rotating in screen space by the relative
    /// bearing to the current mission's target — pile, kiosk,
    /// sorter or gate (tutorial OverrideTarget wins). Straight
    /// ahead points up, right points right, behind points down;
    /// hides on arrival. Replaces the 3D arrow: two 3D attempts
    /// read as a giant gold object filling the first-person view
    /// (user screenshots 2026-12-11). Own canvas at sorting
    /// order 5: above the HUD (0), below order/contract cards
    /// (6), tutorial card (7) and panels (10/11), so menus cover
    /// it; pause hides it explicitly. Positions are fed by
    /// GameplayBootstrap; the mission comes from MissionService.
    /// </summary>
    public class MissionArrow : MonoBehaviour
    {
        private Transform _player;
        private GameObject _arrowRoot;
        private RectTransform _arrowSpin;
        private float _shownAngle;
        private bool _angleInit;
        private Vector3 _pile, _kiosk, _sorter;

        /// <summary>Batch G tutorial: when set, the arrow points here
        /// instead of the mission target.</summary>
        public Vector3? OverrideTarget;
        private Vector3 _southGate, _eastGate, _westGate, _northGate;

        public void Init(Transform player, Vector3 pile, Vector3 kiosk,
            Vector3 sorter, Vector3 southGate, Vector3 eastGate,
            Vector3 westGate, Vector3 northGate)
        {
            _player = player;
            _pile = pile; _kiosk = kiosk; _sorter = sorter;
            _southGate = southGate; _eastGate = eastGate;
            _westGate = westGate; _northGate = northGate;
            BuildHudArrow();
        }

        private void BuildHudArrow()
        {
            var canvasGO = new GameObject("MissionArrowCanvas");
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5; // above HUD, below cards/panels
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            var root = new GameObject("SafeRoot");
            root.transform.SetParent(canvasGO.transform, false);
            var rootRect = root.AddComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            root.AddComponent<SafeAreaFitter>();

            // Just under the mission line, centred on the free
            // band (x536 at the 1280 reference, i.e. -104 from
            // centre anchor) and below the goal/XP bars (which
            // end at y-112): a 44px arrow at y-138 spans
            // y-116..-160, clear of the order card (top-left,
            // ends x376), contract card (top-right, starts
            // x874) and goal line (left, y-124).
            _arrowRoot = new GameObject("MissionArrowHud");
            _arrowRoot.transform.SetParent(root.transform, false);
            var rootArrowRect = _arrowRoot.AddComponent<RectTransform>();
            rootArrowRect.anchorMin = new Vector2(0.5f, 1f);
            rootArrowRect.anchorMax = new Vector2(0.5f, 1f);
            rootArrowRect.anchoredPosition = new Vector2(-104f, -138f);
            rootArrowRect.sizeDelta = new Vector2(44f, 44f);

            // Faint dark disc behind the arrow for readability
            // against sky and factory alike; does not spin.
            var discGO = new GameObject("ArrowDisc");
            discGO.transform.SetParent(_arrowRoot.transform, false);
            var discRect = discGO.AddComponent<RectTransform>();
            discRect.anchorMin = Vector2.zero;
            discRect.anchorMax = Vector2.one;
            discRect.offsetMin = Vector2.zero;
            discRect.offsetMax = Vector2.zero;
            var disc = discGO.AddComponent<CircleGraphic>();
            disc.color = new Color(0.05f, 0.07f, 0.10f, 0.38f);
            disc.raycastTarget = false;

            var spinGO = new GameObject("ArrowSpin");
            spinGO.transform.SetParent(_arrowRoot.transform, false);
            _arrowSpin = spinGO.AddComponent<RectTransform>();
            _arrowSpin.anchorMin = Vector2.zero;
            _arrowSpin.anchorMax = Vector2.one;
            _arrowSpin.offsetMin = Vector2.zero;
            _arrowSpin.offsetMax = Vector2.zero;

            // Dark outline pass (slightly larger polygon) under
            // the gold fill; both procedural, no font glyph.
            var outlineGO = new GameObject("ArrowOutline");
            outlineGO.transform.SetParent(spinGO.transform, false);
            var outlineRect = outlineGO.AddComponent<RectTransform>();
            outlineRect.anchorMin = Vector2.zero;
            outlineRect.anchorMax = Vector2.one;
            outlineRect.offsetMin = new Vector2(-3f, -3f);
            outlineRect.offsetMax = new Vector2(3f, 3f);
            var outline = outlineGO.AddComponent<ArrowGraphic>();
            outline.color = new Color(0.16f, 0.11f, 0.02f, 0.95f);
            outline.raycastTarget = false;

            var fillGO = new GameObject("ArrowFill");
            fillGO.transform.SetParent(spinGO.transform, false);
            var fillRect = fillGO.AddComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            var fill = fillGO.AddComponent<ArrowGraphic>();
            fill.color = new Color(0.98f, 0.78f, 0.2f, 1f);
            fill.raycastTarget = false;

            _arrowRoot.SetActive(false);
        }

        private void LateUpdate()
        {
            if (_player == null || _arrowRoot == null) return;
            var mission = ServiceRegistry.Get<MissionService>()?.ActiveMission;
            if ((mission == null && OverrideTarget == null) ||
                Time.timeScale <= 0f) // paused: pause overlay owns screen
            {
                _arrowRoot.SetActive(false);
                _angleInit = false;
                return;
            }
            Vector3 target = OverrideTarget ?? (mission.targetKind switch
            {
                MissionTargetKind.CollectCans => _pile,
                MissionTargetKind.FeedSorter => _sorter,
                MissionTargetKind.ProcessCans => _sorter,
                MissionTargetKind.UnlockZone => _southGate,
                MissionTargetKind.UnlockEastYard => _eastGate,
                MissionTargetKind.UnlockWestYard => _westGate,
                MissionTargetKind.UnlockNorthYard => _northGate,
                _ => _kiosk, // sell / earn / buy / hire: the kiosk/shop
            });
            Vector3 to = target - _player.position;
            to.y = 0f;
            bool show = to.magnitude > 1.8f;
            _arrowRoot.SetActive(show);
            if (!show)
            {
                _angleInit = false;
                return;
            }
            Vector3 facing = _player.forward;
            facing.y = 0f;
            if (facing.sqrMagnitude < 0.001f) facing = Vector3.forward;
            facing.Normalize();
            // Relative bearing: 0 ahead, +90 target to the right,
            // 180 behind. Screen-space z rotation is counter-
            // clockwise positive, so negate: ahead = up (0),
            // right = -90 (points right), behind = 180 (down).
            float bearing = Vector3.SignedAngle(facing,
                to.normalized, Vector3.up);
            float wanted = -bearing;
            if (!_angleInit)
            {
                _shownAngle = wanted;
                _angleInit = true;
            }
            else
            {
                _shownAngle = Mathf.LerpAngle(_shownAngle, wanted,
                    1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            }
            _arrowSpin.localRotation =
                Quaternion.Euler(0f, 0f, _shownAngle);
            // Gentle pulse so the eye catches it without motion
            // sickness; scale only, position fixed.
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 3.2f) * 0.06f;
            _arrowSpin.localScale = new Vector3(pulse, pulse, 1f);
        }

        /// <summary>Procedural arrow polygon pointing up, drawn
        /// as a triangle fan from an interior point. No sprite
        /// or font glyph needed.</summary>
        private sealed class ArrowGraphic : Graphic
        {
            private static readonly Vector2[] Points =
            {
                new Vector2(0f, 0.50f),    // tip
                new Vector2(0.42f, -0.06f), // right wing
                new Vector2(0.16f, -0.06f), // right notch
                new Vector2(0.16f, -0.50f), // shaft bottom right
                new Vector2(-0.16f, -0.50f),
                new Vector2(-0.16f, -0.06f),
                new Vector2(-0.42f, -0.06f),
            };

            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                Rect rect = rectTransform.rect;
                Vector2 centre = rect.center;
                Vector2 scale = new Vector2(rect.width, rect.height);
                vh.AddVert(centre, color, Vector2.zero);
                foreach (var point in Points)
                    vh.AddVert(centre + point * scale, color,
                        Vector2.zero);
                for (int i = 0; i < Points.Length; i++)
                    vh.AddTriangle(0, i + 1,
                        (i + 1) % Points.Length + 1);
            }
        }
    }
}
