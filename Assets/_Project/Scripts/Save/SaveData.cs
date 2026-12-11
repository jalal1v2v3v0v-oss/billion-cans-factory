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

        // Workers (content batch): cans in workers' hands at save
        // time. They are already inside collected/inTransit; on load
        // they return to the pile so no can is stranded. Additive
        // field with a safe default — old saves load as 0.
        public long workerCarriedCans;

        // Batch A lifetime statistics (additive; old saves load 0).
        public long totalEarned;
        public long totalCollected;
        public double playtimeSeconds;

        // Batch D (additive; old saves load 0/empty): prestige level
        // + processed-baseline for the next prestige, operator-worker
        // count, and packed/premium batches stored on pallets at the
        // loading dock (already inside inTransit — restoring them
        // must not move any counter).
        public int prestigeLevel;
        public long processedAtLastPrestige;
        public int operatorCount;
        public List<SaveMachineEntry> storageBatches = new List<SaveMachineEntry>();

        // Batch E (additive; old saves load empty/zero): per-machine
        // upgrade levels (upgradeId = machine id, entry list because
        // JsonUtility skips Dictionary) and the company contract
        // (state 0 none / 1 offered / 2 active; material -1 = packed/
        // premium output contract; seconds left ticks in-game only).
        public List<SaveUpgradeEntry> machineUpgradeEntries =
            new List<SaveUpgradeEntry>();
        public int contractState;
        public int contractMaterial = -1;
        public long contractTarget;
        public long contractProgress;
        public long contractReward;
        public float contractSecondsLeft;

        // Batch F (additive; old saves load 0 = unseeded, seeded
        // silently from lifetime processed on load): factory level
        // + XP inside the level. Perks derive from level; prestige
        // never resets either field.
        public int factoryLevel;
        public long factoryXp;

        // Player
        public float[] playerPosition = new float[3];
        public List<SaveCanEntry> carriedCans = new List<SaveCanEntry>();

        // Progression. NOTE: JsonUtility does not serialize
        // Dictionary fields at all — the dictionaries below never
        // reached the save file. The entry lists are the persisted
        // form (content batch); GameplayBootstrap mirrors the
        // dictionaries into them on save and reads them back on load,
        // falling back to the dictionaries for any save that has them.
        public Dictionary<string, int> upgradeLevels = new Dictionary<string, int>();
        public List<SaveUpgradeEntry> upgradeLevelEntries = new List<SaveUpgradeEntry>();
        public List<string> unlockedZones = new List<string>();
        public Dictionary<string, long> missionProgress = new Dictionary<string, long>();
        public List<SaveMissionEntry> missionProgressEntries = new List<SaveMissionEntry>();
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
        public class SaveUpgradeEntry
        {
            public string upgradeId;
            public int level;
        }

        [Serializable]
        public class SaveMissionEntry
        {
            public string missionId;
            public long progress;
        }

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
            // Batch C: Premium already counted at manufacture.
            public bool counted;
        }
    }
}
