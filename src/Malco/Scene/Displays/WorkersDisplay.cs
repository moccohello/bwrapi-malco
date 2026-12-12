using System;
using BwrApi.Native;
using Malco.Configuration.Models;
using Malco.Data;
using Malco.Models;

namespace Malco.Scene.Displays
{
    internal sealed class WorkersDisplay : ISceneDisplay
    {
        public BwrSource Sources(SceneSettings settings) =>
            settings.IsEnabled(HudWidgetRegistry.Workers) ? BwrSource.Units : BwrSource.None;

        public void Build(SceneInput input, SceneCanvas canvas)
        {
            WidgetRect rect;
            var snapshot = input.Panels;
            if (!WidgetPlacement.TryPlace(input, HudWidgetRegistry.Workers, out rect) ||
                snapshot.LocalPlayerId < 0 || snapshot.Race == Race.Unknown)
            {
                return;
            }

            var classic = string.Equals(
                MalcoPreferenceValues.NormalizeWorkerCountStyle(input.Settings.Preferences.WorkerCountStyle),
                MalcoPreferenceValues.WorkerCountClassicGreen,
                StringComparison.Ordinal);
            var style = new TextStyle(
                SceneTokens.WorkerFontSize,
                classic ? SceneTokens.SemiBold : SceneTokens.Bold,
                classic ? SceneTokens.ClassicGreen : SceneTokens.Text,
                TextShadow.Drop,
                BwrTextAlign.Left,
                BwrTextVAlign.Middle);
            var idle = Math.Max(0, snapshot.WorkersIdle);
            var total = Math.Max(0, snapshot.WorkersTotal);
            var place = Placement.Screen(rect.Layer);
            var worker = WorkerUnit(snapshot.Race);
            var idleStyle = idle > 0 ? style : style.WithColor(SceneTokens.Muted);
            var icon = canvas.S(SceneTokens.WorkerIcon);
            var valueGap = canvas.S(SceneTokens.WorkerValueGap);
            var itemGap = canvas.S(SceneTokens.WorkerItemGap);
            var centerY = rect.Y + rect.Height / 2;
            var iconY = centerY - icon / 2;

            var totalRight = rect.Right - itemGap;
            var totalIconX = totalRight - Measure(canvas, style, total) - valueGap - icon;
            var idleRight = totalIconX - itemGap;
            var idleIconX = idleRight - Measure(canvas, idleStyle, idle) - valueGap - icon;

            canvas.OutlinedIcon(SceneCanvas.Key(DisplayId.Workers, 2, 2), place, worker, totalIconX, iconY, icon, icon, SceneTokens.WorkerIconColor, SceneTokens.IconSilhouette);
            canvas.OutlinedIcon(SceneCanvas.Key(DisplayId.Workers, 1, 2), place, worker, idleIconX, iconY, icon, icon, SceneTokens.WorkerIconColor, SceneTokens.IconSilhouette);
            canvas.Shapes.BeginText();
            canvas.Shapes.Write("!");
            canvas.Text(SceneCanvas.Key(DisplayId.Workers, 1, 3), place, idleIconX + icon, iconY,
                new TextStyle(SceneTokens.WorkerMarkSize, SceneTokens.Bold, idle > 0 ? SceneTokens.IdleWorkerMark : SceneTokens.Muted, TextShadow.Glow,
                    BwrTextAlign.Center, BwrTextVAlign.Top));

            canvas.Shapes.BeginText();
            canvas.Shapes.Write(total);
            canvas.Text(SceneCanvas.Key(DisplayId.Workers, 2, 1), place, totalRight, centerY, style.At(BwrTextAlign.Right, BwrTextVAlign.Middle));
            canvas.Shapes.BeginText();
            canvas.Shapes.Write(idle);
            canvas.Text(SceneCanvas.Key(DisplayId.Workers, 1, 1), place, idleRight, centerY, idleStyle.At(BwrTextAlign.Right, BwrTextVAlign.Middle));
        }

        private static int Measure(SceneCanvas canvas, in TextStyle style, int value)
        {
            canvas.Shapes.BeginText();
            for (var rest = value; ; rest /= 10)
            {
                canvas.Shapes.Write("0");
                if (rest < 10) break;
            }

            var width = canvas.TextWidth(style);
            canvas.Shapes.DiscardText();
            return width;
        }

        private static int WorkerUnit(Race race)
        {
            switch (race)
            {
                case Race.Zerg: return UnitIds.Drone;
                case Race.Protoss: return UnitIds.Probe;
                default: return UnitIds.Scv;
            }
        }
    }
}
