using System;
using BwrApi.Native;
using Malco.Data;

namespace Malco.Scene.Displays
{
    internal sealed class CommandLinesDisplay : ISceneDisplay
    {
        public BwrSource Sources(SceneSettings settings)
        {
            var sources = BwrSource.None;
            if (settings.IsEnabled(HudWidgetRegistry.BuildingRallyLines)) sources |= BwrSource.Selection;
            if (settings.IsEnabled(HudWidgetRegistry.UnitCommandLines)) sources |= BwrSource.Selection | BwrSource.Orders;
            return sources;
        }

        public void Build(SceneInput input, SceneCanvas canvas)
        {
            var rally = input.Settings.IsEnabled(HudWidgetRegistry.BuildingRallyLines);
            var commands = input.Settings.IsEnabled(HudWidgetRegistry.UnitCommandLines);
            if (!rally && !commands) return;
            var map = Placement.Map(BwrDrawLayer.World);
            var stroke = Math.Max(1, canvas.S(1d));
            var lines = input.Lines;
            for (var index = 0; index < lines.Count; index++)
            {
                var line = lines[index];
                var isRally = line.Kind == LineKind.Rally;
                if (isRally ? !rally : !commands) continue;
                var key = SceneCanvas.Key(
                    DisplayId.CommandLines,
                    line.Source,
                    ((int)line.Kind * 31) + line.Sequence);
                var color = Color(line);
                Dash(line, out var dash, out var gap);
                canvas.Line(key, map, line.SourceMapX, line.SourceMapY, line.TargetMapX, line.TargetMapY,
                    SceneTokens.WithOpacity(color, SceneTokens.LineOpacity), stroke, canvas.S(dash), canvas.S(gap));
                Ring(canvas, key + 1u, line.TargetMapX, line.TargetMapY, isRally ? 4d : 3.5d, color, stroke);
                if (line.Kind == LineKind.Patrol) Ring(canvas, key + 2u, line.SourceMapX, line.SourceMapY, 3.5d, color, stroke);
            }
        }

        internal static uint Color(SpatialLine line) => line.Kind switch
        {
            LineKind.Patrol => SceneTokens.PatrolLine,
            LineKind.Attack => SceneTokens.AttackLine,
            LineKind.Resource => SceneTokens.ResourceLine,
            LineKind.Spell => SceneTokens.SpellLine,
            _ => SceneTokens.DefaultLine
        };

        private static void Ring(SceneCanvas canvas, uint key, int mapX, int mapY, double radius, uint color, int stroke)
        {
            var place = Placement.MapPoint(mapX, mapY, BwrDrawLayer.World);
            var solid = (color & 0x00FFFFFFu) | ((uint)SceneTokens.LineRingFillAlpha << 24);
            canvas.Circle(key ^ 0x5BD1E995u, place, 0, 0, canvas.S(radius), SceneTokens.WithOpacity(solid, SceneTokens.LineRingOpacity), true);
            canvas.Circle(key, place, 0, 0, canvas.S(radius), SceneTokens.WithOpacity(color | 0xFF000000u, SceneTokens.LineRingOpacity), false, stroke);
        }

        private static void Dash(SpatialLine line, out int dash, out int gap)
        {
            if (line.Kind == LineKind.Attack)
            {
                dash = 5;
                gap = 2;
            }
            else if (line.Kind == LineKind.Rally)
            {
                dash = 8;
                gap = 3;
            }
            else
            {
                dash = 4;
                gap = 3;
            }
        }
    }
}
