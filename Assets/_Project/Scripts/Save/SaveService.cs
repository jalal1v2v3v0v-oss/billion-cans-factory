using System;
using System.IO;
using BillionCansFactory.Core;
using UnityEngine;

namespace BillionCansFactory.Save
{
    /// <summary>
    /// Save / load with crash safety (guide section 16):
    /// write to a temp file, then replace the real file only after the
    /// write succeeds, and keep one backup. Never writes every frame —
    /// call Save() at checkpoints: purchase, sale, zone unlock, safe exit.
    /// </summary>
    public class SaveService
    {
        public const string FileName = "save.json";
        public const string BackupFileName = "save.json.bak";
        private const string TempFileName = "save.json.tmp";

        public string SavePath => Path.Combine(Application.persistentDataPath, FileName);
        public string BackupPath => Path.Combine(Application.persistentDataPath, BackupFileName);
        private string TempPath => Path.Combine(Application.persistentDataPath, TempFileName);

        public bool HasSave => File.Exists(SavePath) || File.Exists(BackupPath);

        public bool Save(SaveData data)
        {
            if (data == null) return false;
            try
            {
                data.savedAtUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                string json = JsonUtility.ToJson(data, prettyPrint: true);
                File.WriteAllText(TempPath, json);
                if (File.Exists(SavePath))
                    File.Copy(SavePath, BackupPath, overwrite: true);
                if (File.Exists(SavePath)) File.Delete(SavePath);
                if (File.Exists(BackupPath)) File.Delete(BackupPath);
                File.Move(TempPath, SavePath);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveService] Save failed: {e.Message}");
                TryDeleteTemp();
                return false;
            }
        }

        public bool TryLoad(out SaveData data)
        {
            // Batch A safe save: if the main file is missing/corrupt,
            // fall back to the .bak copy kept by Save().
            if (TryLoadFile(SavePath, out data)) return true;
            if (TryLoadFile(BackupPath, out data))
            {
                Debug.LogWarning("[SaveService] Main save unreadable; " +
                    "recovered from backup.");
                return true;
            }
            data = null;
            return false;
        }

        private bool TryLoadFile(string path, out SaveData data)
        {
            data = null;
            if (!File.Exists(path)) return false;
            try
            {
                string json = File.ReadAllText(path);
                data = JsonUtility.FromJson<SaveData>(json);
                if (data == null) return false;
                if (!SaveMigrator.TryMigrate(data, out var migrateErrors))
                {
                    Debug.LogError("[SaveService] Migration failed: " + string.Join("; ", migrateErrors));
                    return false;
                }
                if (!SaveValidator.Validate(data, out var errors))
                {
                    Debug.LogError("[SaveService] Save invalid: " + string.Join("; ", errors));
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveService] Load failed (file kept as backup): {e.Message}");
                return false;
            }
        }

        public bool DeleteSave()
        {
            try
            {
                if (File.Exists(SavePath)) File.Delete(SavePath);
                TryDeleteTemp();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveService] Delete failed: {e.Message}");
                return false;
            }
        }

        private void TryDeleteTemp()
        {
            try { if (File.Exists(TempPath)) File.Delete(TempPath); } catch { /* best effort */ }
        }
    }
}
