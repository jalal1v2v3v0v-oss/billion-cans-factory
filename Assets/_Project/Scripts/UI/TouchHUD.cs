using BillionCansFactory.Audio;
using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Economy;
using BillionCansFactory.Factory;
using BillionCansFactory.Player;
using BillionCansFactory.Progression;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BillionCansFactory.UI
{
    /// <summary>
    /// The complete touch HUD, built from code (Phase B). No Inspector
    /// wiring, no authored prefabs: GameplayBootstrap adds this component
    /// and it builds the Canvas, the virtual joystick (bottom-left), the
    /// look-drag area (right side), the large action buttons (Interact /
    /// Jump / Run-hold / Drop), the pause button, and all HUD texts.
    ///
    /// Buttons sit ABOVE the look area in the hierarchy, so a tap on a
    /// button never rotates the camera. The root panel carries a
    /// SafeAreaFitter so notches and gesture bars never cover the HUD.
    /// Uses legacy UnityEngine.UI.Text with the built-in Arial font so
    /// the scene runs in a fresh project with no imported font assets;
    /// Phase E replaces this with authored TextMeshPro UI.
    /// </summary>
    public class TouchHUD : MonoBehaviour
    {
        public TouchJoystick Joystick { get; private set; }
        public TouchLookArea LookArea { get; private set; }

        /// <summary>Set by GameplayBootstrap: opens/closes the shop panel.</summary>
        public System.Action OnShopButtonPressed;

        /// <summary>Set by GameplayBootstrap: opens/closes the settings panel.</summary>
        public System.Action OnSettingsButtonPressed;

        private PlayerInputReader _inputReader;
        private Wallet _wallet;
        private CanCounterService _counter;
        private MissionService _missions;

        private Text _balanceText;
        private Text _carriedText;
        private Text _processedText;
        private Text _goalText;
        private Text _missionText;
        private Text _machineText;
        private Text _promptText;
        private Text _toastText;
        private Text _pauseLabel;
        private Text _pauseTextComponent;
        private Text _setText;
        private Text _shopText;
        private Text _moveLabel;
        private Text _useText;
        private Text _jumpText;
        private Text _runText;
        private Text _dropText;
        private GameObject _pauseText;
        private bool _paused;

        private PlayerInteractor _interactor;
        private float _machinePollTimer;

        private void Awake()
        {
            _wallet = ServiceRegistry.Get<Wallet>();
            _counter = ServiceRegistry.Get<CanCounterService>();
            _missions = ServiceRegistry.Get<MissionService>();
            _interactor = FindObjectOfType<PlayerInteractor>();
            BuildUI();
        }

        private void Start() => RefreshLanguage();

        /// <summary>Poll the targeted machine's status line and the goal progress (4x/second, not every frame).</summary>
        private void Update()
        {
            _machinePollTimer += Time.unscaledDeltaTime;
            if (_machinePollTimer < 0.25f) return;
            _machinePollTimer = 0f;
            if (_machineText != null)
            {
                if (_interactor != null && _interactor.CurrentTarget is MachineBase machine)
                    _machineText.text = machine.GetStatusLine();
                else
                    _machineText.text = string.Empty;
            }
            if (_goalText != null && _counter != null)
            {
                long total = _counter.TotalGenerated;
                float pct = total > 0 ? 100f * _counter.Processed / total : 0f;
                _goalText.text = Strings.Goal(CanCounterService.FormatShort(_counter.Processed),
                    CanCounterService.FormatShort(total), pct);
            }
        }

        private void OnEnable()
        {
            GameEvents.OnBalanceChanged += OnBalanceChanged;
            GameEvents.OnCarriedChanged += OnCarriedChanged;
            GameEvents.OnTotalProcessedChanged += OnTotalProcessedChanged;
            GameEvents.OnMissionUpdated += OnMissionUpdated;
            GameEvents.OnToastMessage += ShowToast;
            GameEvents.OnInteractionPromptChanged += OnPromptChanged;
            GameSettings.OnLanguageChanged += RefreshLanguage;
        }

        private void OnDisable()
        {
            GameEvents.OnBalanceChanged -= OnBalanceChanged;
            GameEvents.OnCarriedChanged -= OnCarriedChanged;
            GameEvents.OnTotalProcessedChanged -= OnTotalProcessedChanged;
            GameEvents.OnMissionUpdated -= OnMissionUpdated;
            GameEvents.OnToastMessage -= ShowToast;
            GameEvents.OnInteractionPromptChanged -= OnPromptChanged;
            GameSettings.OnLanguageChanged -= RefreshLanguage;
        }

        /// <summary>Apply the current language to every HUD label and button.</summary>
        public void RefreshLanguage()
        {
            if (_pauseTextComponent != null) _pauseTextComponent.text = Strings.Paused;
            if (_pauseLabel != null) _pauseLabel.text = _paused ? Strings.Resume : Strings.Pause;
            if (_setText != null) _setText.text = Strings.Set;
            if (_shopText != null) _shopText.text = Strings.Shop;
            if (_moveLabel != null) _moveLabel.text = Strings.MoveLabel;
            if (_useText != null) _useText.text = Strings.Use;
            if (_jumpText != null) _jumpText.text = Strings.Jump;
            if (_runText != null) _runText.text = Strings.Run;
            if (_dropText != null) _dropText.text = Strings.Drop;
            RefreshAll();
            if (_interactor != null && _interactor.CurrentTarget != null)
                OnPromptChanged(_interactor.CurrentTarget.InteractionLabel);
        }

        public void SetInputReader(PlayerInputReader reader) => _inputReader = reader;

        private PlayerInputReader Reader
        {
            get
            {
                if (_inputReader == null)
                    _inputReader = FindObjectOfType<PlayerInputReader>();
                return _inputReader;
            }
        }

        // ---------- HUD updates (event-driven, never every frame) ----------

        private void RefreshAll()
        {
            if (_wallet != null) OnBalanceChanged(_wallet.Balance);
            if (_counter != null) OnTotalProcessedChanged(_counter.Processed);
            var inventory = FindObjectOfType<PlayerInventory>();
            OnCarriedChanged(inventory != null ? inventory.CarriedCount : 0,
                inventory != null ? inventory.Capacity : 10);
            OnMissionUpdated(_missions?.ActiveMission?.missionId ?? string.Empty);
        }

        private void OnBalanceChanged(long balance)
        {
            if (_balanceText != null) _balanceText.text = Strings.Coins(balance);
        }

        private void OnCarriedChanged(long carried, long capacity)
        {
            if (_carriedText != null) _carriedText.text = Strings.Bag(carried, capacity);
        }

        private void OnTotalProcessedChanged(long total)
        {
            if (_processedText != null)
                _processedText.text = Strings.Processed(CanCounterService.FormatShort(total));
        }

        private void OnMissionUpdated(string missionId)
        {
            if (_missionText == null) return;
            var mission = _missions?.ActiveMission;
            if (mission == null) { _missionText.text = string.Empty; return; }
            long progress = _missions.GetProgress(mission.missionId);
            _missionText.text = Strings.Mission(Strings.MissionName(mission.missionId),
                progress, mission.targetAmount);
        }

        private void OnPromptChanged(string text)
        {
            if (_promptText == null) return;
            _promptText.text = Strings.Prompt(text);
            _promptText.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        private void ShowToast(string message)
        {
            if (_toastText == null) return;
            _toastText.text = Strings.Toast(message);
            CancelInvoke(nameof(ClearToast));
            Invoke(nameof(ClearToast), 3f);
        }

        private void ClearToast()
        {
            if (_toastText != null) _toastText.text = string.Empty;
        }

        // ---------- Pause (Phase B: simple time freeze + overlay) ----------

        private void TogglePause()
        {
            AudioManager.PlayClick();
            _paused = !_paused;
            Time.timeScale = _paused ? 0f : 1f;
            if (_pauseText != null) _pauseText.SetActive(_paused);
            if (_pauseLabel != null) _pauseLabel.text = _paused ? Strings.Resume : Strings.Pause;
            var reader = Reader;
            if (reader == null) return;
            var controller = reader.GetComponent<PlayerController>();
            if (controller != null) controller.SetMovementEnabled(!_paused);
            var camera = reader.GetComponentInChildren<FirstPersonCamera>();
            if (camera != null) camera.SetLookEnabled(!_paused);
        }

        // ---------- UI construction ----------

        private Font _font;

        private void BuildUI()
        {
            _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (_font == null)
                Debug.LogWarning("[TouchHUD] Built-in Arial font not found; HUD text may not render.");

            var canvasGO = new GameObject("TouchCanvas");
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGO.AddComponent<GraphicRaycaster>();
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            var root = Rect(canvasGO.transform, "SafeRoot", Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<SafeAreaFitter>();

            // Look area FIRST (bottom of hierarchy): everything else draws over it.
            var lookGO = new GameObject("LookArea");
            lookGO.transform.SetParent(root, false);
            var lookRect = lookGO.AddComponent<RectTransform>();
            lookRect.anchorMin = new Vector2(0.38f, 0f);
            lookRect.anchorMax = Vector2.one;
            lookRect.offsetMin = Vector2.zero;
            lookRect.offsetMax = Vector2.zero;
            var lookImage = lookGO.AddComponent<Image>();
            lookImage.color = new Color(0f, 0f, 0f, 0f); // invisible, still raycastable
            LookArea = lookGO.AddComponent<TouchLookArea>();

            // Joystick (bottom-left). Build #9 shipped it nearly invisible
            // (a 14% white disc on brown ground) and the player never found
            // it, so nobody moved in 60 seconds of play: a dark underlay
            // disc now guarantees contrast against sky and ground alike,
            // with a brighter ring and knob on top.
            var joyUnderGO = new GameObject("JoystickUnderlay");
            joyUnderGO.transform.SetParent(root, false);
            var joyUnder = joyUnderGO.AddComponent<RectTransform>();
            joyUnder.anchorMin = Vector2.zero;
            joyUnder.anchorMax = Vector2.zero;
            joyUnder.anchoredPosition = new Vector2(170f, 170f);
            joyUnder.sizeDelta = new Vector2(300f, 300f);
            var joyUnderImage = joyUnderGO.AddComponent<Image>();
            joyUnderImage.sprite = CircleSprite();
            joyUnderImage.color = new Color(0f, 0f, 0f, 0.45f);
            joyUnderImage.raycastTarget = false; // never eats touches

            var joyGO = new GameObject("Joystick");
            joyGO.transform.SetParent(root, false);
            var joyBg = joyGO.AddComponent<RectTransform>();
            joyBg.anchorMin = Vector2.zero;
            joyBg.anchorMax = Vector2.zero;
            joyBg.anchoredPosition = new Vector2(170f, 170f);
            joyBg.sizeDelta = new Vector2(260f, 260f);
            var joyImage = joyGO.AddComponent<Image>();
            joyImage.sprite = CircleSprite();
            joyImage.color = new Color(1f, 1f, 1f, 0.32f);

            var knobGO = new GameObject("Knob");
            knobGO.transform.SetParent(joyGO.transform, false);
            var knob = knobGO.AddComponent<RectTransform>();
            knob.anchorMin = new Vector2(0.5f, 0.5f);
            knob.anchorMax = new Vector2(0.5f, 0.5f);
            knob.anchoredPosition = Vector2.zero;
            knob.sizeDelta = new Vector2(130f, 130f);
            var knobImage = knobGO.AddComponent<Image>();
            knobImage.sprite = CircleSprite();
            knobImage.color = new Color(1f, 1f, 1f, 0.85f);

            Joystick = joyGO.AddComponent<TouchJoystick>();
            Joystick.SetParts(joyBg, knob, 110f);

            // Small label above the stick so the player finds it at a
            // glance — in two builds nobody found the joystick.
            _moveLabel = Label(root, "MoveLabel", 24, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(170f, 352f));
            _moveLabel.text = Strings.MoveLabel;

            // Top bar texts.
            _balanceText = Label(root, "BalanceText", 34, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(0.4f, 1f), new Vector2(20f, -16f));
            _carriedText = Label(root, "CarriedText", 28, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(0.4f, 1f), new Vector2(20f, -60f));
            _goalText = Label(root, "GoalText", 24, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(0.4f, 1f), new Vector2(20f, -100f));
            _processedText = Label(root, "ProcessedText", 28, TextAnchor.UpperCenter,
                new Vector2(0.3f, 1f), new Vector2(0.7f, 1f), new Vector2(0f, -16f));
            _missionText = Label(root, "MissionText", 26, TextAnchor.UpperCenter,
                new Vector2(0.3f, 1f), new Vector2(0.7f, 1f), new Vector2(0f, -56f));
            _machineText = Label(root, "MachineText", 24, TextAnchor.UpperCenter,
                new Vector2(0.2f, 1f), new Vector2(0.8f, 1f), new Vector2(0f, -92f));

            // Centre prompt + toast.
            _promptText = Label(root, "PromptText", 30, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -90f));
            _promptText.gameObject.SetActive(false);
            _toastText = Label(root, "ToastText", 28, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 110f));

            // Pause overlay text.
            _pauseText = Label(root, "PauseText", 44, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero).gameObject;
            _pauseTextComponent = _pauseText.GetComponent<Text>();
            if (_pauseTextComponent != null) _pauseTextComponent.text = Strings.Paused;
            _pauseText.SetActive(false);

            // Action buttons (bottom-right, above the look area).
            Vector2 br = new Vector2(1f, 0f);
            var interact = ActionButton(root, "InteractButton", "USE", br,
                new Vector2(210f, 110f), new Vector2(-130f, 95f),
                new Color(0.15f, 0.55f, 0.25f, 0.9f),
                () => Reader?.OnInteractButton());
            interact.GetComponentInChildren<Text>().fontSize = 34;
            _useText = interact.GetComponentInChildren<Text>();
            var jumpGO = ActionButton(root, "JumpButton", "Jump", br,
                new Vector2(150f, 100f), new Vector2(-330f, 95f),
                new Color(0.2f, 0.35f, 0.6f, 0.9f),
                () => Reader?.OnJumpButton());
            _jumpText = jumpGO.GetComponentInChildren<Text>();
            var run = ActionButton(root, "RunButton", "Run", br,
                new Vector2(150f, 100f), new Vector2(-130f, 235f),
                new Color(0.6f, 0.45f, 0.15f, 0.9f), null);
            _runText = run.GetComponentInChildren<Text>();
            AddHold(run, held => Reader?.SetRunHeld(held));
            var dropGO = ActionButton(root, "DropButton", "Drop", br,
                new Vector2(130f, 80f), new Vector2(-330f, 235f),
                new Color(0.5f, 0.2f, 0.2f, 0.9f),
                () => Reader?.OnDropButton());
            _dropText = dropGO.GetComponentInChildren<Text>();

            // Settings button (top-right, left of shop).
            var setGO = ActionButton(root, "SettingsButton", "Set", new Vector2(1f, 1f),
                new Vector2(130f, 70f), new Vector2(-375f, -45f),
                new Color(0.25f, 0.25f, 0.28f, 0.9f),
                () => { AudioManager.PlayClick(); OnSettingsButtonPressed?.Invoke(); });
            _setText = setGO.GetComponentInChildren<Text>();

            // Shop button (top-right, left of pause).
            var shopGO = ActionButton(root, "ShopButton", "Shop", new Vector2(1f, 1f),
                new Vector2(130f, 70f), new Vector2(-230f, -45f),
                new Color(0.6f, 0.45f, 0.1f, 0.9f),
                () => { AudioManager.PlayClick(); OnShopButtonPressed?.Invoke(); });
            _shopText = shopGO.GetComponentInChildren<Text>();

            // Pause button (top-right).
            var pause = ActionButton(root, "PauseButton", "Pause", new Vector2(1f, 1f),
                new Vector2(130f, 70f), new Vector2(-85f, -45f),
                new Color(0.25f, 0.25f, 0.28f, 0.9f), TogglePause);
            _pauseLabel = pause.GetComponentInChildren<Text>();
        }

        private RectTransform Rect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private Text Label(Transform parent, string name, int fontSize, TextAnchor align,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos)
        {
            var rect = Rect(parent, name, anchorMin, anchorMax);
            rect.anchoredPosition = anchoredPos;
            var text = rect.gameObject.AddComponent<Text>();
            text.font = _font;
            text.fontSize = fontSize;
            text.alignment = align;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            // Build #9 shipped with an invisible top bar: these labels use
            // Upper* alignment on a zero-height rect, and the default
            // verticalOverflow (Truncate) drops every line that starts
            // below the rect. Overflow lets the text draw past the rect.
            text.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(2f, -2f);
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

        private static void AddHold(GameObject buttonGO, UnityAction<bool> onHold)
        {
            var trigger = buttonGO.AddComponent<EventTrigger>();
            var down = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            down.callback.AddListener(_ => onHold?.Invoke(true));
            trigger.triggers.Add(down);
            var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            up.callback.AddListener(_ => onHold?.Invoke(false));
            trigger.triggers.Add(up);
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => onHold?.Invoke(false));
            trigger.triggers.Add(exit);
        }

        /// <summary>
        /// Round sprite for the joystick. Build #11 proved a sprite
        /// generated at runtime never renders on the phone (the joystick
        /// was invisible in two builds), while every plain-colour Image
        /// renders fine. Unity's built-in Knob sprite ships in every
        /// build; if it is ever missing, the Image falls back to a solid
        /// colour rect, which still draws.
        /// </summary>
        private static Sprite CircleSprite() =>
            Resources.GetBuiltinResource<Sprite>("UI/Skin/Knob.psd");
    }
}
