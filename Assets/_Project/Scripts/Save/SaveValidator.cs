using System.Collections.Generic;

namespace BillionCansFactory.Save
{
    /// <summary>
    /// Validates loaded save data before it is applied (guide sections 16
    /// &amp; 24). Rejects negative amounts, NaN/Infinity, impossible
    /// counters and unknown versions with clear errors — never crashes.
    /// </summary>
    public static class SaveValidator
    {
        public static bool Validate(SaveData data, out List<string> errors)
        {
            errors = new List<string>();
            if (data == null) { errors.Add("Save data is null."); return false; }
            if (data.saveVersion < 1 || data.saveVersion > SaveData.CurrentVersion)
                errors.Add($"Unsupported save version: {data.saveVersion}.");

            CheckNonNegative(data.balance, nameof(data.balance), errors);
            CheckNonNegative(data.totalGenerated, nameof(data.totalGenerated), errors);
            CheckNonNegative(data.remaining, nameof(data.remaining), errors);
            CheckNonNegative(data.collected, nameof(data.collected), errors);
            CheckNonNegative(data.processed, nameof(data.processed), errors);
            CheckNonNegative(data.rejected, nameof(data.rejected), errors);
            CheckNonNegative(data.inTransit, nameof(data.inTransit), errors);

            // Collected and inTransit are the same bucket (carried /
            // in machines / stored); counting both double-counts
            // every carried can and rejected every save made with a
            // non-empty bag (self-test find, 2026-12-11).
            long sum = data.remaining + data.inTransit + data.processed + data.rejected;
            if (sum != data.totalGenerated)
                errors.Add($"Inventory equation broken: total {data.totalGenerated} != sum {sum}.");
            if (data.collected != data.inTransit)
                errors.Add($"Collected {data.collected} != inTransit {data.inTransit} (same bucket).");

            if (data.masterVolume < 0f || data.masterVolume > 1f || float.IsNaN(data.masterVolume))
                errors.Add("masterVolume out of range 0..1.");
            if (data.musicVolume < 0f || data.musicVolume > 1f || float.IsNaN(data.musicVolume))
                errors.Add("musicVolume out of range 0..1.");
            if (data.touchSensitivity < 0.1f || data.touchSensitivity > 5f || float.IsNaN(data.touchSensitivity))
                errors.Add("touchSensitivity out of range 0.1..5.");
            if (data.qualityLevel < 0 || data.qualityLevel > 2)
                errors.Add("qualityLevel out of range 0..2.");

            foreach (var entry in data.machineBuffers ?? new List<SaveData.SaveMachineEntry>())
            {
                if (entry.quantity < 0)
                    errors.Add($"Machine buffer for {entry.machineId} has negative quantity.");
                if (entry.quality < 0f || entry.quality > 1f || float.IsNaN(entry.quality))
                    errors.Add($"Machine buffer for {entry.machineId} has invalid quality.");
            }

            foreach (var entry in data.carriedCans ?? new List<SaveData.SaveCanEntry>())
            {
                if (entry.contamination < 0f || entry.contamination > 1f || float.IsNaN(entry.contamination))
                    errors.Add("Carried can has invalid contamination.");
            }
            return errors.Count == 0;
        }

        private static void CheckNonNegative(long value, string name, List<string> errors)
        {
            if (value < 0) errors.Add($"{name} is negative: {value}.");
        }
    }
}
