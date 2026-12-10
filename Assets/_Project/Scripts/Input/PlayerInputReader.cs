using UnityEngine;
using UnityEngine.InputSystem;

namespace BillionCansFactory.Player
{
    /// <summary>
    /// Single place that reads input — TOUCH ONLY (mobile-only guide,
    /// sections 4 and 7). No keyboard, mouse, gamepad, tablet, console
    /// or PC input is created, tested or supported. Gameplay code reads
    /// properties here — never Input.GetKey directly.
    ///
    /// Two touch sources, in priority order:
    ///   1. Code-built touch UI (Phase B): a TouchJoystick + TouchLookArea
    ///      built by TouchHUD, connected with SetTouchControls(). When
    ///      they are assigned, Move/Look come from them.
    ///   2. Input Actions asset (optional, Phase E polish): a single
    ///      "Gameplay" map with Touch bindings (joystick, look drag,
    ///      buttons). Assign it in the Inspector if it exists.
    ///
    /// Touch buttons in the UI call the public On*Button() methods below;
    /// taps are queued for one frame and cleared in LateUpdate, so a tap
    /// is never lost and never fires twice. The Run button is hold-based:
    /// SetRunHeld(true) while the finger is down. Buttons must consume
    /// their own touch: a touch that starts on a button or on the
    /// joystick must not also move the camera (guide section "مواصفات
    /// إلزامية للهواتف الذكية فقط").
    ///
    /// Landscape is the default orientation; the layout must adapt to
    /// different aspect ratios, screen sizes and notches (safe area).
    /// </summary>
    public class PlayerInputReader : MonoBehaviour
    {
        [Header("Input Actions asset (optional — assign in Inspector in Unity)")]
        [SerializeField] private InputActionAsset inputActions;

        [Header("Touch UI (assigned at runtime by TouchHUD / GameplayBootstrap)")]
        [SerializeField] private TouchJoystick moveJoystick;
        [SerializeField] private TouchLookArea lookArea;

        private InputAction _move;
        private InputAction _look;
        private InputAction _jump;
        private InputAction _run;
        private InputAction _interact;
        private InputAction _drop;
        private InputAction _inventory;
        private InputAction _pause;

        // One-frame queues for on-screen touch buttons.
        private bool _interactQueued;
        private bool _dropQueued;
        private bool _jumpQueued;
        private bool _inventoryQueued;
        private bool _pauseQueued;
        private bool _runHeld;

        public Vector2 Move
        {
            get
            {
                if (moveJoystick != null) return moveJoystick.Value;
                return _move != null ? _move.ReadValue<Vector2>() : Vector2.zero;
            }
        }

        public Vector2 Look
        {
            get
            {
                if (lookArea != null) return lookArea.ConsumeLookDelta();
                return _look != null ? _look.ReadValue<Vector2>() : Vector2.zero;
            }
        }

        public bool Run => _runHeld || (_run != null && _run.IsPressed());
        public bool JumpPressed => (_jump != null && _jump.WasPressedThisFrame()) || _jumpQueued;
        public bool InteractPressed => (_interact != null && _interact.WasPressedThisFrame()) || _interactQueued;
        public bool DropPressed => (_drop != null && _drop.WasPressedThisFrame()) || _dropQueued;
        public bool InventoryPressed => (_inventory != null && _inventory.WasPressedThisFrame()) || _inventoryQueued;
        public bool PausePressed => (_pause != null && _pause.WasPressedThisFrame()) || _pauseQueued;

        /// <summary>Connect the code-built touch controls (TouchHUD).</summary>
        public void SetTouchControls(TouchJoystick joystick, TouchLookArea look)
        {
            moveJoystick = joystick;
            lookArea = look;
        }

        /// <summary>Called by the on-screen Interact touch button.</summary>
        public void OnInteractButton() => _interactQueued = true;

        /// <summary>Called by the on-screen Drop touch button.</summary>
        public void OnDropButton() => _dropQueued = true;

        /// <summary>Called by the on-screen Jump touch button.</summary>
        public void OnJumpButton() => _jumpQueued = true;

        /// <summary>Called by the on-screen Bag touch button.</summary>
        public void OnInventoryButton() => _inventoryQueued = true;

        /// <summary>Called by the on-screen Pause touch button.</summary>
        public void OnPauseButton() => _pauseQueued = true;

        /// <summary>Called by the on-screen Run button while held down.</summary>
        public void SetRunHeld(bool held) => _runHeld = held;

        private void Awake()
        {
            if (inputActions == null) return; // touch UI is the Phase B path
            InputActionMap map = inputActions.FindActionMap("Gameplay", throwIfNotFound: false);
            if (map == null)
            {
                Debug.LogWarning("[PlayerInputReader] 'Gameplay' action map not found in the asset.");
                return;
            }
            _move = map.FindAction("Move", throwIfNotFound: false);
            _look = map.FindAction("Look", throwIfNotFound: false);
            _jump = map.FindAction("Jump", throwIfNotFound: false);
            _run = map.FindAction("Run", throwIfNotFound: false);
            _interact = map.FindAction("Interact", throwIfNotFound: false);
            _drop = map.FindAction("Drop", throwIfNotFound: false);
            _inventory = map.FindAction("Inventory", throwIfNotFound: false);
            _pause = map.FindAction("Pause", throwIfNotFound: false);
        }

        private void LateUpdate()
        {
            _interactQueued = false;
            _dropQueued = false;
            _jumpQueued = false;
            _inventoryQueued = false;
            _pauseQueued = false;
        }

        private void OnEnable() => inputActions?.FindActionMap("Gameplay")?.Enable();
        private void OnDisable() => inputActions?.FindActionMap("Gameplay")?.Disable();
    }
}
