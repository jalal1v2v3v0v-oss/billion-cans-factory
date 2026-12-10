using BillionCansFactory.Audio;
using BillionCansFactory.Core;
using BillionCansFactory.Save;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BillionCansFactory.UI
{
    /// <summary>
    /// Main menu (scene 01_MainMenu, guide sections 15, 16). Builds its
    /// own UI from code (Phase E): title, New Game, Continue (only when
    /// a save exists), Settings. No Inspector wiring needed.
    ///
    /// Continue is only enabled when a save file exists. It does not load
    /// the save itself: it sets ContinueRequested and loads the gameplay
    /// scene, and GameplayBootstrap restores the save there (the services
    /// and the player only exist in the gameplay scene).
    /// Uses legacy UnityEngine.UI.Text with the built-in Arial font, like
    /// the other code-built panels, so the scene runs with no imported
    /// font assets.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Header("Scenes")]
        [SerializeField] private string gameplaySceneName = "02_Gameplay";

        /// <summary>True when the player chose Continue; read by GameplayBootstrap.</summary>
        public static bool ContinueRequested { get; private set; }

        public static void ResetContinueRequest() => ContinueRequested = false;

        private SaveService _saveService;
        private Font _font;
        private SettingsPanel _settingsPanel;

        private void Awake()
        {
            GameSettings.LoadFromPlayerPrefs();
            _saveService = ServiceRegistry.Get<SaveService>() ?? new SaveService();
            GameBootstrapper.EnsureEventSystem();
            BuildUI();
            var settingsGO = new GameObject("SettingsPanel");
            _settingsPanel = settingsGO.AddComponent<SettingsPanel>();
            GameEvents.RaiseGameStateChanged(GameState.MainMenu);
        }

        /// <summary>Start fresh (keeps the old save file; it is overwritten on the next save).</summary>
        public void StartNewGame()
        {
            AudioManager.PlayClick();
            ContinueRequested = false;
            SceneManager.LoadScene(gameplaySceneName);
        }

        /// <summary>Continue from the existing save. Does nothing without a save file.</summary>
        public void ContinueGame()
        {
            if (!_saveService.HasSave)
            {
                GameEvents.RaiseToast("No save file yet.");
                AudioManager.PlayError();
                return;
            }
            AudioManager.PlayClick();
            ContinueRequested = true;
            SceneManager.LoadScene(gameplaySceneName);
        }

        private void BuildUI()
        {
            _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (_font == null)
                Debug.LogWarning("[MainMenu] Built-in Arial font not found; menu text may not render.");

            var canvasGO = new GameObject("MenuCanvas");
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGO.AddComponent<GraphicRaycaster>();
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            var root = new GameObject("MenuRoot");
            root.transform.SetParent(canvasGO.transform, false);
            var rootRect = root.AddComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            var bg = root.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.1f, 0.13f, 1f);

            var title = Label(root.transform, "Title", 54, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -140f));
            title.text = "Billion Cans Factory 3D";
            var subtitle = Label(root.transform, "Subtitle", 26, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -200f));
            subtitle.text = "Collect. Sort. Wash. Crush. Pack. Sell. — 1,000,000,000 cans.";

            ActionButton(root.transform, "NewGameButton", "New Game", new Vector2(0.5f, 0.5f),
                new Vector2(300f, 80f), new Vector2(0f, 40f),
                new Color(0.15f, 0.55f, 0.25f, 0.95f), StartNewGame);
            var continueButton = ActionButton(root.transform, "ContinueButton", "Continue",
                new Vector2(0.5f, 0.5f), new Vector2(300f, 80f), new Vector2(0f, -60f),
                new Color(0.2f, 0.35f, 0.6f, 0.95f), ContinueGame);
            continueButton.GetComponent<Button>().interactable = _saveService.HasSave;
            ActionButton(root.transform, "SettingsButton", "Settings", new Vector2(0.5f, 0.5f),
                new Vector2(300f, 80f), new Vector2(0f, -160f),
                new Color(0.25f, 0.25f, 0.28f, 0.95f),
                () => { AudioManager.PlayClick(); _settingsPanel?.Toggle(); });

            var version = Label(root.transform, "Version", 22, TextAnchor.LowerCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f));
            version.text = "v1.0 — Mobile only (Android + iOS)";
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
