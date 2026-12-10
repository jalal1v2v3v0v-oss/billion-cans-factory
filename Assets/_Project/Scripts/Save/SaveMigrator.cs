using System.Collections.Generic;

namespace BillionCansFactory.Save
{
    /// <summary>
    /// Migrates older save versions to the current shape (guide 16).
    /// v1 -> v2: machine buffers did not exist (Phase B had no machines),
    /// so a v1 save simply starts with empty buffers — nothing is lost,
    /// because no v1 save can contain cans inside machines.
    /// Add a case per version when SaveData changes.
    /// </summary>
    public static class SaveMigrator
    {
        public static bool TryMigrate(SaveData data, out List<string> errors)
        {
            errors = new List<string>();
            if (data == null) { errors.Add("Save data is null."); return false; }

            switch (data.saveVersion)
            {
                case 1:
                    data.machineBuffers ??= new List<SaveData.SaveMachineEntry>();
                    data.saveVersion = SaveData.CurrentVersion;
                    return true;
                case SaveData.CurrentVersion:
                    data.machineBuffers ??= new List<SaveData.SaveMachineEntry>();
                    return true;
                default:
                    errors.Add($"No migration path from save version {data.saveVersion} " +
                               $"to {SaveData.CurrentVersion}. A backup is kept; starting fresh is safe.");
                    return false;
            }
        }
    }
}
