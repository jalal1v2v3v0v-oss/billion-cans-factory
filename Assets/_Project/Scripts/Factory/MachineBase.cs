using System.Collections.Generic;
using BillionCansFactory.Audio;
using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Player;
using UnityEngine;

namespace BillionCansFactory.Factory
{
    /// <summary>
    /// Shared base for all machines. Handles ports, status, processing
    /// timer and the Blocked rule (output full = cannot work).
    /// Subclasses only implement the actual transform in ProcessBatch().
    ///
    /// Interaction (Phase C): every machine is an IInteractable. The
    /// default interaction shows its status line; Sorter and Packer
    /// override it (feed cans / sell packed cans). A status light (small
    /// sphere, assigned by GameplayBootstrap) mirrors the status in the
    /// world: green working, yellow idle, red blocked.
    ///
    /// Rejects: when ProcessBatch returns a Rejected batch, it is counted
    /// here at once (CanCounterService) and never enters a port — a
    /// rejected batch can neither block the line nor be lost.
    /// </summary>
    public abstract class MachineBase : MonoBehaviour, IFactoryMachine, IInteractable
    {
        [Header("Machine")]
        [SerializeField] protected string machineId = "machine";
        [SerializeField] protected string displayName = "Machine";
        [SerializeField] protected float processingTimeSeconds = 2f; // guide default: 2s per small batch
        [SerializeField] protected long batchSize = 5;
        [SerializeField] protected int inputBufferCapacity = 10;
        [SerializeField] protected int outputBufferCapacity = 10;

        protected MachinePort InputPort;
        protected MachinePort OutputPort;
        protected MachineStatus Status = MachineStatus.Idle;
        protected float ProcessingTimer;
        protected ProcessingBatch CurrentBatch;
        protected bool HasCurrentBatch;

        private MeshRenderer _statusLight;
        private bool _lightMaterialReady;

        /// <summary>Global processing-speed multiplier from the Processing Speed upgrade (Phase D). Default 1.</summary>
        public static float GlobalSpeedMultiplier = 1f;

        public string MachineId => machineId;
        public string DisplayName => displayName;
        public float Progress => HasCurrentBatch && EffectiveProcessingTime > 0f
            ? Mathf.Clamp01(ProcessingTimer / EffectiveProcessingTime) : 0f;
        public int InputCount => InputPort?.Count ?? 0;
        public int OutputCount => OutputPort?.Count ?? 0;
        public long BatchSize => batchSize;

        /// <summary>Batch D operator boost: 1 + 30% per operator
        /// stationed at this machine (WorkerManager owns the value).</summary>
        public float OperatorBoost = 1f;

        private float EffectiveProcessingTime =>
            processingTimeSeconds / Mathf.Max(0.1f,
                GlobalSpeedMultiplier * OperatorBoost);

        /// <summary>Raise both port capacities by `extra` slots (Machine Capacity upgrade, Phase D).</summary>
        public void ApplyBufferCapacity(int extra)
        {
            InputPort?.SetCapacity(inputBufferCapacity + extra);
            OutputPort?.SetCapacity(outputBufferCapacity + extra);
        }

        /// <summary>Set id, display name and cycle time (GameplayBootstrap).</summary>
        public void Configure(string id, string name, float processingTime)
        {
            machineId = id;
            displayName = name;
            processingTimeSeconds = Mathf.Max(0.1f, processingTime);
        }

        /// <summary>Assign the world status-light renderer (GameplayBootstrap).</summary>
        public void SetStatusLight(MeshRenderer lightRenderer)
        {
            _statusLight = lightRenderer;
            RefreshStatusLight();
        }

        public void RefreshStatusLight()
        {
            if (_statusLight == null) return;
            Color color = Status switch
            {
                MachineStatus.Working => Color.green,
                MachineStatus.Idle => Color.yellow,
                MachineStatus.Blocked => Color.red,
                MachineStatus.Broken => new Color(0.5f, 0f, 0f),
                MachineStatus.NoPower => new Color(1f, 0.5f, 0f),
                MachineStatus.Disabled => Color.gray,
                _ => Color.white,
            };
            // First refresh swaps in a Resources-template material:
            // the primitive's own material uses the error shader
            // (Standard is stripped from the player, builds #11-#13).
            if (!_lightMaterialReady)
            {
                _statusLight.material = DefaultMaterial.Tinted(color);
                _lightMaterialReady = true;
                return;
            }
            var mat = _statusLight.material;
            if (mat != null) mat.color = color;
        }

        /// <summary>One-line status for the HUD (name, state, progress, buffers).</summary>
        public string GetStatusLine()
        {
            string line = $"{DisplayName}: {Status} {Progress:P0} • In {InputCount} • Out {OutputCount}";
            string reason = GetBlockReason();
            if (!string.IsNullOrEmpty(reason)) line += $" — {reason}";
            return line;
        }

        // ---------- Interaction ----------

        public virtual string InteractionLabel => $"Check {DisplayName}";

        public virtual bool CanInteract(PlayerInventory inventory) => true;

        public virtual void Interact(PlayerInventory inventory)
        {
            GameEvents.RaiseToast(GetStatusLine());
        }

        // ---------- Buffers (save / load) ----------

        public List<ProcessingBatch> GetInputSnapshot() =>
            InputPort?.Snapshot() ?? new List<ProcessingBatch>();

        public List<ProcessingBatch> GetOutputSnapshot() =>
            OutputPort?.Snapshot() ?? new List<ProcessingBatch>();

        public bool TryGetCurrentBatch(out ProcessingBatch batch)
        {
            batch = CurrentBatch;
            return HasCurrentBatch;
        }

        public void RestoreBuffers(IEnumerable<ProcessingBatch> input, IEnumerable<ProcessingBatch> output)
        {
            InputPort?.Restore(input);
            OutputPort?.Restore(output);
            HasCurrentBatch = false;
            ProcessingTimer = 0f;
            SetStatus(InputPort != null && !InputPort.IsEmpty ? MachineStatus.Working : MachineStatus.Idle);
        }

        // ---------- Machine core ----------

        protected virtual void Awake()
        {
            InputPort = CreateInputPort();
            OutputPort = CreateOutputPort();
        }

        protected abstract MachinePort CreateInputPort();
        protected abstract MachinePort CreateOutputPort();

        /// <summary>Transform one finished batch into its output batch.</summary>
        protected abstract ProcessingBatch ProcessBatch(ProcessingBatch input);

        public virtual bool CanAccept(ProcessingBatch batch) =>
            Status != MachineStatus.Disabled && Status != MachineStatus.Broken
            && InputPort.Accepts(batch);

        public virtual bool TryEnqueue(ProcessingBatch batch)
        {
            if (!CanAccept(batch)) return false;
            return InputPort.TryPush(batch);
        }

        public virtual void TickProcessing(float deltaTime)
        {
            if (Status == MachineStatus.Disabled || Status == MachineStatus.Broken)
                return;

            if (!HasCurrentBatch)
            {
                if (OutputPort.IsFull) { SetStatus(MachineStatus.Blocked); return; }
                if (!InputPort.TryPop(out CurrentBatch)) { SetStatus(MachineStatus.Idle); return; }
                HasCurrentBatch = true;
                ProcessingTimer = 0f;
                SetStatus(MachineStatus.Working);
            }

            ProcessingTimer += deltaTime;
            if (ProcessingTimer < EffectiveProcessingTime) return;

            ProcessingBatch output = ProcessBatch(CurrentBatch);
            if (output.State == CanState.Rejected)
            {
                // Rejects never enter a port: count them here, at the
                // machine that refused them, so no can is ever lost.
                // (The old design pushed Rejected into an output port
                // that only accepted the transformed state, so the batch
                // could never leave and the machine blocked forever.)
                var counter = ServiceRegistry.Get<CanCounterService>();
                counter?.RegisterRejected(output.Quantity);
                GameEvents.RaiseToast($"Rejected {output.Quantity} can(s) — wrong type for this machine.");
                HasCurrentBatch = false;
                ProcessingTimer = 0f;
                SetStatus(InputPort.IsEmpty ? MachineStatus.Idle : MachineStatus.Working);
                return;
            }

            if (!OutputPort.TryPush(output))
            {
                // Output filled mid-cycle: keep the finished batch, wait.
                SetStatus(MachineStatus.Blocked);
                return;
            }

            HasCurrentBatch = false;
            ProcessingTimer = 0f;
            SetStatus(InputPort.IsEmpty ? MachineStatus.Idle : MachineStatus.Working);
            GameEvents.RaiseMachineBatchCompleted(machineId);
            AudioManager.PlayMachineDone();
        }

        public virtual bool TryDequeue(out ProcessingBatch batch) => OutputPort.TryPop(out batch);

        public virtual bool TryPeek(out ProcessingBatch batch) => OutputPort.TryPeek(out batch);

        public MachineStatus GetStatus() => Status;

        public string GetBlockReason()
        {
            if (Status == MachineStatus.Blocked) return "Output buffer is full.";
            if (Status == MachineStatus.NoPower) return "No power.";
            if (Status == MachineStatus.Broken) return "Broken — repair needed.";
            return string.Empty;
        }

        protected void SetStatus(MachineStatus newStatus)
        {
            if (Status == newStatus) return;
            Status = newStatus;
            RefreshStatusLight();
            GameEvents.RaiseMachineStatusChanged(machineId, newStatus);
        }

        protected virtual void Update() => TickProcessing(Time.deltaTime);
    }
}
