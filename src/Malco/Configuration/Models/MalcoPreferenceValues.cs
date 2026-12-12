using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Malco.Models;

namespace Malco.Configuration.Models
{
    internal sealed class AbilityChoice
    {
        public static readonly AbilityChoice Hidden = new AbilityChoice(false, System.Array.Empty<UnitAbilityDefinition>());

        public AbilityChoice(bool energy, IReadOnlyList<UnitAbilityDefinition> techs)
        {
            Energy = energy;
            Techs = techs;
        }

        public bool Energy { get; }

        public IReadOnlyList<UnitAbilityDefinition> Techs { get; }

        public bool IsHidden => !Energy && Techs.Count == 0;
    }

    internal static class MalcoPreferenceValues
    {
        public const string AbilityHidden = "hidden";
        public const string AbilityEnergy = "energy";
        public const string English = "en_US";
        public const string Korean = "ko_KR";
        public const string AbilityPlaceUnit = "unit";
        public const string AbilityPlaceSelection = "selection";
        public const string AbilityPlaceBoth = "both";
        public const string IconSmall = "small";
        public const string IconMedium = "medium";
        public const string IconLarge = "large";
        public const string MorphIconsKey = "morph-target-icons";
        public const string BurrowedIconsKey = "burrowed-unit-icons";
        public const string CargoIconsKey = "transport-cargo";
        public const string SpellTimerIconsKey = "spell-timers";
        public const string WorkerCountClassicGreen = "classic-green";
        public const string WorkerCountWhite = "white";
        public const int MinimumCompletionCountdownSeconds = 5;
        public const int MaximumCompletionCountdownSeconds = 30;
        public const int CompletionWholeProgressSeconds = MaximumCompletionCountdownSeconds + CompletionCountdownStepSeconds;
        public const int DefaultCompletionCountdownSeconds = CompletionWholeProgressSeconds;
        public const int CompletionCountdownStepSeconds = 5;
        public const double IconTileMargin = 2d;

        public static string LanguageForGameLocale(string locale) =>
            !string.IsNullOrEmpty(locale) && locale.StartsWith("ko", System.StringComparison.OrdinalIgnoreCase) ? Korean : English;

        public static string NormalizeLanguage(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                value = System.Environment.GetEnvironmentVariable("MALCO_UI_LANGUAGE");
            }

            if (string.Equals(value, Korean, System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "ko-KR", System.StringComparison.OrdinalIgnoreCase))
            {
                return Korean;
            }

            if (string.Equals(value, English, System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "en-US", System.StringComparison.OrdinalIgnoreCase))
            {
                return English;
            }

            return string.Equals(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, "ko", System.StringComparison.OrdinalIgnoreCase)
                ? Korean
                : English;
        }

        public static string AbilityModeFor(int unitId, string stored) =>
            stored == null ? AbilityHidden : NormalizeAbilityDisplayModeForUnit(unitId, stored);

        public static string NormalizeAbilityDisplayModeForUnit(int unitId, string value)
        {
            var choice = AbilityChoiceFor(unitId, value);
            if (choice.IsHidden) return AbilityHidden;
            var parts = choice.Techs.Select(ability => ability.Mode);
            return string.Join(AbilitySeparator, choice.Energy ? parts.Prepend(AbilityEnergy) : parts);
        }

        public static AbilityChoice AbilityChoiceFor(int unitId, string value)
        {
            var definition = AbilityCatalog.Find(unitId);
            if (definition == null || string.IsNullOrWhiteSpace(value)) return AbilityChoice.Hidden;
            var parts = value.Split(AbilitySeparator).Select(part => part.Trim()).ToArray();
            bool Chosen(string mode) => parts.Any(part => string.Equals(part, mode, System.StringComparison.OrdinalIgnoreCase));
            var techs = definition.Abilities.Where(ability => Chosen(ability.Mode)).ToArray();
            var energy = HasEnergy(definition) && Chosen(AbilityEnergy);
            return energy || techs.Length > 0 ? new AbilityChoice(energy, techs) : AbilityChoice.Hidden;
        }

        public const char AbilitySeparator = ',';

        public static bool HasEnergy(SpellcasterDefinition unit) => unit.Abilities.Any(ability => ability.UsesEnergy);

        public static string NormalizeAbilityPlace(string value)
        {
            if (string.Equals(value, AbilityPlaceSelection, System.StringComparison.OrdinalIgnoreCase)) return AbilityPlaceSelection;
            if (string.Equals(value, AbilityPlaceBoth, System.StringComparison.OrdinalIgnoreCase)) return AbilityPlaceBoth;
            return AbilityPlaceUnit;
        }

        public static int NormalizeCompletionCountdownSeconds(int value)
        {
            var clamped = System.Math.Max(
                MinimumCompletionCountdownSeconds,
                System.Math.Min(CompletionWholeProgressSeconds, value));
            return ((clamped + CompletionCountdownStepSeconds / 2) /
                    CompletionCountdownStepSeconds) *
                   CompletionCountdownStepSeconds;
        }

        public static string NormalizeIconSize(string value, string fallback)
        {
            if (string.Equals(value, IconSmall, System.StringComparison.OrdinalIgnoreCase))
                return IconSmall;
            if (string.Equals(value, IconMedium, System.StringComparison.OrdinalIgnoreCase))
                return IconMedium;
            if (string.Equals(value, IconLarge, System.StringComparison.OrdinalIgnoreCase))
                return IconLarge;
            return string.Equals(fallback, IconSmall, System.StringComparison.OrdinalIgnoreCase)
                ? IconSmall
                : string.Equals(fallback, IconMedium, System.StringComparison.OrdinalIgnoreCase)
                    ? IconMedium
                    : IconLarge;
        }

        public static string NormalizeWorkerCountStyle(string value)
        {
            return string.Equals(value, WorkerCountWhite, System.StringComparison.OrdinalIgnoreCase)
                ? WorkerCountWhite
                : WorkerCountClassicGreen;
        }

        public static double IconTileWidth(string value)
        {
            switch (NormalizeIconSize(value, IconLarge))
            {
                case IconSmall: return 22d;
                case IconMedium: return 30d;
                default: return 38d;
            }
        }

        public static double IconTileGap(string value)
        {
            switch (NormalizeIconSize(value, IconLarge))
            {
                case IconSmall: return 1d;
                case IconMedium: return 2d;
                default: return 6d;
            }
        }

        public static double IconTileStep(string value) => IconTileWidth(value) + IconTileGap(value);

        public static double ResizeForIconSize(double length, string from, string to)
        {
            var before = IconTileStep(from);
            var after = IconTileStep(to);
            var inner = length - 2d * IconTileMargin + IconTileGap(from);
            return inner * after / before + 2d * IconTileMargin - IconTileGap(to);
        }

        public static double UnitOverlayIconScale(string value)
        {
            switch (NormalizeIconSize(value, IconMedium))
            {
                case IconSmall: return 0.75d;
                case IconLarge: return 1.5d;
                default: return 1d;
            }
        }

        public static double ResourceWorkerBadgeScale(string value)
        {
            switch (NormalizeIconSize(value, IconMedium))
            {
                case IconSmall: return 0.75d;
                case IconLarge: return 1.25d;
                default: return 1d;
            }
        }
    }
}
