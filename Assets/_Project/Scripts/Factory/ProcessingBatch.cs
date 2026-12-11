using BillionCansFactory.Cans;

namespace BillionCansFactory.Factory
{
    /// <summary>
    /// One logical processing batch moving through the line (guide 23).
    /// Processing happens on batches / logical items, not necessarily on
    /// visible GameObjects. Records input/output quantities and transform.
    /// </summary>
    public struct ProcessingBatch
    {
        public CanMaterial Material;
        public CanState State;
        public long Quantity;
        public float Quality; // 0..1, affects sell value
        // Batch C: true once the cans were already counted toward
        // the billion (Premium counts at manufacture). SellBatch
        // must not count them again. Default false = old saves.
        public bool Counted;

        public ProcessingBatch(CanMaterial material, CanState state, long quantity, float quality = 1f)
        {
            Material = material;
            State = state;
            Quantity = quantity;
            Quality = quality;
            Counted = false;
        }

        public bool IsValid => Quantity > 0;
    }
}
