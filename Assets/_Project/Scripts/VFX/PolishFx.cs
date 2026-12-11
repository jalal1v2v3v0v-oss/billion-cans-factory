using BillionCansFactory.Core;
using UnityEngine;

namespace BillionCansFactory.VFX
{
    /// <summary>
    /// Batch G cheap polish particles: one-shot bursts (truck loading
    /// dust, factory level-up at the monument) and a small looping
    /// sparkle (golden can). All use DefaultMaterial.Particles — if no
    /// particle shader survived into the build the renderer hides
    /// instead of showing magenta. Counts are tiny (phone-safe) and
    /// bursts destroy themselves.
    /// </summary>
    public static class PolishFx
    {
        /// <summary>One-shot particle burst at a world position.</summary>
        public static void Burst(Vector3 position, Color color,
            int count = 18, float speed = 2.2f, float size = 0.22f,
            float life = 0.9f, float gravity = 0.35f)
        {
            var go = new GameObject("PolishBurst");
            go.transform.position = position;
            var particles = go.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.25f;
            main.startLifetime = life;
            main.startSpeed = speed;
            main.startSize = size;
            main.startColor = color;
            main.gravityModifier = gravity;
            main.maxParticles = Mathf.Max(8, count);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = particles.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0f, (short)count),
            });
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.45f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                var mat = DefaultMaterial.Particles(
                    new Color(color.r, color.g, color.b, 0.55f));
                if (mat != null) renderer.material = mat;
                else renderer.enabled = false;
                renderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            particles.Play();
            Object.Destroy(go, life + 0.6f);
        }

        /// <summary>Small looping sparkle attached to a transform
        /// (golden can). Dies with its parent.</summary>
        public static void Sparkle(Transform parent, Color color)
        {
            if (parent == null) return;
            var go = new GameObject("Sparkle");
            go.transform.SetParent(parent, false);
            var particles = go.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.loop = true;
            main.playOnAwake = true;
            main.duration = 1f;
            main.startLifetime = 0.7f;
            main.startSpeed = 0.55f;
            main.startSize = 0.11f;
            main.startColor = color;
            main.gravityModifier = -0.12f; // drift gently upward
            main.maxParticles = 24;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = particles.emission;
            emission.rateOverTime = 14f;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.42f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                var mat = DefaultMaterial.Particles(
                    new Color(color.r, color.g, color.b, 0.85f));
                if (mat != null) renderer.material = mat;
                else renderer.enabled = false;
                renderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}
