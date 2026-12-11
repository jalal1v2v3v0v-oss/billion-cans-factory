using BillionCansFactory.Save;
using UnityEngine;

namespace BillionCansFactory.Core
{
    /// <summary>
    /// Phase E: the single runtime source of truth for player settings.
    /// Persisted in PlayerPrefs (the standard Unity store for settings,
    /// separate from the game save) and kept in sync with SaveData:
    /// loading a game save overrides these values with the save's, and
    /// saving the game writes these values into the save. Defaults are
    /// the guide's (section 7): touch sensitivity 1, haptics and camera
    /// shake on, medium quality.
    /// </summary>
    public static class GameSettings
    {
        public static float TouchSensitivity = 1f;
        public static bool InvertY;
        public static bool HapticsEnabled = true;
        public static bool CameraShakeEnabled = true;
        public static bool Muted;
        // Additive (batch 3): music on/off, PlayerPrefs only — the game
        // save format is unchanged, so LoadFrom/WriteTo do not carry it.
        public static bool MusicEnabled = true;
        // Batch A: frame-rate cap option (30/60), PlayerPrefs only.
        public static int TargetFps = 60;
        public static float MasterVolume = 1f;
        public static int QualityLevel = 1; // 0 Low, 1 Medium, 2 High
        public static int Language = 1; // 0 English, 1 Arabic (default: the player's language)

        public static bool IsArabic => Language == 1;

        /// <summary>Raised when the UI language changes; panels refresh their labels.</summary>
        public static event System.Action OnLanguageChanged;

        public static void SetLanguage(int language)
        {
            language = Mathf.Clamp(language, 0, 1);
            if (Language == language) return;
            Language = language;
            SaveToPlayerPrefs();
            OnLanguageChanged?.Invoke();
        }

        private const string Prefix = "bcf_settings_";

        /// <summary>Apply the 30/60 FPS option (Batch A). Low quality
        /// still caps at 30 via QualityManager.ApplyLevel.</summary>
        public static void ApplyFps()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = TargetFps == 30 ? 30 : 60;
        }

        public static void LoadFromPlayerPrefs()
        {
            TouchSensitivity = PlayerPrefs.GetFloat(Prefix + "touchSensitivity", 1f);
            InvertY = PlayerPrefs.GetInt(Prefix + "invertY", 0) == 1;
            HapticsEnabled = PlayerPrefs.GetInt(Prefix + "haptics", 1) == 1;
            CameraShakeEnabled = PlayerPrefs.GetInt(Prefix + "cameraShake", 1) == 1;
            Muted = PlayerPrefs.GetInt(Prefix + "muted", 0) == 1;
            MusicEnabled = PlayerPrefs.GetInt(Prefix + "music", 1) == 1;
            TargetFps = PlayerPrefs.GetInt(Prefix + "targetFps", 60) == 30 ? 30 : 60;
            MasterVolume = PlayerPrefs.GetFloat(Prefix + "masterVolume", 1f);
            QualityLevel = PlayerPrefs.GetInt(Prefix + "quality", 1);
            Language = PlayerPrefs.GetInt(Prefix + "language", 1);
        }

        public static void SaveToPlayerPrefs()
        {
            PlayerPrefs.SetFloat(Prefix + "touchSensitivity", TouchSensitivity);
            PlayerPrefs.SetInt(Prefix + "invertY", InvertY ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "haptics", HapticsEnabled ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "cameraShake", CameraShakeEnabled ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "muted", Muted ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "music", MusicEnabled ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "targetFps", TargetFps);
            PlayerPrefs.SetFloat(Prefix + "masterVolume", MasterVolume);
            PlayerPrefs.SetInt(Prefix + "quality", QualityLevel);
            PlayerPrefs.SetInt(Prefix + "language", Language);
            PlayerPrefs.Save();
        }

        /// <summary>Override with a loaded save's settings (the save is newer).</summary>
        public static void LoadFrom(SaveData data)
        {
            if (data == null) return;
            TouchSensitivity = data.touchSensitivity;
            InvertY = data.invertY;
            HapticsEnabled = data.hapticsEnabled;
            CameraShakeEnabled = data.cameraShakeEnabled;
            Muted = data.muted;
            MasterVolume = data.masterVolume;
            QualityLevel = data.qualityLevel;
            SetLanguage(data.language);
        }

        /// <summary>Write current settings into a save snapshot.</summary>
        public static void WriteTo(SaveData data)
        {
            if (data == null) return;
            data.touchSensitivity = TouchSensitivity;
            data.invertY = InvertY;
            data.hapticsEnabled = HapticsEnabled;
            data.cameraShakeEnabled = CameraShakeEnabled;
            data.muted = Muted;
            data.masterVolume = MasterVolume;
            data.qualityLevel = QualityLevel;
            data.language = Language;
        }
    }
}
