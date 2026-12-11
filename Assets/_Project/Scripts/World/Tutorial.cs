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
            if (_titleText != null)
                _titleText.text = Strings.TutorialTitle;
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
            string text = Strings.TutorialStep(
                (int)_step + 1, StepCount, body);
            if (text != _lastBody)
            {
                _lastBody = text;
                _bodyText.text = text;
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

            // Bottom-centre card: joystick owns bottom-left, USE
            // bottom-right, toast pill floats centre — this band
            // (y ~150-260 at the 1280x720 reference) stays clear.
            _card = new GameObject("TutorialCard");
            _card.transform.SetParent(root.transform, false);
            var cardRect = _card.AddComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0f);
            cardRect.anchorMax = new Vector2(0.5f, 0f);
            cardRect.anchoredPosition = new Vector2(0f, 205f);
            cardRect.sizeDelta = new Vector2(640f, 112f);
            var cardImage = _card.AddComponent<Image>();
            cardImage.color = new Color(0.05f, 0.07f, 0.10f, 0.82f);
            cardImage.raycastTarget = false; // never blocks look-drag

            _titleText = Label(_card.transform, font, "TutorialTitle",
                22, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(24f, -24f));
            _titleText.color = UiStyle.CoinGoldLight;
            _titleText.fontStyle = FontStyle.Bold;

            _bodyText = Label(_card.transform, font, "TutorialBody",
                26, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(24f, -14f));
            var bodyRect = _bodyText.GetComponent<RectTransform>();
            bodyRect.sizeDelta = new Vector2(470f, 84f);
            _bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;

            var skipGO = UiStyle.CreateButton(_card.transform, font,
                "TutorialSkip", Strings.Skip, new Vector2(1f, 0.5f),
                new Vector2(118f, 56f), new Vector2(-72f, 0f),
                new Color(0.35f, 0.3f, 0.15f, 0.95f),
                () => Finish(completed: false), 24);
            _skipText = skipGO.GetComponentInChildren<Text>();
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
