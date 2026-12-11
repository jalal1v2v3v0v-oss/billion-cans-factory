using BillionCansFactory.Audio;
using BillionCansFactory.Core;
using BillionCansFactory.Economy;
using BillionCansFactory.UI;
using UnityEngine;

namespace BillionCansFactory.World
{
    /// <summary>
    /// Batch F factory levels wiring: processed cans grant 1 XP
    /// each (GameStats.OnProcessed — direct sales, line output and
    /// Premium manufacture all funnel through RegisterProcessed, so
    /// no can is double-counted). Contracts, special orders and
    /// missions add bonus XP through AddBonusXp. Level-ups pay the
    /// coin reward with toast + sound + haptics; perks themselves
    /// live in FactoryLevel and apply via EconomyService (sell) and
    /// UpgradeApplier (bag / worker / machine speed, re-applied on
    /// FactoryLevel.OnChanged). Factory level is permanent —
    /// prestige never resets it.
    /// </summary>
    public class BatchFExtras : MonoBehaviour
    {
        private void OnEnable()
        {
            GameStats.OnProcessed += OnProcessed;
            FactoryLevel.OnLevelUp += OnLevelUp;
        }

        private void OnDisable()
        {
            GameStats.OnProcessed -= OnProcessed;
            FactoryLevel.OnLevelUp -= OnLevelUp;
        }

        private static void OnProcessed(long qty) =>
            FactoryLevel.AddXp(qty);

        /// <summary>Bonus XP from contracts / orders / missions.</summary>
        public static void AddBonusXp(long xp) => FactoryLevel.AddXp(xp);

        private static void OnLevelUp(int level, long reward, int perkKind)
        {
            if (reward > 0)
                ServiceRegistry.Get<Wallet>()?.Add(reward);
            GameEvents.RaiseToast(
                Strings.FactoryLevelUp(level, reward, perkKind));
            AudioManager.PlayVictory();
            Haptics.Play();
        }
    }
}
