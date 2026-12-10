using System;
using System.Collections.Generic;

namespace BillionCansFactory.Save
{
    /// <summary>
    /// Everything persisted between sessions (guide section 16).
    /// Plain serializable data only — no Unity objects, no GameObjects.
    /// saveVersion drives migration; bump it whenever this shape changes.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 2;

        public int saveVersion = CurrentVersion;
        public long savedAtUnixSeconds;

        // Economy & counters
        public long balance;
        public long totalGenerated;
        public long remaining;
        public long collected;
        public long processed;
        public long rejected;
        public long inTransit;

        // Player
        public float[] playerPosition = new float[3];
        public List<SaveCanEntry> carriedCans = new List<SaveCanEntry>();

        // Progression
        public Dictionary<string, int> upgradeLevels = new Dictionary<string, int>();
        public List<string> unlockedZones = new List<string>();
        public Dictionary<string, long> missionProgress = new Dictionary<string, long>();
        public List<string> completedMissions = new List<string>();
        public string activeMissionId = "";

        // Machines (Phase C): buffered batches per machine, so cans inside
        // the line survive a save/load. A mid-cycle batch is saved as an
        // input entry and re-processed from scratch on load.
        public List<SaveMachineEntry> machineBuffers = new List<SaveMachineEntry>();

        // Settings (touch only — mobile-only guide, section 7)
        public float masterVolume = 1f;
        public float musicVolume = 0.8f;
        public bool muted;
        public int qualityLevel = 1; // 0 Low, 1 Medium, 2 High (Phase E)
        public float touchSensitivity = 1f;
        public bool invertY;
        public bool hapticsEnabled = true;
        public bool cameraShakeEnabled = true;
        public int language = 1; // 0 English, 1 Arabic

        [Serializable]
        public class SaveCanEntry
        {
            public int material;
            public int state;
            public float contamination;
        }

        [Serializable]
        public class SaveMachineEntry
        {
            public string machineId;
            public int material;
            public int state;
            public long quantity;
            public float quality;
            public bool isInput;
        }
    }
}
