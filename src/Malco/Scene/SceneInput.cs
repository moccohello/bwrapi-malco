using System;
using System.Collections.Generic;
using Malco.Configuration.Models;
using Malco.Data;
using Malco.Models;

namespace Malco.Scene
{
    internal sealed class SceneSettings
    {
        public SceneSettings(bool hudVisible, HudLayoutSnapshot layout)
        {
            HudVisible = hudVisible;
            Layout = layout;
            Preferences = HudDisplayPreferences.FromLayout(layout);
        }

        public bool HudVisible { get; }
        public HudLayoutSnapshot Layout { get; }
        public HudDisplayPreferences Preferences { get; }

        public bool IsEnabled(string widgetKey) => HudVisible && Preferences.IsWidgetEnabled(widgetKey);

        public WidgetLayoutSnapshot? Widget(string key)
        {
            WidgetLayoutSnapshot layout;
            return Layout.Widgets.TryGetValue(key, out layout) ? layout : null;
        }
    }

    internal sealed class SceneInput
    {
        public GameSnapshot Snapshot { get; set; } = new GameSnapshot();
        public IReadOnlyList<SpatialLine> Lines { get; set; } = Array.Empty<SpatialLine>();
        public int RenderWidth { get; set; }
        public int RenderHeight { get; set; }
        public double ConsoleTop { get; set; }
        public bool MenuOpen { get; set; }
        public bool Multiplayer { get; set; }
        public bool Paused { get; set; }
        public ushort[] UpgradeIcons { get; set; }
        public ushort[] TechIcons { get; set; }
        public SceneSettings Settings { get; set; }
        public uint MatchId { get; set; }
        public long NowMs { get; set; }
        public int ViewX { get; set; }
        public int ViewY { get; set; }
        public int ViewWidth { get; set; }
        public int ViewHeight { get; set; }
        public ulong[] SelectedUnits { get; set; } = Array.Empty<ulong>();
        public List<ulong> Targeted { get; } = new List<ulong>();
        public LayoutEditor Editor { get; set; }
        public GameSnapshot Panels => Editor == null ? Snapshot : Editor.Sample.For(Snapshot);

        public double Scale => SceneScale.For(RenderWidth, RenderHeight);
    }

    internal static class SceneScale
    {
        public static double For(int width, int height)
        {
            if (width <= 0 || height <= 0) return 1d;
            return Math.Max(
                SceneTokens.MinimumScale,
                Math.Min(
                    SceneTokens.MaximumScale,
                    Math.Min(width / SceneTokens.NarrowestWidth, height / WidgetLayout.CanvasHeight)));
        }
    }
}
