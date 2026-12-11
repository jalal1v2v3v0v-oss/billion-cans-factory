using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Economy;
using BillionCansFactory.Factory;
using BillionCansFactory.Machines;
using BillionCansFactory.Progression;
using BillionCansFactory.Save;
using BillionCansFactory.UI;
using BillionCansFactory.Workers;
using BillionCansFactory.World;
using UnityEditor;
using UnityEngine;

namespace BillionCansFactory.Editor
{
    /// <summary>
    /// Automated self-test suite (user-approved 2026-12-11). Runs the
    /// game's pure logic inside Unity batchmode — no play mode, no
    /// rendering, no touch — so logic regressions are caught on this
    /// computer before a build reaches the phone.
    ///
    /// Run:
    ///   Unity -batchmode -nographics -quit -projectPath . \
    ///     -executeMethod BillionCansFactory.Editor.SelfTest.Run \
    ///     -logFile selftest.log
    /// Prints one "[SELFTEST] PASS/FAIL area.check" line per check
    /// plus a summary, and exits non-zero if anything failed.
    ///
    /// Safety: in-memory objects and a temp directory only. The
    /// player's real save and PlayerPrefs are never touched; every
    /// static touched here is saved and restored.
    /// </summary>
    public static class SelfTest
    {
        private static int _passed;
        private static int _failed;
        private static readonly List<string> _failures = new List<string>();

        public static void Run()
        {
            _passed = 0;
            _failed = 0;
            _failures.Clear();

            // Save every static the tests touch.
            float sellMult = EconomyService.SellPriceMultiplier;
            long totalEarned = GameStats.TotalEarned;
            long totalCollected = GameStats.TotalCollected;
            double playtime = GameStats.PlaytimeSeconds;
            int prestige = GameStats.PrestigeLevel;
            long prestigeBaseline = GameStats.ProcessedAtLastPrestige;
            int operators = GameStats.OperatorCount;
            var onCollected = GameStats.OnCollected;
            var onProcessed = GameStats.OnProcessed;
            var onEarned = GameStats.OnEarned;
            var onSold = GameStats.OnSold;
            var onSoldBatch = GameStats.OnSoldBatch;
            int language = GameSettings.Language;
            int factoryLevel = FactoryLevel.Level;
            long factoryXp = FactoryLevel.Xp;
            var factoryChanged = FactoryLevel.OnChanged;
            var factoryLevelUp = FactoryLevel.OnLevelUp;
            FieldInfo goldenField = typeof(GameStats).GetField(
                "_goldenUntil", BindingFlags.NonPublic | BindingFlags.Static);
            float goldenUntil = (float)goldenField.GetValue(null);

            try
            {
                GameStats.OnCollected = null;
                GameStats.OnProcessed = null;
                GameStats.OnEarned = null;
                GameStats.OnSold = null;
                GameStats.OnSoldBatch = null;
                FactoryLevel.OnChanged = null;
                FactoryLevel.OnLevelUp = null;

                Area("economy", TestEconomy);
                Area("inventory", TestInventory);
                Area("save", TestSave);
                Area("upgrades-zones-machines", TestUpgradesZonesMachines);
                Area("factory-level", TestFactoryLevel);
                Area("orders-contracts-missions", TestOrdersContractsMissions);
                Area("arabic-strings", TestArabicStrings);
                Area("definitions-mixes", TestDefinitionsMixes);
            }
            finally
            {
                EconomyService.SellPriceMultiplier = sellMult;
                GameStats.TotalEarned = totalEarned;
                GameStats.TotalCollected = totalCollected;
                GameStats.PlaytimeSeconds = playtime;
                GameStats.PrestigeLevel = prestige;
                GameStats.ProcessedAtLastPrestige = prestigeBaseline;
                GameStats.OperatorCount = operators;
                GameStats.OnCollected = onCollected;
                GameStats.OnProcessed = onProcessed;
                GameStats.OnEarned = onEarned;
                GameStats.OnSold = onSold;
                GameStats.OnSoldBatch = onSoldBatch;
                GameSettings.Language = language;
                FactoryLevel.OnChanged = null;
                FactoryLevel.OnLevelUp = null;
                FactoryLevel.Restore(factoryLevel, factoryXp, 0);
                FactoryLevel.OnChanged = factoryChanged;
                FactoryLevel.OnLevelUp = factoryLevelUp;
                goldenField.SetValue(null, goldenUntil);
            }

            Debug.Log($"[SELFTEST] SUMMARY passed={_passed} failed={_failed}");
            foreach (string failure in _failures)
                Debug.LogError("[SELFTEST] FAILED " + failure);
            EditorApplication.Exit(_failed == 0 ? 0 : 1);
        }

        private static void Area(string name, Action test)
        {
            try { test(); }
            catch (Exception e)
            {
                Check(name, "area-completed-without-exception", false,
                    e.GetType().Name + ": " + e.Message);
            }
        }

        private static void Check(string area, string name, bool ok,
            string detail = "")
        {
            if (ok)
            {
                _passed++;
                Debug.Log($"[SELFTEST] PASS {area}.{name}");
            }
            else
            {
                _failed++;
                _failures.Add($"{area}.{name} {detail}");
                Debug.LogError($"[SELFTEST] FAIL {area}.{name} {detail}");
            }
        }

        private static void Eq(string area, string name, long expected,
            long actual) =>
            Check(area, name, expected == actual,
                $"expected={expected} actual={actual}");

        private static void Near(string area, string name, double expected,
            double actual, double tolerance = 0.001) =>
            Check(area, name, Math.Abs(expected - actual) <= tolerance,
                $"expected={expected} actual={actual}");

        private static void ResetEconomyStatics()
        {
            EconomyService.SellPriceMultiplier = 1f;
            GameStats.PrestigeLevel = 0;
            FactoryLevel.Reset();
            FieldInfo golden = typeof(GameStats).GetField("_goldenUntil",
                BindingFlags.NonPublic | BindingFlags.Static);
            golden.SetValue(null, -1f);
        }

        // ---------------- Economy ----------------

        private static void TestEconomy()
        {
            const string A = "economy";
            ResetEconomyStatics();
            var wallet = new Wallet(0);
            var counter = new CanCounterService(1000);
            var eco = new EconomyService(wallet, counter);

            Eq(A, "aluminum-dirty", 2,
                eco.GetUnitPrice(CanMaterial.Aluminum, CanState.Dirty, 1f));
            Eq(A, "aluminum-packed", 3,
                eco.GetUnitPrice(CanMaterial.Aluminum, CanState.Packed, 1f));
            Eq(A, "aluminum-premium", 4,
                eco.GetUnitPrice(CanMaterial.Aluminum, CanState.Premium, 1f));
            Eq(A, "coloured-packed", 3,
                eco.GetUnitPrice(CanMaterial.Coloured, CanState.Packed, 1f));
            Eq(A, "glass-dirty", 1,
                eco.GetUnitPrice(CanMaterial.Glass, CanState.Dirty, 1f));
            Eq(A, "plastic-packed", 2,
                eco.GetUnitPrice(CanMaterial.Plastic, CanState.Packed, 1f));
            Eq(A, "mixed-dirty-min-1", 1,
                eco.GetUnitPrice(CanMaterial.Mixed, CanState.Dirty, 0.5f));
            Eq(A, "damaged-zero-quality-min-1", 1,
                eco.GetUnitPrice(CanMaterial.Damaged, CanState.Dirty, 0f));
            Eq(A, "rejected-worthless", 0,
                eco.GetUnitPrice(CanMaterial.Aluminum, CanState.Rejected, 1f));

            // Premium always beats Packed for the same batch.
            bool premiumWins = true;
            foreach (CanMaterial material in Enum.GetValues(typeof(CanMaterial)))
            foreach (float quality in new[] { 0.3f, 0.5f, 0.8f, 1f })
            {
                long packed = eco.GetUnitPrice(material, CanState.Packed, quality);
                long premium = eco.GetUnitPrice(material, CanState.Premium, quality);
                if (premium <= packed) premiumWins = false;
            }
            Check(A, "premium-always-beats-packed", premiumWins);

            // Batch F rounding: +50% must lift a 1-coin can to 2
            // (flooring kept it at 1).
            EconomyService.SellPriceMultiplier = 1.5f;
            Eq(A, "rounding-bonus-bites", 2,
                eco.GetUnitPrice(CanMaterial.Glass, CanState.Dirty, 1f));
            EconomyService.SellPriceMultiplier = 1f;

            // Prestige +10%/level and factory sell perk stack
            // multiplicatively: packed aluminum 3 x 1.2 x 1.06 = 3.816 -> 4.
            GameStats.PrestigeLevel = 2;
            FactoryLevel.Restore(10, 0, 0); // 3 sell perks = +6%
            Near(A, "prestige-multiplier", 1.2, GameStats.PrestigeMultiplier);
            Near(A, "factory-sell-multiplier", 1.06,
                FactoryLevel.SellMultiplier);
            Eq(A, "prestige-and-perk-stack", 4,
                eco.GetUnitPrice(CanMaterial.Aluminum, CanState.Packed, 1f));
            ResetEconomyStatics();

            // Golden can doubles earnings while active.
            GameStats.ActivateGolden(30f);
            Check(A, "golden-active", GameStats.GoldenActive);
            Near(A, "golden-doubles", 2.0, GameStats.EarningsMultiplier);
            ResetEconomyStatics();
            Check(A, "golden-cleared", !GameStats.GoldenActive);

            // Truck: +25% on full pallets of 50 (formula constants).
            Near(A, "truck-bonus-fraction", 0.25,
                TruckSystem.TruckBonusFraction);
            Eq(A, "pallet-size", 50, TruckSystem.CansPerPallet);
            Eq(A, "truck-bonus-math", 100,
                (long)(400 * TruckSystem.TruckBonusFraction));

            // Wallet never goes negative; failed spend charges nothing.
            var w2 = new Wallet(30);
            Check(A, "wallet-spend-ok", w2.TrySpend(30) && w2.Balance == 0);
            Check(A, "wallet-spend-refused",
                !w2.TrySpend(1) && w2.Balance == 0);
            bool threw = false;
            try { w2.Add(-1); } catch (ArgumentOutOfRangeException) { threw = true; }
            Check(A, "wallet-negative-add-throws", threw);
        }

        // ---------------- Inventory invariant ----------------

        private static void TestInventory()
        {
            const string A = "inventory";
            ResetEconomyStatics();
            var wallet = new Wallet(0);
            var counter = new CanCounterService(1000);
            var eco = new EconomyService(wallet, counter);

            void Equation(string name) =>
                Check(A, name, counter.ValidateInventoryEquation(out long d),
                    $"discrepancy={d} remaining={counter.Remaining} " +
                    $"collected={counter.Collected} inTransit={counter.InTransit} " +
                    $"processed={counter.Processed} rejected={counter.Rejected}");

            Equation("equation-at-start");
            counter.RegisterCollected(100);
            Equation("equation-after-collect");
            Eq(A, "remaining-after-collect", 900, counter.Remaining);

            counter.RegisterRejected(10);
            Equation("equation-after-reject");

            // Sell packed output: counts toward the billion once.
            counter.RegisterCollected(0); // no-op must stay harmless
            long credited = eco.SellBatch(new ProcessingBatch(
                CanMaterial.Aluminum, CanState.Packed, 40, 1f));
            Eq(A, "packed-sale-credited", 120, credited);
            Eq(A, "processed-after-packed-sale", 40, counter.Processed);
            Equation("equation-after-packed-sale");

            // Premium: counted at manufacture, NOT again at sale.
            counter.RegisterProcessed(30); // recycle manufacture
            Eq(A, "processed-after-premium-manufacture", 70,
                counter.Processed);
            var premium = new ProcessingBatch(
                CanMaterial.Aluminum, CanState.Premium, 30, 1f)
                { Counted = true };
            long premiumCredited = eco.SellBatch(premium);
            Eq(A, "premium-sale-credited", 120, premiumCredited);
            Eq(A, "premium-not-recounted", 70, counter.Processed);
            Equation("equation-after-premium-sale");

            // Return the rest to the pile (drop / prestige path).
            counter.RegisterReturnedToWorld(counter.Collected);
            Eq(A, "all-returned", 920, counter.Remaining);
            Eq(A, "nothing-collected", 0, counter.Collected);
            Eq(A, "nothing-in-transit", 0, counter.InTransit);
            Equation("equation-after-return");

            // Over-processing must clamp, never create cans.
            var c2 = new CanCounterService(1000);
            c2.RegisterCollected(5);
            c2.RegisterProcessed(100);
            Eq(A, "over-process-clamped", 5, c2.Processed);
            Check(A, "over-process-equation",
                c2.ValidateInventoryEquation(out long d2),
                $"discrepancy={d2}");

            // Collecting more than remains clamps to the pile.
            var c3 = new CanCounterService(10);
            c3.RegisterCollected(50);
            Eq(A, "over-collect-clamped", 0, c3.Remaining);
            Check(A, "over-collect-equation",
                c3.ValidateInventoryEquation(out long d3),
                $"discrepancy={d3}");

            bool threw = false;
            try { c3.RegisterCollected(-1); }
            catch (ArgumentOutOfRangeException) { threw = true; }
            Check(A, "negative-quantity-throws", threw);

            Check(A, "format-short",
                CanCounterService.FormatShort(999) == "999" &&
                CanCounterService.FormatShort(1500) == "1.5K" &&
                CanCounterService.FormatShort(2_500_000) == "2.5M" &&
                CanCounterService.FormatShort(1_000_000_000) == "1.0B");
        }

        // ---------------- Save ----------------

        private static SaveData SampleSave() => new SaveData
        {
            balance = 12345,
            totalGenerated = 1000,
            remaining = 900,
            collected = 50,
            inTransit = 50,
            processed = 40,
            rejected = 10,
            workerCarriedCans = 7,
            totalEarned = 999,
            totalCollected = 888,
            playtimeSeconds = 3600.5,
            prestigeLevel = 2,
            processedAtLastPrestige = 30,
            operatorCount = 1,
            factoryLevel = 10,
            factoryXp = 25,
            contractState = 2,
            contractMaterial = 1,
            contractTarget = 200,
            contractProgress = 75,
            contractReward = 1000,
            contractSecondsLeft = 321.5f,
            unlockedZones = new List<string> { "start_area", "south_yard" },
            completedMissions = new List<string> { "collect_5" },
            activeMissionId = "sell_5",
            playerPosition = new[] { 1f, 1f, 6f },
            upgradeLevelEntries = new List<SaveData.SaveUpgradeEntry>
            {
                new SaveData.SaveUpgradeEntry { upgradeId = "bag_capacity", level = 3 },
                new SaveData.SaveUpgradeEntry { upgradeId = "hire_worker", level = 2 },
            },
            missionProgressEntries = new List<SaveData.SaveMissionEntry>
            {
                new SaveData.SaveMissionEntry { missionId = "sell_5", progress = 3 },
            },
            machineUpgradeEntries = new List<SaveData.SaveUpgradeEntry>
            {
                new SaveData.SaveUpgradeEntry { upgradeId = "sorter", level = 4 },
            },
            storageBatches = new List<SaveData.SaveMachineEntry>
            {
                new SaveData.SaveMachineEntry
                {
                    machineId = "storage", material = 1, state = 6,
                    quantity = 50, quality = 1f, counted = true,
                },
            },
            machineBuffers = new List<SaveData.SaveMachineEntry>
            {
                new SaveData.SaveMachineEntry
                {
                    machineId = "washer", material = 0, state = 2,
                    quantity = 5, quality = 0.8f, isInput = true,
                },
            },
            carriedCans = new List<SaveData.SaveCanEntry>
            {
                new SaveData.SaveCanEntry
                    { material = 1, state = 0, contamination = 0.5f },
            },
        };

        private static void TestSave()
        {
            const string A = "save";

            // JSON round-trip of every additive field + entry lists
            // (JsonUtility silently drops Dictionary fields, so the
            // entry lists are the persisted form).
            string json = JsonUtility.ToJson(SampleSave());
            var back = JsonUtility.FromJson<SaveData>(json);
            Check(A, "roundtrip-scalars",
                back.balance == 12345 && back.prestigeLevel == 2 &&
                back.factoryLevel == 10 && back.factoryXp == 25 &&
                back.operatorCount == 1 && back.workerCarriedCans == 7);
            Check(A, "roundtrip-contract",
                back.contractState == 2 && back.contractMaterial == 1 &&
                back.contractTarget == 200 && back.contractProgress == 75 &&
                back.contractReward == 1000 &&
                Math.Abs(back.contractSecondsLeft - 321.5f) < 0.01f);
            Check(A, "roundtrip-entry-lists",
                back.upgradeLevelEntries.Count == 2 &&
                back.upgradeLevelEntries[0].level == 3 &&
                back.missionProgressEntries.Count == 1 &&
                back.missionProgressEntries[0].progress == 3 &&
                back.machineUpgradeEntries.Count == 1 &&
                back.machineUpgradeEntries[0].level == 4);
            Check(A, "roundtrip-storage-counted",
                back.storageBatches.Count == 1 &&
                back.storageBatches[0].counted &&
                back.storageBatches[0].quantity == 50);
            Check(A, "roundtrip-zones-missions",
                back.unlockedZones.Contains("south_yard") &&
                back.completedMissions.Contains("collect_5") &&
                back.activeMissionId == "sell_5");
            Check(A, "validator-accepts-carried-cans",
                SaveValidator.Validate(back, out var errors),
                string.Join("; ", errors));

            // Old save: v1, no additive fields at all.
            const string oldJson = "{\"saveVersion\":1,\"balance\":123," +
                "\"totalGenerated\":1000,\"remaining\":900,\"collected\":50," +
                "\"inTransit\":50,\"processed\":40,\"rejected\":10}";
            var old = JsonUtility.FromJson<SaveData>(oldJson);
            Check(A, "old-save-migrates",
                SaveMigrator.TryMigrate(old, out var migErrors) &&
                old.saveVersion == SaveData.CurrentVersion,
                string.Join("; ", migErrors));
            Check(A, "old-save-validates",
                SaveValidator.Validate(old, out var oldErrors),
                string.Join("; ", oldErrors));
            Check(A, "old-save-additive-defaults",
                old.prestigeLevel == 0 && old.factoryLevel == 0 &&
                old.contractState == 0 && old.storageBatches != null &&
                old.machineUpgradeEntries != null);

            // Corrupt counters are rejected, never crash.
            var bad = SampleSave();
            bad.remaining = 1;
            Check(A, "validator-rejects-broken-equation",
                !SaveValidator.Validate(bad, out _));
            var negative = SampleSave();
            negative.balance = -5;
            Check(A, "validator-rejects-negative",
                !SaveValidator.Validate(negative, out _));

            // Atomic save + .bak fallback in a temp directory.
            string dir = Path.Combine(Path.GetTempPath(),
                "bcf-selftest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var service = new SaveService(dir);
                var first = SampleSave(); first.balance = 111;
                var second = SampleSave(); second.balance = 222;
                Check(A, "save-first", service.Save(first));
                Check(A, "save-second", service.Save(second));
                Check(A, "backup-kept", File.Exists(service.BackupPath));
                Check(A, "load-latest",
                    service.TryLoad(out var loaded) && loaded.balance == 222);

                File.WriteAllText(service.SavePath, "{corrupt!!!");
                Check(A, "backup-fallback",
                    service.TryLoad(out var recovered) &&
                    recovered.balance == 111,
                    recovered == null ? "no save recovered"
                        : $"balance={recovered.balance}");

                Check(A, "delete-removes-save-and-backup",
                    service.DeleteSave() && !service.HasSave);
                Check(A, "load-after-delete-fails",
                    !service.TryLoad(out _));
                Check(A, "save-null-refused", !service.Save(null));
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { /* temp */ }
            }
        }

        // ---------------- Upgrades / zones / machines ----------------

        private static void TestUpgradesZonesMachines()
        {
            const string A = "upgrades-zones-machines";

            var catalog = UpgradeApplier.CreateCatalog();
            Eq(A, "catalog-size", 10, catalog.Count);
            var ids = new HashSet<string>();
            bool unique = true, growthOk = true;
            foreach (var def in catalog)
            {
                if (!ids.Add(def.upgradeId)) unique = false;
                if (Math.Abs(def.costGrowth - 1.6f) > 0.001f) growthOk = false;
            }
            Check(A, "catalog-ids-unique", unique);
            Check(A, "catalog-growth-x1.6", growthOk);

            UpgradeDefinition Find(string id) =>
                catalog.Find(d => d.upgradeId == id);
            var bag = Find("bag_capacity");
            Eq(A, "bag-costs", 50 + 80 + 128 + 204 + 327,
                bag.CostForLevel(0) + bag.CostForLevel(1) +
                bag.CostForLevel(2) + bag.CostForLevel(3) +
                bag.CostForLevel(4));
            var hire = Find("hire_worker");
            Eq(A, "hire-max-level", 5, hire.maxLevel);
            Eq(A, "hire-costs", 250 + 400 + 640 + 1024 + 1638,
                hire.CostForLevel(0) + hire.CostForLevel(1) +
                hire.CostForLevel(2) + hire.CostForLevel(3) +
                hire.CostForLevel(4));
            var cart = Find("cart");
            Eq(A, "cart-max-level", 3, cart.maxLevel);
            Eq(A, "cart-base-cost", 300, cart.CostForLevel(0));

            // Purchase atomicity.
            var wallet = new Wallet(40);
            var upgrades = new UpgradeService(wallet);
            Check(A, "buy-refused-when-poor",
                !upgrades.TryBuy(bag) && wallet.Balance == 40 &&
                upgrades.GetLevel(bag) == 0);
            wallet.Add(10);
            Check(A, "buy-charges-once",
                upgrades.TryBuy(bag) && wallet.Balance == 0 &&
                upgrades.GetLevel(bag) == 1);
            upgrades.RestoreLevels(new Dictionary<string, int>
                { { "bag_capacity", 99 }, { "cart", 0 }, { "move_speed", -1 } });
            Check(A, "restore-ignores-nonpositive",
                upgrades.GetLevelById("cart") == 0 &&
                upgrades.GetLevelById("move_speed") == 0);
            Check(A, "maxed-buy-refused", !upgrades.TryBuy(bag));

            // Zones: costs, processed gates, prerequisites.
            Eq(A, "zone-catalog-size", 4, UnlockService.Catalog.Length);
            var south = UnlockService.RequirementFor("south_yard");
            var east = UnlockService.RequirementFor("east_yard");
            var west = UnlockService.RequirementFor("west_yard");
            var north = UnlockService.RequirementFor("north_yard");
            Check(A, "zone-requirements",
                south.CostMoney == 300 && south.RequiredProcessed == 50 &&
                east.CostMoney == 1000 && east.RequiredProcessed == 300 &&
                west.CostMoney == 2500 && west.RequiredProcessed == 800 &&
                west.RequiredZoneId == "east_yard" &&
                north.CostMoney == 6000 && north.RequiredProcessed == 2000 &&
                north.RequiredZoneId == "west_yard");

            var unlocks = new UnlockService();
            var zoneWallet = new Wallet(10000);
            var zoneCounter = new CanCounterService(100000);
            Check(A, "west-blocked-without-east",
                !unlocks.CanUnlock(west, 10000, 5000));
            Check(A, "south-blocked-without-processed",
                !unlocks.CanUnlock(south, 10000, 49));
            zoneCounter.Restore(100000, 95000, 0, 5000, 0, 0);
            Check(A, "unlock-spends-once",
                unlocks.TryUnlock(east, zoneWallet, zoneCounter) &&
                zoneWallet.Balance == 9000 && unlocks.IsUnlocked("east_yard"));
            Check(A, "re-unlock-refused-no-spend",
                !unlocks.TryUnlock(east, zoneWallet, zoneCounter) &&
                zoneWallet.Balance == 9000);
            Check(A, "west-open-after-east",
                unlocks.CanUnlock(west, zoneWallet.Balance, 5000));
            Check(A, "north-blocked-without-west",
                !unlocks.CanUnlock(north, zoneWallet.Balance, 5000));

            // Machines: per-machine upgrade costs/effects/caps.
            var go = new GameObject("SelfTestMachine");
            go.SetActive(false);
            try
            {
                var machine = go.AddComponent<SorterMachine>();
                machine.SetLineIndex(0); // sorter base 120
                Eq(A, "machine-cost-lv0", 120, machine.NextUpgradeCost);
                machine.SetUpgradeLevel(1);
                Eq(A, "machine-cost-lv1", 220, machine.NextUpgradeCost);
                machine.SetUpgradeLevel(4);
                Eq(A, "machine-cost-lv4", 1260, machine.NextUpgradeCost);
                machine.SetUpgradeLevel(99);
                Eq(A, "machine-level-clamped", MachineBase.MaxUpgradeLevel,
                    machine.UpgradeLevel);
                Eq(A, "machine-maxed-cost-zero", 0, machine.NextUpgradeCost);
                Check(A, "machine-is-max", machine.IsMaxUpgrade);
                Near(A, "machine-speed-lv5", Math.Pow(1.2, 5),
                    machine.SpeedMultiplierAt(5), 0.01);
                Eq(A, "machine-buffer-growth", 10,
                    machine.BufferCapacityAt(5) - machine.BufferCapacityAt(0));

                var packerGo = new GameObject("SelfTestPacker");
                packerGo.SetActive(false);
                try
                {
                    var packer = packerGo.AddComponent<PackerMachine>();
                    packer.SetLineIndex(5); // packer base 550
                    Eq(A, "packer-cost-lv0", 550, packer.NextUpgradeCost);
                    packer.SetUpgradeLevel(4);
                    Eq(A, "packer-cost-lv4", 5770, packer.NextUpgradeCost);
                }
                finally { UnityEngine.Object.DestroyImmediate(packerGo); }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }

            // Workers: cap and defaults.
            Eq(A, "worker-cap", 5, WorkerManager.MaxWorkers);
            Eq(A, "worker-base-carry", 5, WorkerAgent.BaseCarryCapacity);
            Eq(A, "prestige-requirement", 50000,
                GameStats.PrestigeRequirement);
        }

        // ---------------- Factory levels ----------------

        private static void TestFactoryLevel()
        {
            const string A = "factory-level";
            FactoryLevel.Reset();
            Eq(A, "starts-level-1", 1, FactoryLevel.Level);
            Eq(A, "xp-to-level-2", 40, FactoryLevel.XpForNext(1));
            Eq(A, "xp-to-level-3", 52, FactoryLevel.XpForNext(2));

            long cumulativeTo10 = 0;
            for (int lvl = 1; lvl < 10; lvl++)
                cumulativeTo10 += FactoryLevel.XpForNext(lvl);
            Check(A, "cumulative-xp-to-10",
                cumulativeTo10 >= 1270 && cumulativeTo10 <= 1290,
                $"cumulative={cumulativeTo10}");

            // Old-save seeding from lifetime processed, silently.
            FactoryLevel.Restore(0, 0, cumulativeTo10);
            Eq(A, "seeded-level-10", 10, FactoryLevel.Level);
            Eq(A, "seeded-xp-zero", 0, FactoryLevel.Xp);

            // Perk rotation and totals at level 10.
            Check(A, "perk-rotation",
                FactoryLevel.PerkForLevel(2) == 0 &&
                FactoryLevel.PerkForLevel(3) == 1 &&
                FactoryLevel.PerkForLevel(4) == 2 &&
                FactoryLevel.PerkForLevel(5) == 3 &&
                FactoryLevel.PerkForLevel(6) == 0 &&
                FactoryLevel.PerkForLevel(1) == -1);
            Check(A, "perk-totals-level-10",
                FactoryLevel.SellPerks == 3 &&
                FactoryLevel.WorkerPerks == 2 &&
                FactoryLevel.MachinePerks == 2 &&
                FactoryLevel.BagPerks == 2);
            Near(A, "worker-perk-multiplier", 1.04,
                FactoryLevel.WorkerSpeedMultiplier);
            Near(A, "machine-perk-multiplier", 1.04,
                FactoryLevel.MachineSpeedMultiplier);
            Eq(A, "bag-perk-bonus", 2, FactoryLevel.BagBonus);

            // Coin rewards.
            Eq(A, "reward-level-2", 55, FactoryLevel.RewardForLevel(2));
            Eq(A, "reward-level-5", 190, FactoryLevel.RewardForLevel(5));
            Eq(A, "reward-level-10", 500, FactoryLevel.RewardForLevel(10));
            Eq(A, "reward-level-20", 1325, FactoryLevel.RewardForLevel(20));
            Eq(A, "reward-level-30", 2340, FactoryLevel.RewardForLevel(30));

            // Level-up event fires once per level with perk kind.
            FactoryLevel.Reset();
            int events = 0, lastLevel = 0, lastPerk = -99;
            long lastReward = 0;
            FactoryLevel.OnLevelUp = (lvl, reward, perk) =>
            {
                events++; lastLevel = lvl; lastReward = reward; lastPerk = perk;
            };
            FactoryLevel.AddXp(40);
            Check(A, "level-up-event",
                events == 1 && lastLevel == 2 && lastReward == 55 &&
                lastPerk == 0 && FactoryLevel.Level == 2 &&
                FactoryLevel.Xp == 0,
                $"events={events} level={FactoryLevel.Level}");
            FactoryLevel.OnLevelUp = null;

            // Over-full saved XP normalizes instead of sticking.
            FactoryLevel.Restore(2, 10000, 0);
            Check(A, "overfull-xp-normalized",
                FactoryLevel.Xp < FactoryLevel.XpNeeded,
                $"level={FactoryLevel.Level} xp={FactoryLevel.Xp}");

            // Cap: filling the bar at 50 pays again, no new perk.
            FactoryLevel.Restore(FactoryLevel.MaxLevel,
                FactoryLevel.XpForNext(FactoryLevel.MaxLevel) - 1, 0);
            int capEvents = 0, capPerk = 99;
            FactoryLevel.OnLevelUp = (lvl, reward, perk) =>
            {
                capEvents++; capPerk = perk;
            };
            FactoryLevel.AddXp(1);
            Check(A, "cap-repeat-reward",
                FactoryLevel.Level == FactoryLevel.MaxLevel &&
                capEvents == 1 && capPerk == -1 &&
                FactoryLevel.Xp == 0);
            FactoryLevel.OnLevelUp = null;
            FactoryLevel.Reset();
        }

        // ---------------- Orders / contracts / missions ----------------

        private static void TestOrdersContractsMissions()
        {
            const string A = "orders-contracts-missions";

            // Special order bonus = 2x base per can.
            Eq(A, "order-reward-aluminum", 120,
                BatchBExtras.OrderReward((int)CanMaterial.Aluminum, 30));
            Eq(A, "order-reward-glass", 60,
                BatchBExtras.OrderReward((int)CanMaterial.Glass, 30));
            Eq(A, "order-reward-coloured", 60,
                BatchBExtras.OrderReward((int)CanMaterial.Coloured, 15));
            Eq(A, "order-reward-plastic", 40,
                BatchBExtras.OrderReward((int)CanMaterial.Plastic, 20));

            // Contract bonus = 2.5x base (material) / 3 per can
            // (output), rounded to 10; beats the order per can.
            Eq(A, "contract-reward-aluminum", 1000,
                CompanyContracts.ContractReward((int)CanMaterial.Aluminum, 200));
            Eq(A, "contract-reward-glass", 500,
                CompanyContracts.ContractReward((int)CanMaterial.Glass, 200));
            Eq(A, "contract-reward-output", 600,
                CompanyContracts.ContractReward(-1, 200));
            Eq(A, "contract-reward-rounded-10", 380,
                CompanyContracts.ContractReward((int)CanMaterial.Glass, 150));
            Check(A, "contract-beats-order-per-can",
                CompanyContracts.ContractReward((int)CanMaterial.Aluminum, 200) / 200 >
                BatchBExtras.OrderReward((int)CanMaterial.Aluminum, 30) / 30);

            // Daily quests.
            Check(A, "daily-quest-definitions",
                BatchBExtras.QuestCollectTarget == 60 &&
                BatchBExtras.QuestEarnTarget == 150 &&
                BatchBExtras.QuestProcessTarget == 40 &&
                BatchBExtras.QuestCollectReward == 120 &&
                BatchBExtras.QuestEarnReward == 150 &&
                BatchBExtras.QuestProcessReward == 150);

            // Mission chain: order, links, targets, rewards.
            var chain = MissionTracker.CreateChain();
            Eq(A, "mission-chain-size", 15, chain.Count);
            string[] expectedIds =
            {
                "collect_5", "sell_5", "earn_20", "feed_10", "buy_upgrade",
                "unlock_zone", "earn_200", "process_100", "earn_1000",
                "hire_worker", "unlock_east", "process_500", "earn_5000",
                "unlock_west", "unlock_north",
            };
            bool orderOk = chain.Count == expectedIds.Length;
            bool linksOk = true;
            long rewardSum = 0;
            for (int i = 0; i < chain.Count; i++)
            {
                if (chain[i].missionId != expectedIds[i]) orderOk = false;
                string expectedNext = i + 1 < chain.Count
                    ? expectedIds[i + 1] : string.Empty;
                if (chain[i].nextMissionId != expectedNext) linksOk = false;
                if (chain[i].targetAmount <= 0 || chain[i].rewardMoney <= 0)
                    linksOk = false;
                rewardSum += chain[i].rewardMoney;
            }
            Check(A, "mission-chain-order", orderOk);
            Check(A, "mission-chain-links", linksOk);
            Eq(A, "mission-reward-sum", 3615, rewardSum);
            foreach (var mission in chain)
                UnityEngine.Object.DestroyImmediate(mission);

            // Mission completion pays/events exactly once.
            var service = new MissionService();
            var def = ScriptableObject.CreateInstance<MissionDefinition>();
            def.missionId = "selftest_mission";
            def.targetAmount = 5;
            def.rewardMoney = 10;
            int completions = 0;
            service.OnMissionCompleted += _ => completions++;
            Check(A, "mission-progress-partial",
                !service.AddProgress(def, 3) &&
                service.GetProgress(def.missionId) == 3);
            Check(A, "mission-completes",
                service.AddProgress(def, 2) && completions == 1 &&
                service.IsCompleted(def.missionId));
            Check(A, "mission-no-double-complete",
                !service.AddProgress(def, 10) && completions == 1);
            UnityEngine.Object.DestroyImmediate(def);
        }

        // ---------------- Arabic / strings ----------------

        private static bool HasPresentationForm(string s)
        {
            foreach (char c in s)
                if (c >= '\uFE70' && c <= '\uFEFF') return true;
            return false;
        }

        private static void TestArabicStrings()
        {
            const string A = "arabic-strings";

            // Shaping primitives.
            Check(A, "lam-alef-ligature",
                ArabicText.Visual("لا").Length == 1);
            Check(A, "shaped-word-has-presentation-forms",
                HasPresentationForm(ArabicText.Visual("سلام")));
            Check(A, "english-passthrough",
                ArabicText.Display("Sell cans", true) == "Sell cans");
            Check(A, "arabic-detected",
                ArabicText.ContainsArabic("علبة") &&
                !ArabicText.ContainsArabic("cans"));

            // Multi-line order card: line order + digits intact.
            GameSettings.Language = 1; // Arabic (field: no PlayerPrefs)
            string card = Strings.OrderCard(
                Strings.MaterialName((int)CanMaterial.Glass), 0, 30, 165, 60);
            string[] lines = card.Split('\n');
            Check(A, "order-card-two-lines", lines.Length == 2,
                $"lines={lines.Length}");
            Check(A, "order-card-progress-digits",
                card.Contains("0/30") && !card.Contains("03/0"), card);
            Check(A, "order-card-line-order",
                lines.Length == 2 && lines[0].Contains("0/30") &&
                lines[1].Contains("60") && lines[1].Contains("165"));
            Check(A, "order-card-shaped-once",
                HasPresentationForm(card));

            string contract = Strings.ContractActive(
                Strings.ContractWhat((int)CanMaterial.Aluminum),
                75, 200, 321, 1000);
            Check(A, "contract-card-digits",
                contract.Contains("75/200") && !contract.Contains("002/57"));

            // Parameterized toasts translate with numbers intact.
            string toast = Strings.Toast("Sold 12 cans for 30 coins.");
            Check(A, "toast-parameterized",
                toast.Contains("12") && toast.Contains("30") &&
                !toast.Contains("Sold"), toast);
            Check(A, "toast-unknown-passthrough",
                Strings.Toast("Something untranslated.") ==
                "Something untranslated.");
            Check(A, "bag-digits", Strings.Bag(3, 10).Contains("3/10"));

            // Every enum/catalog name exists in both languages and
            // is not just the raw id echoed back.
            foreach (int language in new[] { 0, 1 })
            {
                GameSettings.Language = language;
                string suffix = language == 1 ? "-ar" : "-en";

                var materialNames = new HashSet<string>();
                bool materialsOk = true;
                foreach (CanMaterial material in
                         Enum.GetValues(typeof(CanMaterial)))
                {
                    string name = Strings.MaterialName((int)material);
                    if (string.IsNullOrEmpty(name) ||
                        !materialNames.Add(name)) materialsOk = false;
                }
                Check(A, "material-names" + suffix, materialsOk);

                bool zonesOk = true;
                foreach (var req in UnlockService.Catalog)
                {
                    string name = Strings.ZoneName(req.ZoneId);
                    if (string.IsNullOrEmpty(name) || name == req.ZoneId)
                        zonesOk = false;
                }
                Check(A, "zone-names" + suffix, zonesOk);

                bool missionsOk = true;
                foreach (var mission in MissionTracker.CreateChain())
                {
                    string name = Strings.MissionName(mission.missionId);
                    if (string.IsNullOrEmpty(name) ||
                        name == mission.missionId) missionsOk = false;
                    UnityEngine.Object.DestroyImmediate(mission);
                }
                Check(A, "mission-names" + suffix, missionsOk);

                bool upgradesOk = true;
                foreach (var def in UpgradeApplier.CreateCatalog())
                {
                    string name = Strings.UpgradeName(def.upgradeId);
                    if (string.IsNullOrEmpty(name) || name == def.upgradeId)
                        upgradesOk = false;
                    UnityEngine.Object.DestroyImmediate(def);
                }
                Check(A, "upgrade-names" + suffix, upgradesOk);

                bool machinesOk = true;
                foreach (string machine in new[]
                         { "Sorter", "Washer", "Dryer", "Crusher",
                           "Recycle", "Packer", "Conveyor" })
                {
                    string name = Strings.MachineName(machine);
                    if (string.IsNullOrEmpty(name)) machinesOk = false;
                    if (language == 1 && name == machine) machinesOk = false;
                }
                Check(A, "machine-names" + suffix, machinesOk);
            }
            GameSettings.Language = 1;
        }

        // ---------------- Definitions / mixes ----------------

        private static void TestDefinitionsMixes()
        {
            const string A = "definitions-mixes";

            MethodInfo create = typeof(CanWorldSpawner).GetMethod(
                "CreateDefaultDefinitions",
                BindingFlags.NonPublic | BindingFlags.Static);
            var definitions = (List<CanDefinition>)create.Invoke(null, null);
            Eq(A, "definition-count", 6, definitions.Count);

            var seen = new HashSet<CanMaterial>();
            var tints = new HashSet<Color>();
            bool sane = true;
            foreach (var def in definitions)
            {
                if (!seen.Add(def.material)) sane = false;
                if (string.IsNullOrEmpty(def.displayName)) sane = false;
                if (def.contamination < 0f || def.contamination > 1f)
                    sane = false;
                if (def.massKg <= 0f) sane = false;
                tints.Add(def.tint);
                if (def.material == CanMaterial.Glass && def.canBeCrushed)
                    sane = false;
                if (def.material != CanMaterial.Glass && !def.canBeCrushed)
                    sane = false;
            }
            Check(A, "definitions-sane", sane);
            Eq(A, "definition-materials-complete",
                Enum.GetValues(typeof(CanMaterial)).Length, seen.Count);
            Eq(A, "definition-tints-distinct", definitions.Count,
                tints.Count);
            foreach (var def in definitions)
                UnityEngine.Object.DestroyImmediate(def);

            var mixes = new Dictionary<string, float[]>
            {
                { "main", CanWorldSpawner.MainMix },
                { "south", CanWorldSpawner.SouthMix },
                { "east", CanWorldSpawner.EastMix },
                { "west", CanWorldSpawner.WestMix },
                { "north", CanWorldSpawner.NorthMix },
            };
            foreach (var pair in mixes)
            {
                float sum = 0f;
                bool nonNegative = true;
                foreach (float weight in pair.Value)
                {
                    sum += weight;
                    if (weight < 0f) nonNegative = false;
                }
                Check(A, $"mix-{pair.Key}-sums-to-1",
                    pair.Value.Length == 6 && nonNegative &&
                    Math.Abs(sum - 1f) < 0.001f,
                    $"sum={sum} length={pair.Value.Length}");
            }
        }
    }
}
