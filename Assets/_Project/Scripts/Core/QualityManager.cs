using UnityEngine;

namespace BillionCansFactory.Core
{
    /// <summary>
    /// Phase E: render quality for phones (guide sections 19, 25).
    /// Three levels (0 Low, 1 Medium, 2 High) mapped onto the project's
    /// default Unity quality levels (0 Very Low, 2 Medium, 4 High) plus
    /// shadows, pixel lights, anti-aliasing and frame rate. ApplyLevel
    /// is static so the settings panel works in any scene; the instance
    /// (gameplay scene) adds auto-scaling: if the rolling FPS stays
    /// under 42 for a few seconds it steps down a level (with a toast),
    /// and steps back up after 30s above 57 FPS. A low battery
    /// (under 20%, not charging) forces Low once.
    /// </summary>
    public class QualityManager : MonoBehaviour
    {
        public static QualityManager Instance { get; private set; }

        private const int MaxLevel = 2;

        private int _currentLevel = 1;
        private float _frameTimeSum;
        private int _frameCount;
        private float _checkTimer;
        private float _goodTimer;
        private bool _batteryReduced;

        public int CurrentLevel => _currentLevel;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _currentLevel = Mathf.Clamp(GameSettings.QualityLevel, 0, MaxLevel);
            ApplyLevel(_currentLevel);
            CheckBattery();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static void ApplyLevel(int level)
        {
            level = Mathf.Clamp(level, 0, MaxLevel);
            GameSettings.QualityLevel = level;
            switch (level)
            {
                case 0:
                    QualitySettings.SetQualityLevel(0, true);
                    QualitySettings.shadows = ShadowQuality.Disable;
                    QualitySettings.shadowDistance = 0f;
                    QualitySettings.shadowCascades = 1;
                    QualitySettings.pixelLightCount = 0;
                    QualitySettings.antiAliasing = 0;
                    Application.targetFrameRate = 30;
                    break;
                case 1:
                    QualitySettings.SetQualityLevel(2, true);
                    QualitySettings.shadows = ShadowQuality.HardOnly;
                    // Batch G: shorter shadow range + one cascade —
                    // the yard is ~50 m across, 45 m/2 cascades was
                    // desktop-sized for a phone GPU.
                    QualitySettings.shadowDistance = 30f;
                    QualitySettings.shadowCascades = 1;
                    QualitySettings.pixelLightCount = 1;
                    QualitySettings.antiAliasing = 2;
                    Application.targetFrameRate = GameSettings.TargetFps == 30 ? 30 : 60;
                    break;
                default:
                    QualitySettings.SetQualityLevel(4, true);
                    QualitySettings.shadows = ShadowQuality.All;
                    QualitySettings.shadowDistance = 45f;
                    QualitySettings.shadowCascades = 2;
                    QualitySettings.pixelLightCount = 2;
                    QualitySettings.antiAliasing = 4;
                    Application.targetFrameRate = GameSettings.TargetFps == 30 ? 30 : 60;
                    break;
            }
            if (Instance != null) Instance._currentLevel = level;
        }

        private void Update()
        {
            _frameTimeSum += Time.unscaledDeltaTime;
            _frameCount++;
            _checkTimer += Time.unscaledDeltaTime;
            if (_checkTimer < 2f) return;
            _checkTimer = 0f;
            if (_frameCount == 0) return;
            float avgFps = _frameCount / _frameTimeSum;
            _frameTimeSum = 0f;
            _frameCount = 0;

            if (avgFps < 42f && _currentLevel > 0)
            {
                ApplyLevel(_currentLevel - 1);
                _goodTimer = 0f;
                GameEvents.RaiseToast("Quality reduced to keep the game smooth.");
            }
            else if (avgFps > 57f && _currentLevel < MaxLevel)
            {
                _goodTimer += 2f;
                if (_goodTimer >= 30f)
                {
                    ApplyLevel(_currentLevel + 1);
                    _goodTimer = 0f;
                }
            }
            else
            {
                _goodTimer = 0f;
            }
        }

        private void CheckBattery()
        {
            if (_batteryReduced) return;
            if (SystemInfo.batteryLevel >= 0f && SystemInfo.batteryLevel < 0.2f
                && SystemInfo.batteryStatus != BatteryStatus.Charging
                && SystemInfo.batteryStatus != BatteryStatus.Full)
            {
                _batteryReduced = true;
                ApplyLevel(0);
                GameEvents.RaiseToast("Battery low — quality reduced.");
            }
        }
    }
}
