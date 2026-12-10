using System;

namespace BillionCansFactory.Core
{
    /// <summary>
    /// Central, decoupled event bus for cross-system communication.
    /// Systems publish here; UI and other systems subscribe here.
    /// No system may modify counters or the wallet from a UI event handler:
    /// events are notifications only, never the source of truth.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<GameState> OnGameStateChanged;
        public static event Action<long> OnBalanceChanged;
        public static event Action<long, long> OnCarriedChanged; // carried, capacity
        public static event Action<long> OnTotalProcessedChanged;
        public static event Action<string> OnToastMessage;
        public static event Action<string> OnInteractionPromptChanged; // null/empty = hide
        public static event Action<string> OnMissionUpdated; // mission id
        public static event Action<string, MachineStatus> OnMachineStatusChanged;
        public static event Action<long> OnCansFed; // cans fed into the sorter (Phase D)
        public static event Action<string> OnUpgradePurchased; // upgrade id (Phase D)
        public static event Action<string> OnZoneUnlocked; // zone id (Phase D)
        public static event Action<string> OnMachineBatchCompleted; // machine id (Phase E)

        public static void RaiseGameStateChanged(GameState state) => OnGameStateChanged?.Invoke(state);
        public static void RaiseBalanceChanged(long balance) => OnBalanceChanged?.Invoke(balance);
        public static void RaiseCarriedChanged(long carried, long capacity) => OnCarriedChanged?.Invoke(carried, capacity);
        public static void RaiseTotalProcessedChanged(long total) => OnTotalProcessedChanged?.Invoke(total);
        public static void RaiseToast(string message) => OnToastMessage?.Invoke(message);
        public static void RaiseInteractionPrompt(string text) => OnInteractionPromptChanged?.Invoke(text);
        public static void RaiseMissionUpdated(string missionId) => OnMissionUpdated?.Invoke(missionId);
        public static void RaiseMachineStatusChanged(string machineId, MachineStatus status) =>
            OnMachineStatusChanged?.Invoke(machineId, status);
        public static void RaiseCansFed(long count) => OnCansFed?.Invoke(count);
        public static void RaiseUpgradePurchased(string upgradeId) => OnUpgradePurchased?.Invoke(upgradeId);
        public static void RaiseZoneUnlocked(string zoneId) => OnZoneUnlocked?.Invoke(zoneId);
        public static void RaiseMachineBatchCompleted(string machineId) => OnMachineBatchCompleted?.Invoke(machineId);
    }
}
