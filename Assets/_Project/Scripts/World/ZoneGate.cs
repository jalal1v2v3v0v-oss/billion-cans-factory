using BillionCansFactory.Audio;
using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Economy;
using BillionCansFactory.Player;
using BillionCansFactory.Progression;
using UnityEngine;

namespace BillionCansFactory.World
{
    /// <summary>
    /// Phase D: the locked gate to the South Yard. Interacting shows the
    /// requirement (coins + processed cans); when affordable it spends the
    /// coins, unlocks the zone, removes the fence and reveals the second,
    /// richer pile. State survives save/load through UnlockService
    /// (SaveData.unlockedZones); RefreshState is called on load.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ZoneGate : MonoBehaviour, IInteractable
    {
        private UnlockService.ZoneRequirement _requirement;
        private GameObject _fence;
        private GameObject _pileGO;

        public string InteractionLabel => IsUnlocked
            ? "South Yard (open)"
            : $"Unlock South Yard — {_requirement?.CostMoney ?? 0} coins";

        public bool IsUnlocked =>
            ServiceRegistry.Get<UnlockService>()?.IsUnlocked("south_yard") ?? false;

        public void Setup(UnlockService.ZoneRequirement requirement, GameObject fence, GameObject pileGO)
        {
            _requirement = requirement;
            _fence = fence;
            _pileGO = pileGO;
            RefreshState();
        }

        /// <summary>Show/hide fence and pile to match the unlock state.</summary>
        public void RefreshState()
        {
            bool open = IsUnlocked;
            if (_fence != null) _fence.SetActive(!open);
            if (_pileGO != null) _pileGO.SetActive(open);
        }

        public bool CanInteract(PlayerInventory inventory) => !IsUnlocked;

        public void Interact(PlayerInventory inventory)
        {
            var unlocks = ServiceRegistry.Get<UnlockService>();
            var wallet = ServiceRegistry.Get<Wallet>();
            var counter = ServiceRegistry.Get<CanCounterService>();
            if (unlocks == null || wallet == null || counter == null || _requirement == null) return;
            if (unlocks.IsUnlocked(_requirement.ZoneId)) { RefreshState(); return; }

            if (!unlocks.CanUnlock(_requirement, wallet.Balance, counter.Processed))
            {
                long missingCoins = _requirement.CostMoney - wallet.Balance;
                long missingProcessed = _requirement.RequiredProcessed - counter.Processed;
                string need = string.Empty;
                if (missingCoins > 0) need += $"{missingCoins} more coins";
                if (missingProcessed > 0) need += (need.Length > 0 ? " and " : "") + $"{missingProcessed} more processed cans";
                GameEvents.RaiseToast($"South Yard needs {need}.");
                return;
            }

            if (unlocks.TryUnlock(_requirement, wallet, counter))
            {
                GameEvents.RaiseZoneUnlocked(_requirement.ZoneId);
                RefreshState();
                GameEvents.RaiseToast("South Yard unlocked! A richer pile awaits.");
                AudioManager.PlayUnlock();
                Haptics.Play();
            }
        }
    }
}
