using BillionCansFactory.Audio;
using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Economy;
using BillionCansFactory.Factory;
using BillionCansFactory.Player;
using UnityEngine;

namespace BillionCansFactory.Machines
{
    /// <summary>
    /// Packer: bundles a fixed number of Crushed units into one Packed bundle with a higher sell value (guide section 11).
    /// Interaction (Phase C): sell the packed output. Each dequeued
    /// batch is sold through EconomyService (which also registers the
    /// cans as processed), so the line's money loop closes here.
    /// </summary>
    public class PackerMachine : MachineBase
    {
        public override string InteractionLabel =>
            "Sell packed / upgrade";

        // Always interactable (Batch E): with packed output waiting
        // USE sells it; otherwise it opens the upgrade panel.
        public override bool CanInteract(PlayerInventory inventory) => true;

        public override void Interact(PlayerInventory inventory)
        {
            if (OutputCount <= 0)
            {
                base.Interact(inventory);
                return;
            }
            var economy = ServiceRegistry.Get<EconomyService>();
            if (economy == null) return;

            long totalEarned = 0;
            long totalSold = 0;
            while (TryDequeue(out ProcessingBatch batch))
            {
                totalEarned += economy.SellBatch(batch);
                totalSold += batch.Quantity;
            }

            if (totalSold > 0)
            {
                GameEvents.RaiseToast($"Sold {totalSold} packed cans for {totalEarned} coins.");
                AudioManager.PlayCoin();
                Haptics.Play();
            }
            else
                GameEvents.RaiseToast("No packed cans yet — the line is still working.");
        }

        protected override MachinePort CreateInputPort() =>
            new MachinePort(PortType.Input,
                new[] { CanMaterial.Plastic, CanMaterial.Aluminum, CanMaterial.Glass, CanMaterial.Mixed,
                    CanMaterial.Coloured, CanMaterial.Damaged },
                new[] { CanState.Crushed, CanState.Premium },
                inputBufferCapacity);

        protected override MachinePort CreateOutputPort() =>
            new MachinePort(PortType.Output,
                new[] { CanMaterial.Plastic, CanMaterial.Aluminum, CanMaterial.Glass, CanMaterial.Mixed,
                    CanMaterial.Coloured, CanMaterial.Damaged },
                new[] { CanState.Packed, CanState.Premium },
                outputBufferCapacity);


        protected override ProcessingBatch ProcessBatch(ProcessingBatch input)
        {
            // One packed bundle per batch; quality bonus raises sell
            // value. Premium batches stay Premium (x1.2 value, already
            // counted at manufacture) — packing must not downgrade or
            // double-count them.
            var state = input.State == CanState.Premium
                ? CanState.Premium : CanState.Packed;
            return new ProcessingBatch(input.Material, state,
                input.Quantity, Mathf.Min(1f, input.Quality + 0.1f))
            { Counted = input.Counted };
        }
    }
}
