namespace BillionCansFactory.Core
{
    /// <summary>
    /// Runtime status of a factory machine (guide section 12).
    /// Must be reflected in VFX and UI; a Blocked machine always shows why.
    /// </summary>
    public enum MachineStatus
    {
        Idle,
        Working,
        Blocked,
        NoPower,
        Broken,
        Disabled
    }
}
