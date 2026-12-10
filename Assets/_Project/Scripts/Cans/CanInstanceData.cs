namespace BillionCansFactory.Cans
{
    /// <summary>
    /// Lightweight runtime data for one logical can (or one logical batch
    /// entry). Deliberately NOT a GameObject: the billion-can total is
    /// tracked by CanCounterService with long counters, never by spawning
    /// one object per can (guide section 9).
    /// </summary>
    public struct CanInstanceData
    {
        public CanMaterial Material;
        public CanState State;
        public float MassKg;
        public long SellValue;
        public float Contamination; // 0 = clean, 1 = filthy

        public CanInstanceData(CanDefinition definition, CanState state)
        {
            Material = definition.material;
            State = state;
            MassKg = definition.massKg;
            SellValue = definition.baseSellValue;
            Contamination = definition.contamination;
        }

        public bool IsAccepted => State != CanState.Rejected;
    }
}
