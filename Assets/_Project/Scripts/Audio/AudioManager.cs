using System.Collections.Generic;
using BillionCansFactory.Core;
using UnityEngine;

namespace BillionCansFactory.Audio
{
    /// <summary>
    /// Phase E: sound effects, generated procedurally in code — no audio
    /// assets are needed for the game to have sound. Each sound is a
    /// short sequence of sine tones with a decay envelope, rendered into
    /// an AudioClip at startup and played through a small AudioSource pool.
    /// Music is NOT included: authored tracks belong in Phase E polish
    /// (drop .mp3/.wav files in and wire them to a PlayMusic method).
    /// All Play* methods are static and safe to call before the manager
    /// exists (they no-op) and when muted.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        private const int PoolSize = 4;
        private const int SampleRate = 22050;

        private readonly List<AudioSource> _sources = new List<AudioSource>();
        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private readonly Dictionary<string, float> _lastPlayed = new Dictionary<string, float>();
        private int _nextSource;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            for (int i = 0; i < PoolSize; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                _sources.Add(source);
            }
            BuildClips();
            ApplyMute();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Apply the mute/volume setting (called on start and when it changes).</summary>
        public static void ApplyMute()
        {
            if (Instance == null) return;
            AudioListener.volume = GameSettings.Muted ? 0f : Mathf.Clamp01(GameSettings.MasterVolume);
        }

        public static void PlayPickup() => Play("pickup");
        public static void PlayCoin() => Play("coin");
        public static void PlayClick() => Play("click");
        public static void PlayError() => Play("error");
        public static void PlayBuy() => Play("buy");
        public static void PlayUnlock() => Play("unlock");
        public static void PlayVictory() => Play("victory");
        public static void PlayMachineDone() => Play("machine", 0.25f);

        private static void Play(string name, float minIntervalSeconds = 0.05f)
        {
            if (Instance == null || GameSettings.Muted) return;
            Instance.PlayInternal(name, minIntervalSeconds);
        }

        private void PlayInternal(string name, float minIntervalSeconds)
        {
            if (!_clips.TryGetValue(name, out var clip) || clip == null) return;
            if (_lastPlayed.TryGetValue(name, out float last) && Time.time - last < minIntervalSeconds) return;
            _lastPlayed[name] = Time.time;
            var source = _sources[_nextSource];
            _nextSource = (_nextSource + 1) % _sources.Count;
            source.clip = clip;
            source.Play();
        }

        private void BuildClips()
        {
            _clips["pickup"] = ToneSequence(new[] { (880f, 0.09f) });
            _clips["coin"] = ToneSequence(new[] { (988f, 0.09f), (1319f, 0.14f) });
            _clips["click"] = ToneSequence(new[] { (700f, 0.05f) });
            _clips["error"] = ToneSequence(new[] { (150f, 0.16f) });
            _clips["buy"] = ToneSequence(new[] { (523f, 0.08f), (784f, 0.12f) });
            _clips["unlock"] = ToneSequence(new[] { (392f, 0.09f), (523f, 0.09f), (659f, 0.14f) });
            _clips["victory"] = ToneSequence(new[] { (523f, 0.12f), (659f, 0.12f), (784f, 0.12f), (1047f, 0.3f) });
            _clips["machine"] = ToneSequence(new[] { (330f, 0.1f) });
        }

        /// <summary>Render sequential sine tones with a decay envelope into one clip.</summary>
        private static AudioClip ToneSequence((float freq, float duration)[] tones)
        {
            float total = 0f;
            foreach (var t in tones) total += t.duration;
            int samples = Mathf.CeilToInt(total * SampleRate);
            var data = new float[samples];
            int offset = 0;
            foreach (var (freq, duration) in tones)
            {
                int count = Mathf.RoundToInt(duration * SampleRate);
                for (int i = 0; i < count && offset + i < samples; i++)
                {
                    float t = i / (float)SampleRate;
                    float envelope = Mathf.Exp(-6f * t / duration);
                    data[offset + i] = Mathf.Sin(2f * Mathf.PI * freq * t) * envelope * 0.5f;
                }
                offset += count;
            }
            var clip = AudioClip.Create("sfx", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
