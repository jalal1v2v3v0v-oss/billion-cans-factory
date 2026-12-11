using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Factory;

namespace BillionCansFactory.Machines
{
    /// <summary>
    /// Batch C recycle → Premium manufacture: crushed cans become a
    /// Premium product worth contents x1.2 (V2.1 doc correction —
    /// NOT x10, which double-counted the cans inside a cube).
    ///
    /// Billion counting: Premium cans count at MANUFACTURE, not at
    /// sale (doc). ProcessBatch registers them processed here and
    /// marks the batch Counted so EconomyService.SellBatch does not
    /// count them a second time. The inventory equation still holds:
    /// RegisterProcessed only moves InTransit → Processed.
    ///
    /// Glass never reaches here (crusher rejects it); every crushed
    /// material — including Coloured and Damaged — can be recycled.
    /// </summary>
    public class RecycleMachine : MachineBase
    {
        protected override MachinePort CreateInputPort() =>
            new MachinePort(PortType.Input,
                new[] { CanMaterial.Plastic, CanMaterial.Aluminum,
                    CanMaterial.Glass, CanMaterial.Mixed,
                    CanMaterial.Coloured, CanMaterial.Damaged },
                new[] { CanState.Crushed },
                inputBufferCapacity);

        protected override MachinePort CreateOutputPort() =>
            new MachinePort(PortType.Output,
                new[] { CanMaterial.Plastic, CanMaterial.Aluminum,
                    CanMaterial.Glass, CanMaterial.Mixed,
                    CanMaterial.Coloured, CanMaterial.Damaged },
                new[] { CanState.Premium },
                outputBufferCapacity);

        protected override ProcessingBatch ProcessBatch(ProcessingBatch input)
        {
            var counter = ServiceRegistry.Get<CanCounterService>();
            counter?.RegisterProcessed(input.Quantity);
            return new ProcessingBatch(input.Material, CanState.Premium,
                input.Quantity, 1f) { Counted = true };
        }
    }
}
