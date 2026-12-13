using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Malco.Configuration.Models;
using Malco.Data;
using Malco.Localization;
using Malco.Models;
using Malco.Settings.Contracts;

namespace Malco.Panel
{
    internal enum ItemSource
    {
        Units,
        Buildings,
        Research
    }

    internal sealed class PanelFeature
    {
        public string Id { get; set; }
        public string Category { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string Detail { get; set; }
        public string SwitchKind { get; set; }
        public Func<HudLayoutSnapshot, bool> IsOn { get; set; }
        public Func<bool, SettingsEdit> Switch { get; set; }
        public Action<Utf8JsonWriter, HudLayoutSnapshot> Options { get; set; }
    }

    internal static class PanelCatalog
    {
        public const string ResourceWorkersKey = HudWidgetRegistry.ResourceWorkers;
        public const string ItemShown = "item-shown";
        public const string ItemAvailable = "item-available";
        public const string ItemCompletion = "item-completion";
        public const string SpellTimer = "spell-timer";
        public const string BurrowedUnit = "burrowed-unit";

        private static readonly Race[] Races = { Race.Terran, Race.Zerg, Race.Protoss };

        public static int RaceIndex(Race race) => Array.IndexOf(Races, race);

        private static readonly (string Id, string Title, string Hotkey)[] Categories =
        {
            ("panels", "Screen panels", "S"),
            ("map", "On the battlefield", "B"),
            ("units", "On units", "U")
        };

        public static readonly (Race Race, string Kind)[] SpellTimerKinds =
        {
            (Race.Terran, "Lockdown"),
            (Race.Terran, "Defensive Matrix"),
            (Race.Terran, "Irradiate"),
            (Race.Terran, "Optical Flare"),
            (Race.Zerg, "Ensnare"),
            (Race.Zerg, "Plague"),
            (Race.Zerg, "Parasite"),
            (Race.Zerg, "Dark Swarm"),
            (Race.Protoss, "Psionic Storm"),
            (Race.Protoss, "Stasis Field"),
            (Race.Protoss, "Maelstrom"),
            (Race.Protoss, "Disruption Web")
        };

        public static readonly int[] BurrowingUnitIds = { UnitIds.Drone, UnitIds.Zergling, UnitIds.Hydralisk, UnitIds.Lurker, UnitIds.Defiler, UnitIds.InfestedTerran };

        private static readonly PanelFeature[] Features =
        {
            Widget("panels", HudWidgetRegistry.Workers, "Worker count", "Idle and total worker counts.",
                (w, l) => Choice(w, "Number color", "worker-style", null, l.WorkerCountStyle,
                    (MalcoPreferenceValues.WorkerCountClassicGreen, "Classic green"),
                    (MalcoPreferenceValues.WorkerCountWhite, "White")),
                "Idle and total worker counts. The idle count lights up while any worker is idle."),
            Widget("panels", HudWidgetRegistry.Units, "Army count", "Icons of your combat units with how many you have.",
                (w, l) =>
                {
                    IconSize(w, HudWidgetRegistry.Units, l.UnitIconSize);
                    Items(w, l, "Units to show", ItemShown, ItemSource.Units);
                }),
            Widget("panels", HudWidgetRegistry.Buildings, "Building count", "Icons of your buildings with how many you have.",
                (w, l) =>
                {
                    IconSize(w, HudWidgetRegistry.Buildings, l.BuildingIconSize);
                    Items(w, l, "Buildings to show", ItemShown, ItemSource.Buildings);
                }),
            Widget("panels", HudWidgetRegistry.Upgrades, "Finished upgrades", "Upgrade levels and research you already have.",
                (w, l) =>
                {
                    IconSize(w, HudWidgetRegistry.Upgrades, l.CompletedUpgradeIconSize);
                    Items(w, l, "Upgrades to show", ItemShown, ItemSource.Research);
                }),
            Widget("panels", HudWidgetRegistry.AvailableUpgrades, "Ready to research", "Upgrades and research you can start now.",
                (w, l) =>
                {
                    IconSize(w, HudWidgetRegistry.AvailableUpgrades, l.AvailableUpgradeIconSize);
                    Items(w, l, "Research to list", ItemAvailable, ItemSource.Research);
                },
                "Upgrades and research you can start right now. Ones you cannot start yet are dimmed."),
            Widget("panels", HudWidgetRegistry.UpgradeCompletionWarnings, "Research finishing soon", "Time left on upgrades and research in progress.",
                (w, l) =>
                {
                    Range(w, "Start showing", "countdown", l.CompletionCountdownSeconds,
                        MalcoPreferenceValues.MinimumCompletionCountdownSeconds,
                        MalcoPreferenceValues.CompletionWholeProgressSeconds,
                        MalcoPreferenceValues.CompletionCountdownStepSeconds,
                        UiText.Get("{0} seconds before"),
                        UiText.Get("The whole time"));

                    Items(w, l, "Research to show", ItemCompletion, ItemSource.Research);
                }),

            Widget("map", HudWidgetRegistry.UnitCommandLines, "Where units are going",
                "Lines to where selected units and defenses are headed.", null),
            Widget("map", HudWidgetRegistry.BuildingRallyLines, "Rally lines", "A line from the selected production building to its rally point.", null),
            Widget("map", HudWidgetRegistry.MineralWorkers, "Workers on minerals", "How many workers mine at each base, shown by its minerals.",
                (w, l) => NumberSize(w, l)),
            Widget("map", HudWidgetRegistry.GasWorkers, "Workers on gas", "How many workers harvest each gas building.",
                (w, l) => NumberSize(w, l)),

            Flag("unexplored-terrain", "Unexplored terrain", "Shows the ground and resources of places you have not explored yet instead of hiding them in black.",
                l => l.ShowUnexploredTerrain, SettingsEdit.SetUnexploredTerrainVisible,
                detail: "Shows the ground, resources and neutral buildings of places you have not explored yet on the screen and the minimap, dimmer than places you have explored. Players' units and buildings there stay hidden.",
                category: "map"),

            Flag("transport-cargo", "Passengers in transports", "Icons and counts of the units loaded in each transport.",
                l => l.ShowTransportCargo, SettingsEdit.SetTransportCargoVisible,
                (w, l) => IconSize(w, MalcoPreferenceValues.CargoIconsKey, l.CargoIconSize)),
            Flag("larva-countdown", "Next larva timer", "Time until the next larva appears.",
                l => l.ShowLarvaCountdown, SettingsEdit.SetLarvaCountdownVisible),
            Flag("morph-target-icons", "What eggs become", "An icon above eggs and cocoons showing the unit they turn into.",
                l => l.ShowMorphTargetIcons, SettingsEdit.SetMorphTargetIconsVisible,
                (w, l) => IconSize(w, MalcoPreferenceValues.MorphIconsKey, l.MorphIconSize)),
            Flag("spell-timers", "Spell time left", "Time left on lasting spells, over units and in the selection panel.",
                l => l.ShowSpellTimers, SettingsEdit.SetSpellTimersVisible,
                (w, l) =>
                {
                    IconSize(w, MalcoPreferenceValues.SpellTimerIconsKey, l.SpellTimerIconSize);
                    SpellTimers(w, l);
                },
                "Time left on lasting spells such as Lockdown, Stasis Field, Dark Swarm, and Psionic Storm."),
            Flag("burrowed-unit-icons", "Burrowed units", "An icon where Zerg units are burrowed.",
                l => l.ShowBurrowedUnits, SettingsEdit.SetBurrowedUnitsVisible,
                (w, l) =>
                {
                    IconSize(w, MalcoPreferenceValues.BurrowedIconsKey, l.BurrowedIconSize);
                    BurrowedUnits(w, l);
                },
                "An icon where Zerg units are burrowed. Enemy ones only while detected; stacked units show a count."),
            Flag("abilities", "Spell readiness", "A caster's energy or whether its spell is ready.",
                l => l.ShowAbilityReadiness, SettingsEdit.SetAbilityReadinessVisible,
                (w, l) =>
                {
                    PlaceChoice(w, "ability-place", l.AbilityDisplayPlace);
                    Abilities(w, l);
                },
                "A caster's energy as a number, and a dot for each chosen ability when it is ready. Pick any mix per unit. With several units selected, the bottom selection panel shows energy like 231/250."),
            Widget("units", HudWidgetRegistry.TargetHighlight, "Units under attack", "Your units that a visible enemy is going after slowly turn red.",
                (w, l) => PlaceChoice(w, "target-place", l.TargetHighlightPlace),
                "Your units that a visible enemy is going after slowly turn red. The selection panel shows it only when two or more units are selected.")
        };

        public static IReadOnlyList<PanelFeature> All => Features;

        public static PanelFeature Find(string id) =>
            Features.FirstOrDefault(feature => string.Equals(feature.Id, id, StringComparison.Ordinal));

        public static void WriteCategories(Utf8JsonWriter w, HudLayoutSnapshot layout)
        {
            w.WriteStartArray("categories");
            foreach (var category in Categories)
            {
                w.WriteStartObject();
                w.WriteString("id", category.Id);
                w.WriteString("title", UiText.Get(category.Title));
                w.WriteString("hotkey", category.Hotkey);
                w.WriteStartArray("features");
                foreach (var feature in Features)
                {
                    if (feature.Category == category.Id) WriteFeature(w, feature, layout);
                }

                w.WriteEndArray();
                w.WriteEndObject();
            }

            w.WriteEndArray();
        }

        public static SettingsEdit ItemEdit(string kind, string[] keys, bool value)
        {
            switch (kind)
            {
                case ItemShown: return SettingsEdit.SetItemsShown(keys, value);
                case ItemAvailable: return SettingsEdit.SetAvailableAlerts(keys, value);
                case ItemCompletion: return SettingsEdit.SetCompletionAlerts(keys, value);
                default: return null;
            }
        }

        public static SettingsEdit SwitchEdit(string kind, string key, bool value)
        {
            var feature = Find(key);
            return feature != null && feature.SwitchKind == kind ? feature.Switch(value) : null;
        }

        public static SettingsEdit[] ListEdits(string kind, string[] keys, bool value)
        {
            var edits = new SettingsEdit[keys.Length];
            for (var index = 0; index < keys.Length; index++)
            {
                edits[index] = kind == SpellTimer ? SpellTimerEdit(keys[index], value) : BurrowedUnitEdit(keys[index], value);
                if (edits[index] == null) return null;
            }

            return edits;
        }

        public static string SpellKey(string kind) =>
            BwapiBroodWarTables.TryGetTechIndex(kind.Replace(' ', '_'), out var index) ? TechTreeItem.TechKey(index) : null;

        public static IEnumerable<IGrouping<string, TechTreeItem>> SelectGroups(TechTreeRaceCatalog catalog, ItemSource source)
        {
            switch (source)
            {
                case ItemSource.Units:
                    return catalog.Branches.SelectMany(branch => branch.Items
                            .Where(item => item.Kind == TechTreeItemKind.Unit && !BwapiBroodWarTables.IsWorkerUnitId(item.UnitId))
                            .Select(item => (Group: branch.Building.Name, Item: item)))
                        .GroupBy(pair => pair.Group, pair => pair.Item);
                case ItemSource.Buildings:
                    return catalog.Branches.Select(branch => branch.Building).GroupBy(item => string.Empty);
                default:
                    return catalog.Branches.SelectMany(branch => branch.Items
                            .Where(item => item.Kind == TechTreeItemKind.Upgrade ||
                                           (item.Kind == TechTreeItemKind.Tech && UpgradeAvailabilityPolicy.IsResearchTechTypeId(item.TechIndex)))
                            .Select(item => (Group: branch.Building.Name, Item: item)))
                        .GroupBy(pair => pair.Group, pair => pair.Item);
            }
        }

        public static bool ItemValue(HudLayoutSnapshot layout, string key, string kind)
        {
            if (!layout.ItemSettings.TryGetValue(key, out var setting)) return true;
            switch (kind)
            {
                case ItemAvailable: return setting.AvailableAlert;
                case ItemCompletion: return setting.CompletionAlert;
                default: return setting.Show;
            }
        }

        public static bool WidgetEnabled(HudLayoutSnapshot layout, string key)
        {
            if (layout.Widgets.TryGetValue(key, out var widget)) return widget.Enabled;
            return HudWidgetRegistry.Find(key)?.EnabledByDefault == true;
        }

        public static void Choice(Utf8JsonWriter w, string title, string kind, string key, string value, params (string Value, string Label)[] choices)
        {
            w.WriteStartObject();
            w.WriteString("type", "choice");
            if (title != null) w.WriteString("title", UiText.Get(title));
            Set(w, kind, key);
            w.WriteString("value", value);
            w.WriteStartArray("choices");
            foreach (var choice in choices) Pair(w, choice.Value, UiText.Get(choice.Label));
            w.WriteEndArray();
            w.WriteEndObject();
        }

        public static void Range(Utf8JsonWriter w, string title, string kind, int value, int min, int max, int step, string format, string last)
        {
            w.WriteStartObject();
            w.WriteString("type", "range");
            if (title != null) w.WriteString("title", UiText.Get(title));
            Set(w, kind, null);
            w.WriteNumber("value", value);
            w.WriteNumber("min", min);
            w.WriteNumber("max", max);
            w.WriteNumber("step", step);
            w.WriteString("format", format);
            w.WriteString("last", last);
            w.WriteEndObject();
        }

        public static void Set(Utf8JsonWriter w, string kind, string key)
        {
            w.WriteStartObject("set");
            w.WriteString("kind", kind);
            if (key != null) w.WriteString("key", key);
            w.WriteEndObject();
        }

        public static void Pair(Utf8JsonWriter w, string value, string label)
        {
            w.WriteStartArray();
            w.WriteStringValue(value);
            w.WriteStringValue(label);
            w.WriteEndArray();
        }

        private static void WriteFeature(Utf8JsonWriter w, PanelFeature feature, HudLayoutSnapshot layout)
        {
            w.WriteStartObject();
            w.WriteString("id", feature.Id);
            w.WriteString("title", UiText.Get(feature.Title));
            w.WriteString("desc", UiText.Get(feature.Description));
            if (feature.Detail != null) w.WriteString("detail", UiText.Get(feature.Detail));
            if (PanelPictures.Has(feature.Id)) w.WriteBoolean("picture", true);
            if (feature.Switch != null)
            {
                Set(w, feature.SwitchKind, feature.Id);
                w.WriteBoolean("value", feature.IsOn(layout));
            }

            w.WriteStartArray("options");
            feature.Options?.Invoke(w, layout);
            w.WriteEndArray();
            w.WriteEndObject();
        }

        private static PanelFeature Widget(
            string category,
            string key,
            string title,
            string description,
            Action<Utf8JsonWriter, HudLayoutSnapshot> options,
            string detail = null) =>
            new PanelFeature
            {
                Id = key,
                Category = category,
                Title = title,
                Description = description,
                Detail = detail,
                SwitchKind = "widget",
                IsOn = layout => WidgetEnabled(layout, key),
                Switch = value => SettingsEdit.SetWidgetEnabled(key, value),
                Options = options
            };

        private static PanelFeature Flag(
            string key,
            string title,
            string description,
            Func<HudLayoutSnapshot, bool> isOn,
            Func<bool, SettingsEdit> set,
            Action<Utf8JsonWriter, HudLayoutSnapshot> options = null,
            string detail = null,
            string category = "units") =>
            new PanelFeature
            {
                Id = key,
                Category = category,
                Title = title,
                Description = description,
                Detail = detail,
                SwitchKind = "flag",
                IsOn = isOn,
                Switch = set,
                Options = options
            };

        private static void PlaceChoice(Utf8JsonWriter w, string kind, string value) =>
            Choice(w, "Where to show", kind, null, value,
                (MalcoPreferenceValues.AbilityPlaceUnit, "Above units"),
                (MalcoPreferenceValues.AbilityPlaceSelection, "Selection panel"),
                (MalcoPreferenceValues.AbilityPlaceBoth, "Both"));

        private static void SizeChoice(Utf8JsonWriter w, string title, string key, string value) =>
            Choice(w, title, "icon-size", key, value,
                (MalcoPreferenceValues.IconSmall, "Small"),
                (MalcoPreferenceValues.IconMedium, "Medium"),
                (MalcoPreferenceValues.IconLarge, "Large"));

        private static void IconSize(Utf8JsonWriter w, string key, string value) => SizeChoice(w, "Icon size", key, value);

        private static void NumberSize(Utf8JsonWriter w, HudLayoutSnapshot layout) =>
            SizeChoice(w, "Number size", ResourceWorkersKey, layout.ResourceWorkerIconSize);

        private static void Items(Utf8JsonWriter w, HudLayoutSnapshot layout, string title, string kind, ItemSource source) =>
            RaceItems(w, title, kind, Races, race =>
            {
                foreach (var group in SelectGroups(TechTreeCatalog.GetRaceCatalog(race), source))
                {
                    ItemGroup(w, group.Key.Length > 0 ? UiText.GameName(group.Key) : null,
                        group.Select(item => (item.Key, item.Name, ItemValue(layout, item.Key, kind))));
                }
            });

        private static void Toggles(Utf8JsonWriter w, string title, string kind, IEnumerable<(Race Race, string Key, string Name, bool On)> entries) =>
            RaceItems(w, title, kind, entries.Select(entry => entry.Race).Distinct(), race =>
                ItemGroup(w, null, entries.Where(entry => entry.Race == race).Select(entry => (entry.Key, entry.Name, entry.On))));

        private static void RaceItems(Utf8JsonWriter w, string title, string kind, IEnumerable<Race> races, Action<Race> groups)
        {
            w.WriteStartObject();
            w.WriteString("type", "items");
            w.WriteString("title", UiText.Get(title));
            Set(w, kind, null);
            w.WriteStartArray("races");
            foreach (var race in races)
            {
                w.WriteStartObject();
                w.WriteString("label", UiText.Get(race.ToString()));
                w.WriteStartArray("groups");
                groups(race);
                w.WriteEndArray();
                w.WriteEndObject();
            }

            w.WriteEndArray();
            w.WriteEndObject();
        }

        private static void ItemGroup(Utf8JsonWriter w, string label, IEnumerable<(string Key, string Name, bool On)> items)
        {
            var korean = UiText.CurrentLanguage == MalcoPreferenceValues.Korean;
            w.WriteStartObject();
            if (label != null) w.WriteString("label", label);
            w.WriteStartArray("items");
            foreach (var item in items)
            {
                w.WriteStartArray();
                w.WriteStringValue(item.Key);
                w.WriteStringValue(UiText.GameName(item.Name));
                w.WriteBooleanValue(item.On);
                if (korean) w.WriteStringValue(item.Name);
                w.WriteEndArray();
            }

            w.WriteEndArray();
            w.WriteEndObject();
        }

        private static void SpellTimers(Utf8JsonWriter w, HudLayoutSnapshot layout) =>
            Toggles(w, "Spells to show", SpellTimer, SpellTimerKinds.Select(spell =>
                (spell.Race, SpellKey(spell.Kind), spell.Kind, !layout.HiddenSpellTimers.Contains(spell.Kind))));

        private static void BurrowedUnits(Utf8JsonWriter w, HudLayoutSnapshot layout) =>
            Toggles(w, "Units to show", BurrowedUnit, BurrowingUnitIds.Select(unitId =>
                (Race.Zerg, TechTreeItem.UnitKey(unitId), BwapiBroodWarTables.GetUnitName(unitId), !layout.HiddenBurrowedUnitIds.Contains(unitId))));

        private static SettingsEdit SpellTimerEdit(string key, bool value)
        {
            foreach (var spell in SpellTimerKinds)
            {
                if (SpellKey(spell.Kind) == key) return SettingsEdit.SetSpellTimerShown(spell.Kind, value);
            }

            return null;
        }

        private static SettingsEdit BurrowedUnitEdit(string key, bool value)
        {
            foreach (var unitId in BurrowingUnitIds)
            {
                if (TechTreeItem.UnitKey(unitId) == key) return SettingsEdit.SetBurrowedUnitShown(unitId, value);
            }

            return null;
        }

        private static void Abilities(Utf8JsonWriter w, HudLayoutSnapshot layout)
        {
            w.WriteStartObject();
            w.WriteString("type", "modes");
            w.WriteString("title", UiText.Get("What to show for each unit"));
            w.WriteStartArray("words");
            w.WriteStringValue(MalcoPreferenceValues.AbilityHidden);
            w.WriteStringValue(MalcoPreferenceValues.AbilityEnergy);
            w.WriteEndArray();
            w.WriteStartArray("races");
            foreach (var race in Races)
            {
                w.WriteStartObject();
                w.WriteString("label", UiText.Get(race.ToString()));
                w.WriteStartArray("units");
                foreach (var unit in AbilityCatalog.ForRace(race))
                {
                    var key = AbilityKey(unit.UnitId);
                    w.WriteStartObject();
                    w.WriteString("label", UiText.GameName(unit.Name));
                    w.WriteString("icon", key);
                    Set(w, "ability", key);
                    w.WriteString("value", AbilityMode(layout, unit.UnitId));
                    w.WriteStartArray("choices");
                    Pair(w, MalcoPreferenceValues.AbilityHidden, UiText.Get("Hidden"));
                    if (MalcoPreferenceValues.HasEnergy(unit)) Pair(w, MalcoPreferenceValues.AbilityEnergy, UiText.Get("Energy number"));
                    foreach (var ability in unit.Abilities)
                    {
                        w.WriteStartArray();
                        w.WriteStringValue(ability.Mode);
                        w.WriteStringValue(UiText.GameName(ability.Name));
                        w.WriteStringValue(AbilityIconKey(ability));
                        w.WriteEndArray();
                    }
                    w.WriteEndArray();
                    w.WriteEndObject();
                }

                w.WriteEndArray();
                w.WriteEndObject();
            }

            w.WriteEndArray();
            w.WriteEndObject();
        }

        // techdata.dat has rows only up to tech 43; Nuclear Strike's command icon is its weapon's row in weapons.dat.
        private static readonly Dictionary<int, int> WeaponOfTechWithoutRow = new Dictionary<int, int> { { 45, 31 } };

        public static string AbilityIconKey(UnitAbilityDefinition ability) =>
            WeaponOfTechWithoutRow.TryGetValue(ability.TechId, out var weapon)
                ? "weapon:" + weapon.ToString(CultureInfo.InvariantCulture)
                : ability.Mode;

        private static string AbilityKey(int unitId) => "unit:" + unitId.ToString(CultureInfo.InvariantCulture);

        private static string AbilityMode(HudLayoutSnapshot layout, int unitId) =>
            MalcoPreferenceValues.AbilityModeFor(unitId, layout.AbilityDisplayModes.TryGetValue(AbilityKey(unitId), out var mode) ? mode : null);
    }
}
