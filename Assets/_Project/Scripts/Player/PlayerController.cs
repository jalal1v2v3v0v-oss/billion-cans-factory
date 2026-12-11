using BillionCansFactory.Audio;
using UnityEngine;

namespace BillionCansFactory.Player
{
    /// <summary>
    /// First-person movement — TOUCH ONLY (mobile-only guide, section 7):
    /// virtual joystick to move, touch Run button to run, touch Jump
    /// button to jump. Default walk speed 4.5 m/s (guide section 3).
    /// Physics via CharacterController; no Rigidbody on the player.
    /// No keyboard / mouse / gamepad input.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement (guide defaults)")]
        [SerializeField] private float walkSpeed = 4.5f;
        [SerializeField] private float runSpeed = 7f;
        [SerializeField] private float jumpHeight = 1.2f;
        [SerializeField] private float gravity = -20f;

        private CharacterController _controller;
        private PlayerInputReader _input;
        private Vector3 _velocity;
        private float _stepDistance;
        private bool _movementEnabled = true;
        private Vector3 _spawnPoint = new Vector3(0f, 1f, 6f);

        public float WalkSpeed => walkSpeed;
        public bool IsRunning { get; private set; }
        public bool IsGrounded => _controller != null && _controller.isGrounded;

        /// <summary>Where the safety net puts the player back.</summary>
        public void SetSpawnPoint(Vector3 spawnPoint) => _spawnPoint = spawnPoint;

        /// <summary>Override walk/run speeds (Move Speed upgrade, Phase D).</summary>
        public void SetMoveSpeed(float walk, float run)
        {
            walkSpeed = Mathf.Max(1f, walk);
            runSpeed = Mathf.Max(walkSpeed, run);
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _input = GetComponent<PlayerInputReader>();
        }

        public void SetMovementEnabled(bool enabled)
        {
            _movementEnabled = enabled;
            if (!enabled) _velocity = Vector3.zero;
        }

        private void Update()
        {
            if (!_movementEnabled || _input == null) return;

            // Safety net (build #11): the player fell through the thin
            // ground plane on the first frames and never came back — the
            // factory appeared above and the world vanished. Whatever
            // goes wrong, the player can never stay in the void: put
            // them back at the spawn point at once.
            if (transform.position.y < -5f)
            {
                transform.position = _spawnPoint;
                _velocity = Vector3.zero;
                return;
            }

            // A loading hitch can give a huge first deltaTime; without
            // the clamp one frame could move the player metres and
            // tunnel through the ground. Terminal velocity caps the
            // fall speed for the same reason.
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Vector2 move = _input.Move;
            IsRunning = _input.Run;
            float speed = IsRunning ? runSpeed : walkSpeed;

            Vector3 direction = transform.right * move.x + transform.forward * move.y;
            _controller.Move(direction * (speed * dt));

            // Footsteps (round 2): one soft step per stride length
            // while grounded and actually moving.
            float planarSpeed = direction.magnitude * speed;
            if (IsGrounded && planarSpeed > 0.6f)
            {
                _stepDistance += planarSpeed * dt;
                float stride = IsRunning ? 2.6f : 1.9f;
                if (_stepDistance >= stride)
                {
                    _stepDistance = 0f;
                    AudioManager.PlayFootstep(IsRunning);
                }
            }
            else _stepDistance = 0f;

            if (IsGrounded && _velocity.y < 0f) _velocity.y = -2f;
            if (_input.JumpPressed && IsGrounded)
                _velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);

            _velocity.y += gravity * dt;
            _velocity.y = Mathf.Max(_velocity.y, -30f);
            _controller.Move(_velocity * dt);
        }
    }
}
