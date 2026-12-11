using System;
using BillionCansFactory.Core;
using UnityEngine;

namespace BillionCansFactory.Cans
{
    /// <summary>
    /// THE single source of truth for the billion-can count (guide 9 & 23).
    /// All counters are long. Only this class mutates them; UI and display
    /// scripts must read through it and never write.
    ///
    /// Inventory equation (must always hold):
    ///   TotalGenerated = Remaining + InTransit + Processed + Rejected
    /// where InTransit = cans currently carried by the player/workers,
    /// sitting inside machine buffers, or stored on pallets.
    /// Collected is the same bucket under its older name (mission
    /// tracking reads it); the two are always equal and must never
    /// both be added into the equation — doing so double-counted
    /// every carried can, broke the equation whenever the bag was
    /// non-empty, and made SaveValidator reject real saves
    /// (self-test find, 2026-12-11).
    /// </summary>
    public class CanCounterService
    {
        public long TotalGenerated { get; private set; }
        public long Remaining { get; private set; }   // still in the pile / world
        public long Collected { get; private set; }   // picked up, not yet processed
        public long Processed { get; private set; }   // finished the line (sold or packed)
        public long Rejected { get; private set; }    // sorted out as waste
        public long InTransit { get; private set; }   // carried or inside machines

        public event Action OnCountersChanged;

        public CanCounterService(long totalGenerated = 1_000_000_000L)
        {
            if (totalGenerated < 0) throw new ArgumentOutOfRangeException(nameof(totalGenerated));
            TotalGenerated = totalGenerated;
            Remaining = totalGenerated;
        }

        /// <summary>Player picked cans up from the pile.</summary>
        public void RegisterCollected(long quantity)
        {
            ValidateQuantity(quantity);
            quantity = Math.Min(quantity, Remaining);
            if (quantity <= 0) return;
            Remaining -= quantity;
            Collected += quantity;
            GameStats.TotalCollected += quantity; // Batch A lifetime stat
            GameStats.OnCollected?.Invoke(quantity); // Batch B quests
            InTransit += quantity;
            Notify();
        }

        /// <summary>Cans finished processing (crushed/packed and sold).</summary>
        public void RegisterProcessed(long quantity)
        {
            ValidateQuantity(quantity);
            quantity = Math.Min(quantity, InTransit);
            if (quantity <= 0) return;
            Processed += quantity;
            GameStats.OnProcessed?.Invoke(quantity); // Batch B quests
            Collected = Math.Max(0, Collected - quantity);
            InTransit = Math.Max(0, InTransit - quantity);
            Notify();
        }

        /// <summary>Cans rejected by the sorter / line.</summary>
        public void RegisterRejected(long quantity)
        {
            ValidateQuantity(quantity);
            quantity = Math.Min(quantity, InTransit);
            if (quantity <= 0) return;
            Rejected += quantity;
            Collected = Math.Max(0, Collected - quantity);
            InTransit = Math.Max(0, InTransit - quantity);
            Notify();
        }

        /// <summary>Cans dropped back into the world pile.</summary>
        public void RegisterReturnedToWorld(long quantity)
        {
            ValidateQuantity(quantity);
            quantity = Math.Min(quantity, InTransit);
            if (quantity <= 0) return;
            Remaining += quantity;
            Collected = Math.Max(0, Collected - quantity);
            InTransit = Math.Max(0, InTransit - quantity);
            Notify();
        }

        /// <summary>Checks the inventory equation. Call after load and in tests.</summary>
        public bool ValidateInventoryEquation(out long discrepancy)
        {
            long sum = Remaining + InTransit + Processed + Rejected;
            discrepancy = TotalGenerated - sum;
            return discrepancy == 0;
        }

        public float ProgressFraction =>
            TotalGenerated <= 0 ? 0f : (float)Processed / TotalGenerated;

        /// <summary>Short display format: 1.2K, 3.4M, 1.0B (guide section 9).</summary>
        public static string FormatShort(long value)
        {
            if (value < 0) return "-" + FormatShort(-value);
            if (value < 1_000) return value.ToString();
            if (value < 1_000_000) return (value / 1_000d).ToString("0.0") + "K";
            if (value < 1_000_000_000) return (value / 1_000_000d).ToString("0.0") + "M";
            if (value < 1_000_000_000_000) return (value / 1_000_000_000d).ToString("0.0") + "B";
            return (value / 1_000_000_000_000d).ToString("0.0") + "T";
        }

        /// <summary>Restore counters from a save file (validated by SaveValidator first).</summary>
        public void Restore(long totalGenerated, long remaining, long collected,
                            long processed, long rejected, long inTransit)
        {
            TotalGenerated = totalGenerated;
            Remaining = remaining;
            // Collected and InTransit are one bucket (see class
            // summary); normalize so they can never drift apart.
            Collected = inTransit;
            Processed = processed;
            Rejected = rejected;
            InTransit = inTransit;
            Notify();
        }

        private static void ValidateQuantity(long quantity)
        {
            if (quantity < 0)
                throw new ArgumentOutOfRangeException(nameof(quantity), "Can quantity can never be negative.");
        }

        private void Notify()
        {
            OnCountersChanged?.Invoke();
            GameEvents.RaiseTotalProcessedChanged(Processed);
        }
    }
}
