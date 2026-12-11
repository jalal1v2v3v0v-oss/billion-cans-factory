using BillionCansFactory.Core;
using UnityEngine;

namespace BillionCansFactory.Cans
{
    /// <summary>
    /// The visible body of ONE can (guide sections 8, 9). Visual only:
    /// it is never the source of truth for counts — CanCounterService is.
    /// No Collider, no Rigidbody: near cans are pooled decoration on the
    /// pile, and the pile itself is one logical count + one big visual.
    /// Placeholder art (Phase A/B): a small cylinder with the material
    /// tint. Replace with a real can model in Phase E without changing
    /// any gameplay code — only this view.
    /// </summary>
    public class CanView : MonoBehaviour
    {
        private MeshRenderer _renderer;
        private Material _materialInstance;

        private void Awake()
        {
            // Build the placeholder body once: cylinder, can-sized.
            var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "CanBody";
            body.transform.SetParent(transform, false);
            body.transform.localScale = new Vector3(0.12f, 0.18f, 0.12f);
            // The primitive brings a Collider we do not want: raycasts
            // must hit the pile, not individual decoration cans.
            var collider = body.GetComponent<Collider>();
            if (collider != null) Destroy(collider);

            _renderer = body.GetComponent<MeshRenderer>();
            if (_renderer != null)
            {
                // Resources-template material instance (builds
                // #11-#13: the primitive's own material uses the
                // error shader because Standard is stripped from the
                // player). ApplyVisual re-tints this instance.
                _materialInstance = DefaultMaterial.Tinted(Color.white);
                _renderer.material = _materialInstance;
            }
        }

        /// <summary>Colour the can by material; dirty cans look duller.</summary>
        public void ApplyVisual(CanDefinition definition, CanState state)
        {
            if (_materialInstance == null || definition == null) return;
            Color tint = definition.tint;
            if (state == CanState.Dirty) tint *= 0.55f; // dull, filthy
            else if (state == CanState.Rejected) tint = Color.gray * 0.5f;
            _materialInstance.color = tint;
        }

        public void ApplyTint(Color tint)
        {
            if (_materialInstance != null) _materialInstance.color = tint;
        }

        private void OnDestroy()
        {
            if (_materialInstance != null) Destroy(_materialInstance);
        }
    }
}
