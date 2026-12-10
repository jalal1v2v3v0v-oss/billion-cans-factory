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
            StartChainAtFirstIncomplete();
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
        }

        private void BuildChain()
        {
            _chain.Add(CreateMission("collect_5", "Collect 5 cans", "Pick up 5 cans from the pile.",
                MissionTargetKind.CollectCans, 5, 10, "sell_5"));
            _chain.Add(CreateMission("sell_5", "Sell 5 cans", "Sell 5 cans at the sell point.",
                MissionTargetKind.ProcessCans, 5, 15, "earn_20"));
            _chain.Add(CreateMission("earn_20", "Earn 20 coins", "Earn 20 coins in total.",
                MissionTargetKind.EarnMoney, 20, 25, "feed_10"));
            _chain.Add(CreateMission("feed_10", "Feed the sorter", "Feed 10 cans into the sorter.",
                MissionTargetKind.FeedSorter, 10, 40, "buy_upgrade"));
            _chain.Add(CreateMission("buy_upgrade", "Buy an upgrade", "Buy your first upgrade in the shop.",
                MissionTargetKind.BuyUpgrade, 1, 50, "unlock_zone"));
            _chain.Add(CreateMission("unlock_zone", "Open the South Yard", "Unlock the South Yard gate.",
                MissionTargetKind.UnlockZone, 1, 75, "earn_200"));
            _chain.Add(CreateMission("earn_200", "Earn 200 coins", "Earn 200 coins in total.",
                MissionTargetKind.EarnMoney, 200, 100, ""));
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
                _missions.SetActiveMission(_chain[_chainIndex]);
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
            FeedActiveMission();
        }

        private void OnZoneUnlocked(string zoneId)
        {
            _zonesUnlocked++;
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
                _ => 0,
            };
            if (amount <= 0) return;
            bool completed = _missions.AddProgress(mission, amount);
            if (!completed) return;

            if (_wallet != null && mission.rewardMoney > 0)
                _wallet.Add(mission.rewardMoney);
            GameEvents.RaiseToast(Strings.MissionComplete(
                Strings.MissionName(mission.missionId), mission.rewardMoney));
            _chainIndex++;
            if (_chainIndex < _chain.Count)
                _missions.SetActiveMission(_chain[_chainIndex]);
        }
    }
}
