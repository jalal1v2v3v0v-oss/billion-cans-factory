using System;
using BillionCansFactory.Audio;
using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Economy;
using BillionCansFactory.Factory;
using BillionCansFactory.Progression;
using BillionCansFactory.UI;
using UnityEngine;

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
    /// Floating guide arrow (round 3): a small arrow held in front
    /// of the player at eye level, yaw-only, pointing horizontally
    /// at the current mission's target — pile, kiosk, sorter or
    /// gate — hiding when the player arrives. (User screenshot
    /// 2026-12-11: the old 1.2 m arrow at player+2.75 m sat over
    /// the head and filled the screen pointing at the sky.)
    /// Positions are fed by GameplayBootstrap; the mission comes
    /// from MissionService.
    /// </summary>
    public class MissionArrow : MonoBehaviour
    {
        private Transform _player;
        private Transform _arrow;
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
            BuildArrow();
        }

        private void BuildArrow()
        {
            _arrow = new GameObject("MissionArrow").transform;
            var gold = new Color(0.98f, 0.78f, 0.2f);
            // ~0.5 m long overall, constant world scale.
            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shaft.transform.SetParent(_arrow, false);
            shaft.transform.localPosition = new Vector3(0f, 0f, -0.11f);
            shaft.transform.localScale = new Vector3(0.07f, 0.07f, 0.28f);
            var head = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            head.transform.SetParent(_arrow, false);
            head.transform.localPosition = new Vector3(0f, 0f, 0.14f);
            head.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            head.transform.localScale = new Vector3(0.22f, 0.14f, 0.22f);
            foreach (var part in new[] { shaft, head })
            {
                var collider = part.GetComponent<Collider>();
                if (collider != null) Destroy(collider);
                var renderer = part.GetComponent<MeshRenderer>();
                if (renderer != null)
                {
                    renderer.material = DefaultMaterial.Emissive(gold, 0.8f);
                    renderer.shadowCastingMode =
                        UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
        }

        private void LateUpdate()
        {
            if (_player == null || _arrow == null) return;
            var mission = ServiceRegistry.Get<MissionService>()?.ActiveMission;
            if (mission == null && OverrideTarget == null)
            {
                _arrow.gameObject.SetActive(false);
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
            _arrow.gameObject.SetActive(show);
            if (!show) return;
            // Held 1.35 m in front of the player's facing at about
            // eye level, so it is always in view but never fills
            // the screen; yaw-only rotation toward the target, so
            // it can never pitch at the sky or ground.
            Vector3 facing = _player.forward;
            facing.y = 0f;
            if (facing.sqrMagnitude < 0.001f) facing = Vector3.forward;
            facing.Normalize();
            float bob = Mathf.Sin(Time.time * 2.6f) * 0.05f;
            // Player origin is at the feet, camera at +1.6 m.
            _arrow.position = _player.position + facing * 1.35f
                + new Vector3(0f, 1.8f + bob, 0f);
            var wanted = Quaternion.LookRotation(to.normalized);
            _arrow.rotation = Quaternion.Slerp(_arrow.rotation, wanted,
                1f - Mathf.Exp(-8f * Time.deltaTime));
        }
    }
}
