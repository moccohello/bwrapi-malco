using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using BwrApi.Client;
using BwrApi.Native;
using Malco.Diagnostics;
using Malco.Scene;

namespace Malco.Link
{
    internal sealed class GameResources : ISceneResources
    {
        private const int WidthCacheLimit = 4096;
        private const uint GameFont = 1;
        private static readonly long GameFontCheckTicks = Stopwatch.Frequency * 3;
        private static readonly long IconPollTicks = Stopwatch.Frequency / 10;
        private readonly Dictionary<(int Size, int Weight), uint> _fonts = new Dictionary<(int, int), uint>();
        private readonly Dictionary<int, IconSlot> _icons = new Dictionary<int, IconSlot>();
        private readonly Dictionary<(int Hash, int Length, uint Font), int> _widths = new Dictionary<(int, int, uint), int>();
        private readonly HashSet<string> _reported = new HashSet<string>(StringComparer.Ordinal);
        private BwrSession _session;
        private uint _nextFont = 1;
        private bool _gameFont;
        private long _gameFontCheckAt;

        public void Attach(BwrSession session)
        {
            _session = session;
            _fonts.Clear();
            _icons.Clear();
            _widths.Clear();
            _nextFont = 1;
            _reported.Clear();
            _gameFont = false;
            _gameFontCheckAt = 0;
        }

        public void Detach() => Attach(null);

        public uint Font(double pixelSize, int weight)
        {
            if (!_gameFont && _session != null && Stopwatch.GetTimestamp() >= _gameFontCheckAt) TryGameFont();
            var size = Math.Max(2, (int)Math.Round(pixelSize * 2d));
            uint font;
            if (_fonts.TryGetValue((size, weight), out font)) return font;
            font = 0;
            if (_session != null)
            {
                try
                {
                    font = _nextFont++;
                    SetFont(font, size, weight);
                }
                catch (BwrException error)
                {
                    Report("font", error);
                    font = 0;
                }
            }

            _fonts[(size, weight)] = font;
            return font;
        }

        public uint CommandIcon(int frame, IconArt art)
        {
            if (frame < 0 || _session == null) return 0;
            IconSlot slot;
            var now = Stopwatch.GetTimestamp();
            var id = frame * 2 + (int)art;
            if (!_icons.TryGetValue(id, out slot))
            {
                slot = new IconSlot { Image = (uint)id + 1u, State = BwrImageState.Pending, NextPoll = now };
                try
                {
                    _session.ImageGame(slot.Image, BwrGameImage.CommandIcon, (uint)frame, art == IconArt.Silhouette ? BwrImageFlags.Tint : default);
                }
                catch (BwrException error)
                {
                    Report("icon", error);
                    slot.State = BwrImageState.Failed;
                }
            }

            if (slot.State == BwrImageState.Pending && now >= slot.NextPoll)
            {
                try
                {
                    slot.State = _session.ImageState(slot.Image);
                }
                catch (BwrException error)
                {
                    Report("icon state", error);
                    slot.State = BwrImageState.Failed;
                }

                slot.NextPoll = now + IconPollTicks;
            }

            _icons[id] = slot;
            return slot.State == BwrImageState.Ready ? slot.Image : 0;
        }

        public int TextWidth(ReadOnlySpan<byte> utf8, uint font, double pixelSize)
        {
            if (utf8.IsEmpty) return 0;
            var hash = new HashCode();
            hash.AddBytes(utf8);
            var key = (hash.ToHashCode(), utf8.Length, font);
            int width;
            if (_widths.TryGetValue(key, out width)) return width;
            width = (int)Math.Ceiling(utf8.Length * pixelSize * 0.55d);
            if (_session != null && font != 0)
            {
                try
                {
                    var shape = new BwrShape { Kind = BwrShapeKind.Text, Font = font };
                    width = _session.TextSize(Encoding.UTF8.GetString(utf8), shape, BwrDrawResolution.Render).Width;
                }
                catch (BwrException error)
                {
                    Report("text size", error);
                }
            }

            if (_widths.Count >= WidthCacheLimit) _widths.Clear();
            _widths[key] = width;
            return width;
        }

        // The game holds no faces of its font until it has loaded it.
        private void TryGameFont()
        {
            _gameFontCheckAt = Stopwatch.GetTimestamp() + GameFontCheckTicks;
            try
            {
                if (_session.GameFontRead(GameFont).Length == 0) return;
            }
            catch (BwrException error)
            {
                Report("game font read", error);
                return;
            }

            _widths.Clear();
            _gameFont = true;
            try
            {
                SetAll();
                AppLog.Info("game font in use");
            }
            catch (BwrException error)
            {
                Report("game font", error);
                _gameFont = false;
                _gameFontCheckAt = long.MaxValue;
                try
                {
                    SetAll();
                }
                catch (BwrException again)
                {
                    Report("font", again);
                }
            }
        }

        // Each face of the game font is one regular font file; a bolder weight is simulated and smears its small numbers.
        private void SetFont(uint font, int size, int weight)
        {
            if (_gameFont) _session.FontSet(font, BwrFontSource.Game, null, size / 2f, (uint)SceneTokens.Regular, gameFont: GameFont);
            else _session.FontSet(font, BwrFontSource.System, SceneTokens.FontFamily, size / 2f, (uint)weight);
        }

        private void SetAll()
        {
            foreach (var entry in _fonts)
            {
                if (entry.Value != 0) SetFont(entry.Value, entry.Key.Size, entry.Key.Weight);
            }
        }

        private void Report(string what, BwrException error)
        {
            if (!_reported.Add(what)) return;
            AppLog.Warn("bwrapi " + what + " call failed: " + error.Status + " " + error.Message);
        }

        private struct IconSlot
        {
            public uint Image;
            public BwrImageState State;
            public long NextPoll;
        }
    }
}
