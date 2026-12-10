using System.Collections.Generic;
using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using UnityEngine;

namespace BillionCansFactory.Player
{
    /// <summary>
    /// The player's bag (guide section 10). Numeric capacity only — the
    /// bag does NOT spawn one GameObject per carried can. Default capacity
    /// 10 cans (guide section 3). Pickup is refused with a clear reason
    /// when full; transfers never change the global inventory equation.
    /// </summary>
    public class PlayerInventory : MonoBehaviour
    {
        [Header("Capacity (guide default: 10)")]
        [SerializeField] private int capacity = 10;
        [SerializeField] private bool useWeightLimit;
        [SerializeField] private float maxWeightKg = 20f;

        private readonly List<CanInstanceData> _carried = new List<CanInstanceData>();

        public int Capacity => capacity;
        public int CarriedCount => _carried.Count;
        public bool IsFull => _carried.Count >= capacity;
        public IReadOnlyList<CanInstanceData> Carried => _carried;

        public float CarriedWeightKg
        {
            get
            {
                float total = 0f;
                foreach (var can in _carried) total += can.MassKg;
                return total;
            }
        }

        public bool TryAdd(CanInstanceData can, out string rejectReason)
        {
            rejectReason = null;
            if (IsFull) { rejectReason = "Bag is full."; return false; }
            if (useWeightLimit && CarriedWeightKg + can.MassKg > maxWeightKg)
            {
                rejectReason = "Too heavy.";
                return false;
            }
            _carried.Add(can);
            Notify();
            return true;
        }

        public bool TryRemoveAt(int index, out CanInstanceData can)
        {
            if (index < 0 || index >= _carried.Count) { can = default; return false; }
            can = _carried[index];
            _carried.RemoveAt(index);
            Notify();
            return true;
        }

        /// <summary>Take everything (e.g. selling at a SellPoint). Returns a copy.</summary>
        public List<CanInstanceData> TakeAll()
        {
            var taken = new List<CanInstanceData>(_carried);
            _carried.Clear();
            Notify();
            return taken;
        }

        public void SetCapacity(int newCapacity)
        {
            capacity = Mathf.Max(1, newCapacity);
            Notify();
        }

        private void Notify() => GameEvents.RaiseCarriedChanged(_carried.Count, capacity);
    }
}
