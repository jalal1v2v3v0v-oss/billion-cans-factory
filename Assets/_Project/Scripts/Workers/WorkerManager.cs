using BillionCansFactory.Cans;
using BillionCansFactory.Machines;
using UnityEngine;

namespace BillionCansFactory.Workers
{
    /// <summary>
    /// Owns the hired crew (content batch, max 3 workers). The count
    /// and speed come from the hire_worker / worker_speed upgrade
    /// levels through UpgradeApplier.ApplyAll — after a purchase and
    /// after a save load — so no extra save fields are needed: the
    /// levels already persist in SaveData.upgradeLevels.
    ///
    /// Each worker gets its own lane offset so the crew does not walk
    /// through each other on the pile &lt;-&gt; sorter route. The route
    /// stands east of the main pile, passes a mid waypoint east of the
    /// mound, and deposits in front of the sorter.
    /// </summary>
    public class WorkerManager : MonoBehaviour
    {
        public const int MaxWorkers = 3;

        private static readonly Color[] Shirts =
        {
            new Color(0.92f, 0.52f, 0.14f), // orange
            new Color(0.14f, 0.62f, 0.62f), // teal
            new Color(0.52f, 0.34f, 0.78f), // purple
        };
        private static readonly Color[] Caps =
        {
            new Color(0.85f, 0.72f, 0.16f),
            new Color(0.2f, 0.38f, 0.8f),
            new Color(0.78f, 0.24f, 0.24f),
        };

        private readonly WorkerAgent[] _agents = new WorkerAgent[MaxWorkers];
        private CanWorldSpawner _pile;
        private SorterMachine _sorter;
        private float _speedMultiplier = 1f;

        public void Bind(CanWorldSpawner pile, SorterMachine sorter)
        {
            _pile = pile;
            _sorter = sorter;
        }

        /// <summary>Show exactly `count` workers (hire_worker level).</summary>
        public void SetWorkerCount(int count)
        {
            count = Mathf.Clamp(count, 0, MaxWorkers);
            for (int i = 0; i < MaxWorkers; i++)
            {
                if (i < count)
                {
                    EnsureAgent(i);
                    if (_agents[i] != null && !_agents[i].gameObject.activeSelf)
                        _agents[i].gameObject.SetActive(true);
                }
                else if (_agents[i] != null && _agents[i].gameObject.activeSelf
                    && !_agents[i].IsCarrying)
                {
                    // Count never decreases in play; this only guards a
                    // restored save. A carrying worker is left active so
                    // its cans are never lost from the counters.
                    _agents[i].gameObject.SetActive(false);
                }
            }
        }

        /// <summary>Total cans in workers' hands (for the save file).</summary>
        public int CarriedCount
        {
            get
            {
                int total = 0;
                foreach (var agent in _agents)
                    if (agent != null && agent.gameObject.activeSelf)
                        total += agent.CarriedCount;
                return total;
            }
        }

        /// <summary>worker_speed upgrade: 1 + 15% per level.</summary>
        public void SetSpeedMultiplier(float multiplier)
        {
            _speedMultiplier = Mathf.Max(0.1f, multiplier);
            foreach (var agent in _agents)
                if (agent != null) agent.SetSpeedMultiplier(_speedMultiplier);
        }

        private void EnsureAgent(int index)
        {
            if (_agents[index] != null || _pile == null || _sorter == null)
                return;

            float lane = (index - 1) * 0.95f;
            Vector3 pilePos = _pile.transform.position;
            Vector3 sorterPos = _sorter.transform.position;
            // East edge of the mound, clear of its slope; mid waypoint
            // east of the pile; deposit spot in front of the sorter.
            Vector3 pileStand = pilePos + new Vector3(4.7f, 0f, 1.5f + lane);
            Vector3 midPoint = new Vector3(-1.5f + lane * 0.6f, 0f, -6.4f);
            Vector3 sorterStand = sorterPos + new Vector3(lane, 0f, 1.9f);

            var go = new GameObject("Worker" + (index + 1));
            go.transform.SetParent(transform, false);
            var agent = go.AddComponent<WorkerAgent>();
            agent.Setup(_pile, _sorter, pileStand, midPoint, sorterStand,
                Shirts[index], Caps[index]);
            agent.SetSpeedMultiplier(_speedMultiplier);
            _agents[index] = agent;
        }
    }
}
