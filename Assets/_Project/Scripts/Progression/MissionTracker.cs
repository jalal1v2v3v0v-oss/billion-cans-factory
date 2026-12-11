using System.Collections.Generic;
using BillionCansFactory.Audio;
using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Economy;
using BillionCansFactory.UI;
using UnityEngine;

namespace BillionCansFactory.Progression
{
    /// <summary>
    /// Feeds the mission chain (guide section 14) from live game events.
    /// Chain, created in code so the game runs with no authored
    /// ScriptableObjects yet (Phase D authors the full chain):
    ///   1. collect_5    — collect 5 cans (reward 10)
    ///   2. sell_5       — sell 5 cans (reward 15)
    ///   3. earn_20      — earn 20 coins in total (reward 25)
    ///   4. feed_10      — feed 10 cans into the sorter (reward 40)
    ///   5. buy_upgrade  — buy your first upgrade (reward 50)
    ///   6. unlock_zone  — unlock the South Yard (reward 75)
    ///   7. earn_200     — earn 200 coins in total (reward 100)
    ///   8. process_100  — process 100 cans (reward 150, content batch)
    ///   9. earn_1000    — earn 1000 coins in total (reward 200)
    ///  10. hire_worker  — hire your first worker (reward 150)
    ///  11. unlock_east  — unlock the East Yard (reward 300)
    /// On completion the reward is paid once and the next mission starts.
    /// Progress is "ever" counters (total collected / processed / earned /
    /// fed / bought / unlocked), so selling cans never takes progress away.
    /// Restoring a save re-seeds the "ever" baselines from the live counters.
    ///
    /// Victory (Phase D): when Processed reaches TotalGenerated
    /// (1,000,000,000), a one-time toast fires and GameState.Victory is raised.
    /// </summary>
    public class MissionTracker : MonoBehaviour
    {
        private MissionService _missions;
        private CanCounterService _counter;
        private Wallet _wallet;

        private readonly List<MissionDefinition> _chain = new List<MissionDefinition>();
        private int _chainIndex;
        private long _lastCollected;
        private long _lastProcessed;
        private long _everCollected;
        private long _everProcessed;
        private long _everEarned;
        private long _everFed;
        private long _upgradesBought;
        private long _zonesUnlocked;
        private long _workersHired;
        private long _eastUnlocked;
        private long _westUnlocked;
        private long _northUnlocked;
        private long _lastBalance;
        private bool _victoryRaised;

        private void Awake()
        {
            _missions = ServiceRegistry.Get<MissionService>();
            _counter = ServiceRegistry.Get<CanCounterService>();
            _wallet = ServiceRegistry.Get<Wallet>();
            BuildChain();
        }

        private void Start()
        {
            if (_counter != null)
            {
                _lastCollected = _counter.Collected;
                _lastProcessed = _counter.Processed;
                _counter.OnCountersChanged += OnCountersChanged;
            }
            if (_wallet != null)
            {
                _lastBalance = _wallet.Balance;
                _wallet.OnBalanceChanged += OnBalanceChanged;
            }
            GameEvents.OnCansFed += OnCansFed;
            GameEvents.OnUpgradePurchased += OnUpgradePurchased;
            GameEvents.OnZoneUnlocked += OnZoneUnlocked;
            SeedAbsoluteCounters();
            StartChainAtFirstIncomplete();
            FeedActiveMission();
        }

        private void OnDestroy()
        {
            if (_counter != null) _counter.OnCountersChanged -= OnCountersChanged;
            if (_wallet != null) _wallet.OnBalanceChanged -= OnBalanceChanged;
            GameEvents.OnCansFed -= OnCansFed;
            GameEvents.OnUpgradePurchased -= OnUpgradePurchased;
            GameEvents.OnZoneUnlocked -= OnZoneUnlocked;
        }

        /// <summary>Restore mission progress after a save load.</summary>
        public void RestoreFromSave(Dictionary<string, long> progress, HashSet<string> completed,
            string activeMissionId)
        {
            if (_missions == null) return;
            _missions.Restore(progress, completed);
            _everCollected = 0;
            _everProcessed = 0;
            _everEarned = 0;
            _everFed = 0;
            _upgradesBought = 0;
            _zonesUnlocked = 0;
            SeedAbsoluteCounters();
            if (_counter != null)
            {
                _lastCollected = _counter.Collected;
                _lastProcessed = _counter.Processed;
            }
            if (_wallet != null) _lastBalance = _wallet.Balance;
            _chainIndex = 0;
            for (int i = 0; i < _chain.Count; i++)
            {
                if (_chain[i].missionId == activeMissionId) { _chainIndex = i; break; }
                if (!_missions.IsCompleted(_chain[i].missionId)) { _chainIndex = i; break; }
                _chainIndex = i + 1;
            }
            if (_chainIndex < _chain.Count)
                _missions.SetActiveMission(_chain[_chainIndex]);
            FeedActiveMission();
        }

        /// <summary>Hire/East goals are absolute state, not session
        /// events: seed them from the live services so a worker hired
        /// (or a yard opened) before its mission became active — or in
        /// a previous session — still counts. The older "ever"
        /// counters keep their session+stored-progress behaviour.</summary>
        private void SeedAbsoluteCounters()
        {
            _workersHired = ServiceRegistry.Get<UpgradeService>()
                ?.GetLevelById("hire_worker") ?? 0;
            _eastUnlocked = (ServiceRegistry.Get<UnlockService>()
                ?.IsUnlocked("east_yard") ?? false) ? 1 : 0;
            _westUnlocked = (ServiceRegistry.Get<UnlockService>()
                ?.IsUnlocked("west_yard") ?? false) ? 1 : 0;
            _northUnlocked = (ServiceRegistry.Get<UnlockService>()
                ?.IsUnlocked("north_yard") ?? false) ? 1 : 0;
        }

        private void BuildChain() => _chain.AddRange(CreateChain());

        /// <summary>Mission chain, single source of truth
        /// (tracker + automated self-test).</summary>
        public static List<MissionDefinition> CreateChain()
        {
            var chain = new List<MissionDefinition>();
            chain.Add(CreateMission("collect_5", "Collect 5 cans", "Pick up 5 cans from the pile.",
                MissionTargetKind.CollectCans, 5, 10, "sell_5"));
            chain.Add(CreateMission("sell_5", "Sell 5 cans", "Sell 5 cans at the sell point.",
                MissionTargetKind.ProcessCans, 5, 15, "earn_20"));
            chain.Add(CreateMission("earn_20", "Earn 20 coins", "Earn 20 coins in total.",
                MissionTargetKind.EarnMoney, 20, 25, "feed_10"));
            chain.Add(CreateMission("feed_10", "Feed the sorter", "Feed 10 cans into the sorter.",
                MissionTargetKind.FeedSorter, 10, 40, "buy_upgrade"));
            chain.Add(CreateMission("buy_upgrade", "Buy an upgrade", "Buy your first upgrade in the shop.",
                MissionTargetKind.BuyUpgrade, 1, 50, "unlock_zone"));
            chain.Add(CreateMission("unlock_zone", "Open the South Yard", "Unlock the South Yard gate.",
                MissionTargetKind.UnlockZone, 1, 75, "earn_200"));
            chain.Add(CreateMission("earn_200", "Earn 200 coins", "Earn 200 coins in total.",
                MissionTargetKind.EarnMoney, 200, 100, "process_100"));
            chain.Add(CreateMission("process_100", "Process 100 cans", "Process 100 cans through the line.",
                MissionTargetKind.ProcessCans, 100, 150, "earn_1000"));
            chain.Add(CreateMission("earn_1000", "Earn 1000 coins", "Earn 1000 coins in total.",
                MissionTargetKind.EarnMoney, 1000, 200, "hire_worker"));
            chain.Add(CreateMission("hire_worker", "Hire a worker", "Hire a worker in the shop.",
                MissionTargetKind.HireWorker, 1, 150, "unlock_east"));
            chain.Add(CreateMission("unlock_east", "Open the East Yard", "Unlock the East Yard gate.",
                MissionTargetKind.UnlockEastYard, 1, 300, "process_500"));
            chain.Add(CreateMission("process_500", "Process 500 cans", "Process 500 cans through the line.",
                MissionTargetKind.ProcessCans, 500, 400, "earn_5000"));
            chain.Add(CreateMission("earn_5000", "Earn 5000 coins", "Earn 5000 coins in total.",
                MissionTargetKind.EarnMoney, 5000, 500, "unlock_west"));
            chain.Add(CreateMission("unlock_west", "Open the West Yard", "Unlock the West Yard gate.",
                MissionTargetKind.UnlockWestYard, 1, 600, "unlock_north"));
            chain.Add(CreateMission("unlock_north", "Open the North Yard", "Unlock the North Yard gate.",
                MissionTargetKind.UnlockNorthYard, 1, 1000, ""));
            return chain;
        }

        private static MissionDefinition CreateMission(string id, string name, string desc,
            MissionTargetKind kind, long target, long reward, string next)
        {
            var m = ScriptableObject.CreateInstance<MissionDefinition>();
            m.missionId = id;
            m.displayName = name;
            m.description = desc;
            m.targetKind = kind;
            m.targetAmount = target;
            m.rewardMoney = reward;
            m.nextMissionId = next;
            return m;
        }

        private void StartChainAtFirstIncomplete()
        {
            if (_missions == null) return;
            _chainIndex = 0;
            while (_chainIndex < _chain.Count && _missions.IsCompleted(_chain[_chainIndex].missionId))
                _chainIndex++;
            if (_chainIndex < _chain.Count)
            {
                _missions.SetActiveMission(_chain[_chainIndex]);
                // Absolute goals (worker hired / East opened earlier)
                // complete at once instead of waiting for a new event.
                FeedActiveMission();
            }
        }

        private void OnCountersChanged()
        {
            if (_counter == null) return;
            long collectedDelta = _counter.Collected - _lastCollected;
            if (collectedDelta > 0) _everCollected += collectedDelta;
            long processedDelta = _counter.Processed - _lastProcessed;
            if (processedDelta > 0) _everProcessed += processedDelta;
            _lastCollected = _counter.Collected;
            _lastProcessed = _counter.Processed;
            CheckVictory();
            FeedActiveMission();
        }

        private void CheckVictory()
        {
            if (_victoryRaised || _counter == null || _counter.TotalGenerated <= 0) return;
            if (_counter.Processed < _counter.TotalGenerated) return;
            _victoryRaised = true;
            GameEvents.RaiseToast("You did it — 1,000,000,000 cans processed!");
            AudioManager.PlayVictory();
            GameEvents.RaiseGameStateChanged(GameState.Victory);
        }

        private void OnCansFed(long count)
        {
            if (count <= 0) return;
            _everFed += count;
            FeedActiveMission();
        }

        private void OnUpgradePurchased(string upgradeId)
        {
            _upgradesBought++;
            if (upgradeId == "hire_worker") _workersHired++;
            FeedActiveMission();
        }

        private void OnZoneUnlocked(string zoneId)
        {
            _zonesUnlocked++;
            if (zoneId == "east_yard") _eastUnlocked = 1;
            if (zoneId == "west_yard") _westUnlocked = 1;
            if (zoneId == "north_yard") _northUnlocked = 1;
            FeedActiveMission();
        }

        private void OnBalanceChanged(long balance)
        {
            if (balance > _lastBalance)
                _everEarned += balance - _lastBalance;
            _lastBalance = balance;
            FeedActiveMission();
        }

        private void FeedActiveMission()
        {
            var mission = _missions?.ActiveMission;
            if (mission == null) return;
            long amount = mission.targetKind switch
            {
                MissionTargetKind.CollectCans => _everCollected - _missions.GetProgress(mission.missionId),
                MissionTargetKind.ProcessCans => _everProcessed - _missions.GetProgress(mission.missionId),
                MissionTargetKind.EarnMoney => _everEarned - _missions.GetProgress(mission.missionId),
                MissionTargetKind.FeedSorter => _everFed - _missions.GetProgress(mission.missionId),
                MissionTargetKind.BuyUpgrade => _upgradesBought - _missions.GetProgress(mission.missionId),
                MissionTargetKind.UnlockZone => _zonesUnlocked - _missions.GetProgress(mission.missionId),
                MissionTargetKind.HireWorker => _workersHired - _missions.GetProgress(mission.missionId),
                MissionTargetKind.UnlockEastYard => _eastUnlocked - _missions.GetProgress(mission.missionId),
                MissionTargetKind.UnlockWestYard => _westUnlocked - _missions.GetProgress(mission.missionId),
                MissionTargetKind.UnlockNorthYard => _northUnlocked - _missions.GetProgress(mission.missionId),
                _ => 0,
            };
            if (amount <= 0) return;
            bool completed = _missions.AddProgress(mission, amount);
            if (!completed) return;

            if (_wallet != null && mission.rewardMoney > 0)
                _wallet.Add(mission.rewardMoney);
            // Batch F: mission bonus XP (a fifth of the coin reward).
            World.BatchFExtras.AddBonusXp(
                System.Math.Max(5, mission.rewardMoney / 5));
            GameEvents.RaiseToast(Strings.MissionComplete(
                Strings.MissionName(mission.missionId), mission.rewardMoney));
            _chainIndex++;
            if (_chainIndex < _chain.Count)
            {
                _missions.SetActiveMission(_chain[_chainIndex]);
                // Absolute goals (worker hired / East opened earlier)
                // complete at once instead of waiting for a new event.
                FeedActiveMission();
            }
        }
    }
}
