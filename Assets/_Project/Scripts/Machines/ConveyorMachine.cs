using BillionCansFactory.Cans;
using BillionCansFactory.Factory;
using UnityEngine;

namespace BillionCansFactory.Machines
{
    /// <summary>
    /// Conveyor: moves batches between ports. Supports stop/start, speed
    /// and jam (blocked) state (guide section 11). It does not transform
    /// the batch — it only transports it.
    /// </summary>
    public class ConveyorMachine : MachineBase
    {
        [Header("Conveyor")]
        [SerializeField] private float beltSpeed = 2f;
        [SerializeField] private bool running = true;

        /// <summary>Global belt-speed multiplier from the Conveyor Speed upgrade (Phase D). Default 1.</summary>
        public static float BeltSpeedMultiplier = 1f;

        public float BeltSpeed => beltSpeed;
        public bool Running => running;

        public void SetRunning(bool value)
        {
            running = value;
            if (!running) SetStatus(Core.MachineStatus.Disabled);
            else SetStatus(Core.MachineStatus.Idle);
        }

        protected override MachinePort CreateInputPort() =>
            new MachinePort(PortType.Input,
                new[] { CanMaterial.Plastic, CanMaterial.Aluminum, CanMaterial.Glass, CanMaterial.Mixed,
                    CanMaterial.Coloured, CanMaterial.Damaged },
                new[] { CanState.Dirty, CanState.Clean, CanState.Sorted, CanState.Crushed, CanState.Packed, CanState.Premium },
                inputBufferCapacity);

        protected override MachinePort CreateOutputPort() =>
            new MachinePort(PortType.Output,
                new[] { CanMaterial.Plastic, CanMaterial.Aluminum, CanMaterial.Glass, CanMaterial.Mixed,
                    CanMaterial.Coloured, CanMaterial.Damaged },
                new[] { CanState.Dirty, CanState.Clean, CanState.Sorted, CanState.Crushed, CanState.Packed, CanState.Premium },
                outputBufferCapacity);

        public override void TickProcessing(float deltaTime)
        {
            if (!running) return;
            // Conveyor "processing" is just transit time scaled by belt speed.
            base.TickProcessing(deltaTime * Mathf.Max(0.1f, beltSpeed * BeltSpeedMultiplier));
        }

        protected override ProcessingBatch ProcessBatch(ProcessingBatch input) => input;
    }
}
