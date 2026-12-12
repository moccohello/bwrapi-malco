using Malco.Link;
using Malco.Localization;

namespace Malco.Shell
{
    internal static class StatusText
    {
        public static string Title(MatchState state)
        {
            switch (state.Phase)
            {
                case LinkPhase.Attaching: return UiText.Get("Connecting to StarCraft");
                case LinkPhase.Menu: return UiText.Get("Waiting for a match");
                case LinkPhase.InMatch:
                    return state.Kind == MatchKind.Replay ? UiText.Get("Watching a replay")
                        : state.Kind == MatchKind.Observer ? UiText.Get("Observing a match")
                        : UiText.Get("In match");
                case LinkPhase.Failed: return UiText.Get("Connection failed") + ": " + Reason(state.Reason);
                default: return UiText.Get("Searching for StarCraft");
            }
        }

        private static string Reason(FailureReason reason)
        {
            switch (reason)
            {
                case FailureReason.PrivilegeMismatch: return UiText.Get("different privileges");
                case FailureReason.UnsupportedGame: return UiText.Get("unsupported game version");
                case FailureReason.OtherBuildDll: return UiText.Get("another BWRAPI build is loaded");
                case FailureReason.InjectionFailed: return UiText.Get("could not load into the game");
                case FailureReason.TimedOut: return UiText.Get("no response");
                default: return UiText.Get("unexpected error");
            }
        }
    }
}
