using System.Collections.Generic;
using BwrApi.Native;
using Malco.Data;
using Malco.Models;

namespace Malco.Scene.Displays
{
    internal sealed class UnitCountsDisplay : ISceneDisplay
    {
        private readonly bool _buildings;
        private readonly string _widget;
        private readonly DisplayId _display;
        private readonly SceneLookup _lookup;
        private readonly List<(int UnitId, int Count)> _items = new List<(int, int)>();
        private readonly Comparer<(int UnitId, int Count)> _order;

        private UnitCountsDisplay(bool buildings, SceneLookup lookup)
        {
            _buildings = buildings;
            _widget = buildings ? HudWidgetRegistry.Buildings : HudWidgetRegistry.Units;
            _display = buildings ? DisplayId.Buildings : DisplayId.Units;
            _lookup = lookup;
            _order = Comparer<(int UnitId, int Count)>.Create((left, right) =>
            {
                var compared = _lookup.Order(Key(left.UnitId)).CompareTo(_lookup.Order(Key(right.UnitId)));
                return compared != 0 ? compared : left.UnitId.CompareTo(right.UnitId);
            });
        }

        public static UnitCountsDisplay Units(SceneLookup lookup) => new UnitCountsDisplay(false, lookup);

        public static UnitCountsDisplay Buildings(SceneLookup lookup) => new UnitCountsDisplay(true, lookup);

        public BwrSource Sources(SceneSettings settings) =>
            settings.IsEnabled(_widget) ? BwrSource.Units : BwrSource.None;

        public void Build(SceneInput input, SceneCanvas canvas)
        {
            WidgetRect rect;
            if (!WidgetPlacement.TryPlace(input, _widget, out rect) ) return;
            var preferences = input.Settings.Preferences;
            var panels = input.Panels;
            var counts = _buildings ? panels.BuildingCounts : panels.UnitCounts;
            _items.Clear();
            for (var index = 0; index < counts.Count; index++)
            {
                var item = counts[index];
                if (item.Count <= 0 || (!_buildings && panels.UnitTypes.IsWorker(item.UnitId))) continue;

                if (input.Editor == null && !preferences.IsItemShown(Key(item.UnitId))) continue;
                _items.Add((item.UnitId, item.Count));
            }

            if (_items.Count == 0) return;
            _items.Sort(_order);
            var metrics = TileMetrics.ForIconSize(_buildings ? preferences.BuildingIconSize : preferences.UnitIconSize);
            var flow = new TileFlow(rect, canvas, metrics, SceneTokens.TileMargin, _items.Count, input.RenderWidth, input.RenderHeight);
            var place = Placement.Screen(rect.Layer);
            foreach (var item in _items)
            {
                int x;
                int y;
                if (!flow.Next(out x, out y)) continue;
                Tiles.Draw(
                    canvas,
                    SceneCanvas.Key(_display, (ulong)item.UnitId, 0),
                    place,
                    x,
                    y,
                    metrics,
                    item.UnitId,
                    SceneTokens.UnitIconFill,
                    item.Count);
            }
        }

        private string Key(int unitId) => _buildings ? _lookup.BuildingKey(unitId) : _lookup.UnitKey(unitId);
    }
}
