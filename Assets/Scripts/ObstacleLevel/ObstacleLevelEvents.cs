using System;
using UnityEngine;

namespace ObstacleLevel
{
    /// <summary>
    /// The events of the obstacle level only. Anyone in this level can listen.
    /// I don't use the shared LevelEvents for this because the Crystal count is only relevant in this level.
    /// Subscribe in OnEnable and unsubscribe in OnDisable.
    /// </summary>
    public static class ObstacleLevelEvents
    {
        // Raised by the level manager when the Crystal count changes: (collected, total).
        public static event Action<int, int> CrystalCountChanged;

        // Raised by a DeathZone when the (living) Player falls into it, right before it kills the Player.
        public static event Action PlayerFell;

        // Raised by the DayNightCycle when night or day starts (IsNightSky): true = night, false = day.
        public static event Action<bool> NightChanged;

        // ---------- Raise ----------
        public static void RaiseCrystalCountChanged(int collected, int total)
        {
            CrystalCountChanged?.Invoke(collected, total);
        }

        public static void RaisePlayerFell() => PlayerFell?.Invoke();

        public static void RaiseNightChanged(bool night)
        {
            NightChanged?.Invoke(night);
        }

        // clear the static events when the game reloads
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            CrystalCountChanged = null;
            PlayerFell = null;
            NightChanged = null;
        }
    }
}
