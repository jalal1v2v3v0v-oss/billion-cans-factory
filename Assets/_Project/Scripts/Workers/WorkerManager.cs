using System.Collections.Generic;
using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Factory;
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
        public const int MaxWorkers = 5;

        private static readonly Color[] Shirts =
        {
            new Color(0.92f, 0.52f, 0.14f), // orange
            new Color(0.14f, 0.62f, 0.62f), // teal
            new Color(0.52f, 0.34f, 0.78f), // purple
            new Color(0.25f, 0.65f, 0.3f),  // green
            new Color(0.85f, 0.3f, 0.35f),  // red
        };
        private static readonly Color[] Caps =
        {
            new Color(0.85f, 0.72f, 0.16f),
            new Color(0.2f, 0.38f, 0.8f),
            new Color(0.78f, 0.24f, 0.24f),
            new Color(0.95f, 0.85f, 0.3f),
            new Color(0.3f, 0.3f, 0.32f),
        };

        private readonly WorkerAgent[] _agents = new WorkerAgent[MaxWorkers];
        private CanWorldSpawner _pile;
        private CanWorldSpawner _southPile;
        private CanWorldSpawner _eastPile;
        private CanWorldSpawner _westPile;
        private SorterMachine _sorter;
        private float _speedMultiplier = 1f;
        private int _carryCapacity = WorkerAgent.BaseCarryCapacity;
        private int _workerCount;
        private int _operatorCount;
        private readonly List<MachineBase> _machines =
            new List<MachineBase>();

        public static WorkerManager Instance { get; private set; }
        public int WorkerCount => _workerCount;
        public int OperatorCount => _operatorCount;
        public int CarrierCount => Mathf.Max(0, _workerCount - _operatorCount);

        private void Awake() => Instance = this;

        /// <summary>Batch D: real machines (line order) operators can
        /// be stationed at; conveyors excluded by the caller.</summary>
        public void BindMachines(IEnumerable<MachineBase> machines)
        {
            _machines.Clear();
            if (machines != null) _machines.AddRange(machines);
            RefreshRoles();
        }

        /// <summary>Round 2: the crew serves every yard pile; locked
        /// yards are skipped by the agents until opened.</summary>
        public void Bind(CanWorldSpawner pile, CanWorldSpawner southPile,
            CanWorldSpawner eastPile, CanWorldSpawner westPile,
            SorterMachine sorter)
        {
            _pile = pile;
            _southPile = southPile;
            _eastPile = eastPile;
            _westPile = westPile;
            _sorter = sorter;
        }

        /// <summary>Show exactly `count` workers (hire_worker level).</summary>
        public void SetWorkerCount(int count)
        {
            count = Mathf.Clamp(count, 0, MaxWorkers);
            _workerCount = count;
            if (_operatorCount > count) _operatorCount = count;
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
            RefreshRoles();
        }

        /// <summary>Batch D: first N hired workers become operators
        /// (stationed at machines in line order, +30% speed each);
        /// the rest stay carriers. Persisted via SaveData.operatorCount
        /// and mirrored to GameStats for shop/stats/offline earnings.</summary>
        public void SetOperatorCount(int count)
        {
            _operatorCount = Mathf.Clamp(count, 0, _workerCount);
            RefreshRoles();
        }

        private void RefreshRoles()
        {
            GameStats.OperatorCount = _operatorCount;
            foreach (var machine in _machines)
                if (machine != null) machine.OperatorBoost = 1f;
            for (int i = 0; i < MaxWorkers; i++)
            {
                var agent = _agents[i];
                if (agent == null) continue;
                bool isOperator = i < _operatorCount && i < _workerCount;
                Vector3 station = agent.transform.position;
                Vector3 face = station + Vector3.forward;
                if (isOperator && _machines.Count > 0)
                {
                    var machine = _machines[i % _machines.Count];
                    Vector3 mp = machine.transform.position;
                    // Stand in front of the machine (south side, clear
                    // of the belt), slight lane offset per operator.
                    station = mp + new Vector3((i - 2) * 0.35f, 0f, 1.55f);
                    face = mp;
                    machine.OperatorBoost += 0.3f;
                }
                agent.SetRole(isOperator, station, face);
            }
        }

        /// <summary>Prestige reset: every worker stands down at once
        /// (carried cans return to the pile through the counter).</summary>
        public void ForceResetAll()
        {
            _operatorCount = 0;
            foreach (var machine in _machines)
                if (machine != null) machine.OperatorBoost = 1f;
            foreach (var agent in _agents)
            {
                if (agent == null) continue;
                agent.ForceReset();
                agent.gameObject.SetActive(false);
            }
            _workerCount = 0;
            GameStats.OperatorCount = 0;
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

        /// <summary>Worker Bags upgrade: cans carried per trip.</summary>
        public void SetCarryCapacity(int capacity)
        {
            _carryCapacity = capacity;
            foreach (var agent in _agents)
                if (agent != null) agent.SetCarryCapacity(capacity);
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

            float lane = (index - 2) * 0.8f;
            Vector3 sorterPos = _sorter.transform.position;
            Vector3 sorterStand = sorterPos + new Vector3(lane, 0f, 1.9f);

            // One route per pile; stands sit clear of each mound and
            // mids keep the walk on open ground. Lane offsets stop
            // the crew walking through each other.
            var routes = new[]
            {
                new WorkerAgent.Route
                {
                    Pile = _pile, ZoneId = "",
                    Stand = _pile.transform.position +
                        new Vector3(4.7f, 0f, 1.5f + lane),
                    Mid = new Vector3(-1.5f + lane * 0.6f, 0f, -6.4f),
                },
                new WorkerAgent.Route
                {
                    Pile = _southPile, ZoneId = "south_yard",
                    Stand = new Vector3(5.6f, 0f, 7.2f + lane),
                    Mid = new Vector3(2.5f + lane * 0.6f, 0f, 0.5f),
                },
                new WorkerAgent.Route
                {
                    Pile = _eastPile, ZoneId = "east_yard",
                    Stand = new Vector3(7.4f, 0f, 0.5f + lane),
                    Mid = new Vector3(3f + lane * 0.6f, 0f, -3.2f),
                },
                new WorkerAgent.Route
                {
                    Pile = _westPile, ZoneId = "west_yard",
                    Stand = new Vector3(-8.8f, 0f, 6.2f + lane),
                    Mid = new Vector3(-4f + lane * 0.6f, 0f, -0.5f),
                },
            };

            var go = new GameObject("Worker" + (index + 1));
            go.transform.SetParent(transform, false);
            var agent = go.AddComponent<WorkerAgent>();
            agent.Setup(routes, _sorter, sorterStand,
                Shirts[index], Caps[index], index);
            agent.SetSpeedMultiplier(_speedMultiplier);
            agent.SetCarryCapacity(_carryCapacity);
            _agents[index] = agent;
            RefreshRoles();
        }
    }
}
