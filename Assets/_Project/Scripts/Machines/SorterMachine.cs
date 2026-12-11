using System.Collections.Generic;
using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Factory;
using BillionCansFactory.Player;
using UnityEngine;

namespace BillionCansFactory.Machines
{
    /// <summary>
    /// Sorter: reads a can's material and routes it. Unknown/mixed input goes to the Rejected stream (guide section 11).
    /// Interaction (Phase C): feed cans from the bag. Cans are deposited
    /// grouped by material, up to one batch per material, so a mixed bag
    /// does not become one rejected Mixed batch.
    /// </summary>
    public class SorterMachine : MachineBase
    {
        public override string InteractionLabel =>
            "Feed sorter / upgrade";

        // Always interactable (Batch E): with cans in the bag USE
        // feeds the sorter; empty-handed it opens the upgrade panel.
        public override bool CanInteract(PlayerInventory inventory) => true;

        public override void Interact(PlayerInventory inventory)
        {
            if (inventory == null || inventory.CarriedCount <= 0)
            {
                base.Interact(inventory);
                return;
            }
            int deposited = 0;

            // Group by material so each batch is single-material (the
            // sorter routes by material; a mixed batch is rejected).
            var materials = new HashSet<CanMaterial>();
            foreach (var can in inventory.Carried) materials.Add(can.Material);

            foreach (var material in materials)
            {
                var taken = new List<CanInstanceData>();
                for (int i = inventory.CarriedCount - 1; i >= 0 && taken.Count < BatchSize; i--)
                {
                    if (inventory.Carried[i].Material != material) continue;
                    if (inventory.TryRemoveAt(i, out var can)) taken.Add(can);
                }
                if (taken.Count == 0) continue;

                float quality = 0f;
                foreach (var can in taken) quality += 1f - can.Contamination;
                quality /= taken.Count;

                var batch = new ProcessingBatch(material, CanState.Dirty, taken.Count, quality);
                if (!TryEnqueue(batch))
                {
                    // Input full: put the cans back — never lose them.
                    foreach (var can in taken) inventory.TryAdd(can, out _);
                    GameEvents.RaiseToast("Sorter input is full.");
                    break;
                }
                deposited += taken.Count;
            }

            if (deposited > 0)
            {
                GameEvents.RaiseCansFed(deposited);
                GameEvents.RaiseToast($"Fed {deposited} can(s) into the sorter.");
            }
        }

        protected override MachinePort CreateInputPort() =>
            new MachinePort(PortType.Input,
                new[] { CanMaterial.Plastic, CanMaterial.Aluminum, CanMaterial.Glass, CanMaterial.Mixed,
                    CanMaterial.Coloured, CanMaterial.Damaged },
                new[] { CanState.Dirty, CanState.Clean },
                inputBufferCapacity);

        protected override MachinePort CreateOutputPort() =>
            new MachinePort(PortType.Output,
                new[] { CanMaterial.Plastic, CanMaterial.Aluminum, CanMaterial.Glass, CanMaterial.Mixed,
                    CanMaterial.Coloured, CanMaterial.Damaged },
                new[] { CanState.Sorted },
                outputBufferCapacity);


        protected override ProcessingBatch ProcessBatch(ProcessingBatch input)
        {
            if (input.Material == CanMaterial.Mixed)
            {
                // Mixed/unknown cans are rejected, never silently lost.
                return new ProcessingBatch(input.Material, CanState.Rejected, input.Quantity, 0f);
            }
            return new ProcessingBatch(input.Material, CanState.Sorted, input.Quantity, input.Quality);
        }
    }
}
