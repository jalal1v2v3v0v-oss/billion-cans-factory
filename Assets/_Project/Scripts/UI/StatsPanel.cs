using BillionCansFactory.Audio;
using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Economy;
using UnityEngine;
using UnityEngine.UI;

namespace BillionCansFactory.UI
{
    /// <summary>
    /// Batch A statistics screen: lifetime collected / processed /
    /// earned, current balance, workers, play time and billion-goal
    /// percentage. Built from code like ShopPanel; separate Canvas
    /// (sorting order 10), safe-area fitted, bilingual via Strings.
    /// Values refresh every time it opens.
    /// </summary>
    public class StatsPanel : MonoBehaviour
    {
        public System.Action<bool> OnVisibilityChanged;

        private GameObject _root;
        private Font _font;
        private Text _titleText;
        // +3 quests (B), +prestige/pallets (D),
        // +factory level/perks/achievements (F)
        private readonly Text[] _lines = new Text[15];

        private void Awake() => BuildUI();

        private void OnEnable() => GameSettings.OnLanguageChanged += Refresh;
        private void OnDisable() => GameSettings.OnLanguageChanged -= Refresh;

        public void Toggle()
        {
            if (_root == null) return;
            bool open = !_root.activeSelf;
            _root.SetActive(open);
            if (open) Refresh();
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
            if (_titleText != null) _titleText.text = Strings.StatsTitle;
            var counter = ServiceRegistry.Get<CanCounterService>();
            var wallet = ServiceRegistry.Get<Wallet>();
            var upgrades = ServiceRegistry.Get<UpgradeService>();
            long processed = counter?.Processed ?? 0;
            double pct = counter != null && counter.TotalGenerated > 0
                ? 100.0 * processed / counter.TotalGenerated : 0.0;
            var span = System.TimeSpan.FromSeconds(GameStats.PlaytimeSeconds);
            string hms = $"{(int)span.TotalHours:00}:{span.Minutes:00}:{span.Seconds:00}";
            var questLines = World.BatchBExtras.QuestLines();
            var ach = World.Round3Extras.AchievementSummary();
            string[] values =
            {
                Strings.StatCollected(GameStats.TotalCollected),
                Strings.StatProcessed(processed),
                Strings.StatEarned(GameStats.TotalEarned),
                Strings.StatBalance(wallet?.Balance ?? 0),
                Strings.StatWorkers(upgrades?.GetLevelById("hire_worker") ?? 0),
                Strings.StatPlaytime(hms),
                Strings.StatGoal(pct.ToString("F6")),
                Strings.StatFactoryLevel(FactoryLevel.Level,
                    FactoryLevel.Xp, FactoryLevel.XpNeeded),
                Strings.StatFactoryPerks(FactoryLevel.SellPerks * 2,
                    FactoryLevel.WorkerPerks * 2,
                    FactoryLevel.MachinePerks * 2,
                    FactoryLevel.BagBonus),
                Strings.StatPrestige(GameStats.PrestigeLevel),
                Strings.StatPallets(
                    World.TruckSystem.Instance?.FullPallets ?? 0,
                    World.TruckSystem.Instance?.StoredCans ?? 0),
                Strings.StatAchievements(ach.unlocked, ach.total, ach.coins),
                questLines[0], questLines[1], questLines[2],
            };
            for (int i = 0; i < _lines.Length && i < values.Length; i++)
                if (_lines[i] != null) _lines[i].text = values[i];
        }

        private void BuildUI()
        {
            _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            var canvasGO = new GameObject("StatsCanvas");
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            canvasGO.AddComponent<GraphicRaycaster>();
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            _root = new GameObject("StatsRoot");
            _root.transform.SetParent(canvasGO.transform, false);
            var rootRect = _root.AddComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            var dim = _root.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.6f);
            _root.AddComponent<SafeAreaFitter>();

            var panel = new GameObject("Panel");
            panel.transform.SetParent(_root.transform, false);
            var panelRect = panel.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(760f, 740f);
            panelRect.anchoredPosition = Vector2.zero;
            panel.AddComponent<Image>().color = UiStyle.PanelDark;

            var header = UiStyle.Panel(panel.transform, "Header",
                new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero,
                UiStyle.HeaderDark);
            header.offsetMin = new Vector2(0f, -80f);
            header.offsetMax = Vector2.zero;
            UiStyle.AccentLine(panel.transform, 80f);
            _titleText = Label(panel.transform, "Title", 36, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -40f));
            _titleText.fontStyle = FontStyle.Bold;
            UiStyle.CreateButton(panel.transform, _font, "CloseButton", "X",
                new Vector2(1f, 1f), new Vector2(70f, 60f), new Vector2(-50f, -40f),
                new Color(0.5f, 0.2f, 0.2f, 0.95f), Close);

            // Batch F: 15 rows compacted (40px step, font 22) to
            // fit the same 740px panel under the 80px header.
            float y = -112f;
            for (int i = 0; i < _lines.Length; i++)
            {
                var bg = UiStyle.Panel(panel.transform, "RowBg" + i,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero,
                    i % 2 == 0
                        ? new Color(1f, 1f, 1f, 0.07f)
                        : new Color(1f, 1f, 1f, 0.02f));
                bg.offsetMin = new Vector2(16f, y - 19f);
                bg.offsetMax = new Vector2(-16f, y + 19f);
                _lines[i] = Label(panel.transform, "StatLine" + i, 22,
                    TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(44f, y));
                y -= 40f;
            }
            _root.SetActive(false);
        }

        private Text Label(Transform parent, string name, int fontSize,
            TextAnchor align, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 anchoredPos)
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
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }
    }
}
