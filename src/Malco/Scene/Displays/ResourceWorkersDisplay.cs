using System;
using BwrApi.Native;
using Malco.Configuration.Models;

namespace Malco.Scene.Displays
{
    internal static class ResourceBadge
    {
        public static void Draw(SceneCanvas canvas, SceneSettings settings, uint key, int mapX, int mapY, double lift, int count, int of, uint color)
        {
            var badgeScale = MalcoPreferenceValues.ResourceWorkerBadgeScale(settings.Preferences.ResourceWorkerIconSize);
            var width = canvas.S(SceneTokens.ResourceBadgeWidth * badgeScale);
            var height = canvas.S(SceneTokens.ResourceBadgeHeight * badgeScale);
            var place = Placement.MapPoint(mapX, mapY, BwrDrawLayer.World);
            var top = -height - canvas.S(lift);
            canvas.Box(key, place, -width / 2, top, width, height, SceneTokens.ChipBackground, SceneTokens.ChipBorder, Math.Max(1, canvas.S(1d)), canvas.S(SceneTokens.CornerRadius));
            canvas.Shapes.BeginText();
            canvas.Shapes.Write(count).Write("/").Write(of);
            canvas.Text(key + 2u, place, 0, top + height / 2,
                new TextStyle(SceneTokens.ResourceFontSize * badgeScale, SceneTokens.Bold, color, TextShadow.Glow, BwrTextAlign.Center, BwrTextVAlign.Middle));
        }
    }

    internal sealed class MineralWorkersDisplay : ISceneDisplay
    {
        public BwrSource Sources(SceneSettings settings) =>
            settings.IsEnabled(HudWidgetRegistry.MineralWorkers) ? BwrSource.Units : BwrSource.None;

        public void Build(SceneInput input, SceneCanvas canvas)
        {
            if (!input.Settings.IsEnabled(HudWidgetRegistry.MineralWorkers)) return;
            var groups = input.Snapshot.MineralWorkerGroups;
            for (var index = 0; index < groups.Count; index++)
            {
                var group = groups[index];
                var key = SceneCanvas.Key(DisplayId.MineralWorkers, group.BaseId, 0);
                ResourceBadge.Draw(canvas, input.Settings, key, group.MapX, group.MapY, SceneTokens.MineralLift,
                    Math.Max(0, group.WorkerCount), Math.Max(0, group.MineralPatchCount), SceneTokens.Text);
            }
        }
    }

    internal sealed class GasWorkersDisplay : ISceneDisplay
    {
        private const int FullGas = 3;

        public BwrSource Sources(SceneSettings settings) =>
            settings.IsEnabled(HudWidgetRegistry.GasWorkers) ? BwrSource.Units : BwrSource.None;

        public void Build(SceneInput input, SceneCanvas canvas)
        {
            if (!input.Settings.IsEnabled(HudWidgetRegistry.GasWorkers)) return;
            var groups = input.Snapshot.GasWorkerGroups;
            for (var index = 0; index < groups.Count; index++)
            {
                var group = groups[index];
                var count = Math.Max(0, group.WorkerCount);
                var key = SceneCanvas.Key(DisplayId.GasWorkers, group.GasId, 0);
                ResourceBadge.Draw(canvas, input.Settings, key, group.MapX, group.MapY, SceneTokens.GasLift,
                    count, FullGas, count < FullGas ? SceneTokens.GasShort : SceneTokens.Text);
            }
        }
    }
}
