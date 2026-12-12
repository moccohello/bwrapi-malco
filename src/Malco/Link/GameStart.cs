using System;

namespace Malco.Link
{
    // Battle.net only opens on the ask that finds it closed, so the ask repeats until a game is seen.
    internal sealed class GameStart
    {
        public const int Asks = 6;
        public const int EveryMs = 5000;

        private readonly Func<bool> _ask;
        private int _left;
        private long _nextAt;

        private GameStart(Func<bool> ask, int asks)
        {
            _ask = ask;
            _left = asks;
        }

        public static GameStart Once(Func<bool> ask) => new GameStart(ask, Asks);

        public static GameStart Never() => new GameStart(() => false, 0);

        public void GameMissing(long nowMs)
        {
            if (_left == 0 || nowMs < _nextAt) return;
            _left = _ask() ? _left - 1 : 0;
            _nextAt = nowMs + EveryMs;
        }

        public void GameSeen() => _left = 0;
    }
}
