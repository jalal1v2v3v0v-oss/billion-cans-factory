using UnityEngine;
using UnityEngine.UI;

namespace BillionCansFactory.UI
{
    /// <summary>
    /// A filled circle drawn as a triangle-fan mesh — no sprite needed.
    ///
    /// Build #13 proved the joystick's sprite path is dead on the
    /// phone: Resources.GetBuiltinResource("UI/Skin/Knob.psd") returns
    /// nothing usable in the player, so the underlay, ring and knob
    /// all rendered as nested squares. A mesh circle always draws,
    /// exactly like the plain-colour Images that render fine.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class CircleGraphic : Graphic
    {
        [SerializeField] private int segments = 48;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform.rect;
            Vector2 centre = rect.center;
            float radius = Mathf.Min(rect.width, rect.height) * 0.5f;

            vh.AddVert(centre, color, Vector2.zero);
            for (int i = 0; i <= segments; i++)
            {
                float angle = i / (float)segments * Mathf.PI * 2f;
                Vector2 point = centre + new Vector2(
                    Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                vh.AddVert(point, color, Vector2.zero);
            }
            for (int i = 0; i < segments; i++)
                vh.AddTriangle(0, i + 1, i + 2);
        }
    }
}
