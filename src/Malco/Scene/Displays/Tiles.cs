using System;
using BwrApi.Native;
using Malco.Configuration.Models;

namespace Malco.Scene.Displays
{
    internal readonly struct TileMetrics
    {
        private const double TileMaxSide = 38d;
        private const double TileMinSide = 22d;

        private TileMetrics(double side, double gap)
        {
            Side = side;
            Gap = gap;
            CountFontSize = Math.Max(SceneTokens.TileCountMin, Math.Min(SceneTokens.TileCountMax, side * SceneTokens.TileCountShare));
        }

        public double Side { get; }
        public double Gap { get; }
        public double CountFontSize { get; }
        public double Step => Side + Gap;

        public static TileMetrics ForIconSize(string iconSize) =>
            FromWidth(MalcoPreferenceValues.IconTileWidth(iconSize), MalcoPreferenceValues.IconTileGap(iconSize));

        public static TileMetrics FromWidth(double width, double gap) =>
            new TileMetrics(Math.Min(TileMaxSide, Math.Max(TileMinSide, width)), gap);
    }

    internal struct TileFlow
    {
        private readonly int _left;
        private readonly int _right;
        private readonly int _top;
        private readonly int _bottom;
        private readonly int _side;
        private readonly int _step;
        private readonly int _columns;
        private readonly int _shown;
        private readonly bool _fromRight;
        private int _index;

        public TileFlow(WidgetRect rect, SceneCanvas canvas, TileMetrics metrics, double margin, int count, int screenWidth, int screenHeight)
        {
            _left = rect.X + canvas.S(margin);
            _right = rect.Right - canvas.S(margin);
            _side = canvas.S(metrics.Side);
            _step = Math.Max(1, canvas.S(metrics.Step));
            _columns = Math.Max(1, (_right - _left - _side) / _step + 1);
            var rows = Math.Max(1, (rect.Bottom - canvas.S(margin) - rect.Y - canvas.S(margin) - _side) / _step + 1);
            _shown = Math.Min(count, _columns * rows);
            _fromRight = 2 * rect.X + rect.Width > screenWidth;
            var used = (_shown + _columns - 1) / _columns;
            _top = 2 * rect.Y + rect.Height > screenHeight
                ? rect.Bottom - canvas.S(margin) - _side - Math.Max(0, used - 1) * _step
                : rect.Y + canvas.S(margin);
            _bottom = rect.Bottom - canvas.S(margin);
            _index = 0;
        }

        public bool Next(out int x, out int y)
        {
            var index = _index++;
            x = 0;
            y = 0;
            if (index >= _shown) return false;
            var row = index / _columns;
            var column = index % _columns;
            var inRow = Math.Min(_columns, _shown - row * _columns);
            x = _fromRight ? _right - _side - (inRow - 1 - column) * _step : _left + column * _step;
            y = _top + row * _step;
            return y + _side <= _bottom;
        }
    }

    internal enum TileTone
    {
        Plain,
        Ready,
        Blocked
    }

    internal static class Tiles
    {
        public static void Draw(
            SceneCanvas canvas,
            uint key,
            in Placement place,
            int x,
            int y,
            TileMetrics metrics,
            int iconFrame,
            double iconFill,
            int value,
            TileTone tone = TileTone.Plain)
        {
            var first = canvas.Shapes.Count;
            var side = canvas.S(metrics.Side);
            var radius = canvas.S(SceneTokens.CornerRadius);
            var stroke = Math.Max(1, canvas.S(1d));
            canvas.Box(key, place, x, y, side, side, SceneTokens.ChipBackground, SceneTokens.ChipBorder, stroke, radius);
            var icon = (int)Math.Round(side * iconFill);
            var offset = (side - icon) / 2;
            canvas.Icon(key + 2u, place, iconFrame, x + offset, y + offset, icon, icon,
                tone == TileTone.Blocked ? SceneTokens.BlockedIcon : tone == TileTone.Ready ? SceneTokens.ReadyIcon : SceneTokens.HudIcon,
                tone == TileTone.Blocked ? 0u : tone == TileTone.Ready ? SceneTokens.ReadySilhouette : SceneTokens.IconSilhouette);
            if (value >= 0) Count(canvas, key, place, x, y, side, metrics, value);
            canvas.Fade(first);
        }

        private static void Count(SceneCanvas canvas, uint key, in Placement place, int x, int y, int side, TileMetrics metrics, int value)
        {
            var count = new TextStyle(metrics.CountFontSize, SceneTokens.Bold, SceneTokens.Text, TextShadow.Glow, BwrTextAlign.Right, BwrTextVAlign.Middle);
            canvas.Shapes.BeginText();
            canvas.Shapes.Write(value);
            canvas.Text(
                key + 6u,
                place,
                x + side - canvas.S(SceneTokens.TileCountInset),
                y + side - canvas.S(metrics.CountFontSize * 0.4d),
                count,
                1);
        }
    }
}
