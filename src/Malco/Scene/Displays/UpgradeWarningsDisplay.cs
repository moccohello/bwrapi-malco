using System;
using System.Collections.Generic;
using BwrApi.Native;
using Malco.Configuration.Models;
using Malco.Models;

namespace Malco.Scene.Displays
{
    internal sealed class UpgradeWarningsDisplay : ISceneDisplay
    {
        private readonly SceneLookup _lookup;
        private readonly List<UpgradeState> _items = new List<UpgradeState>();
        private readonly List<int> _clocks = new List<int>();
        private readonly Comparer<UpgradeState> _byRemaining = Comparer<UpgradeState>.Create((left, right) =>
            UpgradeText.RemainingSeconds(left).CompareTo(UpgradeText.RemainingSeconds(right)));

        public UpgradeWarningsDisplay(SceneLookup lookup)
        {
            _lookup = lookup;
        }

        public BwrSource Sources(SceneSettings settings) =>
            settings.IsEnabled(HudWidgetRegistry.UpgradeCompletionWarnings) ? UpgradeTilesDisplay.UpgradeSources : BwrSource.None;

        public void Build(SceneInput input, SceneCanvas canvas)
        {
            WidgetRect rect;
            if (!WidgetPlacement.TryPlace(input, HudWidgetRegistry.UpgradeCompletionWarnings, out rect) ) return;
            var preferences = input.Settings.Preferences;
            var whole = preferences.ShowsWholeProgress;
            var upgrades = input.Panels.Upgrades;
            _items.Clear();
            for (var index = 0; index < upgrades.Count; index++)
            {
                var state = upgrades[index];
                if (state.IsComplete) continue;
                if (input.Editor == null && !preferences.IsCompletionWarningEnabled(_lookup.StateKey(state))) continue;
                var visible = whole
                    ? state.IsInProgress && UpgradeText.RemainingSeconds(state) > 0d
                    : UpgradeText.IsInCompletionWarningWindow(state, preferences.CompletionCountdownSeconds);
                if (visible) _items.Add(state);
            }

            if (_items.Count == 0) return;
            _items.Sort(_byRemaining);
            var place = Placement.Screen(rect.Layer);
            var rowHeight = canvas.S(SceneTokens.WarningRowHeight);
            var gap = canvas.S(SceneTokens.WarningGap);
            var padding = canvas.S(SceneTokens.WarningPad);
            var radius = canvas.S(SceneTokens.CornerRadius);
            var stroke = Math.Max(1, canvas.S(1d));
            var iconSize = canvas.S(SceneTokens.WarningIcon);
            var barHeight = Math.Max(3, canvas.S(SceneTokens.WarningBarHeight));
            var countdown = new TextStyle(SceneTokens.WarningCountdownSize, SceneTokens.Bold, SceneTokens.Amber, TextShadow.Drop);
            var name = new TextStyle(SceneTokens.WarningNameSize, SceneTokens.SemiBold, SceneTokens.Text, TextShadow.Drop);
            var first = canvas.Shapes.Count;
            _clocks.Clear();
            var y = rect.Y;
            for (var index = 0; index < _items.Count; index++)
            {
                if (y + rowHeight > rect.Bottom) break;
                var state = _items[index];
                var key = SceneCanvas.Key(DisplayId.UpgradeWarnings, (ulong)state.Code, 0);
                canvas.Box(key, place, rect.X, y, rect.Width, rowHeight, SceneTokens.ChipBackground, SceneTokens.ChipBorder, stroke, radius);
                var iconX = rect.X + padding;
                var iconY = y + (rowHeight - iconSize) / 2;
                canvas.Icon(key + 12u, place, SceneLookup.IconFrame(state, input), iconX, iconY, iconSize, iconSize, SceneTokens.HudIcon, SceneTokens.IconSilhouette);

                var copyX = iconX + iconSize + padding;
                var copyWidth = Math.Max(1, rect.Right - padding - copyX);
                var barY = y + rowHeight - padding - barHeight;
                canvas.Box(key + 30u, place, copyX, barY, copyWidth, barHeight, SceneTokens.ProgressTrack);
                var filled = (int)Math.Round(copyWidth * Math.Max(0d, Math.Min(100d, state.ProgressPercent)) / 100d);
                if (filled > 0) canvas.Box(key + 32u, place, copyX, barY, filled, barHeight, SceneTokens.Amber);

                var lineY = y + padding - canvas.S(1d);
                canvas.Shapes.BeginText();
                canvas.Shapes.WriteClock(UpgradeText.RemainingSeconds(state));
                canvas.Text(key + 20u, place, copyX, lineY, countdown.At(BwrTextAlign.Left, BwrTextVAlign.Top, copyWidth), 1);
                _clocks.Add(canvas.Shapes.Count - 1);
                lineY += canvas.S(SceneTokens.WarningCountdownLine);
                canvas.Shapes.BeginText();
                canvas.Shapes.Write(_lookup.UpgradeName(state));
                canvas.Text(key + 40u, place, copyX, lineY, Fit(canvas, name, copyWidth).At(BwrTextAlign.Left, BwrTextVAlign.Top, copyWidth), 1);
                y += rowHeight + gap;
            }

            canvas.Fade(first);
            foreach (var clock in _clocks) canvas.Shapes[clock].Duration = 0;
        }

        private static TextStyle Fit(SceneCanvas canvas, TextStyle style, int width)
        {
            var natural = canvas.TextWidth(style);
            if (natural <= width) return style;
            for (var size = Math.Floor(style.Size * width / natural * 2d) / 2d; size > SceneTokens.WarningNameMinSize; size -= 0.5d)
            {
                var smaller = style.WithSize(size);
                if (canvas.TextWidth(smaller) <= width) return smaller;
            }

            return style.WithSize(SceneTokens.WarningNameMinSize);
        }
    }
}
