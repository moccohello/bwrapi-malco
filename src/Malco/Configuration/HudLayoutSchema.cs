using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Malco.Configuration.Models;

namespace Malco.Configuration
{
    internal sealed partial class HudLayoutFileStore
    {
        private static bool TryRead(string path, out HudLayoutConfig layout)
        {
            layout = null;
            try
            {
                string json;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream))
                {
                    json = reader.ReadToEnd();
                }

                bool wholeProgress;
                using (var document = JsonDocument.Parse(json))
                {
                    if (!HasCurrentSchema(document.RootElement)) return false;

                    wholeProgress = document.RootElement.TryGetProperty("CompletionDisplayMode", out var mode) &&
                                    mode.ValueKind == JsonValueKind.String &&
                                    string.Equals(mode.GetString(), "progress", StringComparison.OrdinalIgnoreCase);
                }

                layout = JsonSerializer.Deserialize(json, HudLayoutJson.Default.HudLayoutConfig);
                if (layout == null) return false;

                if (layout.Widgets == null || layout.Widgets.Count == 0)
                {
                    var language = layout.Language;
                    layout = HudLayoutConfig.CreateDefault();
                    layout.Language = MalcoPreferenceValues.NormalizeLanguage(language);
                    return true;
                }

                if (wholeProgress) layout.CompletionCountdownSeconds = MalcoPreferenceValues.CompletionWholeProgressSeconds;
                NormalizeCurrentSchema(layout);
                return true;
            }
            catch (Exception ex) when (ex is JsonException || ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
        }

        private static bool HasCurrentSchema(JsonElement root)
        {
            if (root.ValueKind != JsonValueKind.Object) return false;
            foreach (var property in root.EnumerateObject())
            {
                if (string.Equals(property.Name, "SchemaVersion", StringComparison.OrdinalIgnoreCase))
                {
                    return property.Value.ValueKind == JsonValueKind.Number &&
                           property.Value.TryGetInt32(out var version) &&
                           version == CurrentSchemaVersion;
                }
            }

            return true;
        }

        private static void NormalizeCurrentSchema(
            HudLayoutConfig layout)
        {
            layout.Language = MalcoPreferenceValues.NormalizeLanguage(layout.Language);
            layout.CompletionCountdownSeconds =
                MalcoPreferenceValues.NormalizeCompletionCountdownSeconds(layout.CompletionCountdownSeconds);
            layout.WorkerCountStyle = MalcoPreferenceValues.NormalizeWorkerCountStyle(layout.WorkerCountStyle);
            layout.HiddenSpellTimers ??= new List<string>();
            layout.HiddenBurrowedUnitIds ??= new List<int>();
            RemoveNullValues(layout.Widgets);
            layout.ItemSettings ??= new Dictionary<string, HudItemSetting>();
            RemoveNullValues(layout.ItemSettings);
            layout.UnitIconSize = MalcoPreferenceValues.NormalizeIconSize(
                layout.UnitIconSize,
                MalcoPreferenceValues.IconLarge);
            layout.BuildingIconSize = MalcoPreferenceValues.NormalizeIconSize(
                layout.BuildingIconSize,
                MalcoPreferenceValues.IconLarge);
            layout.CompletedUpgradeIconSize = MalcoPreferenceValues.NormalizeIconSize(
                layout.CompletedUpgradeIconSize,
                MalcoPreferenceValues.IconMedium);
            layout.AvailableUpgradeIconSize = MalcoPreferenceValues.NormalizeIconSize(
                layout.AvailableUpgradeIconSize,
                MalcoPreferenceValues.IconSmall);
            layout.ResourceWorkerIconSize = MalcoPreferenceValues.NormalizeIconSize(
                layout.ResourceWorkerIconSize,
                MalcoPreferenceValues.IconMedium);
            layout.MorphIconSize = MalcoPreferenceValues.NormalizeIconSize(layout.MorphIconSize, MalcoPreferenceValues.IconMedium);
            layout.BurrowedIconSize = MalcoPreferenceValues.NormalizeIconSize(layout.BurrowedIconSize, MalcoPreferenceValues.IconMedium);
            layout.CargoIconSize = MalcoPreferenceValues.NormalizeIconSize(layout.CargoIconSize, MalcoPreferenceValues.IconMedium);
            layout.SpellTimerIconSize = MalcoPreferenceValues.NormalizeIconSize(layout.SpellTimerIconSize, MalcoPreferenceValues.IconMedium);
            if (!layout.Widgets.Comparer.Equals(StringComparer.OrdinalIgnoreCase))
            {
                layout.Widgets = new Dictionary<string, WidgetLayout>(layout.Widgets, StringComparer.OrdinalIgnoreCase);
            }

            layout.AbilityDisplayPlace = MalcoPreferenceValues.NormalizeAbilityPlace(layout.AbilityDisplayPlace);
            layout.TargetHighlightPlace = MalcoPreferenceValues.NormalizeAbilityPlace(layout.TargetHighlightPlace);
            foreach (var definition in HudWidgetRegistry.EditorFeatures())
            {
                if (!layout.Widgets.ContainsKey(definition.Key))
                {
                    layout.GetOrCreate(
                        definition.Key,
                        definition.X,
                        definition.Y,
                        definition.Width,
                        definition.Height,
                        definition.EnabledByDefault);
                }
            }

            if (!layout.ItemSettings.Comparer.Equals(StringComparer.OrdinalIgnoreCase))
            {
                layout.ItemSettings = new Dictionary<string, HudItemSetting>(layout.ItemSettings, StringComparer.OrdinalIgnoreCase);
            }
            var normalizedAbilityModes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in layout.AbilityDisplayModes ?? new Dictionary<string, string>())
            {
                int unitId;
                if (string.IsNullOrWhiteSpace(entry.Key) ||
                    !entry.Key.StartsWith("unit:", StringComparison.OrdinalIgnoreCase) ||
                    !int.TryParse(entry.Key.Substring(5), NumberStyles.Integer, CultureInfo.InvariantCulture, out unitId) ||
                    Malco.Models.AbilityCatalog.Find(unitId) == null)
                {
                    continue;
                }

                var key = "unit:" + unitId.ToString(CultureInfo.InvariantCulture);
                var mode = MalcoPreferenceValues.NormalizeAbilityDisplayModeForUnit(unitId, entry.Value);
                normalizedAbilityModes[key] = mode;
            }
            layout.AbilityDisplayModes = normalizedAbilityModes;

            EnforceMinimum(layout, HudWidgetRegistry.Upgrades);
            EnforceMinimum(layout, HudWidgetRegistry.AvailableUpgrades);
            EnforceMinimum(layout, HudWidgetRegistry.UpgradeCompletionWarnings);
        }

        private static void RemoveNullValues<T>(Dictionary<string, T> values) where T : class
        {
            foreach (var key in new List<string>(values.Keys))
            {
                if (values[key] == null) values.Remove(key);
            }
        }

        private static void EnforceMinimum(HudLayoutConfig layout, string key)
        {
            if (!layout.Widgets.TryGetValue(key, out var widget))
            {
                return;
            }

            var width = Math.Max(widget.Width, HudWidgetLayoutPolicy.MinimumWidth(key));
            var height = Math.Max(widget.Height, HudWidgetLayoutPolicy.MinimumHeight(key));
            widget.Width = width;
            widget.Height = height;
        }
    }
}
