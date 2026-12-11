using BillionCansFactory.Audio;
using BillionCansFactory.Core;
using BillionCansFactory.Economy;
using BillionCansFactory.Factory;
using UnityEngine;
using UnityEngine.UI;

namespace BillionCansFactory.UI
{
    /// <summary>
    /// Batch E: per-machine upgrade panel. Using a real machine with
    /// nothing to feed/sell opens this card for that machine: level,
    /// speed, cycle time, buffer size, next-level gains and cost.
    /// Buying is atomic (Wallet.TrySpend) and applies at once
    /// (MachineBase.SetUpgradeLevel); levels persist additively in
    /// SaveData.machineUpgradeEntries via GameplayBootstrap.
    /// Movement freezes while open (like the shop); walking away
    /// (should movement ever be re-enabled) or the Close button
    /// dismisses it. Separate canvas above the shop (sorting 11),
    /// Safe Area fitted, bilingual through Strings.
    /// </summary>
    public class MachineUpgradePanel : MonoBehaviour
    {
        /// <summary>Raised with true on open, false on close.</summary>
        public System.Action<bool> OnVisibilityChanged;

        private Wallet _wallet;
        private Transform _player;
        private MachineBase _machine;
        private GameObject _root;
        private Text _titleText;
        private Text _bodyText;
        private Text _balanceText;
        private Text _buyText;
        private Text _closeText;
        private Button _buyButton;
        private GameObject _buyGO;
        private Font _font;

        public bool IsOpen => _root != null && _root.activeSelf;

        private void Awake()
        {
            _wallet = ServiceRegistry.Get<Wallet>();
            BuildUI();
        }

        private void OnEnable()
        {
            GameEvents.OnBalanceChanged += OnBalanceChanged;
            GameSettings.OnLanguageChanged += Refresh;
        }

        private void OnDisable()
        {
            GameEvents.OnBalanceChanged -= OnBalanceChanged;
            GameSettings.OnLanguageChanged -= Refresh;
        }

        public void BindPlayer(Transform player) => _player = player;

        public void Open(MachineBase machine)
        {
            if (machine == null || _root == null) return;
            _machine = machine;
            bool wasOpen = IsOpen;
            _root.SetActive(true);
            Refresh();
            AudioManager.PlayClick();
            if (!wasOpen) OnVisibilityChanged?.Invoke(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            _root.SetActive(false);
            _machine = null;
            AudioManager.PlayClick();
            OnVisibilityChanged?.Invoke(false);
        }

        private void Update()
        {
            // Walk-away close (movement is frozen while open, so this
            // is a backstop for teleports / prestige resets).
            if (!IsOpen || _player == null || _machine == null) return;
            Vector3 d = _player.position - _machine.transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 5f * 5f) Close();
        }

        private void OnBalanceChanged(long balance)
        {
            if (IsOpen) Refresh();
        }

        private void Buy()
        {
            if (_machine == null || _wallet == null) return;
            if (_machine.IsMaxUpgrade) return;
            long cost = _machine.NextUpgradeCost;
            if (!_wallet.TrySpend(cost))
            {
                GameEvents.RaiseToast("Not enough coins.");
                AudioManager.PlayError();
                return;
            }
            _machine.SetUpgradeLevel(_machine.UpgradeLevel + 1);
            GameEvents.RaiseUpgradePurchased(
                "machine_" + _machine.MachineId);
            GameEvents.RaiseToast(Strings.MachineUpgraded(
                Strings.MachineName(_machine.DisplayName),
                _machine.UpgradeLevel));
            AudioManager.PlayMachineUpgrade(); // Batch G clank
            Haptics.Play();
            Refresh();
        }

        private void Refresh()
        {
            if (_machine == null) return;
            int level = _machine.UpgradeLevel;
            bool maxed = _machine.IsMaxUpgrade;
            if (_titleText != null)
                _titleText.text = Strings.MachinePanelTitle(
                    Strings.MachineName(_machine.DisplayName), level,
                    MachineBase.MaxUpgradeLevel);
            if (_bodyText != null)
                _bodyText.text = Strings.MachinePanelBody(
                    _machine.UpgradeSpeedMultiplier,
                    _machine.EffectiveCycleSeconds,
                    _machine.BufferCapacity, maxed,
                    _machine.SpeedMultiplierAt(level + 1),
                    _machine.CycleSecondsAt(level + 1),
                    _machine.BufferCapacityAt(level + 1));
            if (_balanceText != null && _wallet != null)
                _balanceText.text = Strings.Coins(_wallet.Balance);
            if (_closeText != null) _closeText.text = Strings.Close;
            long cost = _machine.NextUpgradeCost;
            bool affordable = !maxed && _wallet != null &&
                _wallet.CanAfford(cost);
            if (_buyText != null)
                _buyText.text = maxed
                    ? Strings.Max
                    : Strings.MachineUpgradeBuy(cost);
            if (_buyButton != null) _buyButton.interactable = affordable;
            UiStyle.SetButtonColor(_buyGO, maxed
                ? new Color(0.55f, 0.42f, 0.12f, 0.95f)
                : affordable
                    ? new Color(0.15f, 0.55f, 0.25f, 0.95f)
                    : new Color(0.32f, 0.33f, 0.36f, 0.95f));
        }

        // ---------- UI construction (ShopPanel pattern) ----------

        private void BuildUI()
        {
            _font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            var canvasGO = new GameObject("MachinePanelCanvas");
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 11; // above HUD (0), orders (6), shop (10)
            canvasGO.AddComponent<GraphicRaycaster>();
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            _root = new GameObject("MachinePanelRoot");
            _root.transform.SetParent(canvasGO.transform, false);
            var rootRect = _root.AddComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            _root.AddComponent<Image>().color =
                new Color(0f, 0f, 0f, 0.55f);
            _root.AddComponent<SafeAreaFitter>();

            var panel = new GameObject("Panel");
            panel.transform.SetParent(_root.transform, false);
            var panelRect = panel.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(760f, 440f);
            panelRect.anchoredPosition = Vector2.zero;
            panel.AddComponent<Image>().color = UiStyle.PanelDark;

            var header = UiStyle.Panel(panel.transform, "Header",
                new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero,
                Vector2.zero, UiStyle.HeaderDark);
            header.offsetMin = new Vector2(0f, -76f);
            header.offsetMax = Vector2.zero;
            UiStyle.AccentLine(panel.transform, 76f);

            _titleText = Label(panel.transform, "Title", 34,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 1f),
                new Vector2(0f, -40f));
            _titleText.fontStyle = FontStyle.Bold;
            _titleText.color = UiStyle.CoinGoldLight;

            _bodyText = Label(panel.transform, "Body", 28,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 1f),
                new Vector2(0f, -180f));
            _bodyText.lineSpacing = 1.35f;

            _balanceText = Label(panel.transform, "Balance", 26,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 1f),
                new Vector2(0f, -300f));
            _balanceText.color = UiStyle.CoinGoldLight;

            _buyGO = UiStyle.CreateButton(panel.transform, _font,
                "BuyButton", "Upgrade", new Vector2(0.5f, 0f),
                new Vector2(340f, 76f), new Vector2(-190f, 64f),
                new Color(0.15f, 0.55f, 0.25f, 0.95f), Buy, 30);
            _buyButton = _buyGO.GetComponent<Button>();
            _buyText = _buyGO.GetComponentInChildren<Text>();

            var closeGO = UiStyle.CreateButton(panel.transform, _font,
                "CloseButton", "Close", new Vector2(0.5f, 0f),
                new Vector2(240f, 76f), new Vector2(170f, 64f),
                new Color(0.32f, 0.33f, 0.36f, 0.95f), Close, 30);
            _closeText = closeGO.GetComponentInChildren<Text>();

            _root.SetActive(false);
        }

        private Text Label(Transform parent, string name, int fontSize,
            TextAnchor align, Vector2 anchor, Vector2 anchoredPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.anchoredPosition = anchoredPos;
            var text = go.AddComponent<Text>();
            text.font = _font;
            text.fontSize = fontSize;
            text.alignment = align;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }
    }
}
