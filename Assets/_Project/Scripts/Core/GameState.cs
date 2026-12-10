using System;

namespace BillionCansFactory.Core
{
    /// <summary>
    /// High-level states of the application / game session.
    /// Kept intentionally small: gameplay systems do not branch on this
    /// enum directly; they listen to GameEvents instead.
    /// </summary>
    public enum GameState
    {
        Boot,
        MainMenu,
        Playing,
        Paused,
        Settings,
        Victory // 1,000,000,000 cans processed (Phase D)
    }
}
