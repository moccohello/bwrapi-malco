using System;
using System.Collections.Generic;
using BwrApi.Native;
using Malco.Configuration.Models;
using Malco.Models;

namespace Malco.Scene.Displays
{
    internal abstract class UpgradeTilesDisplay : ISceneDisplay
    {
        public const BwrSource UpgradeSources = BwrSource.Units | BwrSource.Upgrades | BwrSource.Techs;

        private readonly SceneLookup _lookup;
        private readonly string _widget;
        private readonly DisplayId _id;
        private readonly List<UpgradeState> _items = new List<UpgradeState>();
        private readonly Comparer<UpgradeState> _order;

        protected UpgradeTilesDisplay(SceneLookup lookup, string widget, DisplayId id)
        {
            _lookup = lookup;
            _widget = widget;
            _id = id;
            _order = Comparer<UpgradeState>.Create((left, right) =>
            {
                var leftKey = lookup.StateKey(left);
                var rightKey = lookup.StateKey(right);
                var compared = lookup.Order(leftKey).CompareTo(lookup.Order(rightKey));
                return compared != 0 ? compared : StringComparer.OrdinalIgnoreCase.Compare(leftKey, rightKey);
            });
        }

        public BwrSource Sources(SceneSettings settings) => settings.IsEnabled(_widget) ? UpgradeSources : BwrSource.None;

        public void Build(SceneInput input, SceneCanvas canvas)
        {
            if (!WidgetPlacement.TryPlace(input, _widget, out var rect)) return;
            var preferences = input.Settings.Preferences;
            var candidates = Candidates(input.Panels);
            _items.Clear();
            for (var index = 0; index < candidates.Count; index++)
            {
                var state = candidates[index];
                if (Shows(state) && (input.Editor != null || Chosen(preferences, _lookup.StateKey(state)))) _items.Add(state);
            }

            if (_items.Count == 0) return;
            _items.Sort(_order);
            var metrics = TileMetrics.ForIconSize(IconSize(preferences));
            var flow = new TileFlow(rect, canvas, metrics, SceneTokens.TileMargin, _items.Count, input.RenderWidth, input.RenderHeight);
            var place = Placement.Screen(rect.Layer);
            for (var index = 0; index < _items.Count; index++)
            {
                var state = _items[index];
                if (!flow.Next(out var x, out var y)) continue;
                Tiles.Draw(canvas, SceneCanvas.Key(_id, (ulong)state.Code, 0), place, x, y, metrics,
                    SceneLookup.IconFrame(state, input), SceneTokens.UpgradeIconFill, Level(state), Tone(state));
            }
        }

        protected abstract IReadOnlyList<UpgradeState> Candidates(GameSnapshot panels);
        protected abstract bool Shows(UpgradeState state);
        protected abstract bool Chosen(HudDisplayPreferences preferences, string key);
        protected abstract string IconSize(HudDisplayPreferences preferences);
        protected abstract int Level(UpgradeState state);
        protected abstract TileTone Tone(UpgradeState state);
    }

    internal sealed class CompletedUpgradesDisplay : UpgradeTilesDisplay
    {
        public CompletedUpgradesDisplay(SceneLookup lookup) : base(lookup, HudWidgetRegistry.Upgrades, DisplayId.CompletedUpgrades)
        {
        }

        protected override IReadOnlyList<UpgradeState> Candidates(GameSnapshot panels) => panels.Upgrades;
        protected override bool Shows(UpgradeState state) => state.IsComplete;
        protected override bool Chosen(HudDisplayPreferences preferences, string key) => preferences.IsItemShown(key);
        protected override string IconSize(HudDisplayPreferences preferences) => preferences.CompletedUpgradeIconSize;
        protected override int Level(UpgradeState state) => UpgradeText.CompletedLevel(state);
        protected override TileTone Tone(UpgradeState state) => TileTone.Plain;
    }

    internal sealed class AvailableUpgradesDisplay : UpgradeTilesDisplay
    {
        public AvailableUpgradesDisplay(SceneLookup lookup) : base(lookup, HudWidgetRegistry.AvailableUpgrades, DisplayId.AvailableUpgrades)
        {
        }

        protected override IReadOnlyList<UpgradeState> Candidates(GameSnapshot panels) => panels.AvailableUpgrades;
        protected override bool Shows(UpgradeState state) => true;
        protected override bool Chosen(HudDisplayPreferences preferences, string key) => preferences.IsAvailableAlertEnabled(key);
        protected override string IconSize(HudDisplayPreferences preferences) => preferences.AvailableUpgradeIconSize;
        protected override int Level(UpgradeState state) => -1;
        protected override TileTone Tone(UpgradeState state) => state.IsBlocked ? TileTone.Blocked : TileTone.Ready;
    }
}
