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
        private Text _titleText;
        private Text _subtitleText;
        private Text _newGameText;
        private Text _continueText;
        private Text _settingsText;
        private Text _versionText;
        private Text _languageText;

        private void Awake()
        {
            GameSettings.LoadFromPlayerPrefs();
            AudioManager.Ensure(); // music starts in the menu, continues in game
            _saveService = ServiceRegistry.Get<SaveService>() ?? new SaveService();
            GameBootstrapper.EnsureEventSystem();
            BuildUI();
            RefreshLanguage();
            GameSettings.OnLanguageChanged += RefreshLanguage;
            var settingsGO = new GameObject("SettingsPanel");
            _settingsPanel = settingsGO.AddComponent<SettingsPanel>();
            GameEvents.RaiseGameStateChanged(GameState.MainMenu);
        }

        private void OnDestroy() => GameSettings.OnLanguageChanged -= RefreshLanguage;

        /// <summary>Apply the current language to every menu label.</summary>
        private void RefreshLanguage()
        {
            if (_titleText != null) _titleText.text = Strings.Title;
            if (_subtitleText != null) _subtitleText.text = Strings.Tagline;
            if (_newGameText != null) _newGameText.text = Strings.NewGame;
            if (_continueText != null) _continueText.text = Strings.Continue;
            if (_settingsText != null) _settingsText.text = Strings.Settings;
            if (_versionText != null) _versionText.text = Strings.Version;
            if (_languageText != null) _languageText.text = Strings.LanguageButton;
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
            bg.raycastTarget = false;
            BuildBackdrop(root.transform);

            // Title panel: translucent card + gold rule + coin discs.
            var titlePanel = UiStyle.Panel(root.transform, "TitlePanel",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -148f),
                new Vector2(920f, 196f), new Color(0.05f, 0.07f, 0.10f, 0.78f));
            UiStyle.AccentLine(titlePanel, 193f);
            UiStyle.Disc(titlePanel, "TitleCoinL", new Vector2(0f, 0.5f), new Vector2(52f, 0f), 54f, UiStyle.CoinGold);
            UiStyle.Disc(titlePanel, "TitleCoinLInner", new Vector2(0f, 0.5f), new Vector2(52f, 0f), 40f, UiStyle.CoinGoldLight);
            UiStyle.Disc(titlePanel, "TitleCoinR", new Vector2(1f, 0.5f), new Vector2(-52f, 0f), 54f, UiStyle.CoinGold);
            UiStyle.Disc(titlePanel, "TitleCoinRInner", new Vector2(1f, 0.5f), new Vector2(-52f, 0f), 40f, UiStyle.CoinGoldLight);

            var title = Label(root.transform, "Title", 54, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -118f));
            title.fontStyle = FontStyle.Bold;
            var titleShadow = title.gameObject.AddComponent<Shadow>();
            titleShadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
            titleShadow.effectDistance = new Vector2(3f, -3f);
            _titleText = title;
            var subtitle = Label(root.transform, "Subtitle", 26, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -186f));
            subtitle.color = new Color(1f, 0.92f, 0.7f, 1f);
            _subtitleText = subtitle;

            var newGameGO = ActionButton(root.transform, "NewGameButton", "New Game", new Vector2(0.5f, 0.5f),
                new Vector2(340f, 84f), new Vector2(0f, 30f),
                new Color(0.15f, 0.55f, 0.25f, 0.95f), StartNewGame);
            _newGameText = newGameGO.GetComponentInChildren<Text>();
            var continueButton = ActionButton(root.transform, "ContinueButton", "Continue",
                new Vector2(0.5f, 0.5f), new Vector2(340f, 84f), new Vector2(0f, -70f),
                new Color(0.2f, 0.35f, 0.6f, 0.95f), ContinueGame);
            _continueText = continueButton.GetComponentInChildren<Text>();
            continueButton.GetComponent<Button>().interactable = _saveService.HasSave;
            var settingsGO = ActionButton(root.transform, "SettingsButton", "Settings", new Vector2(0.5f, 0.5f),
                new Vector2(340f, 84f), new Vector2(0f, -170f),
                new Color(0.25f, 0.25f, 0.28f, 0.95f),
                () => { AudioManager.PlayClick(); _settingsPanel?.Toggle(); });
            _settingsText = settingsGO.GetComponentInChildren<Text>();

            // Language toggle (top-right): switches English <-> Arabic.
            var langGO = ActionButton(root.transform, "LanguageButton", "EN", new Vector2(1f, 1f),
                new Vector2(140f, 60f), new Vector2(-90f, -45f),
                new Color(0.35f, 0.3f, 0.15f, 0.95f),
                () => { AudioManager.PlayClick(); GameSettings.SetLanguage(GameSettings.IsArabic ? 0 : 1); });
            _languageText = langGO.GetComponentInChildren<Text>();

            var version = Label(root.transform, "Version", 20, TextAnchor.LowerCenter,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f));
            version.color = UiStyle.TextSoft;
            _versionText = version;
        }

        /// <summary>Layered plain-colour backdrop: dusk sky bands, sun disc,
        /// factory silhouette and yard strip along the bottom. Decoration
        /// only — nothing here raycasts.</summary>
        private void BuildBackdrop(Transform root)
        {
            (float top, float bottom, Color color)[] bands =
            {
                (1f, 0.72f, new Color(0.10f, 0.16f, 0.28f, 1f)),
                (0.72f, 0.48f, new Color(0.16f, 0.24f, 0.38f, 1f)),
                (0.48f, 0.30f, new Color(0.30f, 0.34f, 0.42f, 1f)),
                (0.30f, 0.16f, new Color(0.45f, 0.38f, 0.30f, 1f)),
                (0.16f, 0f, new Color(0.23f, 0.18f, 0.12f, 1f)),
            };
            foreach (var (top, bottom, color) in bands)
            {
                var band = UiStyle.Panel(root, "SkyBand", new Vector2(0f, bottom), new Vector2(1f, top),
                    Vector2.zero, Vector2.zero, color);
                band.offsetMin = Vector2.zero;
                band.offsetMax = Vector2.zero;
            }
            UiStyle.Disc(root, "Sun", new Vector2(0.82f, 0.62f), Vector2.zero, 110f,
                new Color(1f, 0.8f, 0.4f, 0.9f));
            UiStyle.Disc(root, "SunCore", new Vector2(0.82f, 0.62f), Vector2.zero, 84f,
                new Color(1f, 0.88f, 0.55f, 1f));

            var silhouette = new Color(0.06f, 0.08f, 0.11f, 1f);
            // Factory block, roof, chimney and can-pile mound.
            UiStyle.Panel(root, "FactoryBlock", new Vector2(0.06f, 0.16f), new Vector2(0.06f, 0.16f),
                new Vector2(170f, 55f), new Vector2(340f, 110f), silhouette);
            UiStyle.Panel(root, "FactoryRoof", new Vector2(0.06f, 0.16f), new Vector2(0.06f, 0.16f),
                new Vector2(170f, 118f), new Vector2(370f, 18f), silhouette);
            UiStyle.Panel(root, "Chimney", new Vector2(0.06f, 0.16f), new Vector2(0.06f, 0.16f),
                new Vector2(90f, 150f), new Vector2(36f, 90f), silhouette);
            UiStyle.Disc(root, "Smoke1", new Vector2(0.06f, 0.16f), new Vector2(90f, 215f), 34f,
                new Color(1f, 1f, 1f, 0.35f));
            UiStyle.Disc(root, "Smoke2", new Vector2(0.06f, 0.16f), new Vector2(112f, 245f), 46f,
                new Color(1f, 1f, 1f, 0.25f));
            UiStyle.Panel(root, "PileMound", new Vector2(0.94f, 0.16f), new Vector2(0.94f, 0.16f),
                new Vector2(-150f, 30f), new Vector2(300f, 60f), silhouette);
            UiStyle.Disc(root, "PileTop", new Vector2(0.94f, 0.16f), new Vector2(-150f, 58f), 120f, silhouette);
            // Lit windows on the factory block.
            for (int i = 0; i < 5; i++)
                UiStyle.Panel(root, "Window" + i, new Vector2(0.06f, 0.16f), new Vector2(0.06f, 0.16f),
                    new Vector2(60f + i * 56f, 62f), new Vector2(30f, 36f),
                    new Color(1f, 0.82f, 0.4f, 0.9f));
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
            // Same guard as the HUD labels: a zero-height rect with the
            // default verticalOverflow (Truncate) can swallow the text.
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private GameObject ActionButton(Transform parent, string name, string label,
            Vector2 anchor, Vector2 size, Vector2 anchoredPos, Color color, UnityAction onClick) =>
            UiStyle.CreateButton(parent, _font, name, label, anchor, size, anchoredPos, color, onClick);
    }
}
