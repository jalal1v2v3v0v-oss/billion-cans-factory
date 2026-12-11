using System.Collections.Generic;
using BillionCansFactory.Core;
using BillionCansFactory.Factory;
using BillionCansFactory.Machines;
using BillionCansFactory.Player;
using BillionCansFactory.Workers;
using UnityEngine;

namespace BillionCansFactory.Economy
{
    /// <summary>
    /// Phase D: turns upgrade LEVELS (UpgradeService) into real effects.
    /// The service only stores levels and charges coins; this applier
    /// owns the catalog and applies every effect — after a purchase and
    /// after a save load (levels are restored first, then ApplyAll runs).
    ///
    /// Catalog (created in code, like MissionTracker's chain):
    ///   bag_capacity      +5 bag slots / level    (base 50)
    ///   move_speed        +0.5 m/s walk & run    (base 80)
    ///   processing_speed  +10% machine speed     (base 100)
    ///   machine_capacity  +2 buffer slots / port (base 120)
    ///   conveyor_speed    +15% belt speed        (base 90)
    ///   sell_price        +10% sell price        (base 150)
    ///   hire_worker       +1 worker, max 3       (base 250, content batch)
    ///   worker_speed      +15% worker speed      (base 120, content batch)
    /// Cost growth x1.6 per level on every line.
    /// </summary>
    public class UpgradeApplier : MonoBehaviour
    {
        private const int BaseBagCapacity = 10;
        private const float BaseWalkSpeed = 4.5f;
        private const float BaseRunSpeed = 7f;

        private UpgradeService _upgrades;
        private PlayerInventory _inventory;
        private PlayerController _controller;
        private CartView _cartView;
        private int _bagLevel;
        private int _cartLevel;
        private WorkerManager _workers;
        private readonly List<UpgradeDefinition> _catalog = new List<UpgradeDefinition>();
        private readonly List<MachineBase> _machines = new List<MachineBase>();

        public IReadOnlyList<UpgradeDefinition> Catalog => _catalog;

        private void Awake()
        {
            _upgrades = ServiceRegistry.Get<UpgradeService>();
            BuildCatalog();
            // Batch F: factory-level perks (bag/worker/machine) are
            // folded into Apply below; re-apply whenever the level
            // changes so a level-up takes effect immediately.
            FactoryLevel.OnChanged += ApplyAll;
        }

        private void OnDestroy() => FactoryLevel.OnChanged -= ApplyAll;

        public void BindPlayer(PlayerInventory inventory, PlayerController controller)
        {
            _inventory = inventory;
            _controller = controller;
        }

        public void BindCart(CartView cartView)
        {
            _cartView = cartView;
            ApplyAll();
        }

        /// <summary>Bag + cart share one capacity (round 3);
        /// Batch F factory bag perks add +1 slot each.</summary>
        private void ApplyCapacity()
        {
            _inventory?.SetCapacity(BaseBagCapacity + _bagLevel * 5
                + _cartLevel * 15 + FactoryLevel.BagBonus);
            _cartView?.SetOwned(_cartLevel > 0);
        }

        /// <summary>Workers are built after the applier; binding also
        /// applies the current levels so a restored save shows its crew.</summary>
        public void BindWorkers(WorkerManager workers)
        {
            _workers = workers;
            ApplyAll();
        }

        public void RegisterMachines(IEnumerable<MachineBase> machines)
        {
            _machines.Clear();
            if (machines != null) _machines.AddRange(machines);
        }

        /// <summary>Apply every owned level. Call after a purchase and after a save load.</summary>
        public void ApplyAll()
        {
            if (_upgrades == null) return;
            foreach (var def in _catalog) Apply(def, _upgrades.GetLevel(def));
        }

        private void Apply(UpgradeDefinition def, int level)
        {
            if (def == null) return;
            switch (def.kind)
            {
                case UpgradeKind.BagCapacity:
                    _bagLevel = level;
                    ApplyCapacity();
                    break;
                case UpgradeKind.Cart:
                    _cartLevel = level;
                    ApplyCapacity();
                    break;
                case UpgradeKind.MoveSpeed:
                    _controller?.SetMoveSpeed(
                        BaseWalkSpeed + level * def.effectPerLevel,
                        BaseRunSpeed + level * def.effectPerLevel);
                    break;
                case UpgradeKind.ProcessingSpeed:
                    // Batch F machine perk stacks multiplicatively
                    // (per-machine level + operator stack on top).
                    MachineBase.GlobalSpeedMultiplier =
                        (1f + level * def.effectPerLevel)
                        * FactoryLevel.MachineSpeedMultiplier;
                    break;
                case UpgradeKind.MachineCapacity:
                    int extra = (int)(level * def.effectPerLevel);
                    foreach (var machine in _machines) machine.ApplyBufferCapacity(extra);
                    break;
                case UpgradeKind.ConveyorSpeed:
                    ConveyorMachine.BeltSpeedMultiplier = 1f + level * def.effectPerLevel;
                    break;
                case UpgradeKind.SellPrice:
                    EconomyService.SellPriceMultiplier = 1f + level * def.effectPerLevel;
                    break;
                case UpgradeKind.WorkerCount:
                    _workers?.SetWorkerCount(level);
                    break;
                case UpgradeKind.WorkerSpeed:
                    // Batch F worker perk stacks multiplicatively.
                    _workers?.SetSpeedMultiplier(
                        (1f + level * def.effectPerLevel)
                        * FactoryLevel.WorkerSpeedMultiplier);
                    break;
                case UpgradeKind.WorkerCarry:
                    _workers?.SetCarryCapacity(
                        Workers.WorkerAgent.BaseCarryCapacity +
                        (int)(level * def.effectPerLevel));
                    break;
            }
        }

        private void BuildCatalog() => _catalog.AddRange(CreateCatalog());

        /// <summary>Upgrade catalog, single source of truth
        /// (shop/applier + automated self-test).</summary>
        public static List<UpgradeDefinition> CreateCatalog()
        {
            var catalog = new List<UpgradeDefinition>();
            catalog.Add(CreateDefinition("bag_capacity", "Bigger Bag", UpgradeKind.BagCapacity, 5, 50, 5f));
            catalog.Add(CreateDefinition("move_speed", "Faster Legs", UpgradeKind.MoveSpeed, 5, 80, 0.5f));
            catalog.Add(CreateDefinition("processing_speed", "Faster Machines", UpgradeKind.ProcessingSpeed, 5, 100, 0.1f));
            catalog.Add(CreateDefinition("machine_capacity", "Bigger Buffers", UpgradeKind.MachineCapacity, 5, 120, 2f));
            catalog.Add(CreateDefinition("conveyor_speed", "Faster Belts", UpgradeKind.ConveyorSpeed, 5, 90, 0.15f));
            catalog.Add(CreateDefinition("sell_price", "Better Prices", UpgradeKind.SellPrice, 5, 150, 0.1f));
            catalog.Add(CreateDefinition("hire_worker", "Hire Worker", UpgradeKind.WorkerCount, 5, 250, 1f));
            catalog.Add(CreateDefinition("worker_speed", "Worker Speed", UpgradeKind.WorkerSpeed, 5, 120, 0.15f));
            catalog.Add(CreateDefinition("worker_carry", "Worker Bags", UpgradeKind.WorkerCarry, 5, 150, 2f));
            // Batch F balance: cart 400 -> 300 base. +15 capacity
            // equals three bag levels (50+80+128=258); at 400 it was
            // never the right buy until the bag was maxed.
            catalog.Add(CreateDefinition("cart", "Push Cart", UpgradeKind.Cart, 3, 300, 15f));
            return catalog;
        }

        private static UpgradeDefinition CreateDefinition(string id, string name, UpgradeKind kind,
            int maxLevel, long baseCost, float effectPerLevel)
        {
            var def = ScriptableObject.CreateInstance<UpgradeDefinition>();
            def.upgradeId = id;
            def.displayName = name;
            def.kind = kind;
            def.maxLevel = maxLevel;
            def.baseCost = baseCost;
            def.costGrowth = 1.6f;
            def.effectPerLevel = effectPerLevel;
            return def;
        }
    }
}
