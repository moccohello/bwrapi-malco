using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Malco.Configuration.Models
{
    internal readonly struct WidgetLayoutSnapshot
    {
        public WidgetLayoutSnapshot(WidgetLayout source)
        {
            Enabled = source.Enabled;
            X = source.X;
            Y = source.Y;
            Width = source.Width;
            Height = source.Height;
            HasRelativeBounds = source.HasRelativeBounds;
            XRatio = source.XRatio;
            YRatio = source.YRatio;
            WidthRatio = source.WidthRatio;
            HeightRatio = source.HeightRatio;
        }

        public bool Enabled { get; }
        public double X { get; }
        public double Y { get; }
        public double Width { get; }
        public double Height { get; }
        public bool HasRelativeBounds { get; }
        public double XRatio { get; }
        public double YRatio { get; }
        public double WidthRatio { get; }
        public double HeightRatio { get; }

        internal WidgetLayout ToMutable()
        {
            return new WidgetLayout
            {
                Enabled = Enabled,
                X = X,
                Y = Y,
                Width = Width,
                Height = Height,
                HasRelativeBounds = HasRelativeBounds,
                XRatio = XRatio,
                YRatio = YRatio,
                WidthRatio = WidthRatio,
                HeightRatio = HeightRatio
            };
        }
    }

    internal readonly struct HudItemSettingSnapshot
    {
        public HudItemSettingSnapshot(HudItemSetting source)
        {
            Show = source.Show;
            AvailableAlert = source.AvailableAlert;
            CompletionAlert = source.CompletionAlert;
        }

        public bool Show { get; }
        public bool AvailableAlert { get; }
        public bool CompletionAlert { get; }

        internal HudItemSetting ToMutable()
        {
            return new HudItemSetting
            {
                Show = Show,
                AvailableAlert = AvailableAlert,
                CompletionAlert = CompletionAlert
            };
        }
    }

    internal sealed class HudLayoutSnapshot
    {
        private readonly ReadOnlyDictionary<string, WidgetLayoutSnapshot> _widgets;
        private readonly ReadOnlyDictionary<string, HudItemSettingSnapshot> _itemSettings;
        private readonly ReadOnlyDictionary<string, string> _abilityDisplayModes;
        private readonly string[] _hiddenSpellTimers;
        private readonly int[] _hiddenBurrowedUnitIds;

        private HudLayoutSnapshot(HudLayoutConfig source)
        {
            SchemaVersion = source.SchemaVersion;
            Language = MalcoPreferenceValues.NormalizeLanguage(source.Language);
            CompletionCountdownSeconds = MalcoPreferenceValues.NormalizeCompletionCountdownSeconds(source.CompletionCountdownSeconds);
            UnitIconSize = source.GetIconSize(HudWidgetRegistry.Units);
            BuildingIconSize = source.GetIconSize(HudWidgetRegistry.Buildings);
            CompletedUpgradeIconSize = source.GetIconSize(HudWidgetRegistry.Upgrades);
            AvailableUpgradeIconSize = source.GetIconSize(HudWidgetRegistry.AvailableUpgrades);
            ResourceWorkerIconSize = source.GetIconSize(HudWidgetRegistry.ResourceWorkers);
            MorphIconSize = source.GetIconSize(MalcoPreferenceValues.MorphIconsKey);
            BurrowedIconSize = source.GetIconSize(MalcoPreferenceValues.BurrowedIconsKey);
            CargoIconSize = source.GetIconSize(MalcoPreferenceValues.CargoIconsKey);
            SpellTimerIconSize = source.GetIconSize(MalcoPreferenceValues.SpellTimerIconsKey);
            WorkerCountStyle = MalcoPreferenceValues.NormalizeWorkerCountStyle(source.WorkerCountStyle);
            ShowTransportCargo = source.ShowTransportCargo;
            ShowLarvaCountdown = source.ShowLarvaCountdown;
            ShowMorphTargetIcons = source.ShowMorphTargetIcons;
            ShowSpellTimers = source.ShowSpellTimers;
            ShowBurrowedUnits = source.ShowBurrowedUnits;
            ShowUnexploredTerrain = source.ShowUnexploredTerrain;
            ShowAbilityReadiness = source.ShowAbilityReadiness;
            StartStarCraft = source.StartStarCraft;
            _widgets = CopyWidgets(source.Widgets);
            _itemSettings = CopyItems(source.ItemSettings);
            _abilityDisplayModes = CopyStrings(source.AbilityDisplayModes);
            AbilityDisplayPlace = MalcoPreferenceValues.NormalizeAbilityPlace(source.AbilityDisplayPlace);
            TargetHighlightPlace = MalcoPreferenceValues.NormalizeAbilityPlace(source.TargetHighlightPlace);
            _hiddenSpellTimers = source.HiddenSpellTimers.ToArray();
            _hiddenBurrowedUnitIds = source.HiddenBurrowedUnitIds.ToArray();
        }

        public int SchemaVersion { get; }
        public string Language { get; }
        public int CompletionCountdownSeconds { get; }
        public string UnitIconSize { get; }
        public string BuildingIconSize { get; }
        public string CompletedUpgradeIconSize { get; }
        public string AvailableUpgradeIconSize { get; }
        public string ResourceWorkerIconSize { get; }
        public string MorphIconSize { get; }
        public string BurrowedIconSize { get; }
        public string CargoIconSize { get; }
        public string SpellTimerIconSize { get; }
        public string WorkerCountStyle { get; }
        public bool ShowTransportCargo { get; }
        public bool ShowLarvaCountdown { get; }
        public bool ShowMorphTargetIcons { get; }
        public bool ShowSpellTimers { get; }
        public bool ShowBurrowedUnits { get; }
        public bool ShowUnexploredTerrain { get; }
        public bool ShowAbilityReadiness { get; }
        public bool StartStarCraft { get; }
        public IReadOnlyDictionary<string, WidgetLayoutSnapshot> Widgets { get { return _widgets; } }
        public IReadOnlyDictionary<string, HudItemSettingSnapshot> ItemSettings { get { return _itemSettings; } }
        public IReadOnlyDictionary<string, string> AbilityDisplayModes { get { return _abilityDisplayModes; } }
        public string AbilityDisplayPlace { get; }
        public string TargetHighlightPlace { get; }
        public IReadOnlyList<string> HiddenSpellTimers { get { return _hiddenSpellTimers; } }
        public IReadOnlyList<int> HiddenBurrowedUnitIds { get { return _hiddenBurrowedUnitIds; } }

        public static HudLayoutSnapshot FromLayout(HudLayoutConfig source)
        {
            return new HudLayoutSnapshot(source);
        }

        public HudLayoutConfig ToMutable()
        {
            var result = new HudLayoutConfig
            {
                SchemaVersion = SchemaVersion,
                Language = Language,
                CompletionCountdownSeconds = CompletionCountdownSeconds,
                UnitIconSize = UnitIconSize,
                BuildingIconSize = BuildingIconSize,
                CompletedUpgradeIconSize = CompletedUpgradeIconSize,
                AvailableUpgradeIconSize = AvailableUpgradeIconSize,
                ResourceWorkerIconSize = ResourceWorkerIconSize,
                MorphIconSize = MorphIconSize,
                BurrowedIconSize = BurrowedIconSize,
                CargoIconSize = CargoIconSize,
                SpellTimerIconSize = SpellTimerIconSize,
                WorkerCountStyle = WorkerCountStyle,
                ShowTransportCargo = ShowTransportCargo,
                ShowLarvaCountdown = ShowLarvaCountdown,
                ShowMorphTargetIcons = ShowMorphTargetIcons,
                ShowSpellTimers = ShowSpellTimers,
                ShowBurrowedUnits = ShowBurrowedUnits,
                ShowUnexploredTerrain = ShowUnexploredTerrain,
                ShowAbilityReadiness = ShowAbilityReadiness,
                StartStarCraft = StartStarCraft,
                AbilityDisplayPlace = AbilityDisplayPlace,
                TargetHighlightPlace = TargetHighlightPlace,
                HiddenSpellTimers = new List<string>(_hiddenSpellTimers),
                HiddenBurrowedUnitIds = new List<int>(_hiddenBurrowedUnitIds)
            };
            foreach (var entry in _widgets)
            {
                result.Widgets[entry.Key] = entry.Value.ToMutable();
            }

            foreach (var entry in _itemSettings)
            {
                result.ItemSettings[entry.Key] = entry.Value.ToMutable();
            }

            foreach (var entry in _abilityDisplayModes)
            {
                result.AbilityDisplayModes[entry.Key] = entry.Value;
            }

            return result;
        }

        private static ReadOnlyDictionary<string, WidgetLayoutSnapshot> CopyWidgets(
            IDictionary<string, WidgetLayout> source)
        {
            var copy = new Dictionary<string, WidgetLayoutSnapshot>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in source) copy[entry.Key] = new WidgetLayoutSnapshot(entry.Value);

            return new ReadOnlyDictionary<string, WidgetLayoutSnapshot>(copy);
        }

        private static ReadOnlyDictionary<string, HudItemSettingSnapshot> CopyItems(
            IDictionary<string, HudItemSetting> source)
        {
            var copy = new Dictionary<string, HudItemSettingSnapshot>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in source) copy[entry.Key] = new HudItemSettingSnapshot(entry.Value);

            return new ReadOnlyDictionary<string, HudItemSettingSnapshot>(copy);
        }

        private static ReadOnlyDictionary<string, string> CopyStrings(IDictionary<string, string> source)
        {
            var copy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in source)
            {
                if (entry.Key.StartsWith("unit:", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(entry.Key.AsSpan(5), out var unitId) &&
                    Malco.Models.AbilityCatalog.Find(unitId) != null)
                {
                    copy[entry.Key] = MalcoPreferenceValues.NormalizeAbilityDisplayModeForUnit(unitId, entry.Value);
                }
            }

            return new ReadOnlyDictionary<string, string>(copy);
        }
    }
}
