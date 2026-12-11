using System.Collections.Generic;
using BillionCansFactory.Audio;
using BillionCansFactory.Core;
using BillionCansFactory.Cans;
using BillionCansFactory.Economy;
using BillionCansFactory.Workers;
using UnityEngine;
using UnityEngine.UI;

namespace BillionCansFactory.UI
{
    /// <summary>
    /// Phase D: the upgrade shop, built from code. A Shop button in the
    /// TouchHUD opens it; it lists every upgrade in the UpgradeApplier
    /// catalog with level, effect and next cost. Buying is atomic
    /// (UpgradeService.TryBuy) and applies immediately via the applier.
    /// The panel is a separate Canvas (sorting order 10) so it draws
    /// above the HUD. Opening it freezes player movement until closed
    /// (GameplayBootstrap wires OnVisibilityChanged).
    /// Uses legacy UnityEngine.UI.Text with the built-in Arial font, like
    /// TouchHUD, so the scene runs with no imported font assets.
    /// </summary>
    public class ShopPanel : MonoBehaviour
    {
        /// <summary>Raised with true when the panel opens, false when it closes.</summary>
        public System.Action<bool> OnVisibilityChanged;

        private UpgradeApplier _applier;
        private UpgradeService _upgrades;
        private Wallet _wallet;
        private GameObject _root;
        private Text _titleText;
        private Text _balanceText;
        private readonly List<Row> _rows = new List<Row>();
        private Font _font;

        // Batch D special rows (worker types + prestige) and the
        // prestige confirmation dialog. Prestige itself is executed
        // by GameplayBootstrap through this callback (it owns the
        // gates/machines/inventory the reset touches).
        public System.Action OnPrestigeConfirmed;
        private Row _operatorRow;
        private Row _carrierRow;
        private Row _prestigeRow;
        private GameObject _prestigeDialog;
        private Text _prestigeTitle;
        private Text _prestigeBody;
        private Text _prestigeConfirmText;
        private Text _prestigeCancelText;

        private class Row
        {
            public UpgradeDefinition Definition;
            public Text NameText;
            public Text EffectText;
            public Text LevelText;
            public Text CostText;
            public Text BuyText;
            public Button BuyButton;
            public GameObject BuyGO;
        }

        private void Awake()
        {
            _upgrades = ServiceRegistry.Get<UpgradeService>();
            _wallet = ServiceRegistry.Get<Wallet>();
            BuildUI();
        }

        private void OnEnable()
        {
            GameEvents.OnBalanceChanged += OnBalanceChanged;
            GameSettings.OnLanguageChanged += RefreshLanguage;
        }

        private void OnDisable()
        {
            GameEvents.OnBalanceChanged -= OnBalanceChanged;
            GameSettings.OnLanguageChanged -= RefreshLanguage;
        }

        /// <summary>Apply the current language to the title and all rows.</summary>
        public void RefreshLanguage()
        {
            if (_titleText != null) _titleText.text = Strings.ShopTitle;
            foreach (var row in _rows)
            {
                if (row.NameText != null) row.NameText.text = Strings.UpgradeNameDisplay(row.Definition.upgradeId);
                if (row.EffectText != null) row.EffectText.text = Strings.UpgradeEffect(row.Definition);
                if (row.BuyText != null) row.BuyText.text = Strings.Buy;
            }
            RefreshSpecialRows();
            Refresh();
        }

        public void Bind(UpgradeApplier applier)
        {
            _applier = applier;
            BuildRows();
        }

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

        private void OnBalanceChanged(long balance)
        {
            if (_balanceText != null) _balanceText.text = Strings.Coins(balance);
            if (_root != null && _root.activeSelf) Refresh();
        }

        private void Refresh()
        {
            if (_balanceText != null && _wallet != null)
                _balanceText.text = Strings.Coins(_wallet.Balance);
            if (_applier == null || _upgrades == null) return;
            foreach (var row in _rows)
            {
                var def = row.Definition;
                int level = _upgrades.GetLevel(def);
                bool maxed = _upgrades.IsMaxed(def);
                long cost = _upgrades.NextCost(def);
                bool affordable = !maxed && _wallet != null && _wallet.CanAfford(cost);
                row.LevelText.text = Strings.Level(level, def.maxLevel);
                row.CostText.text = maxed ? Strings.Max : Strings.Cost(cost);
                row.CostText.color = maxed
                    ? UiStyle.CoinGoldLight
                    : affordable ? Color.white : new Color(0.95f, 0.45f, 0.4f, 1f);
                row.BuyText.text = maxed ? Strings.Max : Strings.Buy;
                row.BuyButton.interactable = affordable;
                // Clear states: green = buy now, grey = cannot afford,
                // gold = maxed out.
                UiStyle.SetButtonColor(row.BuyGO, maxed
                    ? new Color(0.55f, 0.42f, 0.12f, 0.95f)
                    : affordable
                        ? new Color(0.15f, 0.55f, 0.25f, 0.95f)
                        : new Color(0.32f, 0.33f, 0.36f, 0.95f));
            }
            RefreshSpecialRows();
        }

        /// <summary>Batch D rows: switch one worker carrier&lt;-&gt;operator
        /// (free, instant; a carrying worker switches after depositing)
        /// and Prestige (enabled at 50,000 processed this run (Batch F), opens
        /// the confirmation dialog — V2.1: confirm only zones/prestige).</summary>
        private void RefreshSpecialRows()
        {
            var workers = WorkerManager.Instance;
            int operators = workers?.OperatorCount ?? GameStats.OperatorCount;
            int carriers = workers?.CarrierCount ?? 0;
            if (_operatorRow != null)
            {
                _operatorRow.NameText.text = Strings.MakeOperator;
                _operatorRow.EffectText.text = Strings.OperatorEffect;
                _operatorRow.LevelText.text =
                    Strings.WorkerMix(operators, carriers);
                _operatorRow.CostText.text = string.Empty;
                _operatorRow.BuyText.text = Strings.Switch;
                bool can = carriers > 0;
                _operatorRow.BuyButton.interactable = can;
                UiStyle.SetButtonColor(_operatorRow.BuyGO, can
                    ? new Color(0.15f, 0.55f, 0.25f, 0.95f)
                    : new Color(0.32f, 0.33f, 0.36f, 0.95f));
            }
            if (_carrierRow != null)
            {
                _carrierRow.NameText.text = Strings.MakeCarrier;
                _carrierRow.EffectText.text = Strings.CarrierEffect;
                _carrierRow.LevelText.text =
                    Strings.WorkerMix(operators, carriers);
                _carrierRow.CostText.text = string.Empty;
                _carrierRow.BuyText.text = Strings.Switch;
                bool can = operators > 0;
                _carrierRow.BuyButton.interactable = can;
                UiStyle.SetButtonColor(_carrierRow.BuyGO, can
                    ? new Color(0.15f, 0.55f, 0.25f, 0.95f)
                    : new Color(0.32f, 0.33f, 0.36f, 0.95f));
            }
            if (_prestigeRow != null)
            {
                var counter = ServiceRegistry.Get<CanCounterService>();
                long progress = System.Math.Max(0,
                    (counter?.Processed ?? 0) -
                    GameStats.ProcessedAtLastPrestige);
                bool ready = progress >= GameStats.PrestigeRequirement;
                _prestigeRow.NameText.text = Strings.PrestigeName;
                _prestigeRow.EffectText.text =
                    Strings.PrestigeEffect(GameStats.PrestigeLevel);
                _prestigeRow.LevelText.text =
                    Strings.Level(GameStats.PrestigeLevel, GameStats.PrestigeLevel);
                _prestigeRow.CostText.text = Strings.PrestigeProgress(
                    System.Math.Min(progress, GameStats.PrestigeRequirement),
                    GameStats.PrestigeRequirement);
                _prestigeRow.CostText.color = ready
                    ? UiStyle.CoinGoldLight
                    : new Color(0.95f, 0.45f, 0.4f, 1f);
                _prestigeRow.BuyText.text = Strings.PrestigeButton;
                _prestigeRow.BuyButton.interactable = ready;
                UiStyle.SetButtonColor(_prestigeRow.BuyGO, ready
                    ? new Color(0.55f, 0.42f, 0.12f, 0.95f)
                    : new Color(0.32f, 0.33f, 0.36f, 0.95f));
            }
        }

        private void SwitchWorker(bool toOperator)
        {
            var workers = WorkerManager.Instance;
            if (workers == null) return;
            if (toOperator && workers.CarrierCount > 0)
            {
                workers.SetOperatorCount(workers.OperatorCount + 1);
                GameEvents.RaiseToast(
                    Strings.NowOperator(workers.OperatorCount));
            }
            else if (!toOperator && workers.OperatorCount > 0)
            {
                workers.SetOperatorCount(workers.OperatorCount - 1);
                GameEvents.RaiseToast(
                    Strings.NowCarrier(workers.CarrierCount));
            }
            else
            {
                AudioManager.PlayError();
                return;
            }
            AudioManager.PlayClick();
            Haptics.Play();
            RefreshSpecialRows();
        }

        private void OpenPrestigeDialog()
        {
            if (_prestigeDialog == null) return;
            int next = GameStats.PrestigeLevel + 1;
            _prestigeTitle.text = Strings.PrestigeTitle(next);
            _prestigeBody.text = Strings.PrestigeBody(next);
            _prestigeConfirmText.text = Strings.Confirm;
            _prestigeCancelText.text = Strings.Cancel;
            _prestigeDialog.SetActive(true);
            AudioManager.PlayClick();
        }

        private void ClosePrestigeDialog()
        {
            if (_prestigeDialog != null) _prestigeDialog.SetActive(false);
            AudioManager.PlayClick();
        }

        private void ConfirmPrestige()
        {
            if (_prestigeDialog != null) _prestigeDialog.SetActive(false);
            OnPrestigeConfirmed?.Invoke();
            Refresh();
        }

        private void Buy(Row row)
        {
            if (_applier == null || _upgrades == null) return;
            var def = row.Definition;
            if (def == null) return; // special rows have own handlers
            if (!_upgrades.TryBuy(def))
            {
                GameEvents.RaiseToast("Not enough coins.");
                AudioManager.PlayError();
                return;
            }
            _applier.ApplyAll();
            GameEvents.RaiseUpgradePurchased(def.upgradeId);
            GameEvents.RaiseToast(Strings.Bought(Strings.UpgradeName(def.upgradeId), _upgrades.GetLevel(def)));
            AudioManager.PlayBuy();
            Haptics.Play();
            Refresh();
        }

        // ---------- UI construction ----------

        private void BuildUI()
        {
            _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (_font == null)
                Debug.LogWarning("[ShopPanel] Built-in Arial font not found; shop text may not render.");

            var canvasGO = new GameObject("ShopCanvas");
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            canvasGO.AddComponent<GraphicRaycaster>();
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            _root = new GameObject("ShopRoot");
            _root.transform.SetParent(canvasGO.transform, false);
            var rootRect = _root.AddComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            var dim = _root.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.6f);
            _root.AddComponent<SafeAreaFitter>(); // Batch A safe area

            // Panel.
            var panel = new GameObject("Panel");
            panel.transform.SetParent(_root.transform, false);
            var panelRect = panel.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(1000f, 580f);
            panelRect.anchoredPosition = Vector2.zero;
            var panelImage = panel.AddComponent<Image>();
            panelImage.color = UiStyle.PanelDark;

            // Header bar + gold rule; title, balance and close live in it.
            var header = UiStyle.Panel(panel.transform, "Header",
                new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero,
                UiStyle.HeaderDark);
            header.offsetMin = new Vector2(0f, -80f);
            header.offsetMax = Vector2.zero;
            UiStyle.AccentLine(panel.transform, 80f);
            UiStyle.Disc(panel.transform, "HeaderCoin", new Vector2(0f, 1f),
                new Vector2(42f, -40f), 40f, UiStyle.CoinGold);
            UiStyle.Disc(panel.transform, "HeaderCoinInner", new Vector2(0f, 1f),
                new Vector2(42f, -40f), 30f, UiStyle.CoinGoldLight);
            var title = Label(panel.transform, "Title", 36, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(78f, -40f));
            // Pivot at the anchored edge: with the default centre pivot
            // the overflow text hung left over the header coin (sim shot).
            title.rectTransform.pivot = new Vector2(0f, 0.5f);
            title.fontStyle = FontStyle.Bold;
            _titleText = title;
            _balanceText = Label(panel.transform, "Balance", 28, TextAnchor.MiddleRight,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-95f, -40f));
            _balanceText.rectTransform.pivot = new Vector2(1f, 0.5f);
            _balanceText.color = UiStyle.CoinGoldLight;
            var close = ActionButton(panel.transform, "CloseButton", "X", new Vector2(1f, 1f),
                new Vector2(70f, 60f), new Vector2(-50f, -40f),
                new Color(0.5f, 0.2f, 0.2f, 0.95f), Close);

            _root.SetActive(false);
        }

        private void BuildRows()
        {
            if (_applier == null || _root == null) return;
            var panel = _root.transform.Find("Panel");
            if (panel == null) return;

            // 10 upgrade lines + Batch D special rows (make operator,
            // make carrier, prestige): 13 compact rows under the 80px
            // header fit the 580px panel
            // (last row bottom = -94 - 12*38 - 17 = -567).
            float y = -94f;
            int index = 0;
            foreach (var def in _applier.Catalog)
            {
                var row = BuildRow(panel, def, y, index++);
                _rows.Add(row);
                y -= 38f;
            }
            _operatorRow = BuildSpecialRow(panel, y, index++,
                () => SwitchWorker(true));
            y -= 38f;
            _carrierRow = BuildSpecialRow(panel, y, index++,
                () => SwitchWorker(false));
            y -= 38f;
            _prestigeRow = BuildSpecialRow(panel, y, index,
                OpenPrestigeDialog);
            BuildPrestigeDialog();
            RefreshSpecialRows();
        }

        private Row BuildSpecialRow(Transform panel, float y, int index,
            UnityEngine.Events.UnityAction onClick)
        {
            var row = BuildRow(panel, null, y, index);
            row.BuyButton.onClick.RemoveAllListeners();
            row.BuyButton.onClick.AddListener(onClick);
            return row;
        }

        private void BuildPrestigeDialog()
        {
            var canvas = _root.transform.parent;
            _prestigeDialog = new GameObject("PrestigeDialog");
            _prestigeDialog.transform.SetParent(canvas, false);
            var rect = _prestigeDialog.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            _prestigeDialog.AddComponent<Image>().color =
                new Color(0f, 0f, 0f, 0.75f);
            _prestigeDialog.AddComponent<SafeAreaFitter>();

            var panel = new GameObject("Panel");
            panel.transform.SetParent(_prestigeDialog.transform, false);
            var panelRect = panel.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(820f, 420f);
            panelRect.anchoredPosition = Vector2.zero;
            panel.AddComponent<Image>().color = UiStyle.PanelDark;
            UiStyle.AccentLine(panel.transform, 84f);

            _prestigeTitle = Label(panel.transform, "Title", 36,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -44f));
            _prestigeTitle.fontStyle = FontStyle.Bold;
            _prestigeTitle.color = UiStyle.CoinGoldLight;
            _prestigeBody = Label(panel.transform, "Body", 27,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -190f));

            var confirm = ActionButton(panel.transform, "ConfirmButton",
                "Confirm", new Vector2(0.5f, 0f), new Vector2(260f, 72f),
                new Vector2(-160f, 64f),
                new Color(0.55f, 0.42f, 0.12f, 0.95f), ConfirmPrestige);
            _prestigeConfirmText = confirm.GetComponentInChildren<Text>();
            var cancel = ActionButton(panel.transform, "CancelButton",
                "Cancel", new Vector2(0.5f, 0f), new Vector2(260f, 72f),
                new Vector2(160f, 64f),
                new Color(0.32f, 0.33f, 0.36f, 0.95f), ClosePrestigeDialog);
            _prestigeCancelText = cancel.GetComponentInChildren<Text>();
            _prestigeDialog.SetActive(false);
        }

        private Row BuildRow(Transform panel, UpgradeDefinition def, float y, int index)
        {
            var rowGO = new GameObject("Row_" + (def != null ? def.upgradeId : "special" + index));
            rowGO.transform.SetParent(panel, false);
            var rect = rowGO.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(0f, 34f);
            var bg = rowGO.AddComponent<Image>();
            // Alternating row tint + hairline separator.
            bg.color = index % 2 == 0
                ? new Color(1f, 1f, 1f, 0.09f)
                : new Color(1f, 1f, 1f, 0.03f);
            bg.raycastTarget = false;
            var separator = UiStyle.Panel(rowGO.transform, "Separator",
                new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, Vector2.zero,
                new Color(1f, 1f, 1f, 0.14f));
            separator.offsetMin = new Vector2(16f, 0f);
            separator.offsetMax = new Vector2(-16f, 2f);

            var row = new Row { Definition = def };
            var name = Label(rowGO.transform, "Name", 26, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f));
            name.text = def != null
                ? Strings.UpgradeNameDisplay(def.upgradeId) : string.Empty;
            row.NameText = name;
            var effect = Label(rowGO.transform, "Effect", 20, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(300f, 0f));
            effect.text = def != null
                ? Strings.UpgradeEffect(def) : string.Empty;
            row.EffectText = effect;

            row.LevelText = Label(rowGO.transform, "Level", 24, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(120f, 0f));
            row.CostText = Label(rowGO.transform, "Cost", 24, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(260f, 0f));
            var buy = ActionButton(rowGO.transform, "BuyButton", "Buy", new Vector2(1f, 0.5f),
                new Vector2(150f, 36f), new Vector2(-90f, 0f),
                new Color(0.15f, 0.55f, 0.25f, 0.95f), () => Buy(row));
            row.BuyGO = buy;
            row.BuyButton = buy.GetComponent<Button>();
            row.BuyText = buy.GetComponentInChildren<Text>();
            return row;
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
            Vector2 anchor, Vector2 size, Vector2 anchoredPos, Color color,
            UnityEngine.Events.UnityAction onClick) =>
            UiStyle.CreateButton(parent, _font, name, label, anchor, size, anchoredPos, color, onClick);
    }
}
