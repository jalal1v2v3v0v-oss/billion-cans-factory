using System.Collections.Generic;

namespace BillionCansFactory.Economy
{
    /// <summary>
    /// Owns upgrade levels and purchases (guide section 13).
    /// Purchase is atomic: check funds -> spend once -> apply level.
    /// A failed purchase never charges and never applies.
    /// </summary>
    public class UpgradeService
    {
        private readonly Wallet _wallet;
        private readonly Dictionary<string, int> _levels = new Dictionary<string, int>();

        public UpgradeService(Wallet wallet) => _wallet = wallet;

        public int GetLevel(UpgradeDefinition definition) =>
            definition == null ? 0 : GetLevelById(definition.upgradeId);

        /// <summary>Level by id, for systems that track an upgrade
        /// without holding its definition (MissionTracker's hire goal).</summary>
        public int GetLevelById(string upgradeId) =>
            upgradeId != null && _levels.TryGetValue(upgradeId, out int level) ? level : 0;

        public bool IsMaxed(UpgradeDefinition definition) =>
            definition != null && GetLevel(definition) >= definition.maxLevel;

        public long NextCost(UpgradeDefinition definition) =>
            definition == null ? 0 : definition.CostForLevel(GetLevel(definition));

        public bool TryBuy(UpgradeDefinition definition)
        {
            if (definition == null || IsMaxed(definition)) return false;
            long cost = NextCost(definition);
            if (!_wallet.TrySpend(cost)) return false; // insufficient funds: no charge, no level
            _levels[definition.upgradeId] = GetLevel(definition) + 1;
            return true;
        }

        public float TotalEffect(UpgradeDefinition definition) =>
            definition == null ? 0f : GetLevel(definition) * definition.effectPerLevel;

        public Dictionary<string, int> SnapshotLevels() => new Dictionary<string, int>(_levels);

        public void RestoreLevels(Dictionary<string, int> levels)
        {
            _levels.Clear();
            if (levels == null) return;
            foreach (var pair in levels)
                if (pair.Value > 0) _levels[pair.Key] = pair.Value;
        }
    }
}
