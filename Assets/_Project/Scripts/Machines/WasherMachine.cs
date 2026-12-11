using BillionCansFactory.Cans;
using BillionCansFactory.Factory;
using UnityEngine;

namespace BillionCansFactory.Machines
{
    /// <summary>
    /// Washer: accepts Dirty cans and turns them Clean after one cycle
    /// (guide section 11). Accepts Sorted too: the line runs
    /// sort → wash, so sorted cans arrive in the Sorted state.
    /// </summary>
    public class WasherMachine : MachineBase
    {
        protected override MachinePort CreateInputPort() =>
            new MachinePort(PortType.Input,
                new[] { CanMaterial.Plastic, CanMaterial.Aluminum, CanMaterial.Glass, CanMaterial.Mixed,
                    CanMaterial.Coloured, CanMaterial.Damaged },
                new[] { CanState.Dirty, CanState.Sorted },
                inputBufferCapacity);

        protected override MachinePort CreateOutputPort() =>
            new MachinePort(PortType.Output,
                new[] { CanMaterial.Plastic, CanMaterial.Aluminum, CanMaterial.Glass, CanMaterial.Mixed,
                    CanMaterial.Coloured, CanMaterial.Damaged },
                new[] { CanState.Clean },
                outputBufferCapacity);


        protected override ProcessingBatch ProcessBatch(ProcessingBatch input)
        {
            return new ProcessingBatch(input.Material, CanState.Clean, input.Quantity, 1f);
        }
    }
}
