using System;
using BillionCansFactory.Core;

namespace BillionCansFactory.Economy
{
    /// <summary>
    /// Single in-game currency (guide section 13). Balance is long and
    /// can never go negative. Every spend goes through TrySpend so a
    /// purchase can never double-charge.
    /// </summary>
    public class Wallet
    {
        public long Balance { get; private set; }

        public event Action<long> OnBalanceChanged;

        public Wallet(long startingBalance = 0)
        {
            if (startingBalance < 0) throw new ArgumentOutOfRangeException(nameof(startingBalance));
            Balance = startingBalance;
        }

        public void Add(long amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            Balance = checked(Balance + amount);
            GameStats.TotalEarned += amount; // Batch A lifetime stat
            GameStats.OnEarned?.Invoke(amount); // Batch B quests
            Notify();
        }

        public bool TrySpend(long amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (Balance < amount) return false;
            Balance -= amount;
            Notify();
            return true;
        }

        public bool CanAfford(long amount) => amount >= 0 && Balance >= amount;

        public void Restore(long balance)
        {
            if (balance < 0) throw new ArgumentOutOfRangeException(nameof(balance));
            Balance = balance;
            Notify();
        }

        private void Notify()
        {
            OnBalanceChanged?.Invoke(Balance);
            GameEvents.RaiseBalanceChanged(Balance);
        }
    }
}
