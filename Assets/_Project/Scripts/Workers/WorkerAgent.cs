using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Machines;
using UnityEngine;

namespace BillionCansFactory.Workers
{
    /// <summary>
    /// One hired worker (content batch): loops main pile -> sorter.
    /// Walks to the pile, loads a small stack of cans through
    /// CanWorldSpawner.TryCollectForWorker (the same logical counter
    /// path as the player's pickup, so Remaining never goes negative),
    /// walks to the sorter and deposits the cans grouped by material
    /// through MachineBase.TryEnqueue — exactly like the player's
    /// sorter interaction, so sorter capacity is respected. If the
    /// sorter input is full the worker waits beside it and retries;
    /// cans are never dropped or lost.
    ///
    /// Visual: simple primitive character (capsule torso, sphere head,
    /// cap, swinging arms/legs, carried can stack), all collider-free
    /// so it never blocks interaction raycasts or traps the player.
    /// Materials only via DefaultMaterial.Shared. No per-frame
    /// allocations: the carried cans live in a preallocated array and
    /// steering is plain waypoint movement (no NavMesh).
    /// </summary>
    public class WorkerAgent : MonoBehaviour
    {
        public const int BaseCarryCapacity = 5; // one sorter batch
        public const int MaxCarryCapacity = 15; // with Worker Bags Lv5

        /// <summary>One pile the crew can serve (round 2: every
        /// unlocked yard, not just the main pile). ZoneId empty =
        /// always open (main pile).</summary>
        public struct Route
        {
            public CanWorldSpawner Pile;
            public string ZoneId;
            public Vector3 Stand;
            public Vector3 Mid;
        }

        private enum State { ToPile, Loading, ToSorter, Depositing, Waiting,
            ToStation, Operating }

        // Batch D worker types: carrier (default, existing loop) or
        // operator (stationed beside a machine, +30% its speed via
        // WorkerManager). Role switches requested while carrying are
        // deferred until the hands are empty, so cans never strand.
        public bool IsOperator { get; private set; }
        private bool _pendingOperator;
        private bool _hasPendingRole;
        private Vector3 _stationPos;
        private Vector3 _stationFace;
        private GameObject _vest;
        private GameObject _hardHat;

        /// <summary>Keep-out circle (pile heap / machine footprint).
        /// Workers are pushed back outside every frame, so paths
        /// crossing a heap slide around its edge and a worker can
        /// never end up standing buried inside the cans.</summary>
        public struct Obstacle
        {
            public Vector3 Center;
            public float Radius;
        }
        private Obstacle[] _obstacles;

        private Route[] _routes;
        private int _routeIndex;
        private CanWorldSpawner _pile;
        private SorterMachine _sorter;
        private Vector3 _pileStand;
        private Vector3 _midPoint;
        private Vector3 _sorterStand;
        private float _speedMultiplier = 1f;
        private int _carryCapacity = BaseCarryCapacity;

        private State _state = State.ToPile;
        private bool _viaMid = true;
        private float _timer;
        private readonly CanInstanceData[] _carried =
            new CanInstanceData[MaxCarryCapacity];
        private int _carriedCount;
        private int _fedThisTrip;

        private Transform _body;
        private Transform _armLeft;
        private Transform _armRight;
        private Transform _legLeft;
        private Transform _legRight;
        private GameObject _carryStack;
        private GameObject _auraIcon; // Batch A motivation aura marker
        private bool _auraActive;
        private float _walkPhase;
        private float _armPose; // 0 = swinging, 1 = holding the stack

        private const float BaseSpeed = 2.6f;
        private const float ArriveDistance = 0.25f;

        public bool IsCarrying => _carriedCount > 0;
        public int CarriedCount => _carriedCount;

        public void Setup(Route[] routes, SorterMachine sorter,
            Vector3 sorterStand, Color shirt, Color cap, int routeOffset)
        {
            _routes = routes;
            _routeIndex = routeOffset;
            _sorter = sorter;
            _sorterStand = sorterStand;
            transform.position = sorterStand;
            BuildVisual(shirt, cap);
            PickNextRoute();
            _state = State.ToPile;
            _viaMid = true;
        }

        /// <summary>Choose the next unlocked pile in rotation, so the
        /// crew spreads over every open yard. Locked yards are
        /// skipped until their gate opens.</summary>
        private void PickNextRoute()
        {
            if (_routes == null || _routes.Length == 0) return;
            var unlocks = ServiceRegistry.Get<Progression.UnlockService>();
            for (int i = 0; i < _routes.Length; i++)
            {
                _routeIndex = (_routeIndex + 1) % _routes.Length;
                var route = _routes[_routeIndex];
                if (route.Pile == null) continue;
                if (!string.IsNullOrEmpty(route.ZoneId) &&
                    unlocks != null && !unlocks.IsUnlocked(route.ZoneId))
                    continue;
                _pile = route.Pile;
                _pileStand = route.Stand;
                _midPoint = route.Mid;
                return;
            }
            // Everything locked except main: fall back to route 0.
            _pile = _routes[0].Pile;
            _pileStand = _routes[0].Stand;
            _midPoint = _routes[0].Mid;
        }

        public void SetObstacles(Obstacle[] obstacles) =>
            _obstacles = obstacles;

        /// <summary>Worker Bags upgrade: cans per trip.</summary>
        public void SetCarryCapacity(int capacity) =>
            _carryCapacity = Mathf.Clamp(capacity, 1, MaxCarryCapacity);

        public void SetSpeedMultiplier(float multiplier) =>
            _speedMultiplier = Mathf.Max(0.1f, multiplier);

        /// <summary>Batch D: assign carrier/operator role. Operators
        /// walk to their machine station and work there; carriers run
        /// the pile loop. Deferred while carrying.</summary>
        public void SetRole(bool isOperator, Vector3 stationPos,
            Vector3 stationFace)
        {
            _stationPos = stationPos;
            _stationFace = stationFace;
            if (_carriedCount > 0 && isOperator != IsOperator)
            {
                _pendingOperator = isOperator;
                _hasPendingRole = true;
                return;
            }
            ApplyRole(isOperator);
        }

        private void ApplyRole(bool isOperator)
        {
            _hasPendingRole = false;
            IsOperator = isOperator;
            if (_vest != null) _vest.SetActive(isOperator);
            if (_hardHat != null) _hardHat.SetActive(isOperator);
            if (isOperator)
            {
                _state = State.ToStation;
            }
            else if (_state == State.ToStation || _state == State.Operating)
            {
                PickNextRoute();
                _state = State.ToPile;
                _viaMid = true;
            }
        }

        /// <summary>Prestige reset: drop carried cans logically (the
        /// counter returns them to the pile) and stand down.</summary>
        public void ForceReset()
        {
            _carriedCount = 0;
            _fedThisTrip = 0;
            _hasPendingRole = false;
            IsOperator = false;
            if (_vest != null) _vest.SetActive(false);
            if (_hardHat != null) _hardHat.SetActive(false);
            _state = State.ToPile;
            _viaMid = true;
            transform.position = _sorterStand;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            bool moving = false;
            _auraActive = GameStats.HasPlayerPosition &&
                Vector3.Distance(transform.position,
                    GameStats.PlayerPosition) <= 6f;

            switch (_state)
            {
                case State.ToPile:
                    moving = MoveTowards(_viaMid ? _midPoint : _pileStand, dt);
                    if (!moving)
                    {
                        if (_viaMid) { _viaMid = false; }
                        else { _state = State.Loading; _timer = 0.8f; }
                    }
                    break;

                case State.Loading:
                    FaceTowards(_pile != null
                        ? _pile.transform.position : _pileStand, dt);
                    _timer -= dt;
                    if (_timer <= 0f)
                    {
                        _carriedCount = _pile != null
                            ? _pile.TryCollectForWorker(_carryCapacity, _carried)
                            : 0;
                        if (_carriedCount > 0)
                        {
                            _state = State.ToSorter;
                            _viaMid = true;
                        }
                        else
                        {
                            // Pile empty: wait beside it, then retry.
                            _state = State.Waiting;
                            _timer = 2f;
                        }
                    }
                    break;

                case State.ToSorter:
                    moving = MoveTowards(_viaMid ? _midPoint : _sorterStand, dt);
                    if (!moving)
                    {
                        if (_viaMid) { _viaMid = false; }
                        else { _state = State.Depositing; _timer = 0f; }
                    }
                    break;

                case State.Depositing:
                    FaceTowards(_sorter != null
                        ? _sorter.transform.position : _sorterStand, dt);
                    _timer -= dt;
                    if (_timer <= 0f && TryDeposit())
                    {
                        PickNextRoute();
                        _state = State.ToPile;
                        _viaMid = true;
                    }
                    break;

                case State.Waiting:
                    _timer -= dt;
                    if (_timer <= 0f) { _state = State.Loading; _timer = 0.4f; }
                    break;

                case State.ToStation:
                    moving = MoveTowards(_stationPos, dt);
                    if (!moving) _state = State.Operating;
                    break;

                case State.Operating:
                    // Stationed at the machine: face it and work the
                    // controls (arm pose handled in Animate).
                    FaceTowards(_stationFace, dt);
                    break;
            }

            ResolveObstacles();

            // Deferred role switch lands once hands are empty.
            if (_hasPendingRole && _carriedCount == 0 &&
                _state == State.ToPile)
                ApplyRole(_pendingOperator);

            Animate(dt, moving);
        }

        /// <summary>Deposit carried cans grouped by material. Returns
        /// true when the hands are empty; false while the sorter input
        /// is full (retry after a short wait, cans kept).</summary>
        private bool TryDeposit()
        {
            if (_sorter == null) { _timer = 0.6f; return false; }

            // All 6 materials (Batch C added coloured/damaged; the old
            // m < 4 loop stranded them in workers' hands forever).
            for (int m = 0; m < 6 && _carriedCount > 0; m++)
            {
                var material = (CanMaterial)m;
                int count = 0;
                float qualitySum = 0f;
                for (int i = 0; i < _carriedCount; i++)
                {
                    if (_carried[i].Material != material) continue;
                    count++;
                    qualitySum += 1f - _carried[i].Contamination;
                }
                if (count == 0) continue;

                var batch = new Factory.ProcessingBatch(
                    material, CanState.Dirty, count, qualitySum / count);
                if (!_sorter.TryEnqueue(batch))
                {
                    _timer = 0.6f; // sorter full: wait beside it
                    break;
                }

                // Compact the carried array, dropping this material.
                int write = 0;
                for (int i = 0; i < _carriedCount; i++)
                    if (_carried[i].Material != material)
                        _carried[write++] = _carried[i];
                _carriedCount = write;
                _fedThisTrip += count;
            }

            if (_fedThisTrip > 0)
            {
                GameEvents.RaiseCansFed(_fedThisTrip);
                _fedThisTrip = 0;
            }
            return _carriedCount == 0;
        }

        /// <summary>Push the worker outside every keep-out circle
        /// (heaps, machine footprints). Runs every frame in every
        /// state, so it also frees a worker restored inside a moved
        /// pile. Targets (pile-edge stands, operator stations) are
        /// already outside, so this only corrects path crossings.</summary>
        private void ResolveObstacles()
        {
            if (_obstacles == null) return;
            Vector3 pos = transform.position;
            for (int i = 0; i < _obstacles.Length; i++)
            {
                Vector3 away = pos - _obstacles[i].Center;
                away.y = 0f;
                float radius = _obstacles[i].Radius;
                float distSq = away.sqrMagnitude;
                if (distSq >= radius * radius) continue;
                float dist = Mathf.Sqrt(distSq);
                Vector3 dir = dist > 0.001f
                    ? away / dist : Vector3.right;
                pos = _obstacles[i].Center + dir * radius;
                pos.y = transform.position.y;
            }
            transform.position = pos;
        }

        /// <summary>Walk toward a point; returns true while still moving.</summary>
        private bool MoveTowards(Vector3 target, float dt)
        {
            Vector3 to = target - transform.position;
            to.y = 0f;
            float distance = to.magnitude;
            if (distance <= ArriveDistance) return false;

            // Batch A motivation aura: +25% speed within 6 m of the
            // player, with a gold marker over the head.
            _auraActive = GameStats.HasPlayerPosition &&
                Vector3.Distance(transform.position,
                    GameStats.PlayerPosition) <= 6f;
            float aura = _auraActive ? 1.25f : 1f;
            Vector3 step = to / distance *
                Mathf.Min(distance, BaseSpeed * _speedMultiplier * aura * dt);
            transform.position += step;
            FaceTowards(transform.position + to, dt);
            _walkPhase += dt * 9f * _speedMultiplier * aura;
            return true;
        }

        private void FaceTowards(Vector3 target, float dt)
        {
            Vector3 to = target - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.001f) return;
            Quaternion wanted = Quaternion.LookRotation(to.normalized);
            transform.rotation = Quaternion.Slerp(
                transform.rotation, wanted, Mathf.Min(1f, dt * 8f));
        }

        private void Animate(float dt, bool moving)
        {
            if (_body == null) return;
            float bob = moving ? Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.07f : 0f;
            _body.localPosition = new Vector3(0f, bob, 0f);

            bool operating = _state == State.Operating;
            _armPose = Mathf.MoveTowards(_armPose,
                _carriedCount > 0 || operating ? 1f : 0f, dt * 4f);
            float swing = moving ? Mathf.Sin(_walkPhase) * 32f
                : operating ? Mathf.Sin(Time.time * 6f) * 14f : 0f;
            float hold = -68f; // arms raised forward, holding the stack
            float armAngle = Mathf.Lerp(swing, hold, _armPose);
            float armAngleOther = Mathf.Lerp(-swing, hold, _armPose);
            if (_armLeft != null)
                _armLeft.localRotation = Quaternion.Euler(armAngle, 0f, 6f);
            if (_armRight != null)
                _armRight.localRotation = Quaternion.Euler(armAngleOther, 0f, -6f);
            if (_legLeft != null)
                _legLeft.localRotation = Quaternion.Euler(-swing * 0.8f, 0f, 0f);
            if (_legRight != null)
                _legRight.localRotation = Quaternion.Euler(swing * 0.8f, 0f, 0f);
            if (_carryStack != null && _carryStack.activeSelf != (_carriedCount > 0))
                _carryStack.SetActive(_carriedCount > 0);
            if (_auraIcon != null && _auraIcon.activeSelf != _auraActive)
                _auraIcon.SetActive(_auraActive);
            if (_auraIcon != null && _auraActive)
                _auraIcon.transform.localPosition = new Vector3(0f,
                    2.25f + Mathf.Sin(Time.time * 3f) * 0.06f, 0f);
        }

        // ---------- Visual (primitives, collider-free) ----------

        private void BuildVisual(Color shirt, Color cap)
        {
            var skin = new Color(0.92f, 0.72f, 0.55f);
            var pants = new Color(0.22f, 0.26f, 0.38f);
            var shoes = new Color(0.16f, 0.14f, 0.13f);
            Color shirtDark = shirt * 0.75f;

            _body = new GameObject("Body").transform;
            _body.SetParent(transform, false);

            // Legs on hip pivots so they can swing.
            _legLeft = LimbPivot(_body, new Vector3(-0.12f, 0.8f, 0f));
            _legRight = LimbPivot(_body, new Vector3(0.12f, 0.8f, 0f));
            foreach (Transform leg in new[] { _legLeft, _legRight })
            {
                Part(PrimitiveType.Capsule, new Vector3(0f, -0.36f, 0f),
                    new Vector3(0.17f, 0.38f, 0.17f), pants, leg);
                Part(PrimitiveType.Cube, new Vector3(0f, -0.76f, 0.05f),
                    new Vector3(0.17f, 0.09f, 0.3f), shoes, leg);
            }

            // Torso + belt.
            Part(PrimitiveType.Capsule, new Vector3(0f, 1.14f, 0f),
                new Vector3(0.54f, 0.42f, 0.38f), shirt, _body);
            Part(PrimitiveType.Cube, new Vector3(0f, 0.88f, 0f),
                new Vector3(0.46f, 0.12f, 0.34f), shirtDark, _body);

            // Arms on shoulder pivots.
            _armLeft = LimbPivot(_body, new Vector3(-0.35f, 1.4f, 0f));
            _armRight = LimbPivot(_body, new Vector3(0.35f, 1.4f, 0f));
            foreach (Transform arm in new[] { _armLeft, _armRight })
            {
                Part(PrimitiveType.Capsule, new Vector3(0f, -0.28f, 0f),
                    new Vector3(0.14f, 0.32f, 0.14f), shirt, arm);
                Part(PrimitiveType.Sphere, new Vector3(0f, -0.62f, 0f),
                    new Vector3(0.17f, 0.17f, 0.17f), skin, arm);
            }

            // Head + cap with brim.
            Part(PrimitiveType.Sphere, new Vector3(0f, 1.74f, 0f),
                new Vector3(0.42f, 0.46f, 0.42f), skin, _body);
            Part(PrimitiveType.Sphere, new Vector3(0f, 1.9f, 0f),
                new Vector3(0.47f, 0.24f, 0.47f), cap, _body);
            Part(PrimitiveType.Cube, new Vector3(0f, 1.86f, 0.27f),
                new Vector3(0.34f, 0.05f, 0.26f), cap, _body);

            // Carried stack of cans in front of the chest.
            _carryStack = new GameObject("CarryStack");
            _carryStack.transform.SetParent(_body, false);
            _carryStack.transform.localPosition = new Vector3(0f, 1.02f, 0.44f);
            Part(PrimitiveType.Cylinder, new Vector3(-0.11f, 0f, 0f),
                new Vector3(0.17f, 0.12f, 0.17f),
                new Color(0.78f, 0.8f, 0.84f), _carryStack.transform);
            Part(PrimitiveType.Cylinder, new Vector3(0.11f, 0f, 0f),
                new Vector3(0.17f, 0.12f, 0.17f),
                new Color(0.75f, 0.25f, 0.2f), _carryStack.transform);
            Part(PrimitiveType.Cylinder, new Vector3(0f, 0.25f, 0f),
                new Vector3(0.17f, 0.12f, 0.17f),
                new Color(0.2f, 0.45f, 0.8f), _carryStack.transform);
            _carryStack.SetActive(false);

            // Batch D operator kit: hi-vis vest + yellow hard hat,
            // shown only while this worker is an operator.
            _vest = new GameObject("OperatorVest");
            _vest.transform.SetParent(_body, false);
            Part(PrimitiveType.Cube, new Vector3(0f, 1.16f, 0f),
                new Vector3(0.58f, 0.52f, 0.44f),
                new Color(0.85f, 0.95f, 0.15f), _vest.transform);
            Part(PrimitiveType.Cube, new Vector3(0f, 1.16f, 0f),
                new Vector3(0.6f, 0.1f, 0.46f),
                new Color(0.75f, 0.78f, 0.82f), _vest.transform);
            _vest.SetActive(false);
            _hardHat = new GameObject("OperatorHardHat");
            _hardHat.transform.SetParent(_body, false);
            Part(PrimitiveType.Sphere, new Vector3(0f, 1.94f, 0f),
                new Vector3(0.52f, 0.3f, 0.52f),
                new Color(0.98f, 0.8f, 0.1f), _hardHat.transform);
            Part(PrimitiveType.Cylinder, new Vector3(0f, 1.88f, 0f),
                new Vector3(0.56f, 0.04f, 0.56f),
                new Color(0.98f, 0.8f, 0.1f), _hardHat.transform);
            _hardHat.SetActive(false);
            BuildAuraIcon();
        }

        private void BuildAuraIcon()
        {
            _auraIcon = new GameObject("AuraIcon");
            _auraIcon.transform.SetParent(_body, false);
            _auraIcon.transform.localPosition = new Vector3(0f, 2.25f, 0f);
            Part(PrimitiveType.Sphere, Vector3.zero,
                new Vector3(0.2f, 0.2f, 0.2f),
                new Color(1f, 0.8f, 0.2f), _auraIcon.transform);
            _auraIcon.SetActive(false);
        }

        private static Transform LimbPivot(Transform parent, Vector3 position)
        {
            var pivot = new GameObject("Limb").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = position;
            return pivot;
        }

        private static void Part(PrimitiveType type, Vector3 position,
            Vector3 scale, Color color, Transform parent)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var collider = go.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
                renderer.material = DefaultMaterial.Shared(color);
        }
    }
}
