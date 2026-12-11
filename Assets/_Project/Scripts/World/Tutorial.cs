using BillionCansFactory.Audio;
using BillionCansFactory.Core;
using BillionCansFactory.Economy;
using BillionCansFactory.Player;
using BillionCansFactory.UI;
using UnityEngine;
using UnityEngine.UI;

namespace BillionCansFactory.World
{
    /// <summary>
    /// Batch G first-minute interactive tutorial. Runs only on a
    /// brand-new game (GameplayBootstrap decides: no save restored
    /// and the PlayerPrefs done-flag unset), or on demand from
    /// Settings → Replay tutorial. Prestige never retriggers it.
    ///
    /// Five steps, each advanced by the player's real action:
    /// move (walk 2.5 m) → collect at the main heap → sell at the
    /// kiosk → feed the sorter (collect more first if the bag is
    /// empty after selling) → buy a shop upgrade (earn-first prompt
    /// while the balance is under the cheapest upgrade). The mission
    /// guide arrow is overridden to point at each step's target.
    /// The prompt card sits bottom-centre, clear of the order card
    /// (top-left), contract card (top-right), mission/golden text
    /// (top centre) and XP bar; it never blocks movement (only the
    /// Skip button raycasts).
    /// </summary>
    public class Tutorial : MonoBehaviour
    {
        private const string DoneKey = "bcf_tutorial_done";
        private const int StepCount = 5;
        private const long CheapestUpgrade = 50; // bag_capacity base

        public static bool DoneFlag =>
            PlayerPrefs.GetInt(DoneKey, 0) != 0;

        private enum Step { Move, Collect, Sell, Feed, Shop }

        private Transform _player;
        private MissionArrow _arrow;
        private PlayerInventory _inventory;
        private Vector3 _pile, _kiosk, _sorter;

        private GameObject _card;
        private Text _titleText;
        private Text _bodyText;
        private Text _skipText;

        private bool _active;
        private Step _step;
        private Vector3 _stepStartPos;
        private float _pollTimer;
        private string _lastBody;

        public void Init(Transform player, MissionArrow arrow,
            PlayerInventory inventory, Vector3 pile, Vector3 kiosk,
            Vector3 sorter)
        {
            _player = player;
            _arrow = arrow;
            _inventory = inventory;
            _pile = pile;
            _kiosk = kiosk;
            _sorter = sorter;
            BuildCard();
            _card.SetActive(false);
        }

        public void StartTutorial()
        {
            if (_card == null) return;
            _active = true;
            _step = Step.Move;
            _stepStartPos = _player != null
                ? _player.position : Vector3.zero;
            _lastBody = null;
            _card.SetActive(true);
            Refresh();
        }

        private void OnEnable()
        {
            GameEvents.OnCarriedChanged += OnCarriedChanged;
            GameEvents.OnCansFed += OnCansFed;
            GameEvents.OnUpgradePurchased += OnUpgradePurchased;
            GameStats.OnSold += OnSold;
            GameSettings.OnLanguageChanged += Refresh;
        }

        private void OnDisable()
        {
            GameEvents.OnCarriedChanged -= OnCarriedChanged;
            GameEvents.OnCansFed -= OnCansFed;
            GameEvents.OnUpgradePurchased -= OnUpgradePurchased;
            GameStats.OnSold -= OnSold;
            GameSettings.OnLanguageChanged -= Refresh;
        }

        private void Update()
        {
            if (!_active) return;
            if (_step == Step.Move && _player != null)
            {
                Vector3 d = _player.position - _stepStartPos;
                d.y = 0f;
                if (d.magnitude >= 2.5f) Advance(Step.Collect);
                return;
            }
            // Feed/shop prompts depend on bag + balance, which can
            // change without a dedicated event (daily reward, worker
            // sales): poll cheaply and Refresh only on change.
            _pollTimer -= Time.deltaTime;
            if (_pollTimer > 0f) return;
            _pollTimer = 0.4f;
            if (_step == Step.Feed || _step == Step.Shop) Refresh();
        }

        // ---------- Step detection (real player actions) ----------

        private void OnCarriedChanged(long carried, long capacity)
        {
            if (!_active) return;
            if (_step == Step.Collect && carried > 0)
                Advance(Step.Sell);
            else if (_step == Step.Feed)
                Refresh();
        }

        private void OnSold(int material, long qty, long coins)
        {
            if (_active && _step == Step.Sell && qty > 0)
                Advance(Step.Feed);
        }

        private void OnCansFed(long count)
        {
            if (_active && _step == Step.Feed && count > 0)
                Advance(Step.Shop);
        }

        private void OnUpgradePurchased(string upgradeId)
        {
            if (!_active || _step != Step.Shop) return;
            // Machine upgrades raise the same event with a
            // "machine_" prefix; the tutorial step is the shop.
            if (upgradeId != null &&
                upgradeId.StartsWith("machine_")) return;
            Finish(completed: true);
        }

        private void Advance(Step next)
        {
            _step = next;
            _stepStartPos = _player != null
                ? _player.position : Vector3.zero;
            AudioManager.PlayClick();
            Refresh();
        }

        private void Finish(bool completed)
        {
            _active = false;
            if (_card != null) _card.SetActive(false);
            if (_arrow != null) _arrow.OverrideTarget = null;
            PlayerPrefs.SetInt(DoneKey, 1);
            PlayerPrefs.Save();
            if (completed)
            {
                GameEvents.RaiseToast(Strings.TutorialDone);
                AudioManager.PlayCoin();
                Haptics.Play();
            }
        }

        // ---------- Prompt card ----------

        private void Refresh()
        {
            if (!_active || _bodyText == null) return;
            if (_skipText != null)
                _skipText.text = Strings.Skip;

            long carried = _inventory != null
                ? _inventory.CarriedCount : 0;
            long balance = ServiceRegistry.Get<Wallet>()?.Balance ?? 0;

            string body;
            Vector3 target;
            switch (_step)
            {
                case Step.Move:
                    body = Strings.TutorialMove;
                    target = _pile;
                    break;
                case Step.Collect:
                    body = Strings.TutorialCollect;
                    target = _pile;
                    break;
                case Step.Sell:
                    body = Strings.TutorialSell;
                    target = _kiosk;
                    break;
                case Step.Feed:
                    body = carried > 0
                        ? Strings.TutorialFeed
                        : Strings.TutorialFeedCollect;
                    target = carried > 0 ? _sorter : _pile;
                    break;
                default: // Shop
                    body = balance >= CheapestUpgrade
                        ? Strings.TutorialShop
                        : Strings.TutorialShopEarn(
                            CheapestUpgrade - balance);
                    target = _kiosk;
                    break;
            }
            // Step counter rides the title; the body is the bare
            // instruction so Arabic line-breaking stays clean.
            if (_titleText != null)
                _titleText.text = Strings.TutorialTitle +
                    $" ({(int)_step + 1}/{StepCount})";
            if (body != _lastBody)
            {
                _lastBody = body;
                if (Strings.Arabic)
                {
                    // Shaped Arabic is visual-order: Unity's own
                    // wrap would put the sentence end on the first
                    // line. Pre-break into lines and reverse their
                    // order so it reads top-to-bottom correctly.
                    _bodyText.alignment = TextAnchor.MiddleRight;
                    _bodyText.horizontalOverflow =
                        HorizontalWrapMode.Overflow;
                    _bodyText.text = WrapVisual(body, BodyWidth);
                }
                else
                {
                    _bodyText.alignment = TextAnchor.MiddleLeft;
                    _bodyText.horizontalOverflow =
                        HorizontalWrapMode.Wrap;
                    _bodyText.text = body;
                }
            }
            if (_arrow != null) _arrow.OverrideTarget = target;
        }

        private void BuildCard()
        {
            var font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            var canvasGO = new GameObject("TutorialCanvas");
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 7; // above order/contract cards (6)
            canvasGO.AddComponent<GraphicRaycaster>();
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            var root = new GameObject("TutorialRoot");
            root.transform.SetParent(canvasGO.transform, false);
            var rootRect = root.AddComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            root.AddComponent<SafeAreaFitter>();

            // Bottom-centre card: joystick owns bottom-left
            // (x<=270), DROP/USE bottom-right (x>=966) at the
            // 1280x720 reference, so a 640-wide centred card
            // (x 320-960, y 149-267) stays clear of both; wider
            // phones only widen the gaps. Layout inside, from the
            // card's left edge: 16 pad + 460 body + 14 gap + 118
            // Skip + 16 pad = 624 <= 640.
            _font = font;
            _card = new GameObject("TutorialCard");
            _card.transform.SetParent(root.transform, false);
            var cardRect = _card.AddComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0f);
            cardRect.anchorMax = new Vector2(0.5f, 0f);
            cardRect.anchoredPosition = new Vector2(0f, 208f);
            cardRect.sizeDelta = new Vector2(640f, 118f);
            var cardImage = _card.AddComponent<Image>();
            cardImage.color = new Color(0.05f, 0.07f, 0.10f, 0.82f);
            cardImage.raycastTarget = false; // never blocks look-drag

            // Pivots match the anchors: with the default centre
            // pivot these rects hung half their width left of the
            // card (user screenshot 2026-12-11: body text escaped
            // under the joystick).
            _titleText = Label(_card.transform, font, "TutorialTitle",
                22, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(16f, -6f));
            var titleRect = _titleText.GetComponent<RectTransform>();
            titleRect.pivot = new Vector2(0f, 1f);
            titleRect.sizeDelta = new Vector2(BodyWidth, 28f);
            _titleText.color = UiStyle.CoinGoldLight;
            _titleText.fontStyle = FontStyle.Bold;

            _bodyText = Label(_card.transform, font, "TutorialBody",
                BodyFontSize, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(16f, 10f));
            var bodyRect = _bodyText.GetComponent<RectTransform>();
            bodyRect.pivot = new Vector2(0f, 0f);
            bodyRect.sizeDelta = new Vector2(BodyWidth, 72f);
            _bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _bodyText.verticalOverflow = VerticalWrapMode.Truncate;
            _bodyText.lineSpacing = 1.05f;

            var skipGO = UiStyle.CreateButton(_card.transform, font,
                "TutorialSkip", Strings.Skip, new Vector2(1f, 0.5f),
                new Vector2(118f, 56f), new Vector2(-75f, 0f),
                new Color(0.35f, 0.3f, 0.15f, 0.95f),
                () => Finish(completed: false), 24);
            _skipText = skipGO.GetComponentInChildren<Text>();
        }

        private const float BodyWidth = 460f;
        private const int BodyFontSize = 24;
        private Font _font;

        /// <summary>Break shaped (visual-order) Arabic into lines
        /// fitting maxWidth, then reverse the line order: visual
        /// word order runs end-of-sentence first, so the last
        /// packed line is the sentence start and must render on
        /// top. Widths measured from the real font.</summary>
        private string WrapVisual(string visual, float maxWidth)
        {
            if (_font == null) return visual;
            _font.RequestCharactersInTexture(visual, BodyFontSize);
            float space = CharWidth(' ');
            var lines = new System.Collections.Generic.List<string>();
            string line = null;
            float lineWidth = 0f;
            foreach (string word in visual.Split(' '))
            {
                if (word.Length == 0) continue;
                float w = 0f;
                foreach (char c in word) w += CharWidth(c);
                if (line != null && lineWidth + space + w > maxWidth)
                {
                    lines.Add(line);
                    line = word;
                    lineWidth = w;
                }
                else
                {
                    line = line == null ? word : line + " " + word;
                    lineWidth += (lineWidth > 0f ? space : 0f) + w;
                }
            }
            if (line != null) lines.Add(line);
            lines.Reverse();
            return string.Join("\n", lines);
        }

        private float CharWidth(char c)
        {
            return _font.GetCharacterInfo(c, out CharacterInfo info,
                BodyFontSize) ? info.advance : BodyFontSize * 0.5f;
        }

        private static Text Label(Transform parent, Font font,
            string name, int fontSize, TextAnchor align, Vector2 anchor,
            Vector2 anchoredPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.anchoredPosition = anchoredPos;
            var text = go.AddComponent<Text>();
            text.font = font;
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
