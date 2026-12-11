using UnityEngine;

namespace BillionCansFactory.Economy
{
    public enum UpgradeKind
    {
        BagCapacity,
        MoveSpeed,
        ProcessingSpeed,
        MachineCapacity,
        ConveyorSpeed,
        SellPrice,
        StorageCapacity,
        WorkerCount,
        WorkerSpeed,
        WorkerCarry,
        Cart
    }

    /// <summary>
    /// One upgrade line, authored as a ScriptableObject
    /// (Assets/_Project/ScriptableObjects/Upgrades/). Cost grows per level.
    /// </summary>
    [CreateAssetMenu(fileName = "UpgradeDefinition", menuName = "Billion Cans/Upgrade Definition")]
    public class UpgradeDefinition : ScriptableObject
    {
        public string upgradeId = "bag_capacity";
        public string displayName = "Bag Capacity";
        public UpgradeKind kind = UpgradeKind.BagCapacity;
        public int maxLevel = 5;
        public long baseCost = 50;
        public float costGrowth = 1.6f;
        [Tooltip("Effect applied per level, e.g. +5 bag slots or +10% speed.")]
        public float effectPerLevel = 5f;

        public long CostForLevel(int level) =>
            (long)(baseCost * System.Math.Pow(costGrowth, level));
    }
}
