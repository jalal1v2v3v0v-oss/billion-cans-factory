using BillionCansFactory.Cans;
using BillionCansFactory.Factory;
using UnityEngine;

namespace BillionCansFactory.Machines
{
    /// <summary>
    /// Crusher: turns suitable cans into Crushed. Glass is refused unless the machine is built to allow it (guide section 11).
    /// Accepts Clean (washed) and Sorted (unwashed) input: the line runs wash → crush.
    /// </summary>
    public class CrusherMachine : MachineBase
    {
        protected override MachinePort CreateInputPort() =>
            new MachinePort(PortType.Input,
                new[] { CanMaterial.Plastic, CanMaterial.Aluminum, CanMaterial.Glass, CanMaterial.Mixed,
                    CanMaterial.Coloured, CanMaterial.Damaged },
                new[] { CanState.Clean, CanState.Sorted },
                inputBufferCapacity);

        protected override MachinePort CreateOutputPort() =>
            new MachinePort(PortType.Output,
                new[] { CanMaterial.Plastic, CanMaterial.Aluminum, CanMaterial.Glass, CanMaterial.Mixed,
                    CanMaterial.Coloured, CanMaterial.Damaged },
                new[] { CanState.Crushed },
                outputBufferCapacity);


        protected override ProcessingBatch ProcessBatch(ProcessingBatch input)
        {
            if (input.Material == CanMaterial.Glass)
            {
                // Glass must not be crushed by this machine: reject, do not lose.
                return new ProcessingBatch(input.Material, CanState.Rejected, input.Quantity, 0f);
            }
            return new ProcessingBatch(input.Material, CanState.Crushed, input.Quantity, input.Quality);
        }
    }
}
