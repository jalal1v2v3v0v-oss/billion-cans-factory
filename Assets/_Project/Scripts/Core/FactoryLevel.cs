using System;

namespace BillionCansFactory.Core
{
    /// <summary>
    /// Batch F factory levels: permanent progression on top of the
    /// run-based economy. XP comes from processed cans (1 XP each,
    /// fed by BatchFExtras from GameStats.OnProcessed) plus bonus XP
    /// for contracts / special orders / missions. Level-ups pay a
    /// coin reward and grant a small permanent perk rotating through
    /// sell price / worker speed / machine speed / bag capacity.
    ///
    /// Curve: XP to next level = round(40 x 1.30^(level-1)).
    /// Level 2 at 40 processed (first minutes), level 10 at ~1,280
    /// cumulative (mid-game), level 20 at ~19k, level 30 at ~270k.
    /// Cap 50 (soft: at cap, filling the bar again pays the level-50
    /// coin reward, no further perks).
    ///
    /// Perks are a pure function of Level (rotation from level 2:
    /// sell, worker, machine, bag, sell, ...), so only Level + Xp
    /// persist (additive SaveData fields). Factory level is
    /// PERMANENT: prestige does not reset it. Old saves (no fields)
    /// seed silently from lifetime processed cans — perks apply,
    /// but no retroactive coin rewards are paid.
    /// </summary>
    public static class FactoryLevel
    {
        public const int MaxLevel = 50;

        public static int Level { get; private set; } = 1;
        /// <summary>XP accumulated inside the current level.</summary>
        public static long Xp { get; private set; }

        /// <summary>Raised whenever Level or Xp changes (HUD bar,
        /// UpgradeApplier re-apply for bag/speed perks).</summary>
        public static Action OnChanged;
        /// <summary>Raised once per level gained: new level, coin
        /// reward, perk kind (0 sell, 1 worker, 2 machine, 3 bag;
        /// -1 at cap repeat). BatchFExtras pays/toasts.</summary>
        public static Action<int, long, int> OnLevelUp;

        public static long XpForNext(int level) =>
            (long)Math.Round(40.0 * Math.Pow(1.30, Math.Max(0, level - 1)));

        public static long XpNeeded => XpForNext(Level);
        public static float ProgressFraction => XpNeeded > 0
            ? Math.Min(1f, (float)Xp / XpNeeded) : 0f;

        /// <summary>Coin reward for reaching <paramref name="level"/>:
        /// 20 x level^1.4 rounded to 5 (Lv2 55, Lv5 190, Lv10 500,
        /// Lv20 1,325, Lv30 2,335).</summary>
        public static long RewardForLevel(int level) =>
            (long)Math.Round(20.0 * Math.Pow(level, 1.4) / 5.0) * 5;

        /// <summary>Perk granted when reaching a level:
        /// 0 sell price, 1 worker speed, 2 machine speed, 3 bag.</summary>
        public static int PerkForLevel(int level) =>
            level < 2 ? -1 : (level - 2) % 4;

        private static int PerkCount(int kind)
        {
            int count = 0;
            for (int lvl = 2; lvl <= Level; lvl++)
                if (PerkForLevel(lvl) == kind) count++;
            return count;
        }

        public static int SellPerks => PerkCount(0);
        public static int WorkerPerks => PerkCount(1);
        public static int MachinePerks => PerkCount(2);
        public static int BagPerks => PerkCount(3);

        /// <summary>+2% sell price per sell perk (additive).</summary>
        public static float SellMultiplier => 1f + 0.02f * SellPerks;
        /// <summary>+2% worker speed per worker perk (additive).</summary>
        public static float WorkerSpeedMultiplier =>
            1f + 0.02f * WorkerPerks;
        /// <summary>+2% machine speed per machine perk (additive).</summary>
        public static float MachineSpeedMultiplier =>
            1f + 0.02f * MachinePerks;
        /// <summary>+1 bag slot per bag perk.</summary>
        public static int BagBonus => BagPerks;

        /// <summary>Fresh game / scene start baseline. Save restore
        /// overwrites this on Continue.</summary>
        public static void Reset()
        {
            Level = 1;
            Xp = 0;
            OnChanged?.Invoke();
        }

        /// <summary>Restore from save. level &lt;= 0 means an old save
        /// without the fields: seed from lifetime processed cans
        /// (1 XP each) silently — level/perks apply, no coin dump.</summary>
        public static void Restore(int level, long xp, long lifetimeProcessed)
        {
            if (level <= 0)
            {
                Level = 1;
                Xp = 0;
                AddXpSilent(Math.Max(0, lifetimeProcessed));
            }
            else
            {
                Level = Math.Min(MaxLevel, Math.Max(1, level));
                Xp = Math.Max(0, xp);
                // Defensive: a hand-edited/corrupt XP must not leave
                // the bar over-full forever.
                while (Xp >= XpNeeded && Level < MaxLevel)
                {
                    Xp -= XpNeeded;
                    Level++;
                }
                if (Xp >= XpNeeded) Xp = XpNeeded - 1;
            }
            OnChanged?.Invoke();
        }

        /// <summary>Grant XP; fires OnLevelUp per level gained
        /// (BatchFExtras pays the coin reward + toast). At cap,
        /// each full bar pays the level-50 reward again.</summary>
        public static void AddXp(long amount)
        {
            if (amount <= 0) return;
            Xp += amount;
            while (Xp >= XpNeeded)
            {
                Xp -= XpNeeded;
                if (Level < MaxLevel)
                {
                    Level++;
                    OnLevelUp?.Invoke(Level, RewardForLevel(Level),
                        PerkForLevel(Level));
                }
                else
                {
                    OnLevelUp?.Invoke(Level, RewardForLevel(MaxLevel), -1);
                }
            }
            OnChanged?.Invoke();
        }

        private static void AddXpSilent(long amount)
        {
            Xp += amount;
            while (Xp >= XpNeeded && Level < MaxLevel)
            {
                Xp -= XpNeeded;
                Level++;
            }
            if (Xp >= XpNeeded) Xp = XpNeeded - 1;
        }
    }
}
