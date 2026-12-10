using BillionCansFactory.Audio;
using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Factory;
using BillionCansFactory.Player;
using UnityEngine;

namespace BillionCansFactory.Economy
{
    /// <summary>
    /// The manual sell point in the starting area (guide sections 3, 13).
    /// The player interacts with it; it sells everything carried that has
    /// a price. Dirty cans sell cheaper (cleanliness scales the price);
    /// unsellable cans (Rejected / Mixed) earn nothing and STAY in the
    /// bag — they are never silently deleted.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class SellPoint : MonoBehaviour, IInteractable
    {
        public string InteractionLabel => "Sell cans";

        private EconomyService _economy;
        private CanCounterService _counter;

        private void Awake()
        {
            _economy = ServiceRegistry.Get<EconomyService>();
            _counter = ServiceRegistry.Get<CanCounterService>();
        }

        public bool CanInteract(PlayerInventory inventory) =>
            inventory != null && inventory.CarriedCount > 0;

        public void Interact(PlayerInventory inventory)
        {
            if (_economy == null || inventory == null) return;

            long totalEarned = 0;
            long totalSold = 0;
            long unsellable = 0;

            // Walk backwards so removals don't shift later indices.
            // Only cans with a price leave the bag; the rest stay.
            for (int i = inventory.CarriedCount - 1; i >= 0; i--)
            {
                var can = inventory.Carried[i];
                float quality = 1f - can.Contamination;
                if (_economy.GetUnitPrice(can.Material, can.State, quality) <= 0)
                {
                    unsellable++;
                    continue;
                }
                if (!inventory.TryRemoveAt(i, out var removed)) continue;
                var batch = new ProcessingBatch(removed.Material, removed.State, 1, 1f - removed.Contamination);
                long earned = _economy.SellBatch(batch);
                totalEarned += earned;
                if (earned > 0) totalSold++;
            }

            if (totalSold > 0)
            {
                GameEvents.RaiseToast($"Sold {totalSold} cans for {totalEarned} coins.");
                AudioManager.PlayCoin();
                Haptics.Play();
            }
            else
            {
                GameEvents.RaiseToast("Nothing sellable in your bag.");
                AudioManager.PlayError();
            }
            if (unsellable > 0)
                GameEvents.RaiseToast($"{unsellable} can(s) stayed in your bag — they need sorting first.");
        }
    }
}
