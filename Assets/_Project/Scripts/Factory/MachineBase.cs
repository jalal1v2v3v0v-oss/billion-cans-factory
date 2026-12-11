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

        // Batch E per-machine upgrades: level 0..5, +20% speed and
        // +2 buffer slots per level, bought at the machine itself
        // (MachineUpgradePanel). LineIndex is the position among the
        // six real machines (conveyors -1 = not upgradeable) and
        // scales the price: later machines cost more.
        public const int MaxUpgradeLevel = 5;
        private int _upgradeLevel;
        private int _lineIndex = -1;
        private int _globalBufferExtra;
        private readonly List<GameObject> _levelPips =
            new List<GameObject>();
        private GameObject _levelBand;

        /// <summary>Batch E: a real machine was used with nothing to
        /// feed/sell — open its upgrade panel (GameplayBootstrap
        /// subscribes; Sorter/Packer feed/sell first when they can).</summary>
        public static System.Action<MachineBase> OnUpgradePanelRequested;

        /// <summary>Global processing-speed multiplier from the Processing Speed upgrade (Phase D). Default 1.</summary>
        public static float GlobalSpeedMultiplier = 1f;

        public string MachineId => machineId;
        public string DisplayName => displayName;
        public float Progress => HasCurrentBatch && EffectiveProcessingTime > 0f
            ? Mathf.Clamp01(ProcessingTimer / EffectiveProcessingTime) : 0f;
        public int InputCount => InputPort?.Count ?? 0;
        public int OutputCount => OutputPort?.Count ?? 0;
        public long BatchSize => batchSize;
        public int UpgradeLevel => _upgradeLevel;
        public bool IsUpgradeable => _lineIndex >= 0;
        public bool IsMaxUpgrade => _upgradeLevel >= MaxUpgradeLevel;
        /// <summary>Speed from this machine's own level: x1.2/level.</summary>
        public float UpgradeSpeedMultiplier =>
            Mathf.Pow(1.2f, _upgradeLevel);
        public float SpeedMultiplierAt(int level) =>
            Mathf.Pow(1.2f, Mathf.Clamp(level, 0, MaxUpgradeLevel));
        public int BufferCapacity =>
            InputPort != null ? InputPort.BufferCapacity
                : inputBufferCapacity + _globalBufferExtra +
                  _upgradeLevel * 2;
        public int BufferCapacityAt(int level) =>
            inputBufferCapacity + _globalBufferExtra +
            Mathf.Clamp(level, 0, MaxUpgradeLevel) * 2;
        /// <summary>Seconds per batch at current level, including the
        /// global speed upgrade and operator boost.</summary>
        public float EffectiveCycleSeconds => EffectiveProcessingTime;
        public float CycleSecondsAt(int level) =>
            processingTimeSeconds / Mathf.Max(0.1f,
                GlobalSpeedMultiplier * OperatorBoost *
                SpeedMultiplierAt(level));

        /// <summary>Cost of the next level (0 when maxed). Base by
        /// line position (sorter 120 ... packer 550), x1.8 per level,
        /// rounded to 10 coins.</summary>
        public long NextUpgradeCost
        {
            get
            {
                if (!IsUpgradeable || IsMaxUpgrade) return 0;
                long[] bases = { 120, 180, 240, 320, 420, 550 };
                double raw = bases[Mathf.Clamp(_lineIndex, 0, 5)] *
                    System.Math.Pow(1.8, _upgradeLevel);
                return (long)System.Math.Round(raw / 10.0) * 10;
            }
        }

        public void SetLineIndex(int index) => _lineIndex = index;

        /// <summary>Set the upgrade level (panel purchase, save load,
        /// prestige reset) and refresh buffers + level visuals.</summary>
        public void SetUpgradeLevel(int level)
        {
            _upgradeLevel = Mathf.Clamp(level, 0, MaxUpgradeLevel);
            RefreshBufferCapacity();
            RefreshLevelVisuals();
        }

        /// <summary>Level pips + accent band built by
        /// GameplayBootstrap; one gold pip lights per level.</summary>
        public void SetLevelVisuals(List<GameObject> pips, GameObject band)
        {
            _levelPips.Clear();
            if (pips != null) _levelPips.AddRange(pips);
            _levelBand = band;
            RefreshLevelVisuals();
        }

        private void RefreshLevelVisuals()
        {
            for (int i = 0; i < _levelPips.Count; i++)
                if (_levelPips[i] != null)
                    _levelPips[i].SetActive(i < _upgradeLevel);
            if (_levelBand != null)
                _levelBand.SetActive(_upgradeLevel > 0);
        }

        private void RefreshBufferCapacity()
        {
            int extra = _globalBufferExtra + _upgradeLevel * 2;
            InputPort?.SetCapacity(inputBufferCapacity + extra);
            OutputPort?.SetCapacity(outputBufferCapacity + extra);
        }

        /// <summary>Batch D operator boost: 1 + 30% per operator
        /// stationed at this machine (WorkerManager owns the value).</summary>
        public float OperatorBoost = 1f;

        private float EffectiveProcessingTime =>
            processingTimeSeconds / Mathf.Max(0.1f,
                GlobalSpeedMultiplier * OperatorBoost *
                UpgradeSpeedMultiplier);

        /// <summary>Raise both port capacities by `extra` slots (Machine Capacity upgrade, Phase D).</summary>
        public void ApplyBufferCapacity(int extra)
        {
            // Global Machine Capacity upgrade; stacks with this
            // machine's own Batch E level bonus (+2/level).
            _globalBufferExtra = extra;
            RefreshBufferCapacity();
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

        public virtual string InteractionLabel => IsUpgradeable
            ? $"Upgrade {DisplayName} Lv {_upgradeLevel}"
            : $"Check {DisplayName}";

        public virtual bool CanInteract(PlayerInventory inventory) => true;

        public virtual void Interact(PlayerInventory inventory)
        {
            // Batch E: real machines open their upgrade panel;
            // conveyors keep the plain status toast.
            if (IsUpgradeable && OnUpgradePanelRequested != null)
                OnUpgradePanelRequested.Invoke(this);
            else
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
