// EditMode test outline — requires the Unity Test Framework
// (Test Framework package + an .asmdef referencing it) to run in Unity.
// These tests exercise pure logic (no scene, no MonoBehaviour Update).
// Run in Unity: Window > General > Test Runner > EditMode.
using BillionCansFactory.Cans;
using NUnit.Framework;

namespace BillionCansFactory.Tests
{
    [TestFixture]
    public class CanCounterTests
    {
        [Test]
        public void InventoryEquation_Holds_AfterCollectProcessRejectAndReturn()
        {
            var counter = new CanCounterService(totalGenerated: 1_000_000_000L);
            counter.RegisterCollected(10);
            counter.RegisterProcessed(4);
            counter.RegisterRejected(2);
            counter.RegisterReturnedToWorld(1);

            Assert.IsTrue(counter.ValidateInventoryEquation(out long discrepancy), $"Discrepancy: {discrepancy}");
            Assert.AreEqual(0, discrepancy);
        }

        [Test]
        public void RegisterCollected_NeverExceedsRemaining()
        {
            var counter = new CanCounterService(totalGenerated: 5);
            counter.RegisterCollected(100);
            Assert.AreEqual(5, counter.Collected);
            Assert.AreEqual(0, counter.Remaining);
            Assert.IsTrue(counter.ValidateInventoryEquation(out _));
        }

        [Test]
        public void FormatShort_ProducesExpectedStrings()
        {
            Assert.AreEqual("999", CanCounterService.FormatShort(999));
            Assert.AreEqual("1.2K", CanCounterService.FormatShort(1200));
            Assert.AreEqual("3.4M", CanCounterService.FormatShort(3_400_000));
            Assert.AreEqual("1.0B", CanCounterService.FormatShort(1_000_000_000));
        }

        [Test]
        public void RegisterProcessed_DoesNotDoubleCount()
        {
            var counter = new CanCounterService(totalGenerated: 100);
            counter.RegisterCollected(10);
            counter.RegisterProcessed(10);
            counter.RegisterProcessed(10); // nothing left to process
            Assert.AreEqual(10, counter.Processed);
            Assert.IsTrue(counter.ValidateInventoryEquation(out _));
        }

        [Test]
        public void NegativeQuantity_Throws()
        {
            var counter = new CanCounterService(totalGenerated: 100);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => counter.RegisterCollected(-1));
        }
    }
}
