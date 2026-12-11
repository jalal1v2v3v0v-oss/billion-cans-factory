using System;
using BillionCansFactory.Audio;
using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Economy;
using BillionCansFactory.UI;
using UnityEngine;
using UnityEngine.UI;

namespace BillionCansFactory.World
{
    /// <summary>
    /// Batch E company contracts: bigger, slower cousins of the
    /// Batch B special orders. One at a time. A card (top-right,
    /// clear of the order card top-left, mission/golden centre text
    /// and the top bar) offers: sell 150-400 cans of one material,
    /// or 100-250 packed/premium cans, within 10 minutes. Accept /
    /// Decline on the card; the offer itself lapses after 90 s.
    /// Progress counts only sales AFTER acceptance, through
    /// GameStats.OnSoldBatch (EconomyService.SellBatch — kiosk,
    /// packer and truck sales all funnel there). Reward bonus is
    /// 2.5x base value per can (material) or 3 coins/can (output,
    /// Batch F balance) — still better per can than special
    /// orders (2x base) — paid
    /// on top of the normal sale proceeds. Expiry has no penalty.
    /// First offer 3 minutes in, then 4 minutes after a contract
    /// ends (complete / expired / declined / lapsed).
    ///
    /// Persistence: GameplayBootstrap snapshots state/material/
    /// target/progress/reward/seconds-left into SaveData (additive)
    /// and restores it on Continue; the clock ticks in-game only,
    /// so closing the game never expires a contract.
    /// </summary>
    public class CompanyContracts : MonoBehaviour
    {
        public const float FirstOfferDelay = 180f;
        public const float GapAfterEnd = 240f;
        public const float OfferLifetime = 90f;
        public const float ContractDeadline = 600f; // 10 minutes

        private enum State { Idle, Offered, Active }

        private State _state = State.Idle;
        private float _timer = FirstOfferDelay;
        private int _material = -1; // -1 = packed/premium output
        private long _target, _progress, _reward;
        private float _secondsLeft;

        private GameObject _card;
        private Text _titleText, _bodyText;
        private Text _acceptText, _declineText;
        private GameObject _acceptGO, _declineGO;
        private float _tick;

        private void Start()
        {
            BuildCard();
            GameStats.OnSoldBatch += OnSoldBatch;
            GameSettings.OnLanguageChanged += RefreshCard;
        }

        private void OnDestroy()
        {
            GameStats.OnSoldBatch -= OnSoldBatch;
            GameSettings.OnLanguageChanged -= RefreshCard;
        }

        private void Update()
        {
            _tick -= Time.deltaTime;
            if (_tick > 0f) return;
            _tick = 0.5f;
            Tick(0.5f);
        }

        private void Tick(float dt)
        {
            switch (_state)
            {
                case State.Idle:
                    _timer -= dt;
                    if (_timer <= 0f) MakeOffer();
                    break;
                case State.Offered:
                    _secondsLeft -= dt;
                    if (_secondsLeft <= 0f) EndContract(silent: true);
                    else RefreshCard();
                    break;
                case State.Active:
                    _secondsLeft -= dt;
                    if (_secondsLeft <= 0f)
                    {
                        GameEvents.RaiseToast(Strings.ContractExpired);
                        EndContract(silent: false);
                    }
                    else RefreshCard();
                    break;
            }
        }

        private void MakeOffer()
        {
            // Half material contracts, half packed/premium output.
            if (UnityEngine.Random.value < 0.5f)
            {
                int[] materials =
                {
                    (int)CanMaterial.Aluminum, (int)CanMaterial.Plastic,
                    (int)CanMaterial.Glass, (int)CanMaterial.Coloured,
                };
                _material = materials[
                    UnityEngine.Random.Range(0, materials.Length)];
                _target = 150 + 50 * UnityEngine.Random.Range(0, 6);
                _reward = ContractReward(_material, _target);
            }
            else
            {
                _material = -1;
                _target = 100 + 25 * UnityEngine.Random.Range(0, 7);
                // Batch F balance: output bonus 4 -> 3 coins/can
                // (premium itself sells for ~4; the bonus was a
                // second full sale price on top).
                _reward = ContractReward(_material, _target);
            }
            _progress = 0;
            _secondsLeft = OfferLifetime;
            _state = State.Offered;
            if (_card != null) _card.SetActive(true);
            RefreshCard();
            GameEvents.RaiseToast(Strings.ContractNew);
            AudioManager.PlayClick();
        }

        /// <summary>Contract bonus (Batch F balance): material
        /// contracts pay 2.5x base value per can (still beats the
        /// special order's 2x); packed/premium output contracts
        /// (material -1) pay 3 coins/can. Rounded to 10.
        /// Self-test checks this.</summary>
        public static long ContractReward(int material, long target)
        {
            if (material < 0) return Round10(target * 3);
            long basePrice = material == (int)CanMaterial.Aluminum ||
                material == (int)CanMaterial.Coloured ? 2 : 1;
            return Round10((long)(target * basePrice * 2.5));
        }

        private static long Round10(long value) =>
            (long)Math.Round(value / 10.0) * 10;

        private void Accept()
        {
            if (_state != State.Offered) return;
            _state = State.Active;
            _progress = 0;
            _secondsLeft = ContractDeadline;
            RefreshCard();
            GameEvents.RaiseToast(Strings.ContractAccepted);
            AudioManager.PlayClick();
            Haptics.Play();
        }

        private void Decline()
        {
            if (_state != State.Offered) return;
            GameEvents.RaiseToast(Strings.ContractDeclined);
            AudioManager.PlayClick();
            EndContract(silent: false);
        }

        private void EndContract(bool silent)
        {
            _state = State.Idle;
            _timer = GapAfterEnd;
            _material = -1;
            _target = _progress = _reward = 0;
            _secondsLeft = 0f;
            if (_card != null) _card.SetActive(false);
        }

        /// <summary>Prestige reset: any offer/contract is dropped.</summary>
        public void ResetForPrestige()
        {
            EndContract(silent: true);
            _timer = FirstOfferDelay;
        }

        private void OnSoldBatch(int material, int state, long qty,
            long coins)
        {
            if (_state != State.Active || qty <= 0) return;
            bool counts = _material >= 0
                ? material == _material
                : state == (int)CanState.Packed ||
                  state == (int)CanState.Premium;
            if (!counts) return;
            _progress += qty;
            if (_progress >= _target)
            {
                long reward = _reward;
                long target = _target;
                EndContract(silent: false);
                ServiceRegistry.Get<Wallet>()?.Add(reward);
                // Batch F: contract completion bonus XP (half the
                // target, on top of the per-can processed XP).
                BatchFExtras.AddBonusXp(target / 2);
                GameEvents.RaiseToast(Strings.ContractDone(reward));
                AudioManager.PlayContractDone(); // Batch G jingle
                Haptics.Play();
            }
            else RefreshCard();
        }

        // ---------- Save / load (GameplayBootstrap) ----------

        public void Snapshot(out int state, out int material,
            out long target, out long progress, out long reward,
            out float secondsLeft)
        {
            state = _state == State.Offered ? 1
                : _state == State.Active ? 2 : 0;
            material = _material;
            target = _target;
            progress = _progress;
            reward = _reward;
            secondsLeft = _secondsLeft;
        }

        public void Restore(int state, int material, long target,
            long progress, long reward, float secondsLeft)
        {
            if ((state != 1 && state != 2) || target <= 0 ||
                secondsLeft <= 0f)
            {
                _state = State.Idle;
                _timer = FirstOfferDelay;
                if (_card != null) _card.SetActive(false);
                return;
            }
            _state = state == 1 ? State.Offered : State.Active;
            _material = material;
            _target = target;
            _progress = Math.Max(0, progress);
            _reward = reward;
            _secondsLeft = secondsLeft;
            if (_card != null) _card.SetActive(true);
            RefreshCard();
        }

        // ---------- Card UI (top-right, below the top bar) ----------

        private void RefreshCard()
        {
            if (_titleText != null) _titleText.text = Strings.ContractTitle;
            bool offered = _state == State.Offered;
            if (_acceptGO != null) _acceptGO.SetActive(offered);
            if (_declineGO != null) _declineGO.SetActive(offered);
            if (_acceptText != null) _acceptText.text = Strings.ContractAccept;
            if (_declineText != null) _declineText.text = Strings.ContractDecline;
            if (_bodyText == null || _state == State.Idle) return;
            string what = Strings.ContractWhat(_material);
            _bodyText.text = offered
                ? Strings.ContractOffer(what, _target, _reward,
                    Mathf.CeilToInt(ContractDeadline / 60f))
                : Strings.ContractActive(what,
                    Math.Min(_progress, _target), _target,
                    Mathf.CeilToInt(Math.Max(0f, _secondsLeft)), _reward);
        }

        private void BuildCard()
        {
            var font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            var canvasGO = new GameObject("ContractCanvas");
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 6; // like the order card
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            var root = new GameObject("ContractRoot");
            root.transform.SetParent(canvasGO.transform, false);
            var rootRect = root.AddComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            root.AddComponent<SafeAreaFitter>();

            // Top-right under the 92px top bar: clear of the order
            // card (top-left), mission/golden centre text and the
            // contextual buttons (bottom-right).
            _card = new GameObject("ContractCard");
            _card.transform.SetParent(root.transform, false);
            var rect = _card.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-16f, -108f);
            rect.sizeDelta = new Vector2(390f, 168f);
            _card.AddComponent<Image>().color = UiStyle.PillDark;
            var accent = UiStyle.Panel(_card.transform, "Accent",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero, UiStyle.AccentGold);
            accent.offsetMin = new Vector2(0f, -4f);
            accent.offsetMax = Vector2.zero;

            _titleText = CardLabel(_card.transform, font, "Title", 26,
                new Vector2(18f, -30f), FontStyle.Bold,
                new Color(0.98f, 0.8f, 0.3f));
            _bodyText = CardLabel(_card.transform, font, "Body", 24,
                new Vector2(18f, -82f), FontStyle.Normal, Color.white);

            _acceptGO = UiStyle.CreateButton(_card.transform, font,
                "AcceptButton", "Accept", new Vector2(0f, 0f),
                new Vector2(170f, 52f), new Vector2(103f, 38f),
                new Color(0.15f, 0.55f, 0.25f, 0.95f), Accept, 26);
            _acceptText = _acceptGO.GetComponentInChildren<Text>();
            _declineGO = UiStyle.CreateButton(_card.transform, font,
                "DeclineButton", "Decline", new Vector2(0f, 0f),
                new Vector2(170f, 52f), new Vector2(287f, 38f),
                new Color(0.4f, 0.22f, 0.2f, 0.95f), Decline, 26);
            _declineText = _declineGO.GetComponentInChildren<Text>();

            _card.SetActive(false);
        }

        private static Text CardLabel(Transform parent, Font font,
            string name, int size, Vector2 pos, FontStyle style,
            Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = pos;
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.alignment = TextAnchor.MiddleLeft;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }
    }
}
