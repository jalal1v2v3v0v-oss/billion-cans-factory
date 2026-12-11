using BillionCansFactory.Core;
using UnityEngine;

namespace BillionCansFactory.Player
{
    /// <summary>
    /// First-person interactive hands (batch 5, user request: hands
    /// that interact "physically and behaviourally"). Two view-model
    /// arms built from primitives hang off the camera — work-shirt
    /// sleeves, skin hands, curled fingers — and move with spring
    /// physics and per-action behaviour:
    ///
    ///  - Idle: breathing sway; arms lag and overshoot behind fast
    ///    camera turns (spring-damper), tilt when strafing.
    ///  - Walk/run: arm swing synced to real speed; running pumps
    ///    harder and pulls the arms back.
    ///  - Carrying: while the bag is non-empty the left hand holds a
    ///    visible can up in view; empty bag = both hands relaxed low.
    ///  - Pickup: right hand reaches forward-down and grabs (fingers
    ///    close). Sell/feed: both hands push forward, handing over.
    ///    Gate unlock: right hand twists like turning a key. Drop:
    ///    right hand tosses.
    ///  - Jump/fall: arms rise; landing dips with spring overshoot.
    ///
    /// Render-only: no colliders, shadows off, ~30 small primitives,
    /// shared materials, no per-frame allocations. Reacts only to
    /// existing GameEvents / controller state — no gameplay changes.
    /// Hidden while paused (Time.timeScale == 0) and on non-Playing
    /// game states.
    /// </summary>
    public class FirstPersonHands : MonoBehaviour
    {
        private enum Action { None, Reach, Push, KeyTurn, Toss }

        // Rest pose in camera space (+Z forward). Camera near plane is
        // the default 0.3, so wrists sit ~0.5 m out: no clipping, and
        // hands stay clear of the centre raycast view.
        // Round 2: a touch smaller, lower and farther after the
        // build #21 phone video (arms read large on screen).
        private static readonly Vector3 LeftRest = new Vector3(-0.21f, -0.31f, 0.56f);
        private static readonly Vector3 RightRest = new Vector3(0.21f, -0.31f, 0.56f);
        private static readonly Vector3 LeftCarry = new Vector3(-0.16f, -0.22f, 0.54f);

        private PlayerController _controller;
        private PlayerInputReader _input;
        private PlayerInventory _inventory;
        private Transform _cameraTransform;
        private Transform _bodyTransform;

        private Transform _rig;
        private Transform _leftArm;
        private Transform _rightArm;
        private Transform _leftHand;
        private Transform _rightHand;
        private Transform[] _leftFingers;
        private Transform[] _rightFingers;
        private GameObject _heldCan;

        // Spring state (look lag + landing dip share one spring).
        private Vector3 _springOffset;
        private Vector3 _springVelocity;
        private float _lastYaw;
        private float _lastPitch;
        private Vector3 _lastBodyPosition;
        private float _verticalSpeed;
        private bool _wasGrounded = true;
        private float _rigRoll;

        private float _walkPhase;
        private float _leftCurl = 0.25f;
        private float _rightCurl = 0.25f;
        private float _carryBlend;
        private Action _action = Action.None;
        private float _actionTime;
        private float _actionDuration = 0.45f;
        private long _lastCarried;
        private long _lastBalance;
        private string _promptLabel;
        private bool _stateVisible = true;

        public void Init(PlayerController controller, PlayerInputReader input,
            PlayerInventory inventory)
        {
            _controller = controller;
            _input = input;
            _inventory = inventory;
        }

        private void Awake()
        {
            _cameraTransform = transform;
            BuildArms();
            _lastBodyPosition = transform.position;
        }

        private void OnEnable()
        {
            GameEvents.OnCarriedChanged += OnCarriedChanged;
            GameEvents.OnBalanceChanged += OnBalanceChanged;
            GameEvents.OnCansFed += OnCansFed;
            GameEvents.OnZoneUnlocked += OnZoneUnlocked;
            GameEvents.OnInteractionPromptChanged += OnPromptChanged;
            GameEvents.OnGameStateChanged += OnGameStateChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnCarriedChanged -= OnCarriedChanged;
            GameEvents.OnBalanceChanged -= OnBalanceChanged;
            GameEvents.OnCansFed -= OnCansFed;
            GameEvents.OnZoneUnlocked -= OnZoneUnlocked;
            GameEvents.OnInteractionPromptChanged -= OnPromptChanged;
            GameEvents.OnGameStateChanged -= OnGameStateChanged;
        }

        // ---------- Construction ----------

        private void BuildArms()
        {
            _rig = new GameObject("HandsRig").transform;
            _rig.SetParent(_cameraTransform, false);
            _rig.localScale = Vector3.one * 0.85f; // round 2: smaller

            _leftArm = BuildArm("LeftArm", -1f, out _leftHand, out _leftFingers);
            _rightArm = BuildArm("RightArm", 1f, out _rightHand, out _rightFingers);
            _leftArm.localPosition = LeftRest;
            _rightArm.localPosition = RightRest;

            // The can the left hand holds while the bag is non-empty.
            _heldCan = new GameObject("HeldCan");
            _heldCan.transform.SetParent(_leftHand, false);
            _heldCan.transform.localPosition = new Vector3(0f, 0.045f, 0.02f);
            _heldCan.transform.localRotation = Quaternion.Euler(12f, 0f, 8f);
            AddPart(_heldCan.transform, PrimitiveType.Cylinder,
                Vector3.zero, Quaternion.identity,
                new Vector3(0.066f, 0.045f, 0.066f),
                new Color(0.78f, 0.8f, 0.84f)); // aluminium body
            AddPart(_heldCan.transform, PrimitiveType.Cylinder,
                new Vector3(0f, 0.047f, 0f), Quaternion.identity,
                new Vector3(0.056f, 0.004f, 0.056f),
                new Color(0.62f, 0.64f, 0.68f)); // lid
            AddPart(_heldCan.transform, PrimitiveType.Cylinder,
                new Vector3(0f, 0f, 0f), Quaternion.identity,
                new Vector3(0.068f, 0.02f, 0.068f),
                new Color(0.85f, 0.45f, 0.15f)); // label band
            _heldCan.SetActive(false);
        }

        /// <summary>One arm: sleeve forearm, wrist, palm, 4 fingers + thumb.
        /// side = -1 left, +1 right. Origin at the wrist.</summary>
        private Transform BuildArm(string name, float side,
            out Transform hand, out Transform[] fingers)
        {
            var skin = new Color(0.87f, 0.64f, 0.47f);
            var sleeve = new Color(0.2f, 0.42f, 0.55f);   // work-shirt blue
            var cuff = new Color(0.92f, 0.6f, 0.16f);     // hi-vis orange cuff

            var arm = new GameObject(name).transform;
            arm.SetParent(_rig, false);

            // Forearm reaches back-down-out from the wrist toward the
            // bottom corner of the screen, like a real FPS view model.
            var forearm = new GameObject("Forearm").transform;
            forearm.SetParent(arm, false);
            forearm.localPosition = new Vector3(side * 0.07f, -0.1f, -0.16f);
            forearm.localRotation = Quaternion.Euler(58f, side * -14f, 0f);
            AddPart(forearm, PrimitiveType.Capsule, Vector3.zero,
                Quaternion.identity, new Vector3(0.095f, 0.19f, 0.095f), sleeve);
            // Cuff ring near the wrist.
            AddPart(forearm, PrimitiveType.Cylinder,
                new Vector3(0f, 0.15f, 0f), Quaternion.identity,
                new Vector3(0.105f, 0.035f, 0.105f), cuff);
            // Skin wrist between cuff and palm.
            AddPart(arm, PrimitiveType.Cylinder,
                new Vector3(side * 0.012f, -0.028f, -0.045f),
                Quaternion.Euler(58f, side * -14f, 0f),
                new Vector3(0.07f, 0.045f, 0.07f), skin);

            hand = new GameObject("Hand").transform;
            hand.SetParent(arm, false);
            hand.localRotation = Quaternion.Euler(24f, side * -10f, side * 6f);
            // Palm.
            AddPart(hand, PrimitiveType.Cube, Vector3.zero,
                Quaternion.identity, new Vector3(0.078f, 0.032f, 0.095f), skin);
            // Knuckle pad.
            AddPart(hand, PrimitiveType.Cube,
                new Vector3(0f, 0.008f, 0.045f), Quaternion.identity,
                new Vector3(0.08f, 0.036f, 0.03f), skin);

            // Four fingers, each a pivot at the knuckle so curl is a
            // simple X rotation. Lengths vary like a real hand.
            fingers = new Transform[4];
            float[] lengths = { 0.052f, 0.062f, 0.058f, 0.044f };
            for (int i = 0; i < 4; i++)
            {
                var finger = new GameObject("Finger" + i).transform;
                finger.SetParent(hand, false);
                finger.localPosition = new Vector3(
                    side * (-0.03f + i * 0.02f), 0.004f, 0.058f);
                AddPart(finger, PrimitiveType.Capsule,
                    new Vector3(0f, 0f, lengths[i] * 0.5f),
                    Quaternion.Euler(90f, 0f, 0f),
                    new Vector3(0.017f, lengths[i] * 0.5f, 0.017f), skin);
                fingers[i] = finger;
            }
            // Thumb on the inner side, angled across the palm.
            var thumb = new GameObject("Thumb").transform;
            thumb.SetParent(hand, false);
            thumb.localPosition = new Vector3(side * -0.042f, -0.002f, 0.012f);
            thumb.localRotation = Quaternion.Euler(18f, side * 38f, side * -24f);
            AddPart(thumb, PrimitiveType.Capsule,
                new Vector3(0f, 0f, 0.026f), Quaternion.Euler(90f, 0f, 0f),
                new Vector3(0.019f, 0.026f, 0.019f), skin);
            // Keep the thumb with the fingers so it curls too.
            var all = new Transform[5];
            fingers.CopyTo(all, 0);
            all[4] = thumb;
            fingers = all;
            return arm;
        }

        private static void AddPart(Transform parent, PrimitiveType type,
            Vector3 position, Quaternion rotation, Vector3 scale, Color color)
        {
            var part = GameObject.CreatePrimitive(type);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localRotation = rotation;
            part.transform.localScale = scale;
            var collider = part.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = part.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.material = DefaultMaterial.Shared(color);
                renderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        // ---------- Events (existing signals only) ----------

        private void OnPromptChanged(string label) => _promptLabel = label;

        private void OnCarriedChanged(long carried, long capacity)
        {
            if (carried > _lastCarried)
                StartAction(Action.Reach, 0.42f);          // picked a can up
            else if (carried < _lastCarried)
            {
                string label = _promptLabel ?? string.Empty;
                if (label.StartsWith("Sell") || label.StartsWith("Feed"))
                    StartAction(Action.Push, 0.5f);        // handing cans over
                else
                    StartAction(Action.Toss, 0.4f);        // dropped from bag
            }
            _lastCarried = carried;
        }

        private void OnBalanceChanged(long balance)
        {
            if (balance > _lastBalance && _action != Action.Push)
                StartAction(Action.Push, 0.5f);            // sold something
            _lastBalance = balance;
        }

        private void OnCansFed(long count) => StartAction(Action.Push, 0.5f);

        private void OnZoneUnlocked(string zoneId) =>
            StartAction(Action.KeyTurn, 0.7f);

        private void OnGameStateChanged(GameState state) =>
            _stateVisible = state == GameState.Playing;

        private void StartAction(Action action, float duration)
        {
            _action = action;
            _actionTime = 0f;
            _actionDuration = duration;
        }

        // ---------- Per-frame behaviour ----------

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            bool visible = _stateVisible && Time.timeScale > 0f;
            if (_rig.gameObject.activeSelf != visible)
                _rig.gameObject.SetActive(visible);
            if (!visible || dt <= 0f) return;

            if (_bodyTransform == null && _controller != null)
            {
                _bodyTransform = _controller.transform;
                _lastBodyPosition = _bodyTransform.position;
            }

            // Real speed from body movement (controller exposes no
            // velocity): horizontal for swing, vertical for air/land.
            Vector3 bodyDelta = _bodyTransform != null
                ? _bodyTransform.position - _lastBodyPosition
                : Vector3.zero;
            if (_bodyTransform != null) _lastBodyPosition = _bodyTransform.position;
            float horizontalSpeed = new Vector2(bodyDelta.x, bodyDelta.z).magnitude / dt;
            _verticalSpeed = Mathf.Lerp(_verticalSpeed, bodyDelta.y / dt, 0.35f);
            bool grounded = _controller == null || _controller.IsGrounded;
            bool running = _controller != null && _controller.IsRunning
                && horizontalSpeed > 1f;

            // Landing dip: grounded again after falling fast.
            if (grounded && !_wasGrounded && _verticalSpeed < -1.5f)
                _springVelocity += Vector3.down *
                    Mathf.Min(0.55f, -_verticalSpeed * 0.09f);
            _wasGrounded = grounded;

            // Look inertia: camera angular velocity pushes the arms
            // the opposite way; the spring pulls them back with
            // overshoot, so fast turns feel weighty.
            float yaw = _cameraTransform.eulerAngles.y;
            float pitch = _cameraTransform.eulerAngles.x;
            float yawDelta = Mathf.DeltaAngle(_lastYaw, yaw);
            float pitchDelta = Mathf.DeltaAngle(_lastPitch, pitch);
            _lastYaw = yaw;
            _lastPitch = pitch;
            _springVelocity += new Vector3(
                -yawDelta * 0.045f, pitchDelta * 0.032f, 0f);

            // Spring-damper toward rest (stiffness 90, damping 13:
            // slightly under-damped, visible overshoot, settles fast).
            Vector3 springForce = -_springOffset * 110f - _springVelocity * 17f;
            _springVelocity += springForce * dt;
            _springOffset += _springVelocity * dt;
            _springOffset = Vector3.ClampMagnitude(_springOffset, 0.09f);

            // Walk cycle + breathing.
            float speed01 = Mathf.Clamp01(horizontalSpeed / 4.5f);
            _walkPhase += dt * (2.2f + horizontalSpeed * 1.35f);
            float bobAmp = grounded ? Mathf.Lerp(0f, running ? 0.03f : 0.013f, speed01) : 0f;
            float bobY = Mathf.Sin(_walkPhase * 2f) * bobAmp
                + Mathf.Sin(Time.time * 1.4f) * 0.004f;      // breathing
            float swayX = Mathf.Sin(_walkPhase) * bobAmp * 0.8f;
            float swing = grounded
                ? Mathf.Sin(_walkPhase) * Mathf.Lerp(0f, running ? 30f : 14f, speed01)
                : 0f;

            // Strafe tilt.
            float strafe = _input != null ? _input.Move.x : 0f;
            _rigRoll = Mathf.Lerp(_rigRoll, -strafe * 4f, dt * 8f);

            // Carrying pose blend + held can visibility.
            bool carrying = _inventory != null && _inventory.CarriedCount > 0;
            _carryBlend = Mathf.MoveTowards(_carryBlend,
                carrying ? 1f : 0f, dt * 5f);
            if (_heldCan.activeSelf != carrying) _heldCan.SetActive(carrying);

            // Action animation curves.
            Vector3 rightAction = Vector3.zero;
            Vector3 leftAction = Vector3.zero;
            float rightTwist = 0f;
            float actionCurl = -1f;
            if (_action != Action.None)
            {
                _actionTime += dt;
                float t = Mathf.Clamp01(_actionTime / _actionDuration);
                float curve = Mathf.Sin(t * Mathf.PI);        // out and back
                switch (_action)
                {
                    case Action.Reach:
                        rightAction = new Vector3(-0.05f, -0.1f, 0.24f) * curve;
                        actionCurl = t < 0.55f ? 0.05f : 1f;  // open, then grab
                        break;
                    case Action.Push:
                        rightAction = new Vector3(0f, 0.02f, 0.2f) * curve;
                        leftAction = new Vector3(0f, 0.02f, 0.2f) * curve;
                        actionCurl = 0.15f;
                        break;
                    case Action.KeyTurn:
                        rightAction = new Vector3(-0.04f, 0.03f, 0.16f) * curve;
                        rightTwist = Mathf.Sin(t * Mathf.PI * 2f) * 65f * curve;
                        actionCurl = 0.9f;
                        break;
                    case Action.Toss:
                        rightAction = new Vector3(0.03f,
                            Mathf.Sin(t * Mathf.PI) * 0.09f, 0.14f * curve);
                        actionCurl = t < 0.4f ? 0.9f : 0.05f; // hold, then release
                        break;
                }
                if (t >= 1f) _action = Action.None;
            }

            // Air pose: arms rise while airborne, more when falling.
            float airLift = grounded ? 0f
                : Mathf.Clamp(0.05f - _verticalSpeed * 0.008f, 0.03f, 0.13f);

            Vector3 rigOffset = _springOffset + new Vector3(swayX, bobY, 0f);
            _rig.localPosition = rigOffset;
            _rig.localRotation = Quaternion.Euler(0f, 0f, _rigRoll);

            Vector3 leftTarget = Vector3.Lerp(LeftRest, LeftCarry, _carryBlend)
                + leftAction + new Vector3(0f, airLift, running ? -0.03f : 0f);
            Vector3 rightTarget = RightRest + rightAction
                + new Vector3(0f, airLift, running ? -0.03f : 0f);
            _leftArm.localPosition = leftTarget;
            _rightArm.localPosition = rightTarget;
            _leftArm.localRotation = Quaternion.Euler(
                -swing * (1f - _carryBlend * 0.7f), 0f, 0f);
            _rightArm.localRotation = Quaternion.Euler(swing, 0f, rightTwist);

            // Finger curl: relaxed / holding the can / action override.
            float leftCurlTarget = Mathf.Lerp(0.25f, 0.85f, _carryBlend);
            float rightCurlTarget = actionCurl >= 0f ? actionCurl : 0.25f;
            _leftCurl = Mathf.MoveTowards(_leftCurl, leftCurlTarget, dt * 7f);
            _rightCurl = Mathf.MoveTowards(_rightCurl, rightCurlTarget, dt * 9f);
            ApplyCurl(_leftFingers, _leftCurl);
            ApplyCurl(_rightFingers, _rightCurl);
        }

        private static void ApplyCurl(Transform[] fingers, float curl)
        {
            if (fingers == null) return;
            for (int i = 0; i < fingers.Length; i++)
            {
                if (fingers[i] == null) continue;
                // Thumb (last) keeps its angled base rotation and
                // curls less; fingers fold up to ~95 degrees.
                float angle = i == fingers.Length - 1
                    ? curl * 40f : curl * 95f;
                Vector3 euler = fingers[i].localEulerAngles;
                fingers[i].localRotation = Quaternion.Euler(
                    i == fingers.Length - 1 ? 18f - angle * 0.4f : angle,
                    euler.y, euler.z);
            }
        }
    }
}
