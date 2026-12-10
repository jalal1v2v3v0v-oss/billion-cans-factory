using System.Collections.Generic;
using BillionCansFactory.Cans;
using UnityEngine;

namespace BillionCansFactory.Factory
{
    public enum PortType { Input, Output }

    /// <summary>
    /// One input or output port of a machine (guide section 12).
    /// Declares which materials/states it accepts and how much its
    /// buffer holds. FactoryGraph only connects compatible ports.
    /// </summary>
    public class MachinePort
    {
        public PortType Type { get; }
        public CanMaterial[] AcceptedMaterials { get; }
        public CanState[] AcceptedStates { get; }
        public int BufferCapacity { get; private set; }

        /// <summary>Change the buffer size (Machine Capacity upgrade, Phase D).</summary>
        public void SetCapacity(int capacity) => BufferCapacity = Mathf.Max(1, capacity);

        private readonly Queue<ProcessingBatch> _buffer = new Queue<ProcessingBatch>();

        public MachinePort(PortType type, CanMaterial[] acceptedMaterials,
                           CanState[] acceptedStates, int bufferCapacity)
        {
            Type = type;
            AcceptedMaterials = acceptedMaterials ?? new CanMaterial[0];
            AcceptedStates = acceptedStates ?? new CanState[0];
            BufferCapacity = bufferCapacity;
        }

        public int Count => _buffer.Count;
        public bool IsFull => _buffer.Count >= BufferCapacity;
        public bool IsEmpty => _buffer.Count == 0;

        public bool Accepts(ProcessingBatch batch)
        {
            if (IsFull) return false;
            if (AcceptedMaterials.Length > 0 && System.Array.IndexOf(AcceptedMaterials, batch.Material) < 0)
                return false;
            if (AcceptedStates.Length > 0 && System.Array.IndexOf(AcceptedStates, batch.State) < 0)
                return false;
            return true;
        }

        public bool TryPush(ProcessingBatch batch)
        {
            if (!Accepts(batch)) return false;
            _buffer.Enqueue(batch);
            return true;
        }

        public bool TryPop(out ProcessingBatch batch)
        {
            if (_buffer.Count == 0) { batch = default; return false; }
            batch = _buffer.Dequeue();
            return true;
        }

        public bool TryPeek(out ProcessingBatch batch)
        {
            if (_buffer.Count == 0) { batch = default; return false; }
            batch = _buffer.Peek();
            return true;
        }

        /// <summary>Copy of the buffered batches, in order (save / load).</summary>
        public List<ProcessingBatch> Snapshot() => new List<ProcessingBatch>(_buffer);

        /// <summary>Replace the buffer contents (load). Trusts the save: it was validated first.</summary>
        public void Restore(IEnumerable<ProcessingBatch> batches)
        {
            _buffer.Clear();
            if (batches == null) return;
            foreach (var batch in batches)
            {
                if (_buffer.Count >= BufferCapacity) break;
                _buffer.Enqueue(batch);
            }
        }
    }
}
