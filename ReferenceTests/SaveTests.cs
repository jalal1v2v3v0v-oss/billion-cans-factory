// EditMode test outline — requires the Unity Test Framework
// (Test Framework package + an .asmdef referencing it) to run in Unity.
// These tests exercise pure logic (no scene, no MonoBehaviour Update).
// Run in Unity: Window > General > Test Runner > EditMode.
using System.Collections.Generic;
using BillionCansFactory.Save;
using NUnit.Framework;
using UnityEngine;

namespace BillionCansFactory.Tests
{
    [TestFixture]
    public class SaveTests
    {
        private static SaveData ValidData() => new SaveData
        {
            saveVersion = SaveData.CurrentVersion,
            balance = 100,
            totalGenerated = 1_000_000_000L,
            remaining = 999_999_900L,
            collected = 0,
            processed = 100,
            rejected = 0,
            inTransit = 0,
        };

        [Test]
        public void Validator_AcceptsValidSave()
        {
            Assert.IsTrue(SaveValidator.Validate(ValidData(), out var errors),
                string.Join("; ", errors));
        }

        [Test]
        public void Validator_RejectsNegativeBalance()
        {
            var data = ValidData();
            data.balance = -5;
            Assert.IsFalse(SaveValidator.Validate(data, out var errors));
            Assert.IsNotEmpty(errors);
        }

        [Test]
        public void Validator_RejectsBrokenInventoryEquation()
        {
            var data = ValidData();
            data.processed = 101; // sum no longer equals total
            Assert.IsFalse(SaveValidator.Validate(data, out _));
        }

        [Test]
        public void Validator_RejectsUnsupportedVersion()
        {
            var data = ValidData();
            data.saveVersion = 99;
            Assert.IsFalse(SaveValidator.Validate(data, out _));
        }

        [Test]
        public void Migrator_AcceptsCurrentVersion_AndRefusesUnknown()
        {
            Assert.IsTrue(SaveMigrator.TryMigrate(ValidData(), out _));
            var old = ValidData();
            old.saveVersion = 42;
            Assert.IsFalse(SaveMigrator.TryMigrate(old, out _));
        }

        [Test]
        public void Migrator_UpgradesV1_WithEmptyMachineBuffers()
        {
            var old = ValidData();
            old.saveVersion = 1;
            old.machineBuffers = null; // v1 saves have no such field
            Assert.IsTrue(SaveMigrator.TryMigrate(old, out _));
            Assert.AreEqual(SaveData.CurrentVersion, old.saveVersion);
            Assert.IsNotNull(old.machineBuffers);
            Assert.IsTrue(SaveValidator.Validate(old, out var errors), string.Join("; ", errors));
        }

        [Test]
        public void Validator_RejectsNegativeMachineQuantity()
        {
            var data = ValidData();
            data.machineBuffers.Add(new SaveData.SaveMachineEntry
            {
                machineId = "sorter",
                material = 1,
                state = 0,
                quantity = -1,
                quality = 1f,
                isInput = true,
            });
            Assert.IsFalse(SaveValidator.Validate(data, out _));
        }

        [Test]
        public void SaveData_RoundTripsThroughJson()
        {
            var original = ValidData();
            string json = JsonUtility.ToJson(original);
            var restored = JsonUtility.FromJson<SaveData>(json);
            Assert.IsTrue(SaveValidator.Validate(restored, out var errors), string.Join("; ", errors));
            Assert.AreEqual(original.balance, restored.balance);
            Assert.AreEqual(original.processed, restored.processed);
        }
    }
}
