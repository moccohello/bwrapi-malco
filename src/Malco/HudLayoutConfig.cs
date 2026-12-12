using System;
using System.Collections.Generic;
using System.Globalization;
using Malco.Configuration.Models;
using Malco.Models;

namespace Malco
{
    internal sealed class HudLayoutConfig
    {
        public HudLayoutConfig()
        {
            SchemaVersion = Configuration.HudLayoutFileStore.CurrentSchemaVersion;
            Language = MalcoPreferenceValues.NormalizeLanguage(null);
            CompletionCountdownSeconds = MalcoPreferenceValues.DefaultCompletionCountdownSeconds;
            UnitIconSize = MalcoPreferenceValues.IconMedium;
            BuildingIconSize = MalcoPreferenceValues.IconMedium;
            CompletedUpgradeIconSize = MalcoPreferenceValues.IconMedium;
            AvailableUpgradeIconSize = MalcoPreferenceValues.IconMedium;
            ResourceWorkerIconSize = MalcoPreferenceValues.IconMedium;
            MorphIconSize = MalcoPreferenceValues.IconMedium;
            BurrowedIconSize = MalcoPreferenceValues.IconMedium;
            CargoIconSize = MalcoPreferenceValues.IconMedium;
            SpellTimerIconSize = MalcoPreferenceValues.IconMedium;
            WorkerCountStyle = MalcoPreferenceValues.WorkerCountClassicGreen;
            Widgets = new Dictionary<string, WidgetLayout>(StringComparer.OrdinalIgnoreCase);
            ItemSettings = new Dictionary<string, HudItemSetting>(StringComparer.OrdinalIgnoreCase);
            AbilityDisplayModes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            AbilityDisplayPlace = MalcoPreferenceValues.AbilityPlaceUnit;
            TargetHighlightPlace = MalcoPreferenceValues.AbilityPlaceUnit;
            HiddenSpellTimers = new List<string>();
            HiddenBurrowedUnitIds = new List<int>();
            ShowTransportCargo = true;
            ShowLarvaCountdown = true;
            ShowMorphTargetIcons = true;
            ShowSpellTimers = true;
            ShowBurrowedUnits = true;
            ShowAbilityReadiness = true;
            StartStarCraft = true;
        }

        public static HudLayoutConfig CreateDefault()
        {
            var result = new HudLayoutConfig();
            foreach (var definition in HudWidgetRegistry.EditorFeatures())
            {
                var widget = new WidgetLayout
                {
                    Enabled = definition.EnabledByDefault,
                    X = definition.X,
                    Y = definition.Y,
                    Width = definition.Width,
                    Height = definition.Height
                };
                widget.UpdateRelativeBounds(WidgetLayout.CanvasWidth, WidgetLayout.CanvasHeight);
                result.Widgets[definition.Key] = widget;
            }
            foreach (var key in DefaultHiddenItemKeys)
            {
                result.SetItemShown(key, false);
            }
            foreach (var key in DefaultDisabledAvailableAlertKeys)
            {
                result.SetAvailableUpgradeAlert(key, false);
            }
            foreach (var key in DefaultDisabledCompletionAlertKeys)
            {
                result.SetCompletionWarning(key, false);
            }
            foreach (var unit in new[] { 9, 67, 71, 46, 45, 107, 12, 1, 60, 63 })
            {
                result.SetAbilityDisplayMode("unit:" + unit, MalcoPreferenceValues.AbilityEnergy);
            }
            result.AbilityDisplayPlace = MalcoPreferenceValues.AbilityPlaceBoth;
            result.ShowTransportCargo = false;
            result.ShowMorphTargetIcons = false;
            result.ShowBurrowedUnits = false;
            result.ShowUnexploredTerrain = true;
            return result;
        }

        private static readonly string[] DefaultHiddenItemKeys =
        {
            "unit:64",
            "building:106", "building:107", "building:108", "building:109", "building:110",
            "building:125", "building:112", "building:122", "building:120", "building:123",
            "building:114", "building:115", "building:116", "building:117", "building:118",
            "building:142", "building:139", "building:135", "building:141", "building:137",
            "building:138", "building:136", "building:140", "building:144", "building:134",
            "building:154", "building:156", "building:157", "building:166", "building:164",
            "building:163", "building:165", "building:155", "building:171", "building:159",
            "building:169", "building:170", "building:172"
        };

        private static readonly string[] DefaultDisabledAvailableAlertKeys =
        {
            "upgrade:24", "upgrade:14", "upgrade:6", "tech:20", "upgrade:40", "tech:27",
            "upgrade:49", "tech:31", "upgrade:35", "upgrade:36", "upgrade:38", "upgrade:37",
            "upgrade:39", "upgrade:41", "upgrade:42", "tech:25", "upgrade:47", "upgrade:44",
            "upgrade:25", "upgrade:26", "tech:11", "upgrade:30", "upgrade:29", "tech:32",
            "upgrade:4", "upgrade:12", "tech:13", "tech:17", "upgrade:31", "upgrade:32",
            "tech:24", "tech:30", "upgrade:51", "tech:5", "tech:3", "upgrade:17",
            "upgrade:9", "upgrade:2", "upgrade:54", "tech:9", "upgrade:22", "tech:2",
            "upgrade:19", "tech:1", "upgrade:20", "upgrade:21", "tech:10", "tech:8"
        };

        private static readonly string[] DefaultDisabledCompletionAlertKeys =
        {
            "upgrade:24", "upgrade:14", "upgrade:6", "tech:20", "upgrade:40", "tech:27",
            "upgrade:49", "tech:31", "upgrade:35", "upgrade:36", "upgrade:38", "upgrade:37",
            "upgrade:39", "upgrade:41", "upgrade:42", "tech:25", "upgrade:47", "upgrade:44",
            "upgrade:25", "upgrade:26", "tech:11", "upgrade:30", "upgrade:29", "upgrade:4",
            "upgrade:12", "tech:13", "tech:17", "upgrade:31", "upgrade:32", "tech:24",
            "tech:30", "upgrade:51", "tech:5", "upgrade:17", "upgrade:9", "upgrade:2",
            "upgrade:54", "tech:9", "upgrade:22", "tech:2", "upgrade:19", "tech:1",
            "upgrade:20", "upgrade:21", "tech:10", "tech:8", "upgrade:16", "upgrade:27",
            "upgrade:28", "tech:15"
        };

        public int SchemaVersion { get; set; }

        public string Language { get; set; }

        public int CompletionCountdownSeconds { get; set; }

        public string UnitIconSize { get; set; }

        public string BuildingIconSize { get; set; }

        public string CompletedUpgradeIconSize { get; set; }

        public string AvailableUpgradeIconSize { get; set; }

        public string ResourceWorkerIconSize { get; set; }

        public string MorphIconSize { get; set; }

        public string BurrowedIconSize { get; set; }

        public string CargoIconSize { get; set; }

        public string SpellTimerIconSize { get; set; }

        public string WorkerCountStyle { get; set; }

        public Dictionary<string, WidgetLayout> Widgets { get; set; }

        public Dictionary<string, HudItemSetting> ItemSettings { get; set; }

        public Dictionary<string, string> AbilityDisplayModes { get; set; }

        public string AbilityDisplayPlace { get; set; }

        public string TargetHighlightPlace { get; set; }

        public List<string> HiddenSpellTimers { get; set; }

        public List<int> HiddenBurrowedUnitIds { get; set; }

        public bool ShowTransportCargo { get; set; }

        public bool ShowLarvaCountdown { get; set; }

        public bool ShowMorphTargetIcons { get; set; }

        public bool ShowSpellTimers { get; set; }

        public bool ShowBurrowedUnits { get; set; }

        public bool ShowUnexploredTerrain { get; set; }

        public bool ShowAbilityReadiness { get; set; }

        public bool StartStarCraft { get; set; }

        public void ReplaceKeepingLanguage(HudLayoutConfig source)
        {
            CompletionCountdownSeconds = source.CompletionCountdownSeconds;
            UnitIconSize = source.UnitIconSize;
            BuildingIconSize = source.BuildingIconSize;
            CompletedUpgradeIconSize = source.CompletedUpgradeIconSize;
            AvailableUpgradeIconSize = source.AvailableUpgradeIconSize;
            ResourceWorkerIconSize = source.ResourceWorkerIconSize;
            MorphIconSize = source.MorphIconSize;
            BurrowedIconSize = source.BurrowedIconSize;
            CargoIconSize = source.CargoIconSize;
            SpellTimerIconSize = source.SpellTimerIconSize;
            WorkerCountStyle = source.WorkerCountStyle;
            Widgets = source.Widgets;
            ItemSettings = source.ItemSettings;
            AbilityDisplayModes = source.AbilityDisplayModes;
            AbilityDisplayPlace = source.AbilityDisplayPlace;
            TargetHighlightPlace = source.TargetHighlightPlace;
            HiddenSpellTimers = source.HiddenSpellTimers;
            HiddenBurrowedUnitIds = source.HiddenBurrowedUnitIds;
            ShowTransportCargo = source.ShowTransportCargo;
            ShowLarvaCountdown = source.ShowLarvaCountdown;
            ShowMorphTargetIcons = source.ShowMorphTargetIcons;
            ShowSpellTimers = source.ShowSpellTimers;
            ShowBurrowedUnits = source.ShowBurrowedUnits;
            ShowUnexploredTerrain = source.ShowUnexploredTerrain;
            ShowAbilityReadiness = source.ShowAbilityReadiness;
            StartStarCraft = source.StartStarCraft;
        }

        private static readonly (string Key, string Fallback, Func<HudLayoutConfig, string> Get, Action<HudLayoutConfig, string> Set)[] IconSizes =
        {
            (HudWidgetRegistry.Units, MalcoPreferenceValues.IconLarge, c => c.UnitIconSize, (c, v) => c.UnitIconSize = v),
            (HudWidgetRegistry.Buildings, MalcoPreferenceValues.IconLarge, c => c.BuildingIconSize, (c, v) => c.BuildingIconSize = v),
            (HudWidgetRegistry.Upgrades, MalcoPreferenceValues.IconMedium, c => c.CompletedUpgradeIconSize, (c, v) => c.CompletedUpgradeIconSize = v),
            (HudWidgetRegistry.AvailableUpgrades, MalcoPreferenceValues.IconSmall, c => c.AvailableUpgradeIconSize, (c, v) => c.AvailableUpgradeIconSize = v),
            (HudWidgetRegistry.ResourceWorkers, MalcoPreferenceValues.IconMedium, c => c.ResourceWorkerIconSize, (c, v) => c.ResourceWorkerIconSize = v),
            (MalcoPreferenceValues.MorphIconsKey, MalcoPreferenceValues.IconMedium, c => c.MorphIconSize, (c, v) => c.MorphIconSize = v),
            (MalcoPreferenceValues.BurrowedIconsKey, MalcoPreferenceValues.IconMedium, c => c.BurrowedIconSize, (c, v) => c.BurrowedIconSize = v),
            (MalcoPreferenceValues.CargoIconsKey, MalcoPreferenceValues.IconMedium, c => c.CargoIconSize, (c, v) => c.CargoIconSize = v),
            (MalcoPreferenceValues.SpellTimerIconsKey, MalcoPreferenceValues.IconMedium, c => c.SpellTimerIconSize, (c, v) => c.SpellTimerIconSize = v)
        };

        private static int IconSizeIndex(string featureKey)
        {
            for (var index = 0; index < IconSizes.Length; index++)
            {
                if (string.Equals(IconSizes[index].Key, featureKey, StringComparison.OrdinalIgnoreCase)) return index;
            }

            return -1;
        }

        public string GetIconSize(string featureKey)
        {
            var index = IconSizeIndex(featureKey);
            return index < 0
                ? MalcoPreferenceValues.IconLarge
                : MalcoPreferenceValues.NormalizeIconSize(IconSizes[index].Get(this), IconSizes[index].Fallback);
        }

        public bool SetIconSize(string featureKey, string size)
        {
            var before = GetIconSize(featureKey);
            if (!StoreIconSize(featureKey, size)) return false;
            WidgetLayout widget;
            if (!Widgets.TryGetValue(featureKey, out widget)) return true;
            var after = GetIconSize(featureKey);
            widget.Width = MalcoPreferenceValues.ResizeForIconSize(widget.Width, before, after);
            widget.Height = MalcoPreferenceValues.ResizeForIconSize(widget.Height, before, after);
            if (widget.HasRelativeBounds) widget.UpdateRelativeSize(WidgetLayout.CanvasWidth, WidgetLayout.CanvasHeight);
            return true;
        }

        private static bool HasIconSize(string key) =>
            string.Equals(key, HudWidgetRegistry.Units, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(key, HudWidgetRegistry.Buildings, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(key, HudWidgetRegistry.Upgrades, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(key, HudWidgetRegistry.AvailableUpgrades, StringComparison.OrdinalIgnoreCase);

        public bool IsSpellTimerShown(string kind) => !HiddenSpellTimers.Contains(kind);

        public bool SetSpellTimerShown(string kind, bool shown)
        {
            if (string.IsNullOrWhiteSpace(kind) || IsSpellTimerShown(kind) == shown) return false;
            if (shown) HiddenSpellTimers.RemoveAll(item => item == kind);
            else HiddenSpellTimers.Add(kind);
            return true;
        }

        public bool IsBurrowedUnitShown(int unitId) => !HiddenBurrowedUnitIds.Contains(unitId);

        public bool SetBurrowedUnitShown(int unitId, bool shown)
        {
            if (IsBurrowedUnitShown(unitId) == shown) return false;
            if (shown) HiddenBurrowedUnitIds.RemoveAll(item => item == unitId);
            else HiddenBurrowedUnitIds.Add(unitId);
            return true;
        }

        private bool StoreIconSize(string featureKey, string size)
        {
            var index = IconSizeIndex(featureKey);
            if (index < 0) return false;
            var entry = IconSizes[index];
            var current = MalcoPreferenceValues.NormalizeIconSize(entry.Get(this), entry.Fallback);
            var normalized = MalcoPreferenceValues.NormalizeIconSize(size, current);
            if (string.Equals(current, normalized, StringComparison.Ordinal)) return false;
            entry.Set(this, normalized);
            return true;
        }

        public bool SetAbilityDisplayMode(string key, string mode)
        {
            int unitId;
            if (!TryParseAbilityKey(key, out unitId))
            {
                return false;
            }

            var canonicalKey = "unit:" + unitId.ToString(CultureInfo.InvariantCulture);
            var normalized = MalcoPreferenceValues.NormalizeAbilityDisplayModeForUnit(unitId, mode);
            if (string.Equals(normalized, MalcoPreferenceValues.AbilityModeFor(unitId, null), StringComparison.Ordinal))
                return AbilityDisplayModes.Remove(canonicalKey);
            if (AbilityDisplayModes.TryGetValue(canonicalKey, out var current) &&
                string.Equals(MalcoPreferenceValues.AbilityModeFor(unitId, current), normalized, StringComparison.Ordinal))
                return false;

            AbilityDisplayModes[canonicalKey] = normalized;
            return true;
        }

        private static bool TryParseAbilityKey(string key, out int unitId)
        {
            unitId = 0;
            return !string.IsNullOrWhiteSpace(key) &&
                   key.StartsWith("unit:", StringComparison.OrdinalIgnoreCase) &&
                   int.TryParse(key.Substring(5), NumberStyles.Integer, CultureInfo.InvariantCulture, out unitId) &&
                   AbilityCatalog.Find(unitId) != null;
        }

        public WidgetLayout GetOrCreate(
            string key,
            double x,
            double y,
            double width,
            double height,
            bool enabledByDefault)
        {
            if (!Widgets.TryGetValue(key, out var layout))
            {
                layout = new WidgetLayout
                {
                    Enabled = enabledByDefault,
                    X = x,
                    Y = y,
                    Width = width,
                    Height = height
                };
                Widgets[key] = layout;
            }

            layout.Normalize(
                x,
                y,
                width,
                height,
                HudWidgetLayoutPolicy.MinimumWidth(key),
                HudWidgetLayoutPolicy.MinimumHeight(key));
            return layout;
        }

        public bool IsAvailableUpgradeAlertEnabled(string key) =>
            string.IsNullOrEmpty(key) || !ItemSettings.TryGetValue(key, out var setting) || setting.AvailableAlert;

        public bool IsCompletionWarningEnabled(string key) =>
            string.IsNullOrEmpty(key) || !ItemSettings.TryGetValue(key, out var setting) || setting.CompletionAlert;

        public void SetAvailableUpgradeAlert(string key, bool enabled)
        {
            if (!string.IsNullOrEmpty(key))
            {
                GetOrCreateItemSetting(key).AvailableAlert = enabled;
            }
        }

        public void SetCompletionWarning(string key, bool enabled)
        {
            if (!string.IsNullOrEmpty(key))
            {
                GetOrCreateItemSetting(key).CompletionAlert = enabled;
            }
        }

        public bool IsItemShown(string key) =>
            string.IsNullOrEmpty(key) || !ItemSettings.TryGetValue(key, out var setting) || setting.Show;

        public void SetItemShown(string key, bool enabled)
        {
            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            GetOrCreateItemSetting(key).Show = enabled;
        }

        public HudItemSetting GetOrCreateItemSetting(string key)
        {
            if (!ItemSettings.TryGetValue(key, out var setting))
            {
                setting = new HudItemSetting();
                ItemSettings[key] = setting;
            }

            return setting;
        }
    }
}
