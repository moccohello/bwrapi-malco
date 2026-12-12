using System.Collections.Generic;

namespace Malco
{
    internal sealed class HudWidgetDefinition
    {
        public HudWidgetDefinition(string key, double x, double y, double width, double height, bool enabledByDefault = true)
        {
            Key = key;
            X = x;
            Y = y;
            Width = width;
            Height = height;
            EnabledByDefault = enabledByDefault;
        }

        public string Key { get; }

        public double X { get; }

        public double Y { get; }

        public double Width { get; }

        public double Height { get; }

        public bool EnabledByDefault { get; }
    }

    internal static class HudWidgetRegistry
    {
        public const string Workers = "workers";
        public const string Units = "units";
        public const string Buildings = "buildings";
        public const string Upgrades = "upgrades";
        public const string AvailableUpgrades = "available-upgrades";
        public const string UpgradeCompletionWarnings = "upgrade-completion-warnings";
        public const string BuildingRallyLines = "building-rally-lines";
        public const string UnitCommandLines = "unit-command-lines";
        public const string MineralWorkers = "mineral-workers";
        public const string GasWorkers = "gas-workers";
        public const string TargetHighlight = "target-highlight";
        public const string ResourceWorkers = "resource-workers";

        public static readonly HudWidgetDefinition WorkersWidget =
            new HudWidgetDefinition(Workers, 1130d, 31.305d, 142d, 32d);

        public static readonly HudWidgetDefinition UnitsWidget =
            new HudWidgetDefinition(Units, 4d, 4d, 198.50733476318817d, 98d, false);

        public static readonly HudWidgetDefinition BuildingsWidget =
            new HudWidgetDefinition(Buildings, 296d, 4d, 197.68646706487567d, 66d, false);

        public static readonly HudWidgetDefinition UpgradesWidget =
            new HudWidgetDefinition(Upgrades, 568d, 4d, 166.5d, 169d, false);

        public static readonly HudWidgetDefinition AvailableUpgradesWidget =
            new HudWidgetDefinition(AvailableUpgrades, 1107.5378501135503d, 425.6162932717764d, 164.46214988644965d, 66d);

        public static readonly HudWidgetDefinition UpgradeCompletionWarningsWidget =
            new HudWidgetDefinition(UpgradeCompletionWarnings, 1104.4447388342163d, 86.62266113943417d, 171.5552611657835d, 138d);

        private static readonly HudWidgetDefinition[] Definitions =
        {
            WorkersWidget,
            UnitsWidget,
            BuildingsWidget,
            UpgradesWidget,
            AvailableUpgradesWidget,
            UpgradeCompletionWarningsWidget,
            new HudWidgetDefinition(BuildingRallyLines, 0d, 0d, 1d, 1d),
            new HudWidgetDefinition(UnitCommandLines, 0d, 0d, 1d, 1d, false),
            new HudWidgetDefinition(MineralWorkers, 0d, 0d, 1d, 1d),
            new HudWidgetDefinition(GasWorkers, 0d, 0d, 1d, 1d),
            new HudWidgetDefinition(TargetHighlight, 0d, 0d, 1d, 1d, false),
        };

        public static IEnumerable<HudWidgetDefinition> EditorFeatures() => Definitions;

        public static HudWidgetDefinition Find(string key)
        {
            foreach (var definition in Definitions)
            {
                if (string.Equals(definition.Key, key, System.StringComparison.OrdinalIgnoreCase)) return definition;
            }

            return null;
        }

    }

    internal static class HudWidgetLayoutPolicy
    {
        private const double MinimumWidgetWidth = 64d;
        private const double MinimumWidgetHeight = 48d;

        public static double MinimumWidth(string key)
        {
            if (string.Equals(key, HudWidgetRegistry.UpgradeCompletionWarnings, System.StringComparison.OrdinalIgnoreCase))
            {
                return 144d;
            }

            return MinimumWidgetWidth;
        }

        public static double MinimumHeight(string key)
        {
            if (string.Equals(key, HudWidgetRegistry.Workers, System.StringComparison.OrdinalIgnoreCase))
            {
                return 28d;
            }

            if (string.Equals(key, HudWidgetRegistry.UpgradeCompletionWarnings, System.StringComparison.OrdinalIgnoreCase))
            {
                return 48d;
            }

            return MinimumWidgetHeight;
        }
    }
}
