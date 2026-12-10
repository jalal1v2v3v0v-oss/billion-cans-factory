// EditMode test outline — requires the Unity Test Framework
// (Test Framework package + an .asmdef referencing it) to run in Unity.
// These tests exercise pure logic (no scene, no MonoBehaviour Update).
// Run in Unity: Window > General > Test Runner > EditMode.
using BillionCansFactory.Cans;
using BillionCansFactory.Economy;
using BillionCansFactory.Factory;
using NUnit.Framework;

namespace BillionCansFactory.Tests
{
    [TestFixture]
    public class EconomyTests
    {
        [Test]
        public void Wallet_NeverGoesNegative_WhenSpendingMoreThanBalance()
        {
            var wallet = new Wallet(10);
            bool spent = wallet.TrySpend(50);
            Assert.IsFalse(spent);
            Assert.AreEqual(10, wallet.Balance);
        }

        [Test]
        public void Wallet_SpendSucceeds_AndDeductsExactlyOnce()
        {
            var wallet = new Wallet(100);
            Assert.IsTrue(wallet.TrySpend(40));
            Assert.AreEqual(60, wallet.Balance);
        }

        [Test]
        public void EconomyService_SellBatch_CreditsPrice_AndRegistersProcessed()
        {
            var wallet = new Wallet(0);
            var counter = new CanCounterService(totalGenerated: 1000);
            var economy = new EconomyService(wallet, counter);
            counter.RegisterCollected(5);

            long earned = economy.SellBatch(new ProcessingBatch(CanMaterial.Aluminum, CanState.Clean, 5, 1f));

            Assert.Greater(earned, 0);
            Assert.AreEqual(earned, wallet.Balance);
            Assert.AreEqual(5, counter.Processed);
        }

        [Test]
        public void EconomyService_DirtyOrRejectedCans_EarnNothing()
        {
            var wallet = new Wallet(0);
            var counter = new CanCounterService(totalGenerated: 1000);
            var economy = new EconomyService(wallet, counter);

            long earned = economy.SellBatch(new ProcessingBatch(CanMaterial.Plastic, CanState.Dirty, 10, 1f));
            Assert.AreEqual(0, earned);
            Assert.AreEqual(0, wallet.Balance);
            Assert.AreEqual(0, counter.Processed);
        }

        [Test]
        public void UpgradeService_CannotBuyWithoutFunds_AndNeverCharges()
        {
            var wallet = new Wallet(0);
            var service = new UpgradeService(wallet);
            var def = ScriptableObject.CreateInstance<UpgradeDefinition>();
            def.upgradeId = "bag_capacity";
            def.baseCost = 50;
            def.maxLevel = 3;

            Assert.IsFalse(service.TryBuy(def));
            Assert.AreEqual(0, wallet.Balance);
            Assert.AreEqual(0, service.GetLevel(def));
        }

        [Test]
        public void UpgradeService_CannotExceedMaxLevel()
        {
            var wallet = new Wallet(10000);
            var service = new UpgradeService(wallet);
            var def = ScriptableObject.CreateInstance<UpgradeDefinition>();
            def.upgradeId = "bag_capacity";
            def.baseCost = 10;
            def.costGrowth = 1f;
            def.maxLevel = 2;

            Assert.IsTrue(service.TryBuy(def));
            Assert.IsTrue(service.TryBuy(def));
            Assert.IsFalse(service.TryBuy(def));
            Assert.AreEqual(2, service.GetLevel(def));
        }
    }
}
