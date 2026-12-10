using UnityEngine;

namespace BillionCansFactory.UI
{
    /// <summary>
    /// Mobile-only UI: fits a RectTransform inside the device safe area
    /// (notch, punch-hole camera, rounded corners, gesture bar), so HUD
    /// buttons and text are never hidden behind phone hardware.
    ///
    /// Attach to the root RectTransform of the HUD / canvas panel that
    /// must stay visible (or to the Canvas itself). It converts
    /// Screen.safeArea (pixels) into anchor offsets, re-applies when the
    /// safe area changes (rotation, fold, split-screen), and does
    /// nothing on devices whose safe area is the full screen.
    ///
    /// Must be used together with the landscape default orientation and
    /// with touch-sized controls (guide: large buttons, readable text,
    /// no hover / right-click). No keyboard or mouse behaviour here.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rect;
        private Rect _lastSafeArea = new Rect(0f, 0f, 0f, 0f);
        private Vector2 _lastResolution = Vector2.zero;

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
            ApplySafeArea();
        }

        private void Update()
        {
            // Rotation / fold / multi-window can change the safe area.
            Rect safeArea = Screen.safeArea;
            Vector2 resolution = new Vector2(Screen.width, Screen.height);
            if (safeArea != _lastSafeArea || resolution != _lastResolution)
                ApplySafeArea();
        }

        private void ApplySafeArea()
        {
            if (_rect == null) return;
            Rect safeArea = Screen.safeArea;
            _lastSafeArea = safeArea;
            _lastResolution = new Vector2(Screen.width, Screen.height);
            if (Screen.width <= 0 || Screen.height <= 0) return;

            Vector2 anchorMin = safeArea.position;
            Vector2 anchorMax = safeArea.position + safeArea.size;
            anchorMin.x /= Screen.width;
            anchorMin.y /= Screen.height;
            anchorMax.x /= Screen.width;
            anchorMax.y /= Screen.height;

            // Full-screen safe area: leave the RectTransform untouched.
            if (anchorMin == Vector2.zero && anchorMax == Vector2.one) return;

            _rect.anchorMin = anchorMin;
            _rect.anchorMax = anchorMax;
        }
    }
}
