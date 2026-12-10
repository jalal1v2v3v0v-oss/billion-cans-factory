using BillionCansFactory.Core;
using BillionCansFactory.Factory;
using UnityEngine;

namespace BillionCansFactory.VFX
{
    /// <summary>
    /// Phase E: working effects for one machine, built from code — no
    /// particle assets needed. A small looping ParticleSystem (coloured
    /// to the machine) plays while the machine is Working and stops
    /// otherwise, and the machine pulses subtly while it works.
    /// Real authored effects (textures, meshes, animation) replace this
    /// in Phase E polish; the wiring (status → effect) stays the same.
    /// </summary>
    public class MachineVFX : MonoBehaviour
    {
        private MachineBase _machine;
        private ParticleSystem _particles;
        private Vector3 _baseScale;
        private bool _working;

        /// <summary>Attach to a machine GO and tint the particles to it.</summary>
        public void Setup(MachineBase machine, Color tint)
        {
            _machine = machine;
            _baseScale = transform.localScale;
            BuildParticles(tint);
        }

        private void OnEnable()
        {
            GameEvents.OnMachineStatusChanged += OnMachineStatusChanged;
        }

        private void OnDisable()
        {
            GameEvents.OnMachineStatusChanged -= OnMachineStatusChanged;
        }

        private void OnMachineStatusChanged(string machineId, MachineStatus status)
        {
            if (_machine == null || machineId != _machine.MachineId) return;
            _working = status == MachineStatus.Working;
            if (_particles == null) return;
            if (_working) _particles.Play();
            else _particles.Stop();
        }

        private void Update()
        {
            if (!_working) return;
            float pulse = 1f + 0.02f * Mathf.Sin(Time.time * 6f);
            transform.localScale = _baseScale * pulse;
        }

        private void BuildParticles(Color tint)
        {
            var go = new GameObject("WorkingParticles");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            _particles = go.AddComponent<ParticleSystem>();

            var main = _particles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 1f;
            main.startLifetime = 0.6f;
            main.startSpeed = 1.5f;
            main.startSize = 0.15f;
            main.maxParticles = 40;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = _particles.emission;
            emission.rateOverTime = 12f;

            var shape = _particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(1.6f, 0.2f, 1.2f);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                // Tint the particle system's own material. Never
                // Shader.Find a particle shader at runtime (build #11:
                // the URP-first lookup left world objects magenta).
                // If the built-in particle shader was stripped from
                // the build, hide the particles rather than showing
                // magenta error quads.
                var mat = renderer.material;
                if (mat != null && mat.shader != null
                    && mat.shader.name != "Hidden/InternalErrorShader")
                {
                    mat.color = new Color(tint.r, tint.g, tint.b, 0.8f);
                }
                else
                {
                    renderer.enabled = false;
                }
            }
        }
    }
}
