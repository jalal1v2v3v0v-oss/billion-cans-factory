using System.Collections.Generic;
using BillionCansFactory.Audio;
using BillionCansFactory.Core;
using BillionCansFactory.Factory;
using UnityEngine;

namespace BillionCansFactory.World
{
    /// <summary>
    /// Per-machine working sound (map-fix batch, user: "the sorter
    /// sound is annoying and never stops"). The old design was one
    /// always-on spatial hum at the middle of the line, audible
    /// across the yard whether anything was processing or not.
    ///
    /// Now each real machine (sorter..packer; conveyors stay silent)
    /// has its own quiet spatial loop that fades in only while the
    /// machine's status is Working and fades out promptly when it
    /// goes idle/blocked. Tight falloff (full volume within ~1.2 m,
    /// gone by ~9 m; sorter quieter and shorter-ranged still) so
    /// the line is heard when standing at it, not from spawn.
    /// Slight per-machine pitch + slow wobble keep six loops from
    /// phasing into one harsh drone. Mute/volume go through
    /// AudioListener like every other sound.
    /// </summary>
    public class MachineAmbience : MonoBehaviour
    {
        private class Voice
        {
            public MachineBase Machine;
            public AudioSource Source;
            public float TargetVolume;
            public float BasePitch;
            public float Phase;
        }

        private readonly List<Voice> _voices = new List<Voice>();

        /// <summary>Attach a voice to every real (upgradeable)
        /// machine in the list. Call once after the line is built.</summary>
        public void Bind(IEnumerable<MachineBase> machines)
        {
            var clip = AudioManager.MachineLoopClip;
            if (clip == null || machines == null) return;
            int index = 0;
            foreach (var machine in machines)
            {
                if (machine == null || !machine.IsUpgradeable)
                    continue;
                bool sorter = machine.MachineId == "sorter";
                var go = new GameObject(
                    "MachineSound_" + machine.MachineId);
                go.transform.SetParent(transform, false);
                go.transform.position =
                    machine.transform.position + Vector3.up * 1.1f;
                var source = go.AddComponent<AudioSource>();
                source.clip = clip;
                source.loop = true;
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 1.2f;
                source.maxDistance = sorter ? 7f : 9f;
                source.volume = 0f;
                source.pitch = 0.94f + index * 0.03f;
                _voices.Add(new Voice
                {
                    Machine = machine,
                    Source = source,
                    // Sorter was the named annoyance: quietest.
                    TargetVolume = sorter ? 0.5f
                        : machine.MachineId == "crusher" ? 0.85f
                        : 0.7f,
                    BasePitch = source.pitch,
                    Phase = index * 1.7f,
                });
                index++;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            foreach (var voice in _voices)
            {
                if (voice.Machine == null || voice.Source == null)
                    continue;
                bool working = voice.Machine.GetStatus() ==
                    MachineStatus.Working;
                float goal = working ? voice.TargetVolume : 0f;
                // Fade in gently, out promptly (~0.4 s to silence).
                float rate = working ? 1.2f : 2.5f;
                voice.Source.volume = Mathf.MoveTowards(
                    voice.Source.volume, goal, rate * dt);
                if (voice.Source.volume > 0.001f)
                {
                    if (!voice.Source.isPlaying) voice.Source.Play();
                    voice.Source.pitch = voice.BasePitch *
                        (1f + 0.02f * Mathf.Sin(
                            Time.time * 0.7f + voice.Phase));
                }
                else if (voice.Source.isPlaying)
                {
                    voice.Source.Stop();
                }
            }
        }
    }
}
