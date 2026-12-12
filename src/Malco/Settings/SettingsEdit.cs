using System;
using Malco.Configuration.Models;

namespace Malco.Settings.Contracts
{
    internal enum SettingsEditKind
    {
        SetWidgetEnabled,
        SetWidgetBounds,
        SetItemsShown,
        SetAvailableAlerts,
        SetCompletionAlerts,
        SetLanguage,
        SetCompletionCountdownSeconds,
        SetIconSize,
        SetWorkerCountStyle,
        SetAbilityDisplayMode,
        SetTransportCargoVisible,
        SetLarvaCountdownVisible,
        SetMorphTargetIconsVisible,
        SetSpellTimersVisible,
        SetBurrowedUnitsVisible,
        SetUnexploredTerrainVisible,
        SetStarCraftStart,
        SetAbilityDisplayPlace,
        SetTargetHighlightPlace,
        SetSpellTimerShown,
        SetBurrowedUnitShown,
        ResetToDefaults,
        SetAbilityReadinessVisible
    }

    internal readonly struct WidgetBoundsValue
    {
        public WidgetBoundsValue(
            double x,
            double y,
            double width,
            double height,
            bool hasRelativeBounds,
            double xRatio,
            double yRatio,
            double widthRatio,
            double heightRatio)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
            HasRelativeBounds = hasRelativeBounds;
            XRatio = xRatio;
            YRatio = yRatio;
            WidthRatio = widthRatio;
            HeightRatio = heightRatio;
        }

        public double X { get; }

        public double Y { get; }

        public double Width { get; }

        public double Height { get; }

        public bool HasRelativeBounds { get; }

        public double XRatio { get; }

        public double YRatio { get; }

        public double WidthRatio { get; }

        public double HeightRatio { get; }
    }

    internal sealed class SettingsEdit
    {
        private SettingsEdit(
            SettingsEditKind kind,
            string key,
            bool booleanValue,
            string stringValue,
            int integerValue,
            WidgetBoundsValue bounds,
            string[] keys = null)
        {
            Kind = kind;
            Key = key ?? string.Empty;
            BooleanValue = booleanValue;
            StringValue = stringValue ?? string.Empty;
            IntegerValue = integerValue;
            Bounds = bounds;
            Keys = keys ?? Array.Empty<string>();
        }

        public SettingsEditKind Kind { get; }

        public string Key { get; }

        public bool BooleanValue { get; }

        public string StringValue { get; }

        public int IntegerValue { get; }

        public WidgetBoundsValue Bounds { get; }

        public string[] Keys { get; }

        public bool HasTarget
        {
            get
            {
                switch (Kind)
                {
                    case SettingsEditKind.SetItemsShown:
                    case SettingsEditKind.SetAvailableAlerts:
                    case SettingsEditKind.SetCompletionAlerts:
                        return Keys.Length != 0 && Array.TrueForAll(Keys, key => !string.IsNullOrWhiteSpace(key));
                    case SettingsEditKind.SetWidgetEnabled:
                    case SettingsEditKind.SetWidgetBounds:
                    case SettingsEditKind.SetSpellTimerShown:
                    case SettingsEditKind.SetAbilityDisplayMode:
                    case SettingsEditKind.SetIconSize:
                        return !string.IsNullOrWhiteSpace(Key);
                    default:
                        return true;
                }
            }
        }

        public static SettingsEdit SetWidgetEnabled(string key, bool enabled) =>
            new SettingsEdit(SettingsEditKind.SetWidgetEnabled, key, enabled, string.Empty, 0, default);

        public static SettingsEdit SetWidgetBounds(string key, WidgetBoundsValue bounds) =>
            new SettingsEdit(SettingsEditKind.SetWidgetBounds, key, false, string.Empty, 0, bounds);

        public static SettingsEdit SetItemsShown(string[] keys, bool shown) =>
            new SettingsEdit(SettingsEditKind.SetItemsShown, string.Empty, shown, string.Empty, 0, default, keys);

        public static SettingsEdit SetAvailableAlerts(string[] keys, bool enabled) =>
            new SettingsEdit(SettingsEditKind.SetAvailableAlerts, string.Empty, enabled, string.Empty, 0, default, keys);

        public static SettingsEdit SetCompletionAlerts(string[] keys, bool enabled) =>
            new SettingsEdit(SettingsEditKind.SetCompletionAlerts, string.Empty, enabled, string.Empty, 0, default, keys);

        public static SettingsEdit SetLanguage(string language) =>
            new SettingsEdit(SettingsEditKind.SetLanguage, string.Empty, false, language, 0, default);

        public static SettingsEdit SetAbilityDisplayPlace(string place) =>
            new SettingsEdit(SettingsEditKind.SetAbilityDisplayPlace, string.Empty, false, place, 0, default);

        public static SettingsEdit SetTargetHighlightPlace(string place) =>
            new SettingsEdit(SettingsEditKind.SetTargetHighlightPlace, string.Empty, false, place, 0, default);

        public static SettingsEdit SetSpellTimerShown(string kind, bool shown) =>
            new SettingsEdit(SettingsEditKind.SetSpellTimerShown, kind, shown, string.Empty, 0, default);

        public static SettingsEdit SetBurrowedUnitShown(int unitId, bool shown) =>
            new SettingsEdit(SettingsEditKind.SetBurrowedUnitShown, string.Empty, shown, string.Empty, unitId, default);

        public static SettingsEdit SetCompletionCountdownSeconds(int seconds) =>
            new SettingsEdit(SettingsEditKind.SetCompletionCountdownSeconds, string.Empty, false, string.Empty, seconds, default);

        public static SettingsEdit SetAbilityDisplayMode(string key, string mode) =>
            new SettingsEdit(SettingsEditKind.SetAbilityDisplayMode, key, false, mode, 0, default);

        public static SettingsEdit SetIconSize(string key, string size) =>
            new SettingsEdit(SettingsEditKind.SetIconSize, key, false, size, 0, default);

        public static SettingsEdit SetWorkerCountStyle(string style) =>
            new SettingsEdit(SettingsEditKind.SetWorkerCountStyle, string.Empty, false, style, 0, default);

        public static SettingsEdit SetTransportCargoVisible(bool visible) =>
            new SettingsEdit(SettingsEditKind.SetTransportCargoVisible, string.Empty, visible, string.Empty, 0, default);

        public static SettingsEdit SetLarvaCountdownVisible(bool visible) =>
            new SettingsEdit(SettingsEditKind.SetLarvaCountdownVisible, string.Empty, visible, string.Empty, 0, default);

        public static SettingsEdit SetMorphTargetIconsVisible(bool visible) =>
            new SettingsEdit(SettingsEditKind.SetMorphTargetIconsVisible, string.Empty, visible, string.Empty, 0, default);

        public static SettingsEdit SetSpellTimersVisible(bool visible) =>
            new SettingsEdit(SettingsEditKind.SetSpellTimersVisible, string.Empty, visible, string.Empty, 0, default);

        public static SettingsEdit SetBurrowedUnitsVisible(bool visible) =>
            new SettingsEdit(SettingsEditKind.SetBurrowedUnitsVisible, string.Empty, visible, string.Empty, 0, default);

        public static SettingsEdit SetUnexploredTerrainVisible(bool visible) =>
            new SettingsEdit(SettingsEditKind.SetUnexploredTerrainVisible, string.Empty, visible, string.Empty, 0, default);

        public static SettingsEdit SetStarCraftStart(bool start) =>
            new SettingsEdit(SettingsEditKind.SetStarCraftStart, string.Empty, start, string.Empty, 0, default);

        public static SettingsEdit SetAbilityReadinessVisible(bool visible) =>
            new SettingsEdit(SettingsEditKind.SetAbilityReadinessVisible, string.Empty, visible, string.Empty, 0, default);

        public static SettingsEdit ResetToDefaults() =>
            new SettingsEdit(SettingsEditKind.ResetToDefaults, string.Empty, false, string.Empty, 0, default);
    }
}
