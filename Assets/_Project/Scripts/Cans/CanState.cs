namespace BillionCansFactory.Cans
{
    /// <summary>
    /// Processing state of a can. Machines only accept the states they
    /// are built for; skipping a required stage is forbidden unless a
    /// machine or upgrade explicitly allows it (guide section 8).
    /// </summary>
    public enum CanState
    {
        Dirty,
        Clean,
        Sorted,
        Crushed,
        Packed,
        Rejected,
        // Batch C (appended): recycle-manufactured Premium product.
        // Value = contents x1.2; counted toward the billion at
        // manufacture, not at sale (V2.1 doc correction).
        Premium
    }
}
