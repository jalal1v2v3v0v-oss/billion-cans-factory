using BillionCansFactory.Audio;
using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Economy;
using BillionCansFactory.Player;
using BillionCansFactory.Progression;
using BillionCansFactory.UI;
using UnityEngine;

namespace BillionCansFactory.World
{
    /// <summary>
    /// Phase D + content batch: the locked gate to a yard zone
    /// (South Yard, East Yard). Interacting shows the requirement
    /// (coins + processed cans); when affordable it spends the coins,
    /// unlocks the zone, removes the fence and reveals the richer
    /// pile. State survives save/load through UnlockService
    /// (SaveData.unlockedZones); RefreshState is called on load.
    /// The zone id/name come from the requirement, never hardcoded.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ZoneGate : MonoBehaviour, IInteractable
    {
        private UnlockService.ZoneRequirement _requirement;
        private GameObject _fence;
        private GameObject _pileGO;
        private Collider _gateCollider;

        public string InteractionLabel => IsUnlocked
            ? $"{_requirement?.DisplayName ?? "Yard"} (open)"
            : $"Unlock {_requirement?.DisplayName ?? "Yard"} — {_requirement?.CostMoney ?? 0} coins";

        public bool IsUnlocked =>
            _requirement != null &&
            (ServiceRegistry.Get<UnlockService>()?.IsUnlocked(_requirement.ZoneId) ?? false);

        public void Setup(UnlockService.ZoneRequirement requirement, GameObject fence, GameObject pileGO)
        {
            _requirement = requirement;
            _fence = fence;
            _pileGO = pileGO;
            _gateCollider = GetComponent<Collider>();
            RefreshState();
        }

        /// <summary>Show/hide fence and pile to match the unlock state.</summary>
        public void RefreshState()
        {
            bool open = IsUnlocked;
            if (_fence != null) _fence.SetActive(!open);
            if (_pileGO != null) _pileGO.SetActive(open);
            // Open gate must not block the path into the yard (the
            // East heap now sits beyond its gate).
            if (_gateCollider != null) _gateCollider.enabled = !open;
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
                long missingCoins = System.Math.Max(0,
                    _requirement.CostMoney - wallet.Balance);
                long missingProcessed = System.Math.Max(0,
                    _requirement.RequiredProcessed - counter.Processed);
                GameEvents.RaiseToast(Strings.ZoneNeeds(
                    _requirement.ZoneId, missingCoins, missingProcessed));
                return;
            }

            if (unlocks.TryUnlock(_requirement, wallet, counter))
            {
                GameEvents.RaiseZoneUnlocked(_requirement.ZoneId);
                RefreshState();
                GameEvents.RaiseToast(Strings.ZoneUnlocked(_requirement.ZoneId));
                AudioManager.PlayZoneUnlock(); // Batch G fanfare
                Haptics.Play();
            }
        }
    }
}
