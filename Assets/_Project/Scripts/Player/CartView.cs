using BillionCansFactory.Core;
using UnityEngine;

namespace BillionCansFactory.Player
{
    /// <summary>
    /// Push-cart (round 3): bought in the shop, it rolls in front of
    /// the player and adds carry capacity per level. Pure visual —
    /// capacity lives in UpgradeApplier; this only shows the cart,
    /// spins its wheels with ground speed and bobs over bumps.
    /// Collider-free so it never blocks interaction raycasts.
    /// </summary>
    public class CartView : MonoBehaviour
    {
        private Transform _cart;
        private Transform _wheelLeft;
        private Transform _wheelRight;
        private Vector3 _lastPosition;
        private float _wheelAngle;
        private bool _owned;

        private void Awake()
        {
            BuildCart();
            _cart.gameObject.SetActive(false);
            _lastPosition = transform.position;
        }

        public void SetOwned(bool owned)
        {
            _owned = owned;
            if (_cart != null) _cart.gameObject.SetActive(owned);
        }

        private void LateUpdate()
        {
            if (!_owned || _cart == null) return;
            Vector3 delta = transform.position - _lastPosition;
            delta.y = 0f;
            float speed = Time.deltaTime > 0f
                ? delta.magnitude / Time.deltaTime : 0f;
            _lastPosition = transform.position;
            _wheelAngle += speed * Time.deltaTime * 160f;
            var wheelRotation = Quaternion.Euler(_wheelAngle, 0f, 90f);
            if (_wheelLeft != null) _wheelLeft.localRotation = wheelRotation;
            if (_wheelRight != null) _wheelRight.localRotation = wheelRotation;
            float bob = Mathf.Sin(Time.time * 9f) * 0.012f *
                Mathf.Clamp01(speed / 4f);
            _cart.localPosition = new Vector3(0f, bob, 1.05f);
            _cart.localRotation = Quaternion.Euler(
                Mathf.Sin(Time.time * 7f) * 1.2f * Mathf.Clamp01(speed / 4f),
                0f, 0f);
        }

        private void BuildCart()
        {
            _cart = new GameObject("PushCart").transform;
            _cart.SetParent(transform, false);
            _cart.localPosition = new Vector3(0f, 0f, 1.05f);

            var steel = new Color(0.55f, 0.58f, 0.62f);
            var binColor = new Color(0.16f, 0.45f, 0.75f);
            // Bin: floor + four walls, open top with cans inside.
            Part(PrimitiveType.Cube, new Vector3(0f, 0.42f, 0f),
                new Vector3(0.85f, 0.07f, 1.05f), binColor);
            Part(PrimitiveType.Cube, new Vector3(0f, 0.68f, 0.5f),
                new Vector3(0.85f, 0.55f, 0.06f), binColor);
            Part(PrimitiveType.Cube, new Vector3(0f, 0.68f, -0.5f),
                new Vector3(0.85f, 0.55f, 0.06f), binColor);
            Part(PrimitiveType.Cube, new Vector3(-0.42f, 0.68f, 0f),
                new Vector3(0.06f, 0.55f, 1.05f), binColor);
            Part(PrimitiveType.Cube, new Vector3(0.42f, 0.68f, 0f),
                new Vector3(0.06f, 0.55f, 1.05f), binColor);
            // Cans heaped inside.
            var rng = new System.Random(424242);
            var canColors = new[]
            {
                new Color(0.78f, 0.8f, 0.84f), new Color(0.75f, 0.25f, 0.2f),
                new Color(0.2f, 0.45f, 0.8f), new Color(0.25f, 0.65f, 0.35f),
            };
            for (int i = 0; i < 9; i++)
            {
                var can = Part(PrimitiveType.Cylinder,
                    new Vector3(-0.28f + (i % 3) * 0.28f, 0.92f,
                        -0.32f + (i / 3) * 0.32f),
                    new Vector3(0.2f, 0.24f, 0.2f),
                    canColors[rng.Next(canColors.Length)]);
                can.localRotation = Quaternion.Euler(
                    (float)rng.NextDouble() * 40f - 20f, 0f,
                    (float)rng.NextDouble() * 40f - 20f);
            }
            // Handle bars reaching back to the player's hands.
            foreach (float sx in new[] { -0.34f, 0.34f })
            {
                var bar = Part(PrimitiveType.Cylinder,
                    new Vector3(sx, 0.78f, -0.72f),
                    new Vector3(0.05f, 0.5f, 0.05f), steel);
                bar.localRotation = Quaternion.Euler(72f, 0f, 0f);
            }
            var grip = Part(PrimitiveType.Cylinder,
                new Vector3(0f, 0.92f, -0.94f),
                new Vector3(0.055f, 0.42f, 0.055f),
                new Color(0.2f, 0.16f, 0.12f));
            grip.localRotation = Quaternion.Euler(0f, 0f, 90f);
            // Wheels + axle + front legs.
            _wheelLeft = Wheel(new Vector3(-0.48f, 0.26f, -0.25f));
            _wheelRight = Wheel(new Vector3(0.48f, 0.26f, -0.25f));
            var axle = Part(PrimitiveType.Cylinder,
                new Vector3(0f, 0.26f, -0.25f),
                new Vector3(0.05f, 0.5f, 0.05f), steel);
            axle.localRotation = Quaternion.Euler(0f, 0f, 90f);
            foreach (float sx in new[] { -0.36f, 0.36f })
                Part(PrimitiveType.Cylinder,
                    new Vector3(sx, 0.2f, 0.42f),
                    new Vector3(0.045f, 0.22f, 0.045f), steel);
        }

        private Transform Wheel(Vector3 position)
        {
            var wheel = Part(PrimitiveType.Cylinder, position,
                new Vector3(0.52f, 0.09f, 0.52f),
                new Color(0.13f, 0.13f, 0.15f));
            wheel.localRotation = Quaternion.Euler(0f, 0f, 90f);
            var hub = Part(PrimitiveType.Cylinder, position,
                new Vector3(0.2f, 0.11f, 0.2f),
                new Color(0.75f, 0.77f, 0.8f));
            hub.localRotation = Quaternion.Euler(0f, 0f, 90f);
            return wheel;
        }

        private Transform Part(PrimitiveType type, Vector3 position,
            Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(_cart, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var collider = go.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
                renderer.material = DefaultMaterial.Shared(color);
            return go.transform;
        }
    }
}
