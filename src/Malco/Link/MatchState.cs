using System;
using BwrApi.Client;
using BwrApi.Native;

namespace Malco.Link
{
    internal enum LinkPhase
    {
        NoGame,
        Attaching,
        Menu,
        InMatch,
        Failed
    }

    internal enum MatchKind
    {
        Normal,
        Replay,
        Observer
    }

    internal enum FailureReason
    {
        None,
        PrivilegeMismatch,
        UnsupportedGame,
        OtherBuildDll,
        InjectionFailed,
        TimedOut,
        Other
    }

    internal enum LinkEvent
    {
        GameMissing,
        GameFound,
        AttachFailed,
        MenuSeen,
        MatchSeen,
        GameGone
    }

    internal sealed class MatchState
    {
        public static readonly MatchState NoGame = new MatchState(LinkPhase.NoGame, 0, MatchKind.Normal, FailureReason.None);

        private MatchState(LinkPhase phase, uint matchId, MatchKind kind, FailureReason reason)
        {
            Phase = phase;
            MatchId = matchId;
            Kind = kind;
            Reason = reason;
        }

        public LinkPhase Phase { get; }
        public uint MatchId { get; }
        public MatchKind Kind { get; }
        public FailureReason Reason { get; }

        public MatchState After(LinkEvent change, uint matchId = 0, MatchKind kind = MatchKind.Normal, FailureReason reason = FailureReason.None)
        {
            switch (change)
            {
                case LinkEvent.GameMissing:
                case LinkEvent.GameGone:
                    return Phase == LinkPhase.NoGame ? this : NoGame;
                case LinkEvent.GameFound:
                    return Phase == LinkPhase.Attaching ? this : new MatchState(LinkPhase.Attaching, 0, MatchKind.Normal, FailureReason.None);
                case LinkEvent.AttachFailed:
                    return Phase == LinkPhase.Failed && Reason == reason ? this : new MatchState(LinkPhase.Failed, 0, MatchKind.Normal, reason);
                case LinkEvent.MenuSeen:
                    return Phase == LinkPhase.Menu ? this : new MatchState(LinkPhase.Menu, 0, MatchKind.Normal, FailureReason.None);
                case LinkEvent.MatchSeen:
                    return Phase == LinkPhase.InMatch && MatchId == matchId && Kind == kind
                        ? this
                        : new MatchState(LinkPhase.InMatch, matchId, kind, FailureReason.None);
                default:
                    return this;
            }
        }

        public static FailureReason Classify(Exception error)
        {
            switch (error)
            {
                case TimeoutException:
                    return FailureReason.TimedOut;
                case BwrException bwr:
                    switch (bwr.Status)
                    {
                        case BwrStatus.UnsupportedBuild:
                            return FailureReason.UnsupportedGame;
                        case BwrStatus.NoDll:
                            return FailureReason.OtherBuildDll;
                        case BwrStatus.InstallFailed:
                        case BwrStatus.Failed:
                            return FailureReason.InjectionFailed;
                        case BwrStatus.Timeout:
                            return FailureReason.TimedOut;
                        default:
                            return FailureReason.Other;
                    }
                default:
                    return FailureReason.Other;
            }
        }
    }
}
