using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Economy;
using BillionCansFactory.Progression;
using TMPro;
using UnityEngine;

namespace BillionCansFactory.UI
{
    /// <summary>
    /// Main HUD (guide section 15): balance, carried cans / bag capacity,
    /// total processed cans (short format), current mission. Updates only
    /// when values change — never every frame (guide section 9).
    /// Mobile-only: thumb-friendly layout, large readable text, no hover
    /// or right-click; put this under a SafeAreaFitter so the notch /
    /// gesture bar never covers it. Wire the TMP fields in the Inspector
    /// in Unity (Phase B/E).
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [Header("HUD fields (assign in Inspector)")]
        [SerializeField] private TextMeshProUGUI balanceText;
        [SerializeField] private TextMeshProUGUI carriedText;
        [SerializeField] private TextMeshProUGUI processedText;
        [SerializeField] private TextMeshProUGUI missionText;
        [SerializeField] private TextMeshProUGUI toastText;

        private Wallet _wallet;
        private CanCounterService _counter;
        private MissionService _missions;

        private void Awake()
        {
            _wallet = ServiceRegistry.Get<Wallet>();
            _counter = ServiceRegistry.Get<CanCounterService>();
            _missions = ServiceRegistry.Get<MissionService>();
        }

        private void OnEnable()
        {
            GameEvents.OnBalanceChanged += OnBalanceChanged;
            GameEvents.OnCarriedChanged += OnCarriedChanged;
            GameEvents.OnTotalProcessedChanged += OnTotalProcessedChanged;
            GameEvents.OnMissionUpdated += OnMissionUpdated;
            GameEvents.OnToastMessage += ShowToast;
        }

        private void OnDisable()
        {
            GameEvents.OnBalanceChanged -= OnBalanceChanged;
            GameEvents.OnCarriedChanged -= OnCarriedChanged;
            GameEvents.OnTotalProcessedChanged -= OnTotalProcessedChanged;
            GameEvents.OnMissionUpdated -= OnMissionUpdated;
            GameEvents.OnToastMessage -= ShowToast;
        }

        private void Start() => RefreshAll();

        private void RefreshAll()
        {
            if (_wallet != null) OnBalanceChanged(_wallet.Balance);
            if (_counter != null)
            {
                OnTotalProcessedChanged(_counter.Processed);
                OnCarriedChanged(0, 10);
            }
            if (_missions?.ActiveMission != null) OnMissionUpdated(_missions.ActiveMission.missionId);
        }

        private void OnBalanceChanged(long balance)
        {
            if (balanceText != null) balanceText.text = $"{balance} coins";
        }

        private void OnCarriedChanged(long carried, long capacity)
        {
            if (carriedText != null) carriedText.text = $"Bag: {carried}/{capacity}";
        }

        private void OnTotalProcessedChanged(long total)
        {
            if (processedText != null)
                processedText.text = $"Processed: {CanCounterService.FormatShort(total)} / 1.0B";
        }

        private void OnMissionUpdated(string missionId)
        {
            if (missionText == null || _missions?.ActiveMission == null) return;
            var mission = _missions.ActiveMission;
            long progress = _missions.GetProgress(mission.missionId);
            missionText.text = $"{mission.displayName}  {progress}/{mission.targetAmount}";
        }

        private void ShowToast(string message)
        {
            if (toastText == null) return;
            toastText.text = message;
            CancelInvoke(nameof(ClearToast));
            Invoke(nameof(ClearToast), 3f);
        }

        private void ClearToast()
        {
            if (toastText != null) toastText.text = string.Empty;
        }
    }
}
