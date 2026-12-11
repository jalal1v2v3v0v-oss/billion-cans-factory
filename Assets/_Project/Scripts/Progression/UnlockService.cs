using System.Collections.Generic;

namespace BillionCansFactory.Progression
{
    /// <summary>
    /// Zone unlocks (guide sections 6 &amp; 13). Each zone has one clear
    /// requirement: money, processed cans, or a previous unlock. The
    /// requirement and the current progress are shown before purchase.
    /// </summary>
    public class UnlockService
    {
        public class ZoneRequirement
        {
            public string ZoneId;
            public string DisplayName;
            public long CostMoney;
            public long RequiredProcessed;
            public string RequiredZoneId; // empty = none
        }

        /// <summary>Zone unlock requirements, single source of truth
        /// (GameplayBootstrap gates + automated self-test).</summary>
        public static readonly ZoneRequirement[] Catalog =
        {
            new ZoneRequirement { ZoneId = "south_yard", DisplayName = "South Yard",
                CostMoney = 300, RequiredProcessed = 50, RequiredZoneId = string.Empty },
            new ZoneRequirement { ZoneId = "east_yard", DisplayName = "East Yard",
                CostMoney = 1000, RequiredProcessed = 300, RequiredZoneId = string.Empty },
            new ZoneRequirement { ZoneId = "west_yard", DisplayName = "West Yard",
                CostMoney = 2500, RequiredProcessed = 800, RequiredZoneId = "east_yard" },
            new ZoneRequirement { ZoneId = "north_yard", DisplayName = "North Yard",
                CostMoney = 6000, RequiredProcessed = 2000, RequiredZoneId = "west_yard" },
        };

        public static ZoneRequirement RequirementFor(string zoneId)
        {
            foreach (var req in Catalog)
                if (req.ZoneId == zoneId) return req;
            return null;
        }

        private readonly HashSet<string> _unlocked = new HashSet<string> { "start_area" };

        public bool IsUnlocked(string zoneId) => _unlocked.Contains(zoneId);

        public bool CanUnlock(ZoneRequirement requirement, long balance, long processed)
        {
            if (requirement == null || IsUnlocked(requirement.ZoneId)) return false;
            if (!string.IsNullOrEmpty(requirement.RequiredZoneId) && !IsUnlocked(requirement.RequiredZoneId))
                return false;
            if (balance < requirement.CostMoney) return false;
            if (processed < requirement.RequiredProcessed) return false;
            return true;
        }

        public bool TryUnlock(ZoneRequirement requirement, Economy.Wallet wallet, Cans.CanCounterService counter)
        {
            if (!CanUnlock(requirement, wallet.Balance, counter.Processed)) return false;
            if (requirement.CostMoney > 0 && !wallet.TrySpend(requirement.CostMoney)) return false;
            _unlocked.Add(requirement.ZoneId);
            return true;
        }

        public HashSet<string> SnapshotUnlocked() => new HashSet<string>(_unlocked);

        public void Restore(HashSet<string> unlocked)
        {
            _unlocked.Clear();
            _unlocked.Add("start_area");
            if (unlocked == null) return;
            foreach (string id in unlocked) _unlocked.Add(id);
        }
    }
}
