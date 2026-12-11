using System.Collections.Generic;
using BillionCansFactory.Audio;
using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Economy;
using BillionCansFactory.Player;
using BillionCansFactory.Progression;
using BillionCansFactory.UI;
using BillionCansFactory.VFX;
using UnityEngine;

namespace BillionCansFactory.World
{
    /// <summary>
    /// The locked gate to a yard zone (South/East/West/North).
    /// Interacting shows the requirement (coins + processed cans);
    /// when affordable it spends the coins and unlocks the zone.
    /// State survives save/load through UnlockService
    /// (SaveData.unlockedZones); RefreshState is called on load and
    /// on prestige. The zone id/name come from the requirement,
    /// never hardcoded.
    ///
    /// Map-fix batch (user: make it a complete map, invisible
    /// boundary confining the character): the yard is fully dressed
    /// and its heap VISIBLE from the start, locked or not — buying
    /// a zone no longer makes land/heap appear. What changes on
    /// purchase: the gate rails open, the invisible enclosure
    /// blockers around the yard switch off, the heap becomes
    /// collectible (CanWorldSpawner.SetZoneId guards collection
    /// while locked), and the gate sign drops its price. The fence
    /// itself stays up either way, so the map always reads finished.
    /// A blocker shared by two yards (the South/East border) stays
    /// on while EITHER owner is locked.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ZoneGate : MonoBehaviour, IInteractable
    {
        private UnlockService.ZoneRequirement _requirement;
        private GameObject _gateFill;
        private GameObject _pileGO;
        private Collider _gateCollider;
        private Collider _pileCollider;
        private TextMesh _sign;
        private string _lockedSignText;
        private string _openSignText;
        private readonly List<Collider> _blockers =
            new List<Collider>();

        // Shared-border blockers: a collider owned by two gates is
        // enabled while any owner is locked.
        private static readonly Dictionary<Collider, HashSet<ZoneGate>>
            BlockerOwners =
                new Dictionary<Collider, HashSet<ZoneGate>>();

        public string InteractionLabel => IsUnlocked
            ? $"{_requirement?.DisplayName ?? "Yard"} (open)"
            : $"Unlock {_requirement?.DisplayName ?? "Yard"} — {_requirement?.CostMoney ?? 0} coins";

        public bool IsUnlocked =>
            _requirement != null &&
            (ServiceRegistry.Get<UnlockService>()?.IsUnlocked(_requirement.ZoneId) ?? false);

        public void Setup(UnlockService.ZoneRequirement requirement,
            GameObject gateFill, GameObject pileGO,
            IEnumerable<Collider> blockers = null,
            TextMesh sign = null, string lockedSignText = null,
            string openSignText = null)
        {
            _requirement = requirement;
            _gateFill = gateFill;
            _pileGO = pileGO;
            _sign = sign;
            _lockedSignText = lockedSignText;
            _openSignText = openSignText;
            _gateCollider = GetComponent<Collider>();
            _pileCollider = pileGO != null
                ? pileGO.GetComponent<Collider>() : null;
            if (blockers != null)
            {
                foreach (var blocker in blockers)
                {
                    if (blocker == null) continue;
                    _blockers.Add(blocker);
                    if (!BlockerOwners.TryGetValue(blocker,
                            out var owners))
                    {
                        owners = new HashSet<ZoneGate>();
                        BlockerOwners[blocker] = owners;
                    }
                    owners.Add(this);
                }
            }
            RefreshState();
        }

        /// <summary>Match gate/heap/blockers/sign to the unlock state.
        /// The heap stays visible either way (complete map); only its
        /// collectibility and the enclosure change.</summary>
        public void RefreshState()
        {
            bool open = IsUnlocked;
            if (_gateFill != null) _gateFill.SetActive(!open);
            if (_pileGO != null && !_pileGO.activeSelf)
                _pileGO.SetActive(true);
            // Locked heap must not swallow the gate raycast or be
            // collected through the fence; spawner also guards.
            if (_pileCollider != null) _pileCollider.enabled = open;
            // Open gate must not block the path into the yard (the
            // East heap sits beyond its gate).
            if (_gateCollider != null) _gateCollider.enabled = !open;
            foreach (var blocker in _blockers)
            {
                if (blocker == null) continue;
                bool anyLocked = false;
                if (BlockerOwners.TryGetValue(blocker, out var owners))
                    foreach (var owner in owners)
                        if (!owner.IsUnlocked) { anyLocked = true; break; }
                blocker.enabled = anyLocked;
            }
            if (_sign != null)
            {
                string text = open ? _openSignText : _lockedSignText;
                if (!string.IsNullOrEmpty(text)) _sign.text = text;
            }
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
                // Opening moment: gold burst over the gate (the yard
                // itself was already there, dressed and waiting).
                PolishFx.Burst(transform.position + Vector3.up * 1.6f,
                    new Color(1f, 0.82f, 0.25f), count: 30,
                    speed: 3f, size: 0.24f, life: 1.1f);
                GameEvents.RaiseToast(Strings.ZoneUnlocked(_requirement.ZoneId));
                AudioManager.PlayZoneUnlock(); // Batch G fanfare
                Haptics.Play();
            }
        }
    }
}
