using System;
using BwrApi.Native;
using Malco.Configuration.Models;

namespace Malco.Scene
{
    internal readonly struct WidgetRect
    {
        public WidgetRect(int x, int y, int width, int height, BwrDrawLayer layer)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
            Layer = layer;
        }

        public int X { get; }
        public int Y { get; }
        public int Width { get; }
        public int Height { get; }
        public int Right => X + Width;
        public int Bottom => Y + Height;
        public BwrDrawLayer Layer { get; }
        public bool IsEmpty => Width <= 0 || Height <= 0;

        public WidgetRect OnLayer(BwrDrawLayer layer) => new WidgetRect(X, Y, Width, Height, layer);

        public bool Overlaps(int x, int y, int width, int height) =>
            x < Right && x + width > X && y < Bottom && y + height > Y;
    }

    internal static class WidgetPlacement
    {
        private const double Edge = SceneTokens.WidgetEdge;

        public static WidgetRect Place(WidgetLayoutSnapshot? entry, string key, int renderWidth, int renderHeight, double consoleTop)
        {
            if (entry is not WidgetLayoutSnapshot layout || renderWidth <= 0 || renderHeight <= 0) return default;
            var scale = SceneScale.For(renderWidth, renderHeight);
            var minimumWidth = HudWidgetLayoutPolicy.MinimumWidth(key);
            var minimumHeight = HudWidgetLayoutPolicy.MinimumHeight(key);
            var logicalWidth = Math.Min(Math.Max(minimumWidth, layout.Width), Math.Max(minimumWidth, (renderWidth - 2d * Edge) / scale));
            var logicalHeight = Math.Min(Math.Max(minimumHeight, layout.Height), Math.Max(minimumHeight, (renderHeight - 2d * Edge) / scale));
            var width = logicalWidth * scale;
            var height = logicalHeight * scale;
            var x = layout.HasRelativeBounds ? layout.XRatio * renderWidth : layout.X * renderWidth / WidgetLayout.CanvasWidth;
            var y = layout.HasRelativeBounds ? layout.YRatio * renderHeight : layout.Y * renderHeight / WidgetLayout.CanvasHeight;
            x = Math.Min(Math.Max(Edge, x), Math.Max(Edge, renderWidth - width - Edge));
            y = Math.Min(Math.Max(Edge, y), Math.Max(Edge, renderHeight - height - Edge));
            return At((int)Math.Round(x), (int)Math.Round(y), (int)Math.Round(width), (int)Math.Round(height), consoleTop);
        }

        public static WidgetRect At(int x, int y, int width, int height, double consoleTop) =>
            new WidgetRect(x, y, width, height, consoleTop > 0d && y + height > consoleTop ? BwrDrawLayer.Console : BwrDrawLayer.World);

        public static bool TryPlace(SceneInput input, string key, out WidgetRect rect)
        {
            rect = default;
            if (input.Editor != null) rect = input.Editor.Rect(key).OnLayer(BwrDrawLayer.Console);
            else if (input.Settings.IsEnabled(key)) rect = Place(input.Settings.Widget(key), key, input.RenderWidth, input.RenderHeight, input.ConsoleTop);
            if (rect.IsEmpty) return false;
            return rect.Layer != BwrDrawLayer.Console || !input.MenuOpen;
        }
    }
}
