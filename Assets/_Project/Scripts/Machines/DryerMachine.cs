using BillionCansFactory.Cans;
using BillionCansFactory.Factory;
using UnityEngine;

namespace BillionCansFactory.Machines
{
    /// <summary>
    /// Dryer: receives Clean (wet) cans and makes them ready for the next stage (guide section 11).
    /// </summary>
    public class DryerMachine : MachineBase
    {
        protected override MachinePort CreateInputPort() =>
            new MachinePort(PortType.Input,
                new[] { CanMaterial.Plastic, CanMaterial.Aluminum, CanMaterial.Glass, CanMaterial.Mixed,
                    CanMaterial.Coloured, CanMaterial.Damaged },
                new[] { CanState.Clean },
                inputBufferCapacity);

        protected override MachinePort CreateOutputPort() =>
            new MachinePort(PortType.Output,
                new[] { CanMaterial.Plastic, CanMaterial.Aluminum, CanMaterial.Glass, CanMaterial.Mixed,
                    CanMaterial.Coloured, CanMaterial.Damaged },
                new[] { CanState.Clean },
                outputBufferCapacity);


        protected override ProcessingBatch ProcessBatch(ProcessingBatch input)
        {
            // Drying keeps the Clean state but restores full quality.
            return new ProcessingBatch(input.Material, CanState.Clean, input.Quantity, 1f);
        }
    }
}
