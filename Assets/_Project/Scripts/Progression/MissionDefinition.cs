using UnityEngine;

namespace BillionCansFactory.Progression
{
    public enum MissionTargetKind
    {
        CollectCans,
        ProcessCans,
        EarnMoney,
        BuyUpgrade,
        UnlockZone,
        FeedSorter, // cans fed into the sorter (Phase D)
        HireWorker, // workers hired (content batch)
        UnlockEastYard, // East Yard gate opened (content batch)
        UnlockWestYard, // West Yard gate opened (round 2)
        UnlockNorthYard // North Yard gate opened (Batch E)
    }

    /// <summary>
    /// One mission, authored as a ScriptableObject
    /// (Assets/_Project/ScriptableObjects/Missions/). The first mission is
    /// the tutorial chain from guide section 14: collect 5, sell, buy the
    /// first machine, process the first batch.
    /// </summary>
    [CreateAssetMenu(fileName = "MissionDefinition", menuName = "Billion Cans/Mission Definition")]
    public class MissionDefinition : ScriptableObject
    {
        public string missionId = "collect_5";
        public string displayName = "Collect 5 cans";
        public string description = "Pick up 5 cans from the pile.";
        public MissionTargetKind targetKind = MissionTargetKind.CollectCans;
        public long targetAmount = 5;
        public long rewardMoney = 10;
        public string nextMissionId = ""; // empty = end of chain
    }
}
