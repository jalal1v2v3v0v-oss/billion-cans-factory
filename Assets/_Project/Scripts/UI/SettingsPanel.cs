using System.Collections.Generic;
using BillionCansFactory.Audio;
using BillionCansFactory.Core;
using BillionCansFactory.Player;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BillionCansFactory.UI
{
    /// <summary>
    /// Phase E: the settings panel, built from code and usable in any
    /// scene (menu and gameplay). Touch sensitivity, invert Y, haptics,
    /// camera shake, mute, master volume, and render quality. Changes
    /// apply immediately and persist to PlayerPrefs (GameSettings); the
    /// game save also carries them (SaveData) and wins on load.
    /// The panel is a separate Canvas (sorting order 11) so it draws
    /// above the HUD and the shop.
    /// Uses legacy UnityEngine.UI with the built-in Arial font, like
    /// TouchHUD and ShopPanel, so it runs with no imported font assets.
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        /// <summary>Raised with true when the panel opens, false when it closes.</summary>
        public System.Action<bool> OnVisibilityChanged;

        private GameObject _root;
        private Font _font;
        private Text _sensitivityValue;
        private Text _volumeValue;
        private Button[] _qualityButtons = new Button[3];
        private Text _titleText;
        private Text _languageText;
        private readonly Text[] _qualityButtonTexts = new Text[3];
        private readonly Dictionary<Text, string> _labelKeys = new Dictionary<Text, string>();

        private void Awake()
        {
            BuildUI();
        }

        private void OnEnable() => GameSettings.OnLanguageChanged += RefreshLanguage;
        private void OnDisable() => GameSettings.OnLanguageChanged -= RefreshLanguage;

        /// <summary>Apply the current language to every settings label.</summary>
        private void RefreshLanguage()
        {
            if (_titleText != null) _titleText.text = Strings.SettingsTitle;
            foreach (var pair in _labelKeys)
                if (pair.Key != null) pair.Key.text = LocalizeLabel(pair.Value);
            if (_qualityButtonTexts != null)
                for (int i = 0; i < _qualityButtonTexts.Length; i++)
                    if (_qualityButtonTexts[i] != null)
                        _qualityButtonTexts[i].text = i == 0 ? Strings.QualityLow
                            : i == 1 ? Strings.QualityMedium : Strings.QualityHigh;
            if (_languageText != null) _languageText.text = Strings.LanguageName;
            Refresh();
        }

        private static string LocalizeLabel(string englishKey) => englishKey switch
        {
            "Touch Sensitivity" => Strings.TouchSensitivity,
            "Volume" => Strings.Volume,
            "Invert camera Y" => Strings.InvertCameraY,
            "Haptics" => Strings.Haptics,
            "Camera shake" => Strings.CameraShake,
            "Mute all sound" => Strings.MuteAllSound,
            "Quality" => Strings.Quality,
            _ => englishKey,
        };

        public void Toggle()
        {
            if (_root == null) return;
            bool open = !_root.activeSelf;
            _root.SetActive(open);
            if (open) RefreshLanguage();
            OnVisibilityChanged?.Invoke(open);
        }

        public void Close()
        {
            if (_root == null || !_root.activeSelf) return;
            _root.SetActive(false);
            AudioManager.PlayClick();
            OnVisibilityChanged?.Invoke(false);
        }

        private void Refresh()
        {
            if (_sensitivityValue != null)
                _sensitivityValue.text = GameSettings.TouchSensitivity.ToString("F1");
            if (_volumeValue != null)
                _volumeValue.text = $"{Mathf.RoundToInt(GameSettings.MasterVolume * 100f)}%";
            RefreshQualityButtons();
        }

        private void RefreshQualityButtons()
        {
            for (int i = 0; i < _qualityButtons.Length; i++)
            {
                var button = _qualityButtons[i];
                if (button == null) continue;
                var image = button.GetComponent<Image>();
                if (image == null) continue;
                bool selected = i == GameSettings.QualityLevel;
                image.color = selected
                    ? new Color(0.15f, 0.55f, 0.25f, 0.95f)
                    : new Color(0.25f, 0.25f, 0.28f, 0.95f);
            }
        }

        private void ApplySensitivity(float value)
        {
            GameSettings.TouchSensitivity = value;
            var camera = FindObjectOfType<FirstPersonCamera>();
            if (camera != null) camera.SetSensitivity(value);
            if (_sensitivityValue != null) _sensitivityValue.text = value.ToString("F1");
            GameSettings.SaveToPlayerPrefs();
        }

        private void ApplyVolume(float value)
        {
            GameSettings.MasterVolume = value;
            AudioManager.ApplyMute();
            if (_volumeValue != null) _volumeValue.text = $"{Mathf.RoundToInt(value * 100f)}%";
            GameSettings.SaveToPlayerPrefs();
        }

        private void ApplyQuality(int level)
        {
            QualityManager.ApplyLevel(level);
            RefreshQualityButtons();
            GameSettings.SaveToPlayerPrefs();
        }

        // ---------- UI construction ----------

        private void BuildUI()
        {
            _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (_font == null)
                Debug.LogWarning("[SettingsPanel] Built-in Arial font not found; settings text may not render.");

            var canvasGO = new GameObject("SettingsCanvas");
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 11;
            canvasGO.AddComponent<GraphicRaycaster>();
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            _root = new GameObject("SettingsRoot");
            _root.transform.SetParent(canvasGO.transform, false);
            var rootRect = _root.AddComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            var dim = _root.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.6f);

            var panel = new GameObject("Panel");
            panel.transform.SetParent(_root.transform, false);
            var panelRect = panel.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(900f, 600f);
            panelRect.anchoredPosition = Vector2.zero;
            var panelImage = panel.AddComponent<Image>();
            panelImage.color = new Color(0.12f, 0.13f, 0.16f, 0.97f);

            var title = Label(panel.transform, "Title", 36, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -40f));
            _titleText = title;
            ActionButton(panel.transform, "CloseButton", "X", new Vector2(1f, 1f),
                new Vector2(70f, 60f), new Vector2(-50f, -40f),
                new Color(0.5f, 0.2f, 0.2f, 0.95f), Close);
            // Language toggle in the title bar (works in menu and in game).
            var langButton = ActionButton(panel.transform, "LanguageButton", Strings.LanguageName,
                new Vector2(1f, 1f), new Vector2(170f, 60f), new Vector2(-210f, -40f),
                new Color(0.35f, 0.3f, 0.15f, 0.95f),
                () => GameSettings.SetLanguage(GameSettings.IsArabic ? 0 : 1));
            _languageText = langButton.GetComponentInChildren<Text>();

            float y = -120f;
            _sensitivityValue = SliderRow(panel.transform, "Touch Sensitivity", y,
                0.1f, 5f, GameSettings.TouchSensitivity, ApplySensitivity);
            y -= 70f;
            _volumeValue = SliderRow(panel.transform, "Volume", y,
                0f, 1f, GameSettings.MasterVolume, ApplyVolume);
            y -= 70f;
            ToggleRow(panel.transform, "Invert camera Y", y, GameSettings.InvertY, value =>
            {
                GameSettings.InvertY = value;
                var camera = FindObjectOfType<FirstPersonCamera>();
                if (camera != null) camera.SetInvertY(value);
                GameSettings.SaveToPlayerPrefs();
            });
            y -= 70f;
            ToggleRow(panel.transform, "Haptics", y, GameSettings.HapticsEnabled, value =>
            {
                GameSettings.HapticsEnabled = value;
                GameSettings.SaveToPlayerPrefs();
            });
            y -= 70f;
            ToggleRow(panel.transform, "Camera shake", y, GameSettings.CameraShakeEnabled, value =>
            {
                GameSettings.CameraShakeEnabled = value;
                GameSettings.SaveToPlayerPrefs();
            });
            y -= 70f;
            ToggleRow(panel.transform, "Mute all sound", y, GameSettings.Muted, value =>
            {
                GameSettings.Muted = value;
                AudioManager.ApplyMute();
                GameSettings.SaveToPlayerPrefs();
            });
            y -= 90f;
            QualityRow(panel.transform, y);

            _root.SetActive(false);
        }

        private Text SliderRow(Transform panel, string labelText, float y,
            float min, float max, float value, UnityAction<float> onChanged)
        {
            var label = Label(panel.transform, labelText, 26, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, y));
            label.text = LocalizeLabel(labelText);
            _labelKeys[label] = labelText;

            var sliderGO = new GameObject(labelText + "Slider");
            sliderGO.transform.SetParent(panel.transform, false);
            var sliderRect = sliderGO.AddComponent<RectTransform>();
            sliderRect.anchorMin = new Vector2(0.5f, 1f);
            sliderRect.anchorMax = new Vector2(0.5f, 1f);
            sliderRect.anchoredPosition = new Vector2(80f, y);
            sliderRect.sizeDelta = new Vector2(360f, 30f);
            var slider = sliderGO.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = value;

            var bgGO = new GameObject("Background");
            bgGO.transform.SetParent(sliderGO.transform, false);
            var bgRect = bgGO.AddComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            var bgImage = bgGO.AddComponent<Image>();
            bgImage.color = new Color(1f, 1f, 1f, 0.2f);

            var fillGO = new GameObject("Fill");
            fillGO.transform.SetParent(sliderGO.transform, false);
            var fillRect = fillGO.AddComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            var fillImage = fillGO.AddComponent<Image>();
            fillImage.color = new Color(0.15f, 0.55f, 0.25f, 0.9f);
            slider.fillRect = fillRect;
            slider.targetGraphic = fillImage;

            var valueText = Label(panel.transform, labelText + "Value", 26, TextAnchor.MiddleLeft,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-120f, y));
            slider.onValueChanged.AddListener(onChanged);
            return valueText;
        }

        private void ToggleRow(Transform panel, string labelText, float y, bool initial,
            UnityAction<bool> onChanged)
        {
            var label = Label(panel.transform, labelText, 26, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, y));
            label.text = LocalizeLabel(labelText);
            _labelKeys[label] = labelText;

            var toggleGO = new GameObject(labelText + "Toggle");
            toggleGO.transform.SetParent(panel.transform, false);
            var toggleRect = toggleGO.AddComponent<RectTransform>();
            toggleRect.anchorMin = new Vector2(1f, 1f);
            toggleRect.anchorMax = new Vector2(1f, 1f);
            toggleRect.anchoredPosition = new Vector2(-90f, y);
            toggleRect.sizeDelta = new Vector2(56f, 56f);
            var bgImage = toggleGO.AddComponent<Image>();
            bgImage.color = new Color(1f, 1f, 1f, 0.25f);

            var checkGO = new GameObject("Checkmark");
            checkGO.transform.SetParent(toggleGO.transform, false);
            var checkRect = checkGO.AddComponent<RectTransform>();
            checkRect.anchorMin = new Vector2(0.5f, 0.5f);
            checkRect.anchorMax = new Vector2(0.5f, 0.5f);
            checkRect.sizeDelta = new Vector2(40f, 40f);
            var checkImage = checkGO.AddComponent<Image>();
            checkImage.color = new Color(0.15f, 0.8f, 0.3f, 0.95f);

            var toggle = toggleGO.AddComponent<Toggle>();
            toggle.targetGraphic = bgImage;
            toggle.graphic = checkImage;
            toggle.isOn = initial;
            toggle.onValueChanged.AddListener(onChanged);
        }

        private void QualityRow(Transform panel, float y)
        {
            var label = Label(panel.transform, "Quality", 26, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, y));
            label.text = Strings.Quality;
            _labelKeys[label] = "Quality";
            string[] names = { "Low", "Medium", "High" };
            for (int i = 0; i < names.Length; i++)
            {
                int level = i;
                var button = ActionButton(panel.transform, "Quality" + names[i], names[i],
                    new Vector2(0.5f, 1f), new Vector2(150f, 56f),
                    new Vector2(-120f + i * 170f, y),
                    new Color(0.25f, 0.25f, 0.28f, 0.95f),
                    () => ApplyQuality(level));
                _qualityButtons[i] = button.GetComponent<Button>();
                _qualityButtonTexts[i] = button.GetComponentInChildren<Text>();
            }
            RefreshQualityButtons();
        }

        private Text Label(Transform parent, string name, int fontSize, TextAnchor align,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.anchoredPosition = anchoredPos;
            var text = go.AddComponent<Text>();
            text.font = _font;
            text.fontSize = fontSize;
            text.alignment = align;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            // Guard: a zero-height rect with the default verticalOverflow
            // (Truncate) can swallow the text (see TouchHUD).
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private GameObject ActionButton(Transform parent, string name, string label,
            Vector2 anchor, Vector2 size, Vector2 anchoredPos, Color color, UnityAction onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.sizeDelta = size;
            rect.anchoredPosition = anchoredPos;
            var image = go.AddComponent<Image>();
            image.color = color;
            var button = go.AddComponent<Button>();
            if (onClick != null) button.onClick.AddListener(onClick);
            var textGO = new GameObject("Label");
            textGO.transform.SetParent(go.transform, false);
            var textRect = textGO.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            var text = textGO.AddComponent<Text>();
            text.font = _font;
            text.fontSize = 28;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.text = label;
            return go;
        }
    }
}
