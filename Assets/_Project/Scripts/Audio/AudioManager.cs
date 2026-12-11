using System.Collections.Generic;
using BillionCansFactory.Core;
using UnityEngine;

namespace BillionCansFactory.Audio
{
    /// <summary>
    /// Sound, generated procedurally in code — no audio assets exist.
    ///
    /// Batch 3 upgrade: the old single sine beeps are replaced by small
    /// synthesized instruments (metallic can clink from inharmonic
    /// partials, coin arpeggios, soft machine chime, filtered click,
    /// low error buzz, unlock/victory fanfares), and a calm looping
    /// music track is rendered once at startup: warm pad chords
    /// (C - Am - F - G) under a plucked pentatonic melody with a soft
    /// bass, 8 bars at 80 BPM = 24 s, mono 22050 Hz.
    ///
    /// The manager is DontDestroyOnLoad: Ensure() is called from the
    /// main menu so music starts there and continues into gameplay
    /// (GameplayBootstrap also creates one; the duplicate destroys
    /// itself). Mute/volume go through AudioListener as before; the
    /// music toggle (GameSettings.MusicEnabled) starts/stops the loop.
    /// All Play* methods are static and safe before the manager exists.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        private const int PoolSize = 6;
        private const int SampleRate = 22050;
        private const float MusicVolume = 0.32f;

        private readonly List<AudioSource> _sources = new List<AudioSource>();
        // Batch G spatial one-shots (truck horn/clatter): child GOs so
        // each source can sit at the sound's world position.
        private readonly List<AudioSource> _spatialSources =
            new List<AudioSource>();
        private int _nextSpatial;
        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private readonly Dictionary<string, float> _lastPlayed = new Dictionary<string, float>();
        private AudioSource _musicSource;
        private int _nextSource;

        /// <summary>Create the manager if it does not exist yet (menu entry).</summary>
        public static void Ensure()
        {
            if (Instance != null) return;
            var go = new GameObject("AudioManager");
            go.AddComponent<AudioManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            for (int i = 0; i < PoolSize; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                _sources.Add(source);
            }
            for (int i = 0; i < 3; i++)
            {
                var spatialGO = new GameObject("SpatialSource" + i);
                spatialGO.transform.SetParent(transform, false);
                var spatial = spatialGO.AddComponent<AudioSource>();
                spatial.playOnAwake = false;
                spatial.spatialBlend = 1f;
                spatial.rolloffMode = AudioRolloffMode.Linear;
                spatial.minDistance = 4f;
                spatial.maxDistance = 60f;
                _spatialSources.Add(spatial);
            }
            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.playOnAwake = false;
            _musicSource.loop = true;
            _musicSource.volume = MusicVolume;
            BuildClips();
            _musicSource.clip = BuildMusicLoop();
            ApplyMute();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Apply mute/volume/music settings (start + on change).</summary>
        public static void ApplyMute()
        {
            AudioListener.volume = GameSettings.Muted
                ? 0f : Mathf.Clamp01(GameSettings.MasterVolume);
            if (Instance == null || Instance._musicSource == null) return;
            bool play = GameSettings.MusicEnabled && !GameSettings.Muted;
            if (play && !Instance._musicSource.isPlaying) Instance._musicSource.Play();
            else if (!play && Instance._musicSource.isPlaying) Instance._musicSource.Pause();
        }

        public static void PlayPickup() => Play("pickup", 0.05f, 0.8f);
        public static void PlayCoin() => Play("coin", 0.05f, 0.9f);
        public static void PlayClick() => Play("click", 0.03f, 0.7f);
        public static void PlayError() => Play("error", 0.08f, 0.8f);
        public static void PlayBuy() => Play("buy", 0.05f, 0.9f);
        public static void PlayUnlock() => Play("unlock", 0.1f, 0.95f);
        public static void PlayVictory() => Play("victory", 0.1f, 1f);
        // Map-fix batch: quieter and rarer — with 11 machines
        // completing batches, the old chime fired constantly.
        public static void PlayMachineDone() => Play("machine", 0.6f, 0.28f);
        public static void PlayFootstep(bool running) =>
            Play("footstep", 0.18f, running ? 0.32f : 0.22f);

        // Batch G sounds. Truck horn/clatter are spatial (heard from
        // the dock); the rest are UI/feedback one-shots.
        public static void PlayTruckHorn(Vector3 position) =>
            PlayAt("truck_horn", position, 0.5f, 0.9f);
        public static void PlayTruckClatter(Vector3 position) =>
            PlayAt("truck_clatter", position, 0.3f, 0.8f);
        public static void PlayPalletThunk() => Play("pallet", 0.2f, 0.85f);
        public static void PlayContractDone() =>
            Play("contract", 0.1f, 0.95f);
        public static void PlayLevelUp() => Play("levelup", 0.1f, 1f);
        public static void PlayMachineUpgrade() =>
            Play("machine_upgrade", 0.08f, 0.9f);
        public static void PlayZoneUnlock() =>
            Play("zone_unlock", 0.1f, 1f);

        private static void PlayAt(string name, Vector3 position,
            float minIntervalSeconds, float volume)
        {
            if (Instance == null || GameSettings.Muted) return;
            Instance.PlayAtInternal(name, position,
                minIntervalSeconds, volume);
        }

        private void PlayAtInternal(string name, Vector3 position,
            float minIntervalSeconds, float volume)
        {
            if (!_clips.TryGetValue(name, out var clip) || clip == null)
                return;
            if (_lastPlayed.TryGetValue(name, out float last) &&
                Time.time - last < minIntervalSeconds) return;
            _lastPlayed[name] = Time.time;
            var source = _spatialSources[_nextSpatial];
            _nextSpatial = (_nextSpatial + 1) % _spatialSources.Count;
            source.transform.position = position;
            source.clip = clip;
            source.volume = volume;
            source.pitch = 1f;
            source.Play();
        }

        /// <summary>Soft per-machine working loop (map-fix batch).
        /// Replaces the old always-on factory hum (user: the sorter
        /// sound is annoying and never stops): MachineAmbience plays
        /// this only while a machine is actually processing, at low
        /// volume with tight spatial falloff. Generated once.</summary>
        public static AudioClip MachineLoopClip =>
            Instance != null ? Instance.GetOrBuildMachineLoop() : null;

        private AudioClip _machineLoopClip;
        private AudioClip GetOrBuildMachineLoop()
        {
            if (_machineLoopClip != null) return _machineLoopClip;
            // 1.6 s seamless loop: low motor body only (no harsh
            // upper harmonics), breathing envelope with real gaps so
            // it never reads as a constant drone. All frequencies
            // are whole cycles per loop so it wraps clean.
            _machineLoopClip = Render(1.6f, d =>
            {
                for (int i = 0; i < d.Length; i++)
                {
                    float t = i / (float)SampleRate;
                    float w = 2f * Mathf.PI;
                    float breath = 0.45f + 0.55f *
                        Mathf.Pow(0.5f + 0.5f *
                            Mathf.Sin(w * 1.25f * t - Mathf.PI * 0.5f),
                            1.6f);
                    d[i] = breath * (
                        0.075f * Mathf.Sin(w * 50f * t)
                        + 0.042f * Mathf.Sin(w * 100f * t)
                        + 0.016f * Mathf.Sin(w * 150f * t)
                        + 0.008f * Mathf.Sin(w * 200f * t)
                            * (0.5f + 0.5f * Mathf.Sin(w * 2.5f * t)));
                }
            });
            _machineLoopClip.name = "machine_loop";
            return _machineLoopClip;
        }

        private static void Play(string name, float minIntervalSeconds, float volume)
        {
            if (Instance == null || GameSettings.Muted) return;
            Instance.PlayInternal(name, minIntervalSeconds, volume);
        }

        private void PlayInternal(string name, float minIntervalSeconds, float volume)
        {
            if (!_clips.TryGetValue(name, out var clip) || clip == null) return;
            if (_lastPlayed.TryGetValue(name, out float last) && Time.time - last < minIntervalSeconds) return;
            _lastPlayed[name] = Time.time;
            var source = _sources[_nextSource];
            _nextSource = (_nextSource + 1) % _sources.Count;
            source.clip = clip;
            source.volume = volume;
            // Tiny pitch variation so repeated pickups/coins do not
            // sound like the same sample stamped over and over.
            source.pitch = 1f + (Hash(name) % 5 - 2) * 0.012f;
            source.Play();
        }

        private static int Hash(string s)
        {
            int h = 17;
            foreach (char c in s) h = h * 31 + c;
            return h & 0x7fffffff;
        }

        // ---------- SFX synthesis ----------

        private void BuildClips()
        {
            _clips["pickup"] = Render(0.22f, d =>
            {
                // Can clink: inharmonic metallic partials + a noise tick.
                AddTone(d, 0f, 2093f, 0.16f, 0.30f, new[] { 1f, 0.5f, 0.28f }, 26f);
                AddTone(d, 0f, 2637f, 0.12f, 0.20f, new[] { 1f, 0.4f }, 32f);
                AddTone(d, 0.005f, 3520f, 0.09f, 0.14f, new[] { 1f }, 40f);
                AddNoise(d, 0f, 0.03f, 0.18f, 90f, 12345);
            });
            _clips["coin"] = Render(0.4f, d =>
            {
                Pluck(d, 0f, 987.77f, 0.32f, 0.34f);      // B5
                Pluck(d, 0.07f, 1318.5f, 0.34f, 0.36f);   // E6
                AddTone(d, 0.07f, 2637f, 0.2f, 0.08f, new[] { 1f }, 18f);
            });
            _clips["click"] = Render(0.07f, d =>
            {
                AddNoise(d, 0f, 0.025f, 0.22f, 120f, 777);
                AddTone(d, 0f, 1250f, 0.05f, 0.16f, new[] { 1f, 0.3f }, 60f);
            });
            _clips["error"] = Render(0.32f, d =>
            {
                // Low buzz: odd harmonics, two pulses.
                AddTone(d, 0f, 138f, 0.14f, 0.34f, new[] { 1f, 0f, 0.45f, 0f, 0.2f }, 7f);
                AddTone(d, 0.16f, 124f, 0.15f, 0.34f, new[] { 1f, 0f, 0.45f, 0f, 0.2f }, 7f);
            });
            _clips["buy"] = Render(0.6f, d =>
            {
                Pluck(d, 0f, 523.25f, 0.4f, 0.3f);        // C5
                Pluck(d, 0.08f, 659.25f, 0.4f, 0.3f);     // E5
                Pluck(d, 0.16f, 783.99f, 0.42f, 0.32f);   // G5
                Pluck(d, 0.24f, 1046.5f, 0.4f, 0.34f);    // C6
            });
            _clips["unlock"] = Render(1.05f, d =>
            {
                float[] notes = { 392f, 523.25f, 659.25f, 783.99f, 1046.5f };
                for (int i = 0; i < notes.Length; i++)
                {
                    Pluck(d, i * 0.11f, notes[i], 0.55f, 0.32f);
                    AddTone(d, i * 0.11f, notes[i] * 0.5f, 0.5f, 0.12f, new[] { 1f }, 4f);
                }
            });
            _clips["victory"] = Render(1.7f, d =>
            {
                float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f, 783.99f, 1046.5f, 1318.5f };
                for (int i = 0; i < notes.Length; i++)
                    Pluck(d, i * 0.14f, notes[i], 0.7f, 0.32f);
                // Final warm chord.
                foreach (float f in new[] { 523.25f, 659.25f, 783.99f, 1046.5f })
                    AddTone(d, 1.0f, f, 0.7f, 0.13f, new[] { 1f, 0.25f }, 3.5f);
            });
            _clips["footstep"] = Render(0.14f, d =>
            {
                // Soft gravel step: lowpassed-feeling noise thump.
                AddNoise(d, 0f, 0.09f, 0.5f, 26f, 4242);
                AddTone(d, 0f, 82f, 0.1f, 0.28f, new[] { 1f, 0.4f }, 22f);
            });
            _clips["machine"] = Render(0.65f, d =>
            {
                // Soft two-note chime, long decay.
                AddTone(d, 0f, 659.25f, 0.6f, 0.26f, new[] { 1f, 0.3f, 0.1f }, 6f);
                AddTone(d, 0.09f, 987.77f, 0.55f, 0.2f, new[] { 1f, 0.25f }, 6.5f);
            });

            // ---------- Batch G ----------
            _clips["truck_horn"] = Render(0.7f, d =>
            {
                // Dual-tone air horn (minor third), sustained with a
                // slow decay; odd harmonics give it the brassy edge.
                AddTone(d, 0f, 370f, 0.65f, 0.34f,
                    new[] { 1f, 0.55f, 0.3f, 0.15f }, 1.6f);
                AddTone(d, 0f, 466.16f, 0.65f, 0.30f,
                    new[] { 1f, 0.5f, 0.28f, 0.14f }, 1.6f);
                AddNoise(d, 0f, 0.05f, 0.06f, 60f, 31337);
            });
            _clips["truck_clatter"] = Render(0.6f, d =>
            {
                // Cans rattling into the truck bed: staggered metallic
                // ticks over a soft noise wash.
                AddNoise(d, 0f, 0.5f, 0.10f, 5f, 2718);
                float[] at = { 0f, 0.11f, 0.23f, 0.34f, 0.46f };
                float[] freq = { 1870f, 2340f, 1560f, 2093f, 1760f };
                for (int i = 0; i < at.Length; i++)
                    AddTone(d, at[i], freq[i], 0.14f, 0.20f,
                        new[] { 1f, 0.45f, 0.2f }, 30f);
            });
            _clips["pallet"] = Render(0.4f, d =>
            {
                // Wooden thunk: low body + short noise knock.
                AddTone(d, 0f, 72f, 0.35f, 0.5f,
                    new[] { 1f, 0.4f, 0.15f }, 11f);
                AddTone(d, 0f, 144f, 0.2f, 0.22f, new[] { 1f, 0.3f }, 16f);
                AddNoise(d, 0f, 0.06f, 0.22f, 45f, 999);
            });
            _clips["contract"] = Render(0.95f, d =>
            {
                // Company-contract jingle: dotted rising figure in E
                // major, distinct from the special-order coin sound.
                Pluck(d, 0f, 659.25f, 0.4f, 0.32f);       // E5
                Pluck(d, 0.13f, 830.61f, 0.4f, 0.32f);    // G#5
                Pluck(d, 0.26f, 987.77f, 0.45f, 0.34f);   // B5
                Pluck(d, 0.42f, 1318.5f, 0.55f, 0.36f);   // E6
                AddTone(d, 0.42f, 2637f, 0.35f, 0.08f,
                    new[] { 1f }, 14f);
            });
            _clips["levelup"] = Render(1.25f, d =>
            {
                // Factory level-up fanfare: brass-ish rising arpeggio
                // into a held major chord (own sound, not victory).
                float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
                for (int i = 0; i < notes.Length; i++)
                    AddTone(d, i * 0.12f, notes[i], 0.55f, 0.30f,
                        new[] { 1f, 0.6f, 0.3f, 0.12f }, 4.5f);
                foreach (float f in notes)
                    AddTone(d, 0.52f, f, 0.7f, 0.16f,
                        new[] { 1f, 0.45f, 0.2f }, 3f);
                AddTone(d, 0.52f, 261.63f, 0.7f, 0.18f,
                    new[] { 1f, 0.4f }, 3f);
            });
            _clips["machine_upgrade"] = Render(0.55f, d =>
            {
                // Wrench clank + ratchet clicks + a confirming chime.
                AddTone(d, 0f, 620f, 0.3f, 0.30f,
                    new[] { 1f, 0.55f, 0.3f }, 18f);
                AddTone(d, 0f, 930f, 0.24f, 0.22f,
                    new[] { 1f, 0.4f }, 22f);
                AddTone(d, 0.02f, 1470f, 0.18f, 0.16f,
                    new[] { 1f, 0.3f }, 28f);
                AddNoise(d, 0f, 0.04f, 0.20f, 70f, 5150);
                AddNoise(d, 0.16f, 0.03f, 0.16f, 80f, 5151);
                AddNoise(d, 0.24f, 0.03f, 0.16f, 80f, 5152);
                AddTone(d, 0.32f, 1046.5f, 0.25f, 0.18f,
                    new[] { 1f, 0.3f }, 10f);
            });
            _clips["zone_unlock"] = Render(1.5f, d =>
            {
                // Zone-opening fanfare: horn fifth, rising arpeggio,
                // warm final chord — bigger than the plain unlock.
                AddTone(d, 0f, 392f, 0.5f, 0.26f,
                    new[] { 1f, 0.55f, 0.3f }, 3.5f);
                AddTone(d, 0f, 587.33f, 0.5f, 0.22f,
                    new[] { 1f, 0.5f, 0.25f }, 3.5f);
                float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
                for (int i = 0; i < notes.Length; i++)
                    Pluck(d, 0.18f + i * 0.13f, notes[i], 0.6f, 0.30f);
                foreach (float f in new[] { 523.25f, 659.25f, 783.99f })
                    AddTone(d, 0.78f, f, 0.7f, 0.14f,
                        new[] { 1f, 0.3f }, 3f);
            });
        }

        /// <summary>Render a clip by letting the caller add voices into a buffer.</summary>
        private static AudioClip Render(float duration, System.Action<float[]> fill)
        {
            int samples = Mathf.CeilToInt(duration * SampleRate);
            var data = new float[samples];
            fill(data);
            // Gentle limiter so layered voices never clip harshly.
            for (int i = 0; i < samples; i++)
                data[i] = Mathf.Clamp(data[i], -0.92f, 0.92f);
            var clip = AudioClip.Create("sfx", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Plucked string-ish note: fundamental + harmonics, fast decay.</summary>
        private static void Pluck(float[] data, float start, float freq, float duration, float amp) =>
            AddTone(data, start, freq, duration, amp, new[] { 1f, 0.42f, 0.18f, 0.07f }, 9f);

        /// <summary>Add a harmonic tone with exponential decay and a 4 ms
        /// attack (no clicks). Indices wrap when wrap is true (music loop).</summary>
        private static void AddTone(float[] data, float start, float freq, float duration,
            float amp, float[] harmonics, float decayRate, bool wrap = false)
        {
            int startSample = Mathf.RoundToInt(start * SampleRate);
            int count = Mathf.RoundToInt(duration * SampleRate);
            int attack = Mathf.RoundToInt(0.004f * SampleRate);
            float norm = 0f;
            foreach (float h in harmonics) norm += h;
            if (norm <= 0f) norm = 1f;
            for (int i = 0; i < count; i++)
            {
                int index = startSample + i;
                if (wrap) index = ((index % data.Length) + data.Length) % data.Length;
                else if (index < 0 || index >= data.Length) continue;
                float t = i / (float)SampleRate;
                float env = Mathf.Exp(-decayRate * t);
                if (i < attack) env *= i / (float)attack;
                float sample = 0f;
                for (int h = 0; h < harmonics.Length; h++)
                {
                    if (harmonics[h] <= 0f) continue;
                    sample += harmonics[h] *
                        Mathf.Sin(2f * Mathf.PI * freq * (h + 1) * t);
                }
                data[index] += sample / norm * env * amp;
            }
        }

        /// <summary>Short filtered-noise burst (deterministic LCG, one-pole lowpass).</summary>
        private static void AddNoise(float[] data, float start, float duration,
            float amp, float decayRate, int seed)
        {
            int startSample = Mathf.RoundToInt(start * SampleRate);
            int count = Mathf.RoundToInt(duration * SampleRate);
            uint state = (uint)seed;
            float low = 0f;
            for (int i = 0; i < count; i++)
            {
                int index = startSample + i;
                if (index < 0 || index >= data.Length) continue;
                state = state * 1664525u + 1013904223u;
                float white = (state >> 9) / 8388608f - 1f;
                low += 0.35f * (white - low);
                float t = i / (float)SampleRate;
                data[index] += low * Mathf.Exp(-decayRate * t) * amp;
            }
        }

        // ---------- Music loop ----------

        /// <summary>
        /// Calm factory-yard loop: 8 bars at 80 BPM (24 s). Pad chords
        /// C - Am - F - G (twice) with slow crossfades, a plucked
        /// C-major pentatonic melody, soft bass on beats 1 and 3.
        /// Voices wrap around the buffer end so the loop is seamless.
        /// </summary>
        private static AudioClip BuildMusicLoop()
        {
            const float barSeconds = 3f; // 4 beats at 80 BPM
            const int bars = 8;
            int samples = Mathf.RoundToInt(barSeconds * bars * SampleRate);
            var data = new float[samples];

            // Chord tones per bar (Hz): root position triad + colour note.
            float[][] chords =
            {
                new[] { 261.63f, 329.63f, 392.00f, 493.88f }, // C  (Cmaj7)
                new[] { 220.00f, 261.63f, 329.63f, 392.00f }, // Am (Am7)
                new[] { 174.61f, 220.00f, 261.63f, 329.63f }, // F  (Fmaj7)
                new[] { 196.00f, 246.94f, 293.66f, 392.00f }, // G
                new[] { 261.63f, 329.63f, 392.00f, 493.88f }, // C
                new[] { 220.00f, 261.63f, 329.63f, 392.00f }, // Am
                new[] { 174.61f, 220.00f, 261.63f, 329.63f }, // F
                new[] { 196.00f, 246.94f, 293.66f, 349.23f }, // G7 -> back to C
            };
            float[] bassRoots = { 130.81f, 110f, 87.31f, 98f, 130.81f, 110f, 87.31f, 98f };

            for (int bar = 0; bar < bars; bar++)
            {
                float barStart = bar * barSeconds;
                // Pad: each chord tone swells in/out over the bar
                // (sin^2 window), slight detune for warmth.
                foreach (float freq in chords[bar])
                {
                    AddPadTone(data, barStart, freq, barSeconds, 0.075f);
                    AddPadTone(data, barStart, freq * 1.003f, barSeconds, 0.045f);
                }
                // Bass on beats 1 and 3.
                AddTone(data, barStart, bassRoots[bar], 1.4f, 0.20f,
                    new[] { 1f, 0.25f }, 2.2f, wrap: true);
                AddTone(data, barStart + 1.5f, bassRoots[bar], 1.3f, 0.15f,
                    new[] { 1f, 0.25f }, 2.4f, wrap: true);
            }

            // Plucked melody: (bar, beat, freq). Sparse and calm.
            (int bar, float beat, float freq)[] melody =
            {
                (0, 0f, 523.25f), (0, 1.5f, 659.25f), (0, 2.5f, 783.99f),
                (1, 0.5f, 659.25f), (1, 2f, 523.25f),
                (2, 0f, 587.33f), (2, 1.5f, 523.25f), (2, 3f, 440f),
                (3, 0.5f, 493.88f), (3, 2f, 587.33f),
                (4, 0f, 783.99f), (4, 1f, 659.25f), (4, 2.5f, 587.33f),
                (5, 0.5f, 523.25f), (5, 2f, 440f), (5, 3f, 523.25f),
                (6, 0f, 587.33f), (6, 1.5f, 659.25f),
                (7, 0.5f, 587.33f), (7, 2f, 493.88f), (7, 3f, 392f),
            };
            const float beatSeconds = barSeconds / 4f;
            foreach (var (bar, beat, freq) in melody)
            {
                float start = bar * barSeconds + beat * beatSeconds;
                AddTone(data, start, freq, 1.1f, 0.17f,
                    new[] { 1f, 0.42f, 0.18f, 0.07f }, 5.5f, wrap: true);
                // Faint octave sparkle.
                AddTone(data, start, freq * 2f, 0.5f, 0.035f,
                    new[] { 1f }, 8f, wrap: true);
            }

            for (int i = 0; i < samples; i++)
                data[i] = Mathf.Clamp(data[i], -0.9f, 0.9f);
            var clip = AudioClip.Create("music", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Pad voice: sine + soft 2nd harmonic under a sin^2
        /// window over the whole bar, wrapping for a seamless loop.</summary>
        private static void AddPadTone(float[] data, float start, float freq,
            float duration, float amp)
        {
            int startSample = Mathf.RoundToInt(start * SampleRate);
            int count = Mathf.RoundToInt(duration * SampleRate);
            for (int i = 0; i < count; i++)
            {
                int index = startSample + i;
                index = ((index % data.Length) + data.Length) % data.Length;
                float t = i / (float)SampleRate;
                float phase = i / (float)count;
                float window = Mathf.Sin(Mathf.PI * phase);
                window *= window;
                float sample = Mathf.Sin(2f * Mathf.PI * freq * t)
                    + 0.3f * Mathf.Sin(4f * Mathf.PI * freq * t);
                data[index] += sample * window * amp;
            }
        }
    }
}
