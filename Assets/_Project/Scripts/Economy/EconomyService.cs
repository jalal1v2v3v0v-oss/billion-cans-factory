using BillionCansFactory.Cans;
using BillionCansFactory.Core;
using BillionCansFactory.Factory;

namespace BillionCansFactory.Economy
{
    /// <summary>
    /// Sell-price rules and the sell transaction (guide section 13).
    /// Price depends on material, state, cleanliness and pack quality.
    /// Base price: 1 currency per accepted can (guide section 3).
    /// The sell is one atomic step: validate -> credit wallet ->
    /// register processed. Never credit twice for one batch.
    /// </summary>
    public class EconomyService
    {
        /// <summary>Global sell-price multiplier from the Sell Price upgrade (Phase D). Default 1.</summary>
        public static float SellPriceMultiplier = 1f;

        private readonly Wallet _wallet;
        private readonly CanCounterService _counter;

        public EconomyService(Wallet wallet, CanCounterService counter)
        {
            _wallet = wallet;
            _counter = counter;
        }

        public long GetUnitPrice(CanMaterial material, CanState state, float quality)
        {
            // Only Rejected cans are worthless. Dirty cans DO sell, but
            // cheaper: cleanliness (quality) scales the price. A dirty
            // aluminum can (quality 0.5) is 2 x 0.5 = 1, the guide's base
            // price (section 3) — so the Phase B tutorial loop
            // (collect -> sell -> earn) works before any washing machine
            // exists. Washing a can raises its price (Phase C).
            if (state == CanState.Rejected) return 0;

            long basePrice = material switch
            {
                CanMaterial.Aluminum => 2,
                CanMaterial.Coloured => 2, // Batch C: mid value
                CanMaterial.Glass => 1,
                CanMaterial.Plastic => 1,
                CanMaterial.Damaged => 1, // Batch C: low, min-1 rule
                _ => 1, // Mixed: sells cheap instead of staying stuck
            };
            if (state == CanState.Packed) basePrice += 1;
            if (state == CanState.Crushed) basePrice += 0; // crushed adds value only when packed
            // Round-2 improvement: every non-rejected can sells for at
            // least 1 coin. Before, a dirty glass/plastic/mixed can
            // floored to 0 and stayed in the bag forever ("needs
            // sorting first") — pure friction in the early game.
            // Batch A: golden-can boost doubles sell prices for 30s.
            // Batch D: EarningsMultiplier also carries the permanent
            // prestige bonus (+10% per level).
            // Batch F: factory-level sell perk (+2% per sell perk)
            // stacks multiplicatively with both.
            float scale = UnityEngine.Mathf.Clamp01(quality)
                * SellPriceMultiplier * GameStats.EarningsMultiplier
                * FactoryLevel.SellMultiplier;
            // Batch F balance: round instead of floor. With flooring,
            // percentage bonuses (sell_price upgrade, prestige,
            // factory perks) did nothing until they crossed a whole
            // coin — e.g. dirty aluminum stayed 1 coin even at +50%.
            // Base prices at scale 1 are unchanged by rounding.
            long price = RoundCoins(basePrice * scale);
            if (state == CanState.Premium)
            {
                // Batch C: Premium value = contents x1.2 (V2.1 doc:
                // NOT x10 — that double-counted the 10 cans in a
                // cube). Batch D fix: that alone could price Premium
                // BELOW Packed for the same batch (aluminum 2x1.2=2.4
                // -> 2 vs packed 3), punishing the extra recycle
                // step. Premium is now max(contents x1.2, packed
                // value + 1) so it always wins. Billion counting is
                // unchanged: once, at manufacture.
                long packedValue = RoundCoins((basePrice + 1) * scale);
                long premiumValue = RoundCoins(basePrice * 1.2f * scale);
                price = System.Math.Max(packedValue + 1, premiumValue);
            }
            return System.Math.Max(1, price);
        }

        private static long RoundCoins(float value) =>
            (long)System.Math.Round(value);

        public long GetBatchPrice(ProcessingBatch batch) =>
            GetUnitPrice(batch.Material, batch.State, batch.Quality) * batch.Quantity;

        /// <summary>Sell one finished batch. Returns the amount credited (0 if unsellable).</summary>
        public long SellBatch(ProcessingBatch batch)
        {
            if (!batch.IsValid) return 0;
            long price = GetBatchPrice(batch);
            if (price <= 0) return 0;
            _wallet.Add(price);
            // Premium was counted at manufacture (Batch C); counting
            // again here would inflate the billion total.
            if (!batch.Counted)
                _counter.RegisterProcessed(batch.Quantity);
            // Batch B special orders count cans SOLD by material
            // (manual kiosk + packer both funnel through here).
            GameStats.OnSold?.Invoke((int)batch.Material,
                batch.Quantity, price);
            GameStats.OnSoldBatch?.Invoke((int)batch.Material,
                (int)batch.State, batch.Quantity, price);
            return price;
        }
    }
}
