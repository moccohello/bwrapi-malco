using System;
using System.IO;
using Malco.Configuration;
using Malco.Configuration.Models;
using Xunit;

namespace Malco.ContractTests
{
    public sealed class LayoutMigrationContractTests : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), "malco-migration-" + Guid.NewGuid().ToString("N"));

        public LayoutMigrationContractTests()
        {
            Directory.CreateDirectory(_directory);
        }

        public void Dispose()
        {
            if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
        }

        [Fact]
        public void OldCountdownSettingsKeepTheirMeaning()
        {
            var layout = Load(@"{
  ""SchemaVersion"": 3,
  ""Language"": ""ko_KR"",
  ""CompletionDisplayMode"": ""countdown_10s"",
  ""CompletionCountdownSeconds"": 15,
  ""UnitIconSize"": ""small"",
  ""WorkerCountStyle"": ""white"",
  ""Widgets"": { ""workers"": { ""Enabled"": true, ""X"": 1130, ""Y"": 31.3, ""Width"": 142, ""Height"": 32 } },
  ""AbilityDisplayModes"": { ""unit:9"": ""tech:7"" },
  ""ShowSpellTimers"": true,
  ""HiddenSpellTimers"": [ ""Lockdown"" ],
  ""HiddenBurrowedUnitIds"": [ 37 ]
}");

            Assert.Equal(15, layout.CompletionCountdownSeconds);
            Assert.False(HudDisplayPreferences.FromLayout(HudLayoutSnapshot.FromLayout(layout)).ShowsWholeProgress);
            Assert.Equal(MalcoPreferenceValues.IconSmall, layout.UnitIconSize);
            Assert.Equal(MalcoPreferenceValues.WorkerCountWhite, layout.WorkerCountStyle);
            Assert.Equal("tech:7", layout.AbilityDisplayModes["unit:9"]);
            Assert.Equal(MalcoPreferenceValues.AbilityPlaceUnit, layout.AbilityDisplayPlace);
            Assert.Equal(MalcoPreferenceValues.AbilityPlaceUnit, layout.TargetHighlightPlace);
            Assert.True(HudDisplayPreferences.FromLayout(HudLayoutSnapshot.FromLayout(layout)).TargetsOnUnits);
            Assert.False(HudDisplayPreferences.FromLayout(HudLayoutSnapshot.FromLayout(layout)).TargetsInSelection);
            Assert.Equal(MalcoPreferenceValues.IconMedium, layout.GetIconSize(MalcoPreferenceValues.BurrowedIconsKey));
            Assert.Equal(1d, HudDisplayPreferences.FromLayout(HudLayoutSnapshot.FromLayout(layout)).BurrowedIconScale);
            Assert.True(layout.SetIconSize(MalcoPreferenceValues.BurrowedIconsKey, MalcoPreferenceValues.IconLarge));
            var sized = HudDisplayPreferences.FromLayout(HudLayoutSnapshot.FromLayout(layout));
            Assert.True(sized.BurrowedIconScale > 1d);
            Assert.Equal(1d, sized.CargoIconScale);
            Assert.False(layout.IsSpellTimerShown("Lockdown"));
            Assert.False(layout.IsBurrowedUnitShown(37));
            Assert.True(layout.IsBurrowedUnitShown(38));
            Assert.Equal(142d, layout.Widgets[HudWidgetRegistry.Workers].Width);
        }

        [Fact]
        public void WholeProgressModeBecomesTheStepAfterThirtySeconds()
        {
            var layout = Load(@"{ ""SchemaVersion"": 3, ""CompletionDisplayMode"": ""progress"", ""CompletionCountdownSeconds"": 10, ""Widgets"": { ""workers"": { ""Enabled"": true } } }");

            Assert.Equal(MalcoPreferenceValues.CompletionWholeProgressSeconds, layout.CompletionCountdownSeconds);
            Assert.True(HudDisplayPreferences.FromLayout(HudLayoutSnapshot.FromLayout(layout)).ShowsWholeProgress);
        }

        [Theory]
        [InlineData(MalcoPreferenceValues.IconMedium, MalcoPreferenceValues.IconLarge)]
        [InlineData(MalcoPreferenceValues.IconLarge, MalcoPreferenceValues.IconSmall)]
        [InlineData(MalcoPreferenceValues.IconSmall, MalcoPreferenceValues.IconMedium)]
        public void ChangingIconSizeKeepsHowManyTilesFit(string from, string to)
        {
            var layout = HudLayoutConfig.CreateDefault();
            layout.SetIconSize(HudWidgetRegistry.Units, from);
            var before = Tiles(layout.Widgets[HudWidgetRegistry.Units].Width, from);

            Assert.True(layout.SetIconSize(HudWidgetRegistry.Units, to));

            Assert.Equal(before, Tiles(layout.Widgets[HudWidgetRegistry.Units].Width, to));
        }

        [Fact]
        public void SavedFileHasOneCompletionValue()
        {
            var path = Path.Combine(_directory, "saved.json");
            var layout = HudLayoutConfig.CreateDefault();
            layout.CompletionCountdownSeconds = 20;
            new HudLayoutFileStore(path).Save(HudLayoutSnapshot.FromLayout(layout));

            var text = File.ReadAllText(path);
            Assert.DoesNotContain("CompletionDisplayMode", text, StringComparison.Ordinal);
            Assert.Equal(20, new HudLayoutFileStore(path).Load().Layout.CompletionCountdownSeconds);
        }

        [Theory]
        [InlineData(@"{ ""SchemaVersion"": 2, ""Widgets"": { ""workers"": { ""Enabled"": false } } }")]
        [InlineData(@"{ ""SchemaVersion"": 4, ""Widgets"": { ""workers"": { ""Enabled"": false } } }")]
        [InlineData("not json")]
        public void UnusableFileIsKeptAsideAndDefaultsStart(string json)
        {
            var path = Path.Combine(_directory, "hud-layout.json");
            File.WriteAllText(path, json);

            var loaded = new HudLayoutFileStore(path).Load();

            Assert.Equal(LayoutLoadStatus.ResetToDefaults, loaded.Status);
            Assert.False(File.Exists(path));
            Assert.Equal(json, File.ReadAllText(path + ".broken"));
        }

        [Theory]
        [InlineData(MalcoPreferenceValues.Korean)]
        [InlineData(MalcoPreferenceValues.English)]
        public void FileWithoutSchemaVersionIsReadAsCurrent(string language)
        {
            var layout = Load(@"{ ""Language"": """ + language + @""" }");

            Assert.Equal(language, layout.Language);
            Assert.Equal(HudLayoutConfig.CreateDefault().Widgets.Keys, layout.Widgets.Keys);
        }

        [Fact]
        public void FileOpenByAnotherReaderStillLoads()
        {
            var path = Path.Combine(_directory, "hud-layout.json");
            var layout = HudLayoutConfig.CreateDefault();
            layout.WorkerCountStyle = MalcoPreferenceValues.WorkerCountWhite;
            new HudLayoutFileStore(path).Save(HudLayoutSnapshot.FromLayout(layout));

            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var loaded = new HudLayoutFileStore(path).Load();

                Assert.Equal(LayoutLoadStatus.Loaded, loaded.Status);
                Assert.Equal(MalcoPreferenceValues.WorkerCountWhite, loaded.Layout.WorkerCountStyle);
            }
        }

        [Fact]
        public void NullListsAndEntriesReadAsEmpty()
        {
            var layout = Load(@"{
  ""SchemaVersion"": " + HudLayoutFileStore.CurrentSchemaVersion + @",
  ""Widgets"": { ""workers"": null, ""units"": { ""Enabled"": true, ""X"": 4, ""Y"": 4, ""Width"": 198, ""Height"": 98 } },
  ""ItemSettings"": { ""unit:0"": null },
  ""AbilityDisplayModes"": null,
  ""HiddenSpellTimers"": null,
  ""HiddenBurrowedUnitIds"": null
}");

            Assert.True(layout.Widgets.ContainsKey(HudWidgetRegistry.Workers));
            Assert.True(layout.Widgets[HudWidgetRegistry.Units].Enabled);
            Assert.True(layout.IsItemShown("unit:0"));
            layout.SetItemShown("unit:0", false);
            Assert.False(layout.IsItemShown("unit:0"));
            Assert.True(layout.IsSpellTimerShown("Lockdown"));
            Assert.True(layout.SetSpellTimerShown("Lockdown", false));
            Assert.True(layout.IsBurrowedUnitShown(37));
            Assert.True(layout.SetBurrowedUnitShown(37, false));
            var mode = MalcoPreferenceValues.AbilityModeFor(9, null) == MalcoPreferenceValues.AbilityHidden
                ? MalcoPreferenceValues.AbilityEnergy
                : MalcoPreferenceValues.AbilityHidden;
            Assert.True(layout.SetAbilityDisplayMode("unit:9", mode));

            var empty = Load(@"{ ""SchemaVersion"": " + HudLayoutFileStore.CurrentSchemaVersion + @", ""Widgets"": null, ""ItemSettings"": null }");
            Assert.Equal(HudLayoutConfig.CreateDefault().Widgets.Keys, empty.Widgets.Keys);
            Assert.True(empty.IsItemShown("unit:0"));
        }

        private HudLayoutConfig Load(string json)
        {
            var path = Path.Combine(_directory, "hud-layout.json");
            File.WriteAllText(path, json);
            var loaded = new HudLayoutFileStore(path).Load();
            Assert.Equal(LayoutLoadStatus.Loaded, loaded.Status);
            return loaded.Layout;
        }

        private static int Tiles(double width, string size)
        {
            var step = MalcoPreferenceValues.IconTileStep(size);
            return (int)Math.Floor((width - 2d * MalcoPreferenceValues.IconTileMargin + MalcoPreferenceValues.IconTileGap(size)) / step + 1e-9);
        }
    }
}
