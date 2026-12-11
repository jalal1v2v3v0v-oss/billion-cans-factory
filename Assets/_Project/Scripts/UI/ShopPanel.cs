using System.Collections.Generic;
using BillionCansFactory.Audio;
using BillionCansFactory.Core;
using BillionCansFactory.Economy;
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
        private readonly List<Row> _rows = new List<Row>();
        private Font _font;

        private class Row
        {
            public UpgradeDefinition Definition;
            public Text NameText;
            public Text EffectText;
            public Text LevelText;
            public Text CostText;
            public Text BuyText;
            public Button BuyButton;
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
                if (row.NameText != null) row.NameText.text = Strings.UpgradeName(row.Definition.upgradeId);
                if (row.EffectText != null) row.EffectText.text = Strings.UpgradeEffect(row.Definition);
                if (row.BuyText != null) row.BuyText.text = Strings.Buy;
            }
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
            if (_root != null && _root.activeSelf) Refresh();
        }

        private void Refresh()
        {
            if (_applier == null || _upgrades == null) return;
            foreach (var row in _rows)
            {
                var def = row.Definition;
                int level = _upgrades.GetLevel(def);
                bool maxed = _upgrades.IsMaxed(def);
                long cost = _upgrades.NextCost(def);
                row.LevelText.text = Strings.Level(level, def.maxLevel);
                row.CostText.text = maxed ? Strings.Max : Strings.Cost(cost);
                row.BuyButton.interactable = !maxed && _wallet != null && _wallet.CanAfford(cost);
            }
        }

        private void Buy(Row row)
        {
            if (_applier == null || _upgrades == null) return;
            var def = row.Definition;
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

            // Panel.
            var panel = new GameObject("Panel");
            panel.transform.SetParent(_root.transform, false);
            var panelRect = panel.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(1000f, 580f);
            panelRect.anchoredPosition = Vector2.zero;
            var panelImage = panel.AddComponent<Image>();
            panelImage.color = new Color(0.12f, 0.13f, 0.16f, 0.97f);

            // Title + close.
            var title = Label(panel.transform, "Title", 36, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -40f));
            _titleText = title;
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

            // 8 upgrade lines (content batch added workers): compact
            // rows so the whole catalog fits the 580px panel.
            float y = -100f;
            foreach (var def in _applier.Catalog)
            {
                var row = BuildRow(panel, def, y);
                _rows.Add(row);
                y -= 56f;
            }
        }

        private Row BuildRow(Transform panel, UpgradeDefinition def, float y)
        {
            var rowGO = new GameObject("Row_" + def.upgradeId);
            rowGO.transform.SetParent(panel, false);
            var rect = rowGO.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(0f, 50f);
            var bg = rowGO.AddComponent<Image>();
            bg.color = new Color(1f, 1f, 1f, 0.08f);

            var row = new Row { Definition = def };
            var name = Label(rowGO.transform, "Name", 28, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f));
            name.text = Strings.UpgradeName(def.upgradeId);
            row.NameText = name;
            var effect = Label(rowGO.transform, "Effect", 22, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(300f, 0f));
            effect.text = Strings.UpgradeEffect(def);
            row.EffectText = effect;

            row.LevelText = Label(rowGO.transform, "Level", 24, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(120f, 0f));
            row.CostText = Label(rowGO.transform, "Cost", 24, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(260f, 0f));
            var buy = ActionButton(rowGO.transform, "BuyButton", "Buy", new Vector2(1f, 0.5f),
                new Vector2(150f, 44f), new Vector2(-90f, 0f),
                new Color(0.15f, 0.55f, 0.25f, 0.95f), () => Buy(row));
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
            Vector2 anchor, Vector2 size, Vector2 anchoredPos, Color color, UnityEngine.Events.UnityAction onClick)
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
