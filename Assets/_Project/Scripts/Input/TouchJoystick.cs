using UnityEngine;
using UnityEngine.EventSystems;

namespace BillionCansFactory.Player
{
    /// <summary>
    /// On-screen virtual joystick (mobile-only guide, section 7): lives
    /// in the bottom-left of the touch HUD. Drag from anywhere inside its
    /// background; the knob follows the finger within the radius.
    ///
    /// Value: x = strafe right, y = forward. Magnitude is clamped to 1.
    /// A touch that starts on this joystick never reaches the look area,
    /// because the joystick consumes its own pointer events.
    /// Wire it to PlayerInputReader with SetTouchControls(); the reader
    /// prefers it over the Input Actions asset when it is assigned.
    /// </summary>
    public class TouchJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [Header("Wired by TouchHUD (code-built UI) or in the Inspector")]
        [SerializeField] private RectTransform background;
        [SerializeField] private RectTransform knob;
        [SerializeField] private float radius = 110f;

        /// <summary>Current stick deflection, -1..1 on each axis.</summary>
        public Vector2 Value { get; private set; }

        public void SetParts(RectTransform backgroundRect, RectTransform knobRect, float joystickRadius)
        {
            background = backgroundRect;
            knob = knobRect;
            radius = Mathf.Max(40f, joystickRadius);
        }

        public void OnPointerDown(PointerEventData eventData) => OnDrag(eventData);

        public void OnDrag(PointerEventData eventData)
        {
            if (background == null) return;
            Vector2 centre = background.position;
            // Screen space in Unity is Y-up (origin bottom-left), and
            // PointerEventData.position is in screen space — so pushing
            // the knob UP already gives a positive offset.y = forward.
            // Build #13 negated it ("screen Y points down"), which
            // inverted forward/backward on the phone: pushing up walked
            // backward. Do not negate.
            Vector2 stick = eventData.position - centre;
            if (stick.magnitude > radius)
                stick = stick.normalized * radius;
            Value = stick / radius;
            if (knob != null)
                knob.position = centre + stick;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            Value = Vector2.zero;
            if (knob != null && background != null)
                knob.position = background.position;
        }
    }
}
