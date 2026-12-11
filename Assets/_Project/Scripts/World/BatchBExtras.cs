using System;
using System.Collections.Generic;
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
    /// Batch B (V2.1 doc): Billion Monument, special orders and
    /// daily quests.
    ///
    /// Monument: glass tower west of the spawn road (clear of roads,
    /// piles, kiosk and machines) that fills with coloured cubes by
    /// LOGARITHMIC progress — log10(1+processed)/9 — because linear
    /// progress toward 1e9 would never be visible. Milestones
    /// (100 / 1K / 10K / ... / 1B processed) toast + cube burst.
    /// Existing progress on first run sets the baseline silently.
    ///
    /// Special orders: every few minutes a card asks to SELL N cans
    /// of one material within 3 minutes. Progress hooks
    /// GameStats.OnSold (EconomyService.SellBatch — manual kiosk and
    /// packer both funnel through it). The bonus is 2x the base
    /// value of the required cans, so with the normal sale proceeds
    /// the order pays about x3 in total (doc idea 4).
    ///
    /// Daily quests x3 (collect / earn / process), reset by calendar
    /// date, progress + done flags in PlayerPrefs, listed in the
    /// stats panel. Earn counts every Wallet.Add (rewards included);
    /// done flags are set before paying so a quest cannot re-trigger
    /// itself.
    /// </summary>
    public class BatchBExtras : MonoBehaviour
    {
        // ---------- Daily quests (static so StatsPanel can list) ----------
        public const long QuestCollectTarget = 60;
        public const long QuestEarnTarget = 150;
        public const long QuestProcessTarget = 40;
        public const long QuestCollectReward = 120;
        public const long QuestEarnReward = 150;
        public const long QuestProcessReward = 150;

        private static bool _questsLoaded;
        private static long _qCollect, _qEarn, _qProcess;
        private static bool _qCollectDone, _qEarnDone, _qProcessDone;

        private static void LoadQuests()
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (PlayerPrefs.GetString("bcf_dq_date", "") != today)
            {
                PlayerPrefs.SetString("bcf_dq_date", today);
                _qCollect = _qEarn = _qProcess = 0;
                _qCollectDone = _qEarnDone = _qProcessDone = false;
                SaveQuests();
            }
            else
            {
                _qCollect = PlayerPrefs.GetInt("bcf_dq_collect", 0);
                _qEarn = PlayerPrefs.GetInt("bcf_dq_earn", 0);
                _qProcess = PlayerPrefs.GetInt("bcf_dq_process", 0);
                _qCollectDone = PlayerPrefs.GetInt("bcf_dq_collect_done", 0) != 0;
                _qEarnDone = PlayerPrefs.GetInt("bcf_dq_earn_done", 0) != 0;
                _qProcessDone = PlayerPrefs.GetInt("bcf_dq_process_done", 0) != 0;
            }
            _questsLoaded = true;
        }

        private static void SaveQuests()
        {
            PlayerPrefs.SetInt("bcf_dq_collect", (int)Math.Min(_qCollect, int.MaxValue));
            PlayerPrefs.SetInt("bcf_dq_earn", (int)Math.Min(_qEarn, int.MaxValue));
            PlayerPrefs.SetInt("bcf_dq_process", (int)Math.Min(_qProcess, int.MaxValue));
            PlayerPrefs.SetInt("bcf_dq_collect_done", _qCollectDone ? 1 : 0);
            PlayerPrefs.SetInt("bcf_dq_earn_done", _qEarnDone ? 1 : 0);
            PlayerPrefs.SetInt("bcf_dq_process_done", _qProcessDone ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>Three bilingual quest lines for the stats panel.</summary>
        public static string[] QuestLines()
        {
            if (!_questsLoaded) LoadQuests();
            return new[]
            {
                Strings.QuestCollect(Math.Min(_qCollect, QuestCollectTarget),
                    QuestCollectTarget, QuestCollectReward, _qCollectDone),
                Strings.QuestEarn(Math.Min(_qEarn, QuestEarnTarget),
                    QuestEarnTarget, QuestEarnReward, _qEarnDone),
                Strings.QuestProcess(Math.Min(_qProcess, QuestProcessTarget),
                    QuestProcessTarget, QuestProcessReward, _qProcessDone),
            };
        }

        // ---------- Monument ----------
        private static readonly Vector3 MonumentPos = new Vector3(-5.5f, 0f, 3f);
        private const int CubeLayers = 12;
        private const int CubesPerLayer = 9; // 3x3
        private readonly List<GameObject> _cubes = new List<GameObject>();
        private TextMesh _monumentCount;
        private long _lastShownProcessed = -1;
        // Batch D: one gold star per prestige level (visual cap 10).
        private readonly List<GameObject> _prestigeStars =
            new List<GameObject>();
        private int _lastShownPrestige = -1;
        private static readonly long[] Milestones =
            { 100, 1000, 10000, 100000, 1000000, 10000000, 100000000, 1000000000 };
        private readonly List<(GameObject go, Vector3 vel, float life)> _burst =
            new List<(GameObject, Vector3, float)>();

        // ---------- Special order ----------
        private const float FirstOrderDelay = 60f;
        private const float OrderGap = 150f;
        private const float OrderDeadline = 180f;
        private float _orderTimer = FirstOrderDelay;
        private bool _orderActive;
        private int _orderMaterial;
        private long _orderTarget, _orderProgress, _orderReward;
        private float _orderLeft;
        private GameObject _card;
        private Text _cardTitle, _cardBody;

        private float _tick;

        private void Start()
        {
            LoadQuests();
            BuildMonument();
            BuildOrderCard();
            GameStats.OnCollected += OnCollected;
            GameStats.OnProcessed += OnProcessed;
            GameStats.OnEarned += OnEarned;
            GameStats.OnSold += OnSold;
            GameSettings.OnLanguageChanged += RefreshCard;
        }

        private void OnDestroy()
        {
            GameStats.OnCollected -= OnCollected;
            GameStats.OnProcessed -= OnProcessed;
            GameStats.OnEarned -= OnEarned;
            GameStats.OnSold -= OnSold;
            GameSettings.OnLanguageChanged -= RefreshCard;
        }

        private void Update()
        {
            UpdateBurst();
            _tick -= Time.deltaTime;
            if (_tick > 0f)
            {
                if (_orderActive) RefreshCardTimer();
                return;
            }
            _tick = 0.5f;
            RefreshPrestigeStars();
            RefreshMonument();
            TickOrder(0.5f);
        }

        // ---------- Quest hooks ----------
        private void OnCollected(long qty)
        {
            if (_qCollectDone) return;
            _qCollect += qty;
            if (_qCollect >= QuestCollectTarget)
            {
                _qCollectDone = true;
                SaveQuests();
                PayQuest(QuestCollectReward);
            }
            else SaveQuests();
        }

        private void OnEarned(long amount)
        {
            if (_qEarnDone) return;
            _qEarn += amount;
            if (_qEarn >= QuestEarnTarget)
            {
                _qEarnDone = true;
                SaveQuests();
                PayQuest(QuestEarnReward);
            }
            else SaveQuests();
        }

        private void OnProcessed(long qty)
        {
            if (_qProcessDone) return;
            _qProcess += qty;
            if (_qProcess >= QuestProcessTarget)
            {
                _qProcessDone = true;
                SaveQuests();
                PayQuest(QuestProcessReward);
            }
            else SaveQuests();
        }

        private static void PayQuest(long reward)
        {
            ServiceRegistry.Get<Wallet>()?.Add(reward);
            GameEvents.RaiseToast(Strings.QuestDone(reward));
            AudioManager.PlayCoin();
        }

        // ---------- Special order ----------
        private void OnSold(int material, long qty, long coins)
        {
            if (!_orderActive || material != _orderMaterial) return;
            _orderProgress += qty;
            if (_orderProgress >= _orderTarget)
            {
                _orderActive = false;
                _orderTimer = OrderGap;
                if (_card != null) _card.SetActive(false);
                ServiceRegistry.Get<Wallet>()?.Add(_orderReward);
                // Batch F: special-order bonus XP = target cans.
                BatchFExtras.AddBonusXp(_orderTarget);
                GameEvents.RaiseToast(Strings.OrderDone(_orderReward));
                AudioManager.PlayCoin();
                Haptics.Play();
            }
            else RefreshCard();
        }

        private void TickOrder(float dt)
        {
            if (_orderActive)
            {
                _orderLeft -= dt;
                if (_orderLeft <= 0f)
                {
                    _orderActive = false;
                    _orderTimer = OrderGap;
                    if (_card != null) _card.SetActive(false);
                    GameEvents.RaiseToast(Strings.OrderExpired);
                }
                else RefreshCard();
                return;
            }
            _orderTimer -= dt;
            if (_orderTimer <= 0f) SpawnOrder();
        }

        private void SpawnOrder()
        {
            // Aluminum / Plastic / Glass (Mixed excluded: piles hold
            // little of it and it reads as "wrong type" to players).
            int[] materials = { (int)CanMaterial.Aluminum,
                (int)CanMaterial.Plastic, (int)CanMaterial.Glass,
                (int)CanMaterial.Coloured }; // Batch C
            _orderMaterial = materials[UnityEngine.Random.Range(0, materials.Length)];
            _orderTarget = 15 + 5 * UnityEngine.Random.Range(0, 4); // 15..30
            _orderReward = OrderReward(_orderMaterial, _orderTarget);
            _orderProgress = 0;
            _orderLeft = OrderDeadline;
            _orderActive = true;
            if (_card != null) _card.SetActive(true);
            RefreshCard();
            GameEvents.RaiseToast(Strings.OrderNew(
                Strings.MaterialName(_orderMaterial), _orderTarget, _orderReward));
            AudioManager.PlayClick();
        }

        /// <summary>Special-order bonus: 2x base value per can
        /// (+ the sale itself ≈ x3 total). Self-test checks this.</summary>
        public static long OrderReward(int material, long target)
        {
            long basePrice = material == (int)CanMaterial.Aluminum
                || material == (int)CanMaterial.Coloured ? 2 : 1;
            return target * basePrice * 2;
        }

        private int _lastCardSecond = -1;

        /// <summary>Batch G perf: the countdown only changes once a
        /// second; refreshing every frame re-shaped Arabic text and
        /// dirtied the canvas for nothing.</summary>
        private void RefreshCardTimer()
        {
            int second = Mathf.CeilToInt(Mathf.Max(0f, _orderLeft));
            if (second == _lastCardSecond) return;
            _lastCardSecond = second;
            RefreshCard();
        }

        private void RefreshCard()
        {
            if (_cardTitle != null) _cardTitle.text = Strings.OrderTitle;
            if (_cardBody != null && _orderActive)
                _cardBody.text = Strings.OrderCard(
                    Strings.MaterialName(_orderMaterial),
                    Math.Min(_orderProgress, _orderTarget), _orderTarget,
                    Mathf.CeilToInt(Mathf.Max(0f, _orderLeft)), _orderReward);
        }

        private void BuildOrderCard()
        {
            var font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            var canvasGO = new GameObject("OrderCanvas");
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 6; // above HUD, below panels (10)
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            var root = new GameObject("OrderRoot");
            root.transform.SetParent(canvasGO.transform, false);
            var rootRect = root.AddComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            root.AddComponent<SafeAreaFitter>();

            // Card top-left, under the 92px top bar.
            _card = new GameObject("OrderCard");
            _card.transform.SetParent(root.transform, false);
            var rect = _card.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(16f, -156f); // below goal line (-124)
            rect.sizeDelta = new Vector2(360f, 118f);
            _card.AddComponent<Image>().color = UiStyle.PillDark;
            var accent = UiStyle.Panel(_card.transform, "Accent",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero, UiStyle.AccentGold);
            accent.offsetMin = new Vector2(0f, -4f);
            accent.offsetMax = Vector2.zero;

            _cardTitle = CardLabel(_card.transform, font, "Title", 26,
                new Vector2(18f, -30f), FontStyle.Bold,
                new Color(0.98f, 0.8f, 0.3f));
            _cardBody = CardLabel(_card.transform, font, "Body", 24,
                new Vector2(18f, -78f), FontStyle.Normal, Color.white);
            _card.SetActive(false);
        }

        private static Text CardLabel(Transform parent, Font font, string name,
            int size, Vector2 pos, FontStyle style, Color color)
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
            return text;
        }

        // ---------- Monument ----------
        private void BuildMonument()
        {
            var root = new GameObject("BillionMonument");
            root.transform.position = MonumentPos;

            Part(root.transform, PrimitiveType.Cylinder,
                new Vector3(0f, 0.2f, 0f), new Vector3(3.4f, 0.4f, 3.4f),
                DefaultMaterial.Shared(new Color(0.35f, 0.37f, 0.4f)), true);
            Part(root.transform, PrimitiveType.Cylinder,
                new Vector3(0f, 0.55f, 0f), new Vector3(2.6f, 0.3f, 2.6f),
                DefaultMaterial.Shared(new Color(0.45f, 0.47f, 0.5f)), true);

            // Glass tower (no collider: walk-through would look wrong
            // with a solid base, so the base cylinders collide).
            var glass = Part(root.transform, PrimitiveType.Cube,
                new Vector3(0f, 3.7f, 0f), new Vector3(1.9f, 6f, 1.9f),
                DefaultMaterial.Glass(new Color(0.25f, 0.55f, 0.78f, 0.30f)),
                false);
            if (glass != null)
                glass.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;

            // Corner posts + cap + gold orb.
            var steel = DefaultMaterial.Metallic(new Color(0.55f, 0.58f, 0.62f));
            foreach (float sx in new[] { -0.95f, 0.95f })
            foreach (float sz in new[] { -0.95f, 0.95f })
                Part(root.transform, PrimitiveType.Cube,
                    new Vector3(sx, 3.7f, sz), new Vector3(0.12f, 6.1f, 0.12f),
                    steel, false);
            Part(root.transform, PrimitiveType.Cube,
                new Vector3(0f, 6.85f, 0f), new Vector3(2.3f, 0.3f, 2.3f),
                steel, false);
            Part(root.transform, PrimitiveType.Sphere,
                new Vector3(0f, 7.45f, 0f), new Vector3(0.7f, 0.7f, 0.7f),
                DefaultMaterial.Emissive(new Color(1f, 0.78f, 0.15f), 0.9f),
                false);

            // Fill cubes: 3x3 per layer, coloured palette, hidden
            // until logarithmic progress reveals them.
            var palette = new[]
            {
                new Color(0.85f, 0.3f, 0.22f), new Color(0.2f, 0.55f, 0.85f),
                new Color(0.25f, 0.75f, 0.4f), new Color(0.98f, 0.76f, 0.22f),
                new Color(0.65f, 0.4f, 0.85f), new Color(0.95f, 0.55f, 0.2f),
            };
            for (int layer = 0; layer < CubeLayers; layer++)
            {
                for (int i = 0; i < CubesPerLayer; i++)
                {
                    float x = (i % 3 - 1) * 0.56f;
                    float z = (i / 3 - 1) * 0.56f;
                    float y = 1.0f + layer * 0.47f;
                    var cube = new GameObject("MonumentCube");
                    cube.transform.SetParent(root.transform, false);
                    cube.transform.localPosition = new Vector3(x, y, z);
                    cube.transform.localScale = new Vector3(0.5f, 0.42f, 0.5f);
                    var filter = cube.AddComponent<MeshFilter>();
                    filter.sharedMesh = CubeMesh();
                    var renderer = cube.AddComponent<MeshRenderer>();
                    renderer.material = DefaultMaterial.Emissive(
                        palette[(layer * CubesPerLayer + i) % palette.Length],
                        0.45f);
                    renderer.shadowCastingMode =
                        UnityEngine.Rendering.ShadowCastingMode.Off;
                    cube.SetActive(false);
                    _cubes.Add(cube);
                }
            }

            // Fixed sign on the spawn side (+Z), AddSign style:
            // depth-tested text + backing board.
            MonumentSign(root.transform, "1,000,000,000",
                new Vector3(0f, 1.55f, 1.55f), 64,
                new Color(1f, 0.82f, 0.25f));
            _monumentCount = MonumentSign(root.transform, "0",
                new Vector3(0f, 0.95f, 1.55f), 52, Color.white);

            // Prestige stars arc over the tower cap, hidden until
            // earned. Each star: flattened gold centre + 5 spikes.
            var gold = DefaultMaterial.Emissive(
                new Color(1f, 0.8f, 0.2f), 0.95f);
            for (int i = 0; i < 10; i++)
            {
                float angle = (i - 4.5f) * 0.32f;
                var star = new GameObject("PrestigeStar" + i);
                star.transform.SetParent(root.transform, false);
                star.transform.localPosition = new Vector3(
                    Mathf.Sin(angle) * 2.1f,
                    7.55f + Mathf.Cos(angle) * 0.55f, 0.9f);
                Part(star.transform, PrimitiveType.Sphere,
                    Vector3.zero, new Vector3(0.3f, 0.3f, 0.12f),
                    gold, false);
                for (int spike = 0; spike < 5; spike++)
                {
                    float a = spike * Mathf.PI * 2f / 5f - Mathf.PI / 2f;
                    var tip = Part(star.transform, PrimitiveType.Cube,
                        new Vector3(Mathf.Cos(a) * 0.24f,
                            -Mathf.Sin(a) * 0.24f, 0f),
                        new Vector3(0.13f, 0.34f, 0.1f), gold, false);
                    tip.transform.localRotation =
                        Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg + 90f);
                }
                star.SetActive(false);
                _prestigeStars.Add(star);
            }
        }

        private void RefreshPrestigeStars()
        {
            int level = GameStats.PrestigeLevel;
            if (level == _lastShownPrestige) return;
            _lastShownPrestige = level;
            for (int i = 0; i < _prestigeStars.Count; i++)
                if (_prestigeStars[i].activeSelf != i < level)
                    _prestigeStars[i].SetActive(i < level);
        }

        private static Mesh _cubeMesh;
        private static Mesh CubeMesh()
        {
            if (_cubeMesh != null) return _cubeMesh;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _cubeMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
            return _cubeMesh;
        }

        private static MeshRenderer Part(Transform parent, PrimitiveType type,
            Vector3 localPos, Vector3 scale, Material material, bool collide)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (!collide)
            {
                var collider = go.GetComponent<Collider>();
                if (collider != null) Destroy(collider);
            }
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null && material != null)
                renderer.material = material;
            return renderer;
        }

        private static TextMesh MonumentSign(Transform parent, string text,
            Vector3 localPos, int fontSize, Color color)
        {
            var go = new GameObject("MonumentSign");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            tm.fontSize = fontSize;
            tm.characterSize = 0.1f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                var mat = DefaultMaterial.Text(tm.font, color);
                if (mat != null) renderer.material = mat;
                renderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            float width = Mathf.Max(1.2f, text.Length * fontSize * 0.0062f);
            float height = Mathf.Max(0.45f, fontSize * 0.011f);
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.transform.SetParent(go.transform, false);
            board.transform.localPosition = new Vector3(0f, 0f, 0.07f);
            board.transform.localScale = new Vector3(width, height, 0.06f);
            var boardCollider = board.GetComponent<Collider>();
            if (boardCollider != null) Destroy(boardCollider);
            var boardRenderer = board.GetComponent<MeshRenderer>();
            if (boardRenderer != null)
                boardRenderer.material =
                    DefaultMaterial.Shared(new Color(0.08f, 0.1f, 0.13f));
            return tm;
        }

        private void RefreshMonument()
        {
            var counter = ServiceRegistry.Get<CanCounterService>();
            if (counter == null) return;
            long processed = counter.Processed;
            if (processed == _lastShownProcessed) return;
            _lastShownProcessed = processed;

            double frac = Math.Log10(1.0 + processed) / 9.0; // log scale
            int visible = (int)Math.Round(
                Math.Min(1.0, frac) * _cubes.Count);
            for (int i = 0; i < _cubes.Count; i++)
                if (_cubes[i].activeSelf != i < visible)
                    _cubes[i].SetActive(i < visible);
            if (_monumentCount != null)
                _monumentCount.text = Strings.Num(processed);

            // Milestones: first run sets baseline silently so old
            // progress does not toast-spam on update day.
            int reached = 0;
            foreach (long m in Milestones)
                if (processed >= m) reached++;
            if (!PlayerPrefs.HasKey("bcf_monument_milestone"))
            {
                PlayerPrefs.SetInt("bcf_monument_milestone", reached);
                PlayerPrefs.Save();
                return;
            }
            int celebrated = PlayerPrefs.GetInt("bcf_monument_milestone", 0);
            if (reached > celebrated)
            {
                PlayerPrefs.SetInt("bcf_monument_milestone", reached);
                PlayerPrefs.Save();
                GameEvents.RaiseToast(Strings.MonumentMilestone(
                    Strings.Num(Milestones[reached - 1])));
                AudioManager.PlayVictory();
                SpawnBurst();
            }
        }

        private void SpawnBurst()
        {
            var palette = new[]
            {
                new Color(0.85f, 0.3f, 0.22f), new Color(0.2f, 0.55f, 0.85f),
                new Color(0.25f, 0.75f, 0.4f), new Color(0.98f, 0.76f, 0.22f),
            };
            for (int i = 0; i < 24; i++)
            {
                var go = new GameObject("MonumentBurst");
                go.transform.position = MonumentPos + new Vector3(0f, 7.2f, 0f);
                go.transform.localScale = Vector3.one * 0.16f;
                var filter = go.AddComponent<MeshFilter>();
                filter.sharedMesh = CubeMesh();
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.material = DefaultMaterial.Emissive(
                    palette[i % palette.Length], 0.9f);
                renderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
                float angle = i / 24f * Mathf.PI * 2f;
                var vel = new Vector3(Mathf.Cos(angle) * 2.2f,
                    UnityEngine.Random.Range(2.5f, 4f),
                    Mathf.Sin(angle) * 2.2f);
                _burst.Add((go, vel, 1.6f));
            }
        }

        private void UpdateBurst()
        {
            for (int i = _burst.Count - 1; i >= 0; i--)
            {
                var (go, vel, life) = _burst[i];
                life -= Time.deltaTime;
                if (life <= 0f || go == null)
                {
                    if (go != null) Destroy(go);
                    _burst.RemoveAt(i);
                    continue;
                }
                vel.y -= 6f * Time.deltaTime;
                go.transform.position += vel * Time.deltaTime;
                go.transform.Rotate(180f * Time.deltaTime,
                    240f * Time.deltaTime, 0f);
                _burst[i] = (go, vel, life);
            }
        }
    }
}
