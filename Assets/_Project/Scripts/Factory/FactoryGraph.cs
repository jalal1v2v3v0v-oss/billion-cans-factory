using System.Collections.Generic;
using UnityEngine;

namespace BillionCansFactory.Factory
{
    /// <summary>
    /// Links machine outputs to the next machine's inputs (guide 12).
    /// Only connects compatible ports (material/state/capacity); every
    /// frame it moves at most one batch per connection to avoid bursts.
    /// </summary>
    public class FactoryGraph : MonoBehaviour
    {
        private readonly List<(IFactoryMachine From, IFactoryMachine To)> _links =
            new List<(IFactoryMachine, IFactoryMachine)>();

        public bool Link(IFactoryMachine from, IFactoryMachine to)
        {
            if (from == null || to == null || from == to) return false;
            if (_links.Contains((from, to))) return false;
            _links.Add((from, to));
            return true;
        }

        public bool Unlink(IFactoryMachine from, IFactoryMachine to) =>
            _links.Remove((from, to));

        public int LinkCount => _links.Count;

        private void Update()
        {
            // Peek FIRST, dequeue only when the next machine accepts.
            // The old code dequeued and then could not return a refused
            // batch — it was silently lost, breaking the can-count
            // equation (guide section 9). A refused batch now simply
            // waits; the source machine goes Blocked with a full output.
            foreach (var (from, to) in _links)
            {
                if (!from.TryPeek(out ProcessingBatch batch)) continue;
                if (!to.CanAccept(batch)) continue;
                if (!from.TryDequeue(out batch)) continue;
                if (!to.TryEnqueue(batch))
                {
                    // Unreachable in practice: CanAccept just passed and
                    // nothing else runs between the check and the enqueue
                    // on this thread. Log loudly if the invariant breaks.
                    Debug.LogError($"[FactoryGraph] Batch of {batch.Quantity}x {batch.Material}/{batch.State} " +
                                   "passed CanAccept but was refused on enqueue. Check port compatibility.");
                }
            }
        }
    }
}
