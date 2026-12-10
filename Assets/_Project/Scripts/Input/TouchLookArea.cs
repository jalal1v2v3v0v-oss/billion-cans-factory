using UnityEngine;
using UnityEngine.EventSystems;

namespace BillionCansFactory.Player
{
    /// <summary>
    /// Look-drag area (mobile-only guide, section 7): a transparent panel
    /// over the right side of the touch HUD. Dragging it rotates the
    /// first-person camera. It accumulates pointer deltas; the camera
    /// consumes them once per frame with ConsumeLookDelta(), so a drag is
    /// never applied twice and never lost.
    ///
    /// Buttons sit ABOVE this panel in the UI hierarchy, so a touch that
    /// starts on a button never reaches this area (no camera jump when
    /// tapping Interact / Jump). Wire it to PlayerInputReader with
    /// SetTouchControls(); the reader prefers it over the Input Actions
    /// asset when it is assigned.
    /// </summary>
    public class TouchLookArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private Vector2 _accumulated;
        private bool _dragging;

        /// <summary>Drag delta since the last consume, then resets to zero.</summary>
        public Vector2 ConsumeLookDelta()
        {
            Vector2 delta = _accumulated;
            _accumulated = Vector2.zero;
            return delta;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _dragging = true;
            _accumulated = Vector2.zero;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_dragging) return;
            _accumulated += eventData.delta;
        }

        public void OnPointerUp(PointerEventData eventData) => _dragging = false;
    }
}
