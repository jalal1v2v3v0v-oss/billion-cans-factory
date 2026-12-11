using UnityEngine;

namespace BillionCansFactory.Core
{
    /// <summary>
    /// Batch A lifetime statistics + golden-can boost state.
    /// Counters persist additively in SaveData (totalEarned,
    /// totalCollected, playtimeSeconds); old saves load as 0.
    /// The golden boost is session-only: while active, sell prices
    /// double (EconomyService reads EarningsMultiplier).
    /// PlayerPosition is fed every frame by BatchAExtras so workers
    /// can apply the motivation aura without a scene search.
    /// </summary>
    public static class GameStats
    {
        public static long TotalEarned;
        public static long TotalCollected;
        public static double PlaytimeSeconds;

        public static Vector3 PlayerPosition;
        public static bool HasPlayerPosition;

        // Batch B event hooks (special orders + daily quests).
        // Invoked by CanCounterService / Wallet / EconomyService;
        // subscribed by BatchBExtras. Material is (int)CanMaterial.
        public static System.Action<long> OnCollected;
        public static System.Action<long> OnProcessed;
        public static System.Action<long> OnEarned;
        public static System.Action<int, long, long> OnSold;
        // Batch E company contracts also need the sold STATE
        // (packed/premium output contracts): material, state, qty,
        // coins. Invoked beside OnSold in EconomyService.SellBatch,
        // so kiosk, packer and truck sales all count.
        public static System.Action<int, int, long, long> OnSoldBatch;

        // Batch D: prestige (permanent +10% earnings per level,
        // stacking additively) and operator-worker count. Persisted
        // additively in SaveData; old saves load as 0. The billion
        // counter itself is LIFETIME and never resets on prestige —
        // ProcessedAtLastPrestige is the baseline the next prestige
        // requirement is measured from. Batch F balance: 100,000 ->
        // 50,000 processed this run. At a realistic 150-350
        // processed/min the old gate meant 5-11 hours per prestige
        // for +10% earnings — effectively unreachable; 50,000 is
        // 2.5-5.5 hours, still a long-term goal.
        public const long PrestigeRequirement = 50_000;
        public static int PrestigeLevel;
        public static long ProcessedAtLastPrestige;
        public static int OperatorCount;
        public static float PrestigeMultiplier => 1f + 0.1f * PrestigeLevel;

        private static float _goldenUntil = -1f;

        public static bool GoldenActive => Time.time < _goldenUntil;
        public static float GoldenRemaining =>
            Mathf.Max(0f, _goldenUntil - Time.time);
        public static float EarningsMultiplier =>
            (GoldenActive ? 2f : 1f) * PrestigeMultiplier;

        public static void ActivateGolden(float seconds) =>
            _goldenUntil = Time.time + seconds;

        public static void Restore(long totalEarned, long totalCollected,
            double playtimeSeconds)
        {
            TotalEarned = System.Math.Max(0, totalEarned);
            TotalCollected = System.Math.Max(0, totalCollected);
            PlaytimeSeconds = System.Math.Max(0.0, playtimeSeconds);
        }
    }
}
