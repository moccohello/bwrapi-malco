using Malco.Link;
using Xunit;

namespace Malco.ContractTests
{
    public sealed class MatchStateContractTests
    {
        [Fact]
        public void ReadFailureKeepsTheMatch()
        {
            var match = MatchState.NoGame
                .After(LinkEvent.GameFound)
                .After(LinkEvent.MatchSeen, 7);

            Assert.Same(match, match.After(LinkEvent.MatchSeen, 7));
        }

        [Fact]
        public void OnlyANewMatchStartsAgain()
        {
            var first = MatchState.NoGame.After(LinkEvent.GameFound).After(LinkEvent.MatchSeen, 7);
            var second = first.After(LinkEvent.MatchSeen, 8);
            var replay = second.After(LinkEvent.MatchSeen, 8, MatchKind.Replay);

            Assert.NotSame(first, second);
            Assert.Equal((LinkPhase.InMatch, 8u), (second.Phase, second.MatchId));
            Assert.NotSame(second, replay);
            Assert.Equal(MatchKind.Replay, replay.Kind);
        }

        [Fact]
        public void EndedGameReturnsToSearching()
        {
            var match = MatchState.NoGame.After(LinkEvent.GameFound).After(LinkEvent.MatchSeen, 7);
            var gone = match.After(LinkEvent.GameGone);

            Assert.Same(MatchState.NoGame, gone);
            Assert.Equal(LinkPhase.Attaching, gone.After(LinkEvent.GameFound).Phase);
        }

        [Fact]
        public void FailureCarriesItsReasonAndClearsOnTheNextGame()
        {
            var failed = MatchState.NoGame.After(LinkEvent.GameFound).After(LinkEvent.AttachFailed, reason: FailureReason.PrivilegeMismatch);

            Assert.Equal((LinkPhase.Failed, FailureReason.PrivilegeMismatch), (failed.Phase, failed.Reason));
            Assert.Same(failed, failed.After(LinkEvent.AttachFailed, reason: FailureReason.PrivilegeMismatch));
            Assert.Equal(FailureReason.None, failed.After(LinkEvent.GameFound).Reason);
        }
    }
}
