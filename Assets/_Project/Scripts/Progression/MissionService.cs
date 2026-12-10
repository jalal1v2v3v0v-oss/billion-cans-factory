using System.Collections.Generic;
using BillionCansFactory.Core;

namespace BillionCansFactory.Progression
{
    /// <summary>
    /// Tracks the active mission, its progress and completion (guide 14).
    /// Progress is reported by systems (counter, economy, upgrades) — the
    /// service never reads the pile or the wallet directly.
    /// </summary>
    public class MissionService
    {
        private readonly Dictionary<string, long> _progress = new Dictionary<string, long>();
        private readonly HashSet<string> _completed = new HashSet<string>();

        public MissionDefinition ActiveMission { get; private set; }
        public event System.Action<MissionDefinition> OnMissionCompleted;

        public void SetActiveMission(MissionDefinition mission)
        {
            ActiveMission = mission;
            GameEvents.RaiseMissionUpdated(mission?.missionId ?? string.Empty);
        }

        public long GetProgress(string missionId) =>
            _progress.TryGetValue(missionId, out long value) ? value : 0;

        public bool IsCompleted(string missionId) => _completed.Contains(missionId);

        /// <summary>Add progress toward a mission; completes it (once) at the target.</summary>
        public bool AddProgress(MissionDefinition mission, long amount)
        {
            if (mission == null || amount <= 0 || IsCompleted(mission.missionId)) return false;
            long next = GetProgress(mission.missionId) + amount;
            _progress[mission.missionId] = next;
            GameEvents.RaiseMissionUpdated(mission.missionId);
            if (next >= mission.targetAmount)
            {
                _completed.Add(mission.missionId);
                OnMissionCompleted?.Invoke(mission);
                return true;
            }
            return false;
        }

        public Dictionary<string, long> SnapshotProgress() => new Dictionary<string, long>(_progress);
        public HashSet<string> SnapshotCompleted() => new HashSet<string>(_completed);

        public void Restore(Dictionary<string, long> progress, HashSet<string> completed)
        {
            _progress.Clear();
            _completed.Clear();
            if (progress != null) foreach (var p in progress) _progress[p.Key] = p.Value;
            if (completed != null) foreach (var id in completed) _completed.Add(id);
        }
    }
}
