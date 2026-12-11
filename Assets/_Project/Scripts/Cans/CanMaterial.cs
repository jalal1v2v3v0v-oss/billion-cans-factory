namespace BillionCansFactory.Cans
{
    /// <summary>
    /// Material type of a can/container. Drives sorting, machine
    /// compatibility and sell price. See guide section 8.
    /// </summary>
    public enum CanMaterial
    {
        Plastic,
        Aluminum,
        Glass,
        Mixed,
        // Batch C (appended: save files store the int value).
        Coloured, // painted cans: mid value, distinct bright tint
        Damaged   // dented cans: low value, still sellable (min 1)
    }
}
