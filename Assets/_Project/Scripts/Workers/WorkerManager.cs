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
        private CanWorldSpawner _northPile;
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
            foreach (var agent in _agents)
                if (agent != null) agent.SetObstacles(BuildObstacles());
            RefreshRoles();
        }

        /// <summary>Keep-out circles: every heap (radius + body
        /// margin) and every machine footprint. Operator stations
        /// (1.55 m in front) and the sorter stand (1.9 m) sit outside
        /// the 1.3 m machine circle, so work spots never fight it.</summary>
        private WorkerAgent.Obstacle[] BuildObstacles()
        {
            var list = new List<WorkerAgent.Obstacle>();
            foreach (var pile in new[] { _pile, _southPile, _eastPile, _westPile, _northPile })
                if (pile != null)
                    list.Add(new WorkerAgent.Obstacle
                    {
                        Center = pile.transform.position,
                        Radius = pile.PileRadius + 0.55f,
                    });
            foreach (var machine in _machines)
                if (machine != null)
                    list.Add(new WorkerAgent.Obstacle
                    {
                        Center = machine.transform.position,
                        Radius = 1.3f,
                    });
            return list.ToArray();
        }

        /// <summary>Round 2: the crew serves every yard pile; locked
        /// yards are skipped by the agents until opened.</summary>
        public void Bind(CanWorldSpawner pile, CanWorldSpawner southPile,
            CanWorldSpawner eastPile, CanWorldSpawner westPile,
            CanWorldSpawner northPile, SorterMachine sorter)
        {
            _pile = pile;
            _southPile = southPile;
            _eastPile = eastPile;
            _westPile = westPile;
            _northPile = northPile;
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

            // One route per pile. Stands sit at the heap EDGE
            // (pile radius + 0.75 m, lane spread along the edge) so
            // carriers load facing the cans from outside — never
            // inside the heap. Mids keep walks on open ground and
            // through the yard gates. Obstacle push-out in the agent
            // is the backstop for any path that still clips a heap.
            float laneEdge = lane * 0.45f;
            Vector3 EdgeStand(CanWorldSpawner pile, Vector3 dir)
            {
                if (pile == null) return Vector3.zero;
                Vector3 tangent = new Vector3(-dir.z, 0f, dir.x);
                return pile.transform.position +
                    dir * (pile.PileRadius + 0.75f) + tangent * laneEdge;
            }
            var routes = new[]
            {
                new WorkerAgent.Route
                {
                    Pile = _pile, ZoneId = "",
                    Stand = EdgeStand(_pile, Vector3.right),
                    Mid = new Vector3(-5.5f + lane * 0.6f, 0f, -6.8f),
                },
                new WorkerAgent.Route
                {
                    Pile = _southPile, ZoneId = "south_yard",
                    Stand = EdgeStand(_southPile, Vector3.left),
                    Mid = new Vector3(10f + lane * 0.6f, 0f, 1f),
                },
                new WorkerAgent.Route
                {
                    Pile = _eastPile, ZoneId = "east_yard",
                    Stand = EdgeStand(_eastPile,
                        new Vector3(-0.707f, 0f, -0.707f)),
                    Mid = new Vector3(8f + lane * 0.6f, 0f, -5.5f),
                },
                new WorkerAgent.Route
                {
                    Pile = _westPile, ZoneId = "west_yard",
                    Stand = EdgeStand(_westPile,
                        new Vector3(0.8f, 0f, -0.6f)),
                    Mid = new Vector3(-6.5f + lane * 0.6f, 0f, 1.5f),
                },
                // Batch E North Yard: stand on the heap's south edge
                // (gate side), mid on open ground east of the main
                // heap so the walk threads the north gate gap.
                new WorkerAgent.Route
                {
                    Pile = _northPile, ZoneId = "north_yard",
                    Stand = EdgeStand(_northPile, Vector3.forward),
                    Mid = new Vector3(-8.5f + lane * 0.6f, 0f, -5.5f),
                },
            };

            var go = new GameObject("Worker" + (index + 1));
            go.transform.SetParent(transform, false);
            var agent = go.AddComponent<WorkerAgent>();
            agent.Setup(routes, _sorter, sorterStand,
                Shirts[index], Caps[index], index);
            agent.SetSpeedMultiplier(_speedMultiplier);
            agent.SetCarryCapacity(_carryCapacity);
            agent.SetObstacles(BuildObstacles());
            _agents[index] = agent;
            RefreshRoles();
        }
    }
}
