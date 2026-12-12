using System;
using Malco.Configuration.Models;
using Malco.Settings.Contracts;

namespace Malco.Settings.Controller
{
    internal sealed class SettingsController
    {
        private readonly object _sync = new object();
        private readonly HudLayoutConfig _layout;

        public SettingsController(HudLayoutConfig initialLayout)
        {
            _layout = initialLayout;
        }

        public bool ApplyEdit(SettingsEdit edit)
        {
            if (!edit.HasTarget) return false;

            lock (_sync)
            {
                return ApplyEditLocked(edit);
            }
        }

        public HudLayoutSnapshot Capture()
        {
            lock (_sync)
            {
                return HudLayoutSnapshot.FromLayout(_layout);
            }
        }

        private bool ApplyEditLocked(SettingsEdit edit)
        {
            switch (edit.Kind)
            {
                case SettingsEditKind.SetWidgetEnabled:
                    return SetWidgetEnabled(edit.Key, edit.BooleanValue);
                case SettingsEditKind.SetWidgetBounds:
                    return SetWidgetBounds(edit.Key, edit.Bounds);
                case SettingsEditKind.SetItemsShown:
                    return SetEach(edit.Keys, edit.BooleanValue, SetItemShown);
                case SettingsEditKind.SetAvailableAlerts:
                    return SetEach(edit.Keys, edit.BooleanValue, SetAvailableAlert);
                case SettingsEditKind.SetCompletionAlerts:
                    return SetEach(edit.Keys, edit.BooleanValue, SetCompletionAlert);
                case SettingsEditKind.SetLanguage:
                    return Replace(_layout.Language, MalcoPreferenceValues.NormalizeLanguage(edit.StringValue), value => _layout.Language = value);
                case SettingsEditKind.SetAbilityDisplayPlace:
                    return Replace(_layout.AbilityDisplayPlace, MalcoPreferenceValues.NormalizeAbilityPlace(edit.StringValue), value => _layout.AbilityDisplayPlace = value);
                case SettingsEditKind.SetTargetHighlightPlace:
                    return Replace(_layout.TargetHighlightPlace, MalcoPreferenceValues.NormalizeAbilityPlace(edit.StringValue), value => _layout.TargetHighlightPlace = value);
                case SettingsEditKind.SetWorkerCountStyle:
                    return Replace(_layout.WorkerCountStyle, MalcoPreferenceValues.NormalizeWorkerCountStyle(edit.StringValue), value => _layout.WorkerCountStyle = value);
                case SettingsEditKind.SetSpellTimerShown:
                    return _layout.SetSpellTimerShown(edit.Key, edit.BooleanValue);
                case SettingsEditKind.SetBurrowedUnitShown:
                    return _layout.SetBurrowedUnitShown(edit.IntegerValue, edit.BooleanValue);
                case SettingsEditKind.SetCompletionCountdownSeconds:
                    return Replace(
                        _layout.CompletionCountdownSeconds,
                        MalcoPreferenceValues.NormalizeCompletionCountdownSeconds(edit.IntegerValue),
                        value => _layout.CompletionCountdownSeconds = value);
                case SettingsEditKind.SetIconSize:
                    return _layout.SetIconSize(edit.Key, edit.StringValue);
                case SettingsEditKind.SetAbilityDisplayMode:
                    return _layout.SetAbilityDisplayMode(edit.Key, edit.StringValue);
                case SettingsEditKind.SetTransportCargoVisible:
                    return Replace(_layout.ShowTransportCargo, edit.BooleanValue, value => _layout.ShowTransportCargo = value);
                case SettingsEditKind.SetLarvaCountdownVisible:
                    return Replace(_layout.ShowLarvaCountdown, edit.BooleanValue, value => _layout.ShowLarvaCountdown = value);
                case SettingsEditKind.SetMorphTargetIconsVisible:
                    return Replace(_layout.ShowMorphTargetIcons, edit.BooleanValue, value => _layout.ShowMorphTargetIcons = value);
                case SettingsEditKind.SetSpellTimersVisible:
                    return Replace(_layout.ShowSpellTimers, edit.BooleanValue, value => _layout.ShowSpellTimers = value);
                case SettingsEditKind.SetBurrowedUnitsVisible:
                    return Replace(_layout.ShowBurrowedUnits, edit.BooleanValue, value => _layout.ShowBurrowedUnits = value);
                case SettingsEditKind.SetUnexploredTerrainVisible:
                    return Replace(_layout.ShowUnexploredTerrain, edit.BooleanValue, value => _layout.ShowUnexploredTerrain = value);
                case SettingsEditKind.SetStarCraftStart:
                    return Replace(_layout.StartStarCraft, edit.BooleanValue, value => _layout.StartStarCraft = value);
                case SettingsEditKind.SetAbilityReadinessVisible:
                    return Replace(_layout.ShowAbilityReadiness, edit.BooleanValue, value => _layout.ShowAbilityReadiness = value);
                case SettingsEditKind.ResetToDefaults:
                    _layout.ReplaceKeepingLanguage(HudLayoutConfig.CreateDefault());
                    return true;
                default:
                    return false;
            }
        }

        private static bool Replace<T>(T current, T next, Action<T> assign)
        {
            if (System.Collections.Generic.EqualityComparer<T>.Default.Equals(current, next)) return false;
            assign(next);
            return true;
        }

        private static bool SetEach(string[] keys, bool value, Func<string, bool, bool> set)
        {
            var changed = false;
            foreach (var key in keys) changed |= set(key, value);
            return changed;
        }

        private bool SetItemShown(string key, bool shown)
        {
            if (_layout.IsItemShown(key) == shown) return false;
            _layout.SetItemShown(key, shown);
            return true;
        }

        private bool SetAvailableAlert(string key, bool enabled)
        {
            if (_layout.IsAvailableUpgradeAlertEnabled(key) == enabled) return false;
            _layout.SetAvailableUpgradeAlert(key, enabled);
            return true;
        }

        private bool SetCompletionAlert(string key, bool enabled)
        {
            if (_layout.IsCompletionWarningEnabled(key) == enabled) return false;
            _layout.SetCompletionWarning(key, enabled);
            return true;
        }

        private bool SetWidgetEnabled(string key, bool enabled)
        {
            var definition = HudWidgetRegistry.Find(key);
            if (definition == null) return false;

            if (!_layout.Widgets.TryGetValue(definition.Key, out var widget))
            {
                if (definition.EnabledByDefault == enabled) return false;
                widget = CreateWidget(definition);
            }

            return Replace(widget.Enabled, enabled, value => widget.Enabled = value);
        }

        private WidgetLayout CreateWidget(HudWidgetDefinition definition) =>
            _layout.GetOrCreate(
                definition.Key,
                definition.X,
                definition.Y,
                definition.Width,
                definition.Height,
                definition.EnabledByDefault);

        private bool SetWidgetBounds(string key, WidgetBoundsValue bounds)
        {
            var definition = HudWidgetRegistry.Find(key);
            if (definition == null) return false;

            var minimumWidth = HudWidgetLayoutPolicy.MinimumWidth(definition.Key);
            var minimumHeight = HudWidgetLayoutPolicy.MinimumHeight(definition.Key);
            var hasStoredLayout = _layout.Widgets.TryGetValue(definition.Key, out var widget);
            if (!hasStoredLayout)
            {
                widget = new WidgetLayout
                {
                    Enabled = definition.EnabledByDefault,
                    X = definition.X,
                    Y = definition.Y,
                    Width = definition.Width,
                    Height = definition.Height
                };
                widget.Normalize(definition.X, definition.Y, definition.Width, definition.Height, minimumWidth, minimumHeight);
            }

            var fallbackX = IsValidCoordinate(widget.X) ? widget.X : Math.Max(0d, definition.X);
            var fallbackY = IsValidCoordinate(widget.Y) ? widget.Y : Math.Max(0d, definition.Y);
            var fallbackWidth = IsValidDimension(widget.Width, minimumWidth) ? widget.Width : Math.Max(minimumWidth, definition.Width);
            var fallbackHeight = IsValidDimension(widget.Height, minimumHeight) ? widget.Height : Math.Max(minimumHeight, definition.Height);
            var x = IsValidCoordinate(bounds.X) ? bounds.X : fallbackX;
            var y = IsValidCoordinate(bounds.Y) ? bounds.Y : fallbackY;
            var width = IsValidDimension(bounds.Width, minimumWidth) ? bounds.Width : fallbackWidth;
            var height = IsValidDimension(bounds.Height, minimumHeight) ? bounds.Height : fallbackHeight;
            var xRatio = SanitizeRatio(bounds.XRatio, StoredRatio(widget, widget.XRatio, x / WidgetLayout.CanvasWidth));
            var yRatio = SanitizeRatio(bounds.YRatio, StoredRatio(widget, widget.YRatio, y / WidgetLayout.CanvasHeight));
            var widthRatio = SanitizeRatio(bounds.WidthRatio, StoredRatio(widget, widget.WidthRatio, width / WidgetLayout.CanvasWidth));
            var heightRatio = SanitizeRatio(bounds.HeightRatio, StoredRatio(widget, widget.HeightRatio, height / WidgetLayout.CanvasHeight));

            if (widget.X == x &&
                widget.Y == y &&
                widget.Width == width &&
                widget.Height == height &&
                widget.HasRelativeBounds == bounds.HasRelativeBounds &&
                widget.XRatio == xRatio &&
                widget.YRatio == yRatio &&
                widget.WidthRatio == widthRatio &&
                widget.HeightRatio == heightRatio)
            {
                return false;
            }

            if (!hasStoredLayout) widget = CreateWidget(definition);

            widget.X = x;
            widget.Y = y;
            widget.Width = width;
            widget.Height = height;
            widget.HasRelativeBounds = bounds.HasRelativeBounds;
            widget.XRatio = xRatio;
            widget.YRatio = yRatio;
            widget.WidthRatio = widthRatio;
            widget.HeightRatio = heightRatio;
            return true;
        }

        private static double StoredRatio(WidgetLayout widget, double stored, double fallback) =>
            widget.HasRelativeBounds && IsFinite(stored) ? stored : fallback;

        private static bool IsValidCoordinate(double value) => IsFinite(value) && value >= 0d;

        private static bool IsValidDimension(double value, double minimum) => IsFinite(value) && value >= minimum;

        private static double SanitizeRatio(double value, double fallback)
        {
            var ratio = IsFinite(value) ? value : fallback;
            if (!IsFinite(ratio) || ratio <= 0d) return 0d;
            return ratio >= 1d ? 1d : ratio;
        }

        private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
