using System;
using System.Collections.Generic;
using System.Linq;

namespace Malco.Configuration.Models
{
    internal sealed class HudDisplayPreferences
    {
        private readonly HashSet<string> _hiddenItemKeys;
        private readonly HashSet<string> _disabledWidgetKeys;
        private readonly HashSet<string> _disabledAvailableAlertKeys;
        private readonly HashSet<string> _disabledCompletionWarningKeys;
        private readonly Dictionary<int, AbilityChoice> _abilityChoices;
        private readonly HashSet<string> _hiddenSpellTimers;
        private readonly HashSet<int> _hiddenBurrowedUnitIds;

        private HudDisplayPreferences(
            IEnumerable<string> hiddenItemKeys,
            IEnumerable<string> disabledWidgetKeys,
            IEnumerable<string> disabledAvailableAlertKeys,
            IEnumerable<string> disabledCompletionWarningKeys,
            IDictionary<int, string> abilityDisplayModes,
            string abilityDisplayPlace,
            bool showAbilityReadiness,
            string targetHighlightPlace,
            IEnumerable<string> hiddenSpellTimers,
            IEnumerable<int> hiddenBurrowedUnitIds,
            bool showTransportCargo,
            bool showLarvaCountdown,
            bool showMorphTargetIcons,
            bool showSpellTimers,
            bool showBurrowedUnits,
            string workerCountStyle,
            string unitIconSize,
            string buildingIconSize,
            string completedUpgradeIconSize,
            string availableUpgradeIconSize,
            string resourceWorkerIconSize,
            string morphIconSize,
            string burrowedIconSize,
            string cargoIconSize,
            string spellTimerIconSize,
            int completionCountdownSeconds)
        {
            _hiddenItemKeys = new HashSet<string>(
                hiddenItemKeys ?? Enumerable.Empty<string>(),
                StringComparer.OrdinalIgnoreCase);
            _disabledWidgetKeys = new HashSet<string>(disabledWidgetKeys ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            _disabledAvailableAlertKeys = new HashSet<string>(disabledAvailableAlertKeys ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            _disabledCompletionWarningKeys = new HashSet<string>(disabledCompletionWarningKeys ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            _abilityChoices = new Dictionary<int, AbilityChoice>();
            foreach (var entry in abilityDisplayModes)
            {
                var choice = MalcoPreferenceValues.AbilityChoiceFor(entry.Key, entry.Value);
                if (!choice.IsHidden) _abilityChoices[entry.Key] = choice;
            }
            var showAbilities = showAbilityReadiness && _abilityChoices.Count != 0;
            AbilitiesOnUnits = showAbilities && abilityDisplayPlace != MalcoPreferenceValues.AbilityPlaceSelection;
            AbilitiesInSelection = showAbilities && abilityDisplayPlace != MalcoPreferenceValues.AbilityPlaceUnit;
            TargetsOnUnits = targetHighlightPlace != MalcoPreferenceValues.AbilityPlaceSelection;
            TargetsInSelection = targetHighlightPlace != MalcoPreferenceValues.AbilityPlaceUnit;
            _hiddenSpellTimers = new HashSet<string>(hiddenSpellTimers, StringComparer.Ordinal);
            _hiddenBurrowedUnitIds = new HashSet<int>(hiddenBurrowedUnitIds);
            ShowTransportCargo = showTransportCargo;
            ShowLarvaCountdown = showLarvaCountdown;
            ShowMorphTargetIcons = showMorphTargetIcons;
            ShowSpellTimers = showSpellTimers;
            ShowBurrowedUnits = showBurrowedUnits;
            WorkerCountStyle = workerCountStyle;
            UnitIconSize = unitIconSize;
            BuildingIconSize = buildingIconSize;
            CompletedUpgradeIconSize = completedUpgradeIconSize;
            AvailableUpgradeIconSize = availableUpgradeIconSize;
            ResourceWorkerIconSize = resourceWorkerIconSize;
            MorphIconScale = MalcoPreferenceValues.UnitOverlayIconScale(morphIconSize);
            BurrowedIconScale = MalcoPreferenceValues.UnitOverlayIconScale(burrowedIconSize);
            CargoIconScale = MalcoPreferenceValues.UnitOverlayIconScale(cargoIconSize);
            SpellTimerIconScale = MalcoPreferenceValues.UnitOverlayIconScale(spellTimerIconSize);
            CompletionCountdownSeconds = completionCountdownSeconds;
        }

        public bool IsItemShown(string key) =>
            string.IsNullOrEmpty(key) || !_hiddenItemKeys.Contains(key);

        public bool IsWidgetEnabled(string key) =>
            string.IsNullOrEmpty(key) || !_disabledWidgetKeys.Contains(key);

        public bool IsAvailableAlertEnabled(string key) =>
            string.IsNullOrEmpty(key) || !_disabledAvailableAlertKeys.Contains(key);

        public bool IsCompletionWarningEnabled(string key) =>
            string.IsNullOrEmpty(key) || !_disabledCompletionWarningKeys.Contains(key);

        public int CompletionCountdownSeconds { get; }

        public bool ShowsWholeProgress => CompletionCountdownSeconds >= MalcoPreferenceValues.CompletionWholeProgressSeconds;

        public bool AbilitiesOnUnits { get; }

        public bool AbilitiesInSelection { get; }

        public bool TargetsOnUnits { get; }

        public bool TargetsInSelection { get; }

        public bool IsSpellTimerShown(string kind) => !_hiddenSpellTimers.Contains(kind);

        public bool IsBurrowedUnitShown(int unitId) => !_hiddenBurrowedUnitIds.Contains(unitId);

        public bool ShowTransportCargo { get; }

        public bool ShowLarvaCountdown { get; }

        public bool ShowMorphTargetIcons { get; }

        public bool ShowSpellTimers { get; }

        public bool ShowBurrowedUnits { get; }

        public bool HasUnitSpatialOverlays =>
            ShowTransportCargo ||
            ShowLarvaCountdown ||
            ShowMorphTargetIcons ||
            ShowSpellTimers ||
            ShowBurrowedUnits ||
            AbilitiesOnUnits ||
            AbilitiesInSelection;

        public double MorphIconScale { get; }

        public double BurrowedIconScale { get; }

        public double CargoIconScale { get; }

        public double SpellTimerIconScale { get; }

        public string WorkerCountStyle { get; }

        public string UnitIconSize { get; }

        public string BuildingIconSize { get; }

        public string CompletedUpgradeIconSize { get; }

        public string AvailableUpgradeIconSize { get; }

        public string ResourceWorkerIconSize { get; }

        public AbilityChoice Abilities(int unitId) =>
            _abilityChoices.TryGetValue(unitId, out var choice) ? choice : AbilityChoice.Hidden;

        public static HudDisplayPreferences FromLayout(HudLayoutSnapshot layout)
        {
            var abilityModes = new Dictionary<int, string>();
            foreach (var entry in layout.AbilityDisplayModes)
            {
                if (entry.Key.StartsWith("unit:", StringComparison.OrdinalIgnoreCase) && int.TryParse(entry.Key.AsSpan(5), out var unitId))
                    abilityModes[unitId] = entry.Value;
            }

            return new HudDisplayPreferences(
                layout.ItemSettings.Where(entry => !entry.Value.Show).Select(entry => entry.Key).ToArray(),
                layout.Widgets.Where(entry => !entry.Value.Enabled).Select(entry => entry.Key).ToArray(),
                layout.ItemSettings.Where(entry => !entry.Value.AvailableAlert).Select(entry => entry.Key).ToArray(),
                layout.ItemSettings.Where(entry => !entry.Value.CompletionAlert).Select(entry => entry.Key).ToArray(),
                abilityModes,
                layout.AbilityDisplayPlace,
                layout.ShowAbilityReadiness,
                layout.TargetHighlightPlace,
                layout.HiddenSpellTimers,
                layout.HiddenBurrowedUnitIds,
                layout.ShowTransportCargo,
                layout.ShowLarvaCountdown,
                layout.ShowMorphTargetIcons,
                layout.ShowSpellTimers,
                layout.ShowBurrowedUnits,
                layout.WorkerCountStyle,
                layout.UnitIconSize,
                layout.BuildingIconSize,
                layout.CompletedUpgradeIconSize,
                layout.AvailableUpgradeIconSize,
                layout.ResourceWorkerIconSize,
                layout.MorphIconSize,
                layout.BurrowedIconSize,
                layout.CargoIconSize,
                layout.SpellTimerIconSize,
                layout.CompletionCountdownSeconds);
        }
    }
}
