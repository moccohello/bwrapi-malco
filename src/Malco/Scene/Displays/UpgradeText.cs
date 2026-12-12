using System;
using Malco.Models;

namespace Malco.Scene.Displays
{
    internal static class UpgradeText
    {
        public static double RemainingSeconds(UpgradeState state)
        {
            return state.SecondsRemainingPrecise > 0d
                ? state.SecondsRemainingPrecise
                : Math.Max(0, state.SecondsRemaining);
        }

        public static bool IsInCompletionWarningWindow(UpgradeState state, double windowSeconds)
        {
            var remaining = RemainingSeconds(state);
            return remaining > 0d && remaining <= windowSeconds;
        }

        public static int CompletedLevel(UpgradeState state) =>
            state.IsComplete && state.ShowsLevel ? state.Level : -1;
    }
}
