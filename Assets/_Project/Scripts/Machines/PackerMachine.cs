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
        public override string InteractionLabel => "Sell packed cans";

        public override bool CanInteract(PlayerInventory inventory) => OutputCount > 0;

        public override void Interact(PlayerInventory inventory)
        {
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
                new[] { CanMaterial.Plastic, CanMaterial.Aluminum, CanMaterial.Glass, CanMaterial.Mixed },
                new[] { CanState.Crushed },
                inputBufferCapacity);

        protected override MachinePort CreateOutputPort() =>
            new MachinePort(PortType.Output,
                new[] { CanMaterial.Plastic, CanMaterial.Aluminum, CanMaterial.Glass, CanMaterial.Mixed },
                new[] { CanState.Packed },
                outputBufferCapacity);


        protected override ProcessingBatch ProcessBatch(ProcessingBatch input)
        {
            // One packed bundle per batch; quality bonus raises sell value.
            return new ProcessingBatch(input.Material, CanState.Packed, input.Quantity, Mathf.Min(1f, input.Quality + 0.1f));
        }
    }
}
