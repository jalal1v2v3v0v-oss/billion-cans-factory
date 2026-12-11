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
    /// look-drag area (right side), the contextual action buttons
    /// (batch 4: USE near interactables, JUMP while moving, DROP while
    /// carrying, auto-run at full joystick deflection), the pause
    /// button, and all HUD texts.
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
        public System.Action OnStatsButtonPressed; // Batch A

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
        private Text _toastText;
        private Text _pauseLabel;
        private Text _pauseTextComponent;
        private Text _setText;
        private Text _shopText;
        private Text _statsText;
        private Text _goldenText;
        private Text _moveLabel;
        private Text _useLabel;
        private Text _jumpLabel;
        private Text _dropLabel;
        private Text _runBadgeLabel;
        private GameObject _pauseText;
        private RectTransform _toastPill;
        private RectTransform _goalFill;
        private RectTransform _xpFill; // Batch F factory XP bar
        private int _lastFactoryLevel = -1;
        private int _lastGoldenSecond = -1; // Batch G perf
        private string _lastMachineLine;
        private string _lastGoalLine;
        private bool _paused;

        // Contextual action buttons (batch 4, user design): USE appears
        // only near an interactable with a context icon + label, DROP
        // only while the bag is non-empty, JUMP only while moving, and
        // RUN has no button — full joystick deflection auto-runs with
        // a badge above the stick.
        private enum ContextIcon { Hand, Coin, Gear, Lock }

        private sealed class ContextButton
        {
            public GameObject GO;
            public RectTransform Rect;
            public CanvasGroup Group;
            public Button Button;
            public bool Shown;
            public float Anim; // 0 hidden .. 1 fully shown

            public void Tick(float dt)
            {
                float target = Shown ? 1f : 0f;
                if (Mathf.Approximately(Anim, target) && !Shown)
                {
                    if (GO.activeSelf) GO.SetActive(false);
                    return;
                }
                if (Shown && !GO.activeSelf) GO.SetActive(true);
                Anim = Mathf.MoveTowards(Anim, target, dt / 0.16f);
                float ease = 1f - (1f - Anim) * (1f - Anim);
                float scale = Mathf.Lerp(0.55f, 1f, ease);
                Rect.localScale = new Vector3(scale, scale, 1f);
                Group.alpha = Anim;
                Group.blocksRaycasts = Shown;
                if (Button != null) Button.interactable = Shown && Anim > 0.6f;
                if (!Shown && Anim <= 0.001f) GO.SetActive(false);
            }
        }

        private ContextButton _useButton;
        private ContextButton _jumpButton;
        private ContextButton _dropButton;
        private ContextButton _runBadge;
        private RectTransform _useIconRoot;
        private ContextIcon _useIconKind = ContextIcon.Hand;
        private bool _useIconBuilt;
        private string _currentPromptLabel;
        private bool _autoRunning;
        private float _runHoldTimer;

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

        /// <summary>Contextual buttons + auto-run every frame (cheap);
        /// machine status and goal progress poll 4x/second.</summary>
        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            UpdateContextual(dt);

            if (_goldenText != null)
            {
                bool golden = GameStats.GoldenActive;
                if (_goldenText.gameObject.activeSelf != golden)
                    _goldenText.gameObject.SetActive(golden);
                if (golden)
                {
                    // Batch G: only rebuild (and re-shape Arabic)
                    // when the displayed second actually changes.
                    int second = Mathf.CeilToInt(
                        GameStats.GoldenRemaining);
                    if (second != _lastGoldenSecond)
                    {
                        _lastGoldenSecond = second;
                        _goldenText.text = Strings.GoldenTimer(second);
                    }
                }
                else _lastGoldenSecond = -1;
            }
            _machinePollTimer += dt;
            if (_machinePollTimer < 0.25f) return;
            _machinePollTimer = 0f;
            if (_machineText != null)
            {
                string line = _interactor != null &&
                    _interactor.CurrentTarget is MachineBase machine
                    ? machine.GetStatusLine() : string.Empty;
                if (line != _lastMachineLine)
                {
                    _lastMachineLine = line;
                    _machineText.text = Strings.Toast(line);
                }
            }
            if (_goalText != null && _counter != null)
            {
                long total = _counter.TotalGenerated;
                float pct = total > 0 ? 100f * _counter.Processed / total : 0f;
                string goalLine = Strings.Goal(
                    CanCounterService.FormatShort(_counter.Processed),
                    CanCounterService.FormatShort(total), pct);
                if (goalLine != _lastGoalLine)
                {
                    _lastGoalLine = goalLine;
                    _goalText.text = goalLine;
                }
                if (_goalFill != null)
                {
                    float frac = total > 0
                        ? Mathf.Clamp01((float)_counter.Processed / total) : 0f;
                    _goalFill.anchorMax = new Vector2(Mathf.Max(frac, 0.002f), 1f);
                }
            }
            // Batch F: factory XP fill + level suffix refresh.
            if (_xpFill != null)
                _xpFill.anchorMax = new Vector2(
                    Mathf.Max(FactoryLevel.ProgressFraction, 0.002f), 1f);
            if (_lastFactoryLevel != FactoryLevel.Level)
            {
                _lastFactoryLevel = FactoryLevel.Level;
                if (_counter != null)
                    OnTotalProcessedChanged(_counter.Processed);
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
            if (_autoRunning) SetAutoRun(false);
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
            if (_statsText != null) _statsText.text = Strings.Stats;
            if (_moveLabel != null) _moveLabel.text = Strings.MoveLabel;
            if (_jumpLabel != null) _jumpLabel.text = Strings.Jump;
            if (_dropLabel != null) _dropLabel.text = Strings.Drop;
            if (_runBadgeLabel != null) _runBadgeLabel.text = Strings.Run;
            RefreshAll();
            if (_interactor != null && _interactor.CurrentTarget != null)
                OnPromptChanged(_interactor.CurrentTarget.InteractionLabel, force: true);
            else
                OnPromptChanged(null, force: true);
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
            if (_dropButton != null) _dropButton.Shown = carried > 0;
        }

        private void OnTotalProcessedChanged(long total)
        {
            if (_processedText != null)
                _processedText.text = Strings.ProcessedWithLevel(
                    CanCounterService.FormatShort(total), FactoryLevel.Level);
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

        /// <summary>
        /// The interaction prompt IS the USE button now (batch 4): the
        /// interactor raises this every frame, so unchanged labels
        /// early-out. Empty label hides the button; a label shows it
        /// with the context icon + the translated prompt as its label.
        /// </summary>
        private void OnPromptChanged(string text) => OnPromptChanged(text, force: false);

        private void OnPromptChanged(string text, bool force)
        {
            if (_useButton == null) return;
            if (!force && text == _currentPromptLabel) return;
            _currentPromptLabel = text;
            if (string.IsNullOrEmpty(text))
            {
                _useButton.Shown = false;
                return;
            }
            ContextIcon kind = IconForLabel(text);
            if (!_useIconBuilt || kind != _useIconKind)
            {
                _useIconKind = kind;
                _useIconBuilt = true;
                BuildContextIcon(_useIconRoot, kind);
                UiStyle.SetRoundButtonColor(_useButton.GO, ColorForIcon(kind));
            }
            if (_useLabel != null) _useLabel.text = Strings.Prompt(text);
            _useButton.Shown = true;
        }

        private static ContextIcon IconForLabel(string label)
        {
            if (label == "Sell cans" || label == "Sell packed cans")
                return ContextIcon.Coin;
            if (label == "Feed cans into sorter" || label.StartsWith("Check "))
                return ContextIcon.Gear;
            if (label.StartsWith("Unlock ") || label.EndsWith(" (open)"))
                return ContextIcon.Lock;
            return ContextIcon.Hand; // "Pick up can" + unknown fallback
        }

        private static Color ColorForIcon(ContextIcon kind) => kind switch
        {
            ContextIcon.Coin => new Color(0.72f, 0.52f, 0.1f, 0.95f),
            ContextIcon.Gear => new Color(0.2f, 0.38f, 0.62f, 0.95f),
            ContextIcon.Lock => new Color(0.72f, 0.4f, 0.12f, 0.95f),
            _ => new Color(0.15f, 0.55f, 0.25f, 0.95f),
        };

        /// <summary>
        /// Per-frame contextual logic: button pop animations, JUMP
        /// visible while moving, auto-run at near-full joystick
        /// deflection (sustained 0.15s, hysteresis 0.92/0.80 so it
        /// never flickers) feeding the same SetRunHeld flag the old
        /// Run button used, with the run badge above the stick.
        /// </summary>
        private void UpdateContextual(float dt)
        {
            float magnitude = (!_paused && Joystick != null)
                ? Joystick.Value.magnitude : 0f;

            if (_jumpButton != null) _jumpButton.Shown = magnitude > 0.15f;

            if (!_autoRunning)
            {
                _runHoldTimer = magnitude > 0.92f ? _runHoldTimer + dt : 0f;
                if (_runHoldTimer >= 0.15f) SetAutoRun(true);
            }
            else if (magnitude < 0.80f)
            {
                SetAutoRun(false);
            }
            if (_runBadge != null) _runBadge.Shown = _autoRunning;

            _useButton?.Tick(dt);
            _jumpButton?.Tick(dt);
            _dropButton?.Tick(dt);
            _runBadge?.Tick(dt);
        }

        private void SetAutoRun(bool running)
        {
            _autoRunning = running;
            _runHoldTimer = 0f;
            Reader?.SetRunHeld(running);
        }

        private void ShowToast(string message)
        {
            if (_toastText == null || _toastPill == null) return;
            _toastText.text = Strings.Toast(message);
            _toastPill.gameObject.SetActive(true);
            SizePill(_toastPill, _toastText, 54f);
            CancelInvoke(nameof(ClearToast));
            Invoke(nameof(ClearToast), 3f);
        }

        private void ClearToast()
        {
            if (_toastText != null) _toastText.text = string.Empty;
            if (_toastPill != null) _toastPill.gameObject.SetActive(false);
        }

        /// <summary>Fit a pill background (centre rect + end discs) to its text.</summary>
        private static void SizePill(RectTransform pill, Text text, float height)
        {
            float width = Mathf.Clamp(text.preferredWidth + height + 36f, 240f, 980f);
            pill.sizeDelta = new Vector2(width, height);
            float half = (width - height) * 0.5f;
            var left = pill.Find("PillLeft") as RectTransform;
            var right = pill.Find("PillRight") as RectTransform;
            var centre = pill.Find("PillCentre") as RectTransform;
            if (left != null) left.anchoredPosition = new Vector2(-half, 0f);
            if (right != null) right.anchoredPosition = new Vector2(half, 0f);
            if (centre != null) centre.sizeDelta = new Vector2(width - height, height);
        }

        // ---------- Pause (Phase B: simple time freeze + overlay) ----------

        private void TogglePause()
        {
            AudioManager.PlayClick();
            _paused = !_paused;
            Time.timeScale = _paused ? 0f : 1f;
            if (_paused && _autoRunning) SetAutoRun(false);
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
            // and nobody found it; build #13 proved the built-in Knob
            // sprite does not render in the player (nested squares,
            // a third of the screen wide). CircleGraphic draws a real
            // disc mesh, sized for a thumb: dark underlay for contrast,
            // brighter ring and knob on top.
            var joyUnderGO = new GameObject("JoystickUnderlay");
            joyUnderGO.transform.SetParent(root, false);
            var joyUnder = joyUnderGO.AddComponent<RectTransform>();
            joyUnder.anchorMin = Vector2.zero;
            joyUnder.anchorMax = Vector2.zero;
            joyUnder.anchoredPosition = new Vector2(150f, 150f);
            joyUnder.sizeDelta = new Vector2(240f, 240f);
            var joyUnderImage = joyUnderGO.AddComponent<CircleGraphic>();
            joyUnderImage.color = new Color(0f, 0f, 0f, 0.45f);
            joyUnderImage.raycastTarget = false; // never eats touches

            var joyGO = new GameObject("Joystick");
            joyGO.transform.SetParent(root, false);
            var joyBg = joyGO.AddComponent<RectTransform>();
            joyBg.anchorMin = Vector2.zero;
            joyBg.anchorMax = Vector2.zero;
            joyBg.anchoredPosition = new Vector2(150f, 150f);
            joyBg.sizeDelta = new Vector2(210f, 210f);
            var joyImage = joyGO.AddComponent<CircleGraphic>();
            joyImage.color = new Color(1f, 1f, 1f, 0.32f);

            var knobGO = new GameObject("Knob");
            knobGO.transform.SetParent(joyGO.transform, false);
            var knob = knobGO.AddComponent<RectTransform>();
            knob.anchorMin = new Vector2(0.5f, 0.5f);
            knob.anchorMax = new Vector2(0.5f, 0.5f);
            knob.anchoredPosition = Vector2.zero;
            knob.sizeDelta = new Vector2(96f, 96f);
            var knobImage = knobGO.AddComponent<CircleGraphic>();
            knobImage.color = new Color(1f, 1f, 1f, 0.85f);
            knobImage.raycastTarget = false; // drags land on the ring

            Joystick = joyGO.AddComponent<TouchJoystick>();
            Joystick.SetParts(joyBg, knob, 64f);

            // Small label above the stick so the player finds it at a
            // glance — in two builds nobody found the joystick.
            _moveLabel = Label(root, "MoveLabel", 24, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(150f, 292f));
            _moveLabel.text = Strings.MoveLabel;

            // Top bar (batch 3 declutter): one translucent panel holds
            // coins/bag (left) and processed/mission (centre); the goal
            // gets a thin progress bar under it. Nothing overlaps at the
            // 1280x720 reference or on wider phones: left texts end by
            // x~300, centre texts span ~440-840, top-right buttons start
            // at x~840. The bar never raycasts, so look-drag still works
            // everywhere except on the buttons themselves.
            var topBar = UiStyle.Panel(root, "TopBar", new Vector2(0f, 1f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero, UiStyle.BarTranslucent);
            topBar.offsetMin = new Vector2(0f, -92f);
            topBar.offsetMax = Vector2.zero;
            UiStyle.AccentLine(root, 92f);

            // Goal progress: track + fill directly under the accent line.
            var goalTrack = UiStyle.Panel(root, "GoalTrack", new Vector2(0f, 1f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.45f));
            goalTrack.offsetMin = new Vector2(0f, -103f);
            goalTrack.offsetMax = new Vector2(0f, -95f);
            _goalFill = UiStyle.Panel(goalTrack, "GoalFill", new Vector2(0f, 0f), new Vector2(0.002f, 1f),
                Vector2.zero, Vector2.zero, new Color(0.35f, 0.85f, 0.4f, 0.95f));
            _goalFill.offsetMin = Vector2.zero;
            _goalFill.offsetMax = Vector2.zero;

            // Batch F factory XP: thin purple bar under the goal
            // bar, centre segment only (x ~390-870 at the 1280
            // reference) so it never slides under the order card
            // (top-left, ends x376) or contract card (top-right,
            // starts x874). Level number rides the processed line.
            var xpTrack = UiStyle.Panel(root, "XpTrack", new Vector2(0.305f, 1f), new Vector2(0.68f, 1f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.45f));
            xpTrack.offsetMin = new Vector2(0f, -112f);
            xpTrack.offsetMax = new Vector2(0f, -105f);
            _xpFill = UiStyle.Panel(xpTrack, "XpFill", new Vector2(0f, 0f), new Vector2(0.002f, 1f),
                Vector2.zero, Vector2.zero, new Color(0.62f, 0.4f, 0.95f, 0.95f));
            _xpFill.offsetMin = Vector2.zero;
            _xpFill.offsetMax = Vector2.zero;

            // Coin icon: gold disc + lighter inner disc + glyph.
            UiStyle.Disc(root, "CoinIcon", new Vector2(0f, 1f), new Vector2(36f, -30f), 38f, UiStyle.CoinGold);
            UiStyle.Disc(root, "CoinIconInner", new Vector2(0f, 1f), new Vector2(36f, -30f), 28f, UiStyle.CoinGoldLight);
            var coinGlyph = Label(root, "CoinGlyph", 22, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -30f));
            coinGlyph.text = "¢";
            coinGlyph.color = new Color(0.45f, 0.3f, 0.05f, 1f);
            coinGlyph.fontStyle = FontStyle.Bold;
            _balanceText = Label(root, "BalanceText", 32, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -30f));

            // Bag icon: handle ring (disc + bar-coloured centre) + body + flap.
            UiStyle.Disc(root, "BagHandle", new Vector2(0f, 1f), new Vector2(36f, -62f), 20f,
                new Color(0.85f, 0.65f, 0.4f, 1f));
            UiStyle.Disc(root, "BagHandleHole", new Vector2(0f, 1f), new Vector2(36f, -62f), 11f,
                new Color(0.10f, 0.12f, 0.16f, 1f));
            UiStyle.Panel(root, "BagBody", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -76f), new Vector2(30f, 24f), new Color(0.55f, 0.38f, 0.2f, 1f));
            UiStyle.Panel(root, "BagFlap", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -68f), new Vector2(30f, 7f), new Color(0.7f, 0.5f, 0.28f, 1f));
            _carriedText = Label(root, "CarriedText", 27, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -70f));

            // Centre texts sit in the free band between the left
            // coin/bag texts (end x~300) and the top-right buttons
            // (start x772 at the 1280 reference): centred on x536,
            // not screen centre — at screen centre the processed/
            // level line slid under the Stats button (user
            // screenshot 2026-12-11). Wider phones only widen the
            // band (buttons anchor right, centre anchor moves out).
            _processedText = Label(root, "ProcessedText", 26, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-104f, -28f));
            // Mission target icon: white/red/white concentric discs.
            UiStyle.Disc(root, "MissionTarget", new Vector2(0.5f, 1f), new Vector2(-332f, -66f), 24f, Color.white);
            UiStyle.Disc(root, "MissionTargetMid", new Vector2(0.5f, 1f), new Vector2(-332f, -66f), 16f,
                new Color(0.85f, 0.25f, 0.2f, 1f));
            UiStyle.Disc(root, "MissionTargetDot", new Vector2(0.5f, 1f), new Vector2(-332f, -66f), 7f, Color.white);
            _missionText = Label(root, "MissionText", 25, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-90f, -66f));
            _missionText.color = new Color(1f, 0.92f, 0.7f, 1f);

            // Goal text (left, under the progress bar) + machine status (centre).
            _goalText = Label(root, "GoalText", 21, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -124f));
            _goalText.color = UiStyle.TextSoft;
            _machineText = Label(root, "MachineText", 23, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -124f));
            // Batch A golden-can countdown (hidden unless boost active).
            _goldenText = Label(root, "GoldenText", 27, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -158f));
            _goldenText.color = new Color(1f, 0.82f, 0.25f, 1f);
            _goldenText.fontStyle = FontStyle.Bold;
            _goldenText.gameObject.SetActive(false);

            // Centre toast on a translucent pill. (The old prompt pill
            // is gone: the prompt merged into the contextual USE button.)
            _toastPill = Pill(root, "ToastPill", new Vector2(0f, 120f), 54f, out _toastText, 27);
            _toastPill.gameObject.SetActive(false);

            // Pause overlay: dim + label, toggled as one.
            var pauseDim = UiStyle.Panel(root, "PauseOverlay", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.45f));
            pauseDim.offsetMin = Vector2.zero;
            pauseDim.offsetMax = Vector2.zero;
            _pauseText = pauseDim.gameObject;
            var pauseLabel = Label(pauseDim, "PauseText", 48, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
            _pauseTextComponent = pauseLabel;
            _pauseTextComponent.text = Strings.Paused;
            _pauseText.SetActive(false);

            // Contextual action buttons (batch 4): nothing shows until
            // it is needed. USE (big, bottom-right) appears near an
            // interactable with a context icon + prompt label; JUMP
            // (small, semi-transparent) appears while moving; DROP
            // appears while the bag is non-empty. RUN has no button:
            // full joystick deflection auto-runs and lights the badge
            // above the stick. All start hidden (scale/alpha pop-in).
            Vector2 br = new Vector2(1f, 0f);
            _useButton = MakeContextButton(root, "InteractButton", br, 140f,
                new Vector2(-115f, 130f), ColorForIcon(ContextIcon.Hand),
                () => Reader?.OnInteractButton());
            _useIconRoot = Rect(_useButton.GO.transform, "Icon",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            _useIconRoot.anchoredPosition = new Vector2(0f, 20f);
            _useIconRoot.sizeDelta = new Vector2(84f, 84f);
            // Long Arabic prompts overflowed the right screen edge at
            // font 23 centred on the button (sim shots 04/07/10).
            _useLabel = Label(_useButton.GO.transform, "UseLabel", 20,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(-30f, -42f));
            _useLabel.fontStyle = FontStyle.Bold;

            _jumpButton = MakeContextButton(root, "JumpButton", br, 92f,
                new Vector2(-268f, 105f), new Color(0.2f, 0.35f, 0.6f, 0.72f),
                () => Reader?.OnJumpButton());
            BuildJumpIcon(IconRoot(_jumpButton, 14f));
            _jumpLabel = Label(_jumpButton.GO.transform, "JumpLabel", 20,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -28f));
            _jumpLabel.text = Strings.Jump;

            _dropButton = MakeContextButton(root, "DropButton", br, 92f,
                new Vector2(-268f, 228f), new Color(0.55f, 0.22f, 0.2f, 0.9f),
                () => Reader?.OnDropButton());
            BuildDropIcon(IconRoot(_dropButton, 14f));
            _dropLabel = Label(_dropButton.GO.transform, "DropLabel", 20,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -28f));
            _dropLabel.text = Strings.Drop;

            // Run badge above the joystick (indicator only, no button).
            var badgeGO = new GameObject("RunBadge");
            badgeGO.transform.SetParent(root, false);
            var badgeRect = badgeGO.AddComponent<RectTransform>();
            badgeRect.anchorMin = Vector2.zero;
            badgeRect.anchorMax = Vector2.zero;
            badgeRect.anchoredPosition = new Vector2(150f, 352f);
            badgeRect.sizeDelta = new Vector2(64f, 64f);
            var badgeDisc = badgeGO.AddComponent<CircleGraphic>();
            badgeDisc.color = new Color(0.85f, 0.55f, 0.12f, 0.92f);
            badgeDisc.raycastTarget = false;
            BuildRunIcon(Rect(badgeGO.transform, "Icon",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f)));
            _runBadgeLabel = Label(badgeGO.transform, "RunLabel", 20,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -46f));
            _runBadgeLabel.text = Strings.Run;
            _runBadge = WrapContext(badgeGO, badgeRect, null);

            // Settings button (top-right, left of shop).
            var statsGO = ActionButton(root, "StatsButton", "Stats", new Vector2(1f, 1f),
                new Vector2(112f, 70f), new Vector2(-452f, -45f),
                new Color(0.2f, 0.35f, 0.45f, 0.9f),
                () => { AudioManager.PlayClick(); OnStatsButtonPressed?.Invoke(); });
            _statsText = statsGO.GetComponentInChildren<Text>();

            var setGO = ActionButton(root, "SettingsButton", "Set", new Vector2(1f, 1f),
                new Vector2(112f, 70f), new Vector2(-332f, -45f),
                new Color(0.25f, 0.25f, 0.28f, 0.9f),
                () => { AudioManager.PlayClick(); OnSettingsButtonPressed?.Invoke(); });
            _setText = setGO.GetComponentInChildren<Text>();

            // Shop button (top-right, left of pause).
            var shopGO = ActionButton(root, "ShopButton", "Shop", new Vector2(1f, 1f),
                new Vector2(112f, 70f), new Vector2(-212f, -45f),
                new Color(0.6f, 0.45f, 0.1f, 0.9f),
                () => { AudioManager.PlayClick(); OnShopButtonPressed?.Invoke(); });
            _shopText = shopGO.GetComponentInChildren<Text>();

            // Pause button (top-right).
            var pause = ActionButton(root, "PauseButton", "Pause", new Vector2(1f, 1f),
                new Vector2(112f, 70f), new Vector2(-92f, -45f),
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

        /// <summary>Translucent pill (centre rect + two end discs) with a
        /// centred label; SizePill fits it to the text when shown.</summary>
        private RectTransform Pill(Transform parent, string name, Vector2 anchoredPos,
            float height, out Text text, int fontSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = new Vector2(320f, height);
            UiStyle.Panel(rect, "PillCentre", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(320f - height, height), UiStyle.PillDark);
            UiStyle.Disc(rect, "PillLeft", new Vector2(0.5f, 0.5f),
                new Vector2(-(320f - height) * 0.5f, 0f), height, UiStyle.PillDark);
            UiStyle.Disc(rect, "PillRight", new Vector2(0.5f, 0.5f),
                new Vector2((320f - height) * 0.5f, 0f), height, UiStyle.PillDark);
            text = Label(rect, name + "Text", fontSize, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
            return rect;
        }

        private GameObject ActionButton(Transform parent, string name, string label,
            Vector2 anchor, Vector2 size, Vector2 anchoredPos, Color color, UnityAction onClick) =>
            UiStyle.CreateButton(parent, _font, name, label, anchor, size, anchoredPos, color, onClick);

        // ---------- Contextual buttons + icons (batch 4) ----------
        // Icons are drawn from UI primitives only (discs, rects, glyphs):
        // no sprites/textures, which do not render in the player.

        private ContextButton MakeContextButton(Transform parent, string name,
            Vector2 anchor, float diameter, Vector2 anchoredPos, Color color,
            UnityAction onClick)
        {
            var go = UiStyle.CreateRoundButton(parent, name, anchor, diameter,
                anchoredPos, color, onClick);
            return WrapContext(go, go.GetComponent<RectTransform>(),
                go.GetComponent<Button>());
        }

        private static ContextButton WrapContext(GameObject go, RectTransform rect,
            Button button)
        {
            var group = go.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            go.SetActive(false);
            return new ContextButton
            {
                GO = go,
                Rect = rect,
                Group = group,
                Button = button,
                Shown = false,
                Anim = 0f,
            };
        }

        private RectTransform IconRoot(ContextButton button, float yOffset)
        {
            var root = Rect(button.GO.transform, "Icon",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            root.anchoredPosition = new Vector2(0f, yOffset);
            root.sizeDelta = new Vector2(64f, 64f);
            return root;
        }

        private static void DiscAt(Transform parent, Vector2 pos, float diameter,
            Color color) =>
            UiStyle.Disc(parent, "Part", new Vector2(0.5f, 0.5f), pos, diameter, color);

        private static void RectAt(Transform parent, Vector2 pos, Vector2 size,
            Color color, float rotationZ = 0f)
        {
            var rect = UiStyle.Panel(parent, "Part", new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), pos, size, color);
            if (rotationZ != 0f)
                rect.localRotation = Quaternion.Euler(0f, 0f, rotationZ);
        }

        /// <summary>Rebuild the USE icon for a new context (only called
        /// when the context kind actually changes).</summary>
        private void BuildContextIcon(RectTransform root, ContextIcon kind)
        {
            if (root == null) return;
            for (int i = root.childCount - 1; i >= 0; i--)
                Destroy(root.GetChild(i).gameObject);

            switch (kind)
            {
                case ContextIcon.Coin:
                {
                    DiscAt(root, Vector2.zero, 66f, UiStyle.CoinGold);
                    DiscAt(root, Vector2.zero, 52f, UiStyle.CoinGoldLight);
                    var glyph = Label(root, "CoinGlyph", 40, TextAnchor.MiddleCenter,
                        new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
                    glyph.text = "¢";
                    glyph.color = new Color(0.45f, 0.3f, 0.05f, 1f);
                    glyph.fontStyle = FontStyle.Bold;
                    break;
                }
                case ContextIcon.Gear:
                {
                    var steel = new Color(0.78f, 0.84f, 0.9f, 1f);
                    for (int i = 0; i < 8; i++)
                    {
                        float angle = i * 45f;
                        float rad = angle * Mathf.Deg2Rad;
                        RectAt(root,
                            new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * 27f,
                            new Vector2(13f, 18f), steel, angle - 90f);
                    }
                    DiscAt(root, Vector2.zero, 54f, steel);
                    DiscAt(root, Vector2.zero, 24f, new Color(0.16f, 0.26f, 0.42f, 1f));
                    DiscAt(root, Vector2.zero, 11f, steel);
                    break;
                }
                case ContextIcon.Lock:
                {
                    var metal = new Color(0.82f, 0.85f, 0.88f, 1f);
                    // Shackle: ring (disc punched by a face-coloured disc).
                    DiscAt(root, new Vector2(0f, 16f), 42f, metal);
                    DiscAt(root, new Vector2(0f, 16f), 27f,
                        ColorForIcon(ContextIcon.Lock));
                    // Body + keyhole.
                    RectAt(root, new Vector2(0f, -13f), new Vector2(54f, 42f),
                        new Color(0.98f, 0.78f, 0.3f, 1f));
                    DiscAt(root, new Vector2(0f, -7f), 12f,
                        new Color(0.35f, 0.22f, 0.05f, 1f));
                    RectAt(root, new Vector2(0f, -17f), new Vector2(7f, 14f),
                        new Color(0.35f, 0.22f, 0.05f, 1f));
                    break;
                }
                default: // Hand
                {
                    var skin = new Color(1f, 0.8f, 0.6f, 1f);
                    var shade = new Color(0.85f, 0.62f, 0.42f, 1f);
                    // Fingers (varied heights) behind the palm.
                    RectAt(root, new Vector2(-19f, 14f), new Vector2(10f, 26f), shade);
                    RectAt(root, new Vector2(-6.5f, 18f), new Vector2(10f, 34f), skin);
                    RectAt(root, new Vector2(6.5f, 17f), new Vector2(10f, 32f), skin);
                    RectAt(root, new Vector2(19f, 13f), new Vector2(10f, 24f), shade);
                    // Thumb angled off the left side.
                    RectAt(root, new Vector2(-27f, -4f), new Vector2(10f, 26f), skin, 38f);
                    // Palm.
                    DiscAt(root, new Vector2(0f, -10f), 50f, skin);
                    RectAt(root, new Vector2(0f, -24f), new Vector2(38f, 18f), skin);
                    break;
                }
            }
        }

        private static void BuildJumpIcon(RectTransform root)
        {
            // Two white chevrons pointing up.
            for (int row = 0; row < 2; row++)
            {
                float y = 8f - row * 18f;
                var c = new Color(1f, 1f, 1f, row == 0 ? 1f : 0.55f);
                RectAt(root, new Vector2(-11f, y), new Vector2(26f, 8f), c, 38f);
                RectAt(root, new Vector2(11f, y), new Vector2(26f, 8f), c, -38f);
            }
        }

        private static void BuildDropIcon(RectTransform root)
        {
            var c = Color.white;
            RectAt(root, new Vector2(0f, 12f), new Vector2(11f, 26f), c); // shaft
            RectAt(root, new Vector2(-10f, -4f), new Vector2(24f, 8f), c, -42f);
            RectAt(root, new Vector2(10f, -4f), new Vector2(24f, 8f), c, 42f);
            // Tray the can drops into.
            RectAt(root, new Vector2(0f, -20f), new Vector2(46f, 7f), c);
            RectAt(root, new Vector2(-20f, -13f), new Vector2(7f, 16f), c);
            RectAt(root, new Vector2(20f, -13f), new Vector2(7f, 16f), c);
        }

        private static void BuildRunIcon(RectTransform root)
        {
            // Three speed lines + a forward chevron.
            var c = Color.white;
            RectAt(root, new Vector2(-8f, 13f), new Vector2(30f, 7f), c);
            RectAt(root, new Vector2(-12f, 0f), new Vector2(38f, 7f), c);
            RectAt(root, new Vector2(-8f, -13f), new Vector2(30f, 7f), c);
            RectAt(root, new Vector2(14f, 6f), new Vector2(20f, 7f), c, -42f);
            RectAt(root, new Vector2(14f, -6f), new Vector2(20f, 7f), c, 42f);
        }
    }
}
