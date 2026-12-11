using System.Collections.Generic;
using BillionCansFactory.Core;
using UnityEngine;

namespace BillionCansFactory.World
{
    /// <summary>
    /// Day/night cycle (round-2 improvement). One full cycle is four
    /// minutes of play, starting in the morning so a fresh session
    /// opens in daylight: the sun arcs over, warms at dusk, sets,
    /// and the yard lamps take over at night before dawn. Night is
    /// kept readable — ambient never drops to black — because this
    /// is a working yard, not a horror game.
    ///
    /// Drives: sun rotation/intensity/colour, trilight ambient,
    /// fog colour, camera background, and every registered lamp
    /// point light. No allocations per frame; colours are lerped
    /// from precomputed keyframes.
    /// </summary>
    public class DayNightCycle : MonoBehaviour
    {
        private const float CycleSeconds = 240f; // 4 minutes per day
        private const float StartPhase = 0.30f;  // morning

        private static readonly List<Light> Lamps = new List<Light>();

        /// <summary>Lamp point lights register here as the world is
        /// built (before this component exists); the cycle drives
        /// their intensity. Cleared when a cycle starts, so a scene
        /// reload never keeps dead references.</summary>
        public static void RegisterLamp(Light lamp)
        {
            if (lamp != null) Lamps.Add(lamp);
        }

        private Light _sun;
        private Camera _camera;
        private Transform _sunDisc;
        private float _phase = StartPhase;
        private float _applyTimer; // Batch G perf throttle

        // Keyframes by sun height (-1 night .. 1 noon).
        private static readonly Color DaySky = new Color(0.62f, 0.78f, 0.92f);
        private static readonly Color DuskSky = new Color(0.92f, 0.55f, 0.38f);
        private static readonly Color NightSky = new Color(0.05f, 0.08f, 0.18f);
        private static readonly Color DaySun = new Color(1f, 0.92f, 0.78f);
        private static readonly Color DuskSun = new Color(1f, 0.55f, 0.3f);
        private static readonly Color MoonSun = new Color(0.55f, 0.65f, 0.9f);

        public void Init(Light sun, Camera camera)
        {
            _sun = sun;
            _camera = camera;
            // Visible sun disc (round-3 graphics): emissive sphere
            // riding the same arc as the directional light.
            var disc = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            disc.name = "SunDisc";
            disc.transform.localScale = Vector3.one * 7f;
            var collider = disc.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = disc.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.material = DefaultMaterial.Emissive(
                    new Color(1f, 0.85f, 0.45f), 1.4f);
                renderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            _sunDisc = disc.transform;
            Apply();
        }

        private void Awake()
        {
            // Drop lamps from a previous scene load; this scene's
            // lamps registered before the cycle was created, and
            // Unity-null entries are pruned in Apply.
            Lamps.RemoveAll(lamp => lamp == null);
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return; // paused: freeze the sky
            _phase = (_phase + Time.deltaTime / CycleSeconds) % 1f;
            // Batch G: sky/sun/lamp updates at 10 Hz instead of
            // every frame (RenderSettings writes + lamp loop).
            _applyTimer -= Time.deltaTime;
            if (_applyTimer > 0f) return;
            _applyTimer = 0.1f;
            Apply();
        }

        private void Apply()
        {
            // Sun angle: phase 0.25 = sunrise, 0.5 = noon, 0.75 =
            // sunset. Height is the sine of the arc.
            float angle = (_phase - 0.25f) * 360f;
            float height = Mathf.Sin(angle * Mathf.Deg2Rad);
            float day = Mathf.Clamp01(height * 1.6f + 0.25f); // 0 night, 1 day
            float dusk = Mathf.Clamp01(1f - Mathf.Abs(height) * 3.2f)
                * (height > -0.25f ? 1f : 0f);

            if (_sun != null)
            {
                _sun.transform.rotation = Quaternion.Euler(
                    Mathf.Clamp(angle, -18f, 78f), -35f, 0f);
                _sun.intensity = Mathf.Lerp(0.22f, 1.15f, day);
                _sun.color = Color.Lerp(
                    Color.Lerp(MoonSun, DaySun, day), DuskSun, dusk * 0.8f);
                _sun.shadows = height > 0.04f
                    ? LightShadows.Soft : LightShadows.None;
            }

            Color sky = Color.Lerp(
                Color.Lerp(NightSky, DaySky, day), DuskSky, dusk * 0.55f);
            RenderSettings.fogColor = sky;
            if (_camera != null) _camera.backgroundColor = sky;

            RenderSettings.ambientSkyColor = Color.Lerp(
                new Color(0.16f, 0.2f, 0.34f),
                new Color(0.55f, 0.68f, 0.85f), day);
            RenderSettings.ambientEquatorColor = Color.Lerp(
                new Color(0.14f, 0.15f, 0.2f),
                new Color(0.62f, 0.62f, 0.55f), day);
            RenderSettings.ambientGroundColor = Color.Lerp(
                new Color(0.08f, 0.08f, 0.1f),
                new Color(0.42f, 0.36f, 0.26f), day);

            if (_sunDisc != null)
            {
                float rad = angle * Mathf.Deg2Rad;
                _sunDisc.position = new Vector3(
                    -Mathf.Cos(rad) * 55f,
                    Mathf.Sin(rad) * 55f, -70f);
                _sunDisc.gameObject.SetActive(height > -0.08f);
            }

            // Lamps fade in as the sun sets.
            float lampIntensity = Mathf.Lerp(1.35f, 0f,
                Mathf.Clamp01(height * 2.4f + 0.35f));
            for (int i = Lamps.Count - 1; i >= 0; i--)
            {
                if (Lamps[i] == null) { Lamps.RemoveAt(i); continue; }
                Lamps[i].intensity = lampIntensity;
            }
        }
    }
}
