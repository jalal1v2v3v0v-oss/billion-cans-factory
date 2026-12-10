using BillionCansFactory.Core;
using UnityEngine;

namespace BillionCansFactory.Player
{
    /// <summary>
    /// First-person camera — TOUCH ONLY (mobile-only guide, section 7).
    /// Look comes from a drag on the right half of the touch screen.
    /// There is no mouse cursor on a phone, so this class never touches
    /// Cursor.lockState / Cursor.visible. Sensitivity, Y clamp and
    /// optional axis inversion are settings (guide section 7).
    /// Cinemachine is optional and only needed later for transitions.
    ///
    /// Camera shake (Phase E): the crusher and packer thud when a batch
    /// finishes (GameEvents.OnMachineBatchCompleted); the shake is a
    /// small trauma-based offset that decays, and respects the camera
    /// shake setting.
    /// </summary>
    public class FirstPersonCamera : MonoBehaviour
    {
        [Header("Look (touch drag)")]
        [SerializeField] private Transform playerBody;
        [SerializeField] private float touchSensitivity = 1f;
        [SerializeField] private bool invertY;
        [SerializeField] private float minPitch = -85f;
        [SerializeField] private float maxPitch = 85f;

        private float _pitch;
        private PlayerInputReader _input;
        private bool _lookEnabled = true;
        private float _trauma;

        private void Awake()
        {
            _input = GetComponentInParent<PlayerInputReader>();
            // GameplayBootstrap parents the camera under the player before
            // adding this component, so the parent IS the player body
            // unless it was wired in the Inspector.
            if (playerBody == null) playerBody = transform.parent;
        }

        private void OnEnable() => GameEvents.OnMachineBatchCompleted += OnMachineBatchCompleted;
        private void OnDisable() => GameEvents.OnMachineBatchCompleted -= OnMachineBatchCompleted;

        public void SetLookEnabled(bool enabled) => _lookEnabled = enabled;

        public float Sensitivity => touchSensitivity;
        public void SetSensitivity(float value) => touchSensitivity = Mathf.Max(0.1f, value);
        public void SetInvertY(bool value) => invertY = value;

        /// <summary>Explicitly set the body to yaw (GameplayBootstrap).</summary>
        public void SetPlayerBody(Transform body) => playerBody = body;

        /// <summary>Add a shake impulse (0..1). Ignored when camera shake is off.</summary>
        public void AddShake(float amount)
        {
            if (!GameSettings.CameraShakeEnabled) return;
            _trauma = Mathf.Clamp01(_trauma + amount);
        }

        private void OnMachineBatchCompleted(string machineId)
        {
            // Only the heavy machines thud.
            if (machineId == "crusher" || machineId == "packer") AddShake(0.35f);
        }

        private void Update()
        {
            if (!_lookEnabled || _input == null) return;
            Vector2 look = _input.Look * touchSensitivity;
            _pitch += (invertY ? look.y : -look.y);
            _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);
            transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            if (playerBody != null) playerBody.Rotate(Vector3.up * look.x);

            if (_trauma > 0f)
            {
                _trauma = Mathf.Max(0f, _trauma - Time.deltaTime * 1.5f);
                float s = _trauma * _trauma * 2f;
                transform.localRotation *= Quaternion.Euler(
                    Random.Range(-1f, 1f) * s, Random.Range(-1f, 1f) * s, 0f);
            }
        }
    }
}
