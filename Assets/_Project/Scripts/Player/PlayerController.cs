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
        private bool _movementEnabled = true;

        public float WalkSpeed => walkSpeed;
        public bool IsRunning { get; private set; }
        public bool IsGrounded => _controller != null && _controller.isGrounded;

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

            Vector2 move = _input.Move;
            IsRunning = _input.Run;
            float speed = IsRunning ? runSpeed : walkSpeed;

            Vector3 direction = transform.right * move.x + transform.forward * move.y;
            _controller.Move(direction * (speed * Time.deltaTime));

            if (IsGrounded && _velocity.y < 0f) _velocity.y = -2f;
            if (_input.JumpPressed && IsGrounded)
                _velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);

            _velocity.y += gravity * Time.deltaTime;
            _controller.Move(_velocity * Time.deltaTime);
        }
    }
}
