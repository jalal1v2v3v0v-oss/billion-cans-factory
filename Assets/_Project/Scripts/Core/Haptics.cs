using UnityEngine;

namespace BillionCansFactory.Core
{
    /// <summary>
    /// Phase E: one-line haptics. Only vibrates on a real mobile device
    /// and only when the player left haptics on (GameSettings).
    /// </summary>
    public static class Haptics
    {
        public static void Play()
        {
            if (!GameSettings.HapticsEnabled) return;
            if (!Application.isMobilePlatform) return;
            Handheld.Vibrate();
        }
    }
}
