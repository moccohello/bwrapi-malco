using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Malco;
using Malco.Configuration;
using Malco.Configuration.Models;
using Malco.Data;
using Malco.Models;
using Malco.Scene.Displays;
using Malco.Settings.Contracts;
using Malco.Settings.Controller;
using Xunit;

namespace Malco.ContractTests
{
    public sealed class MorphTargetContractTests
    {
        [Theory]
        [InlineData(36, 37)]
        [InlineData(36, 38)]
        [InlineData(36, 39)]
        [InlineData(36, 41)]
        [InlineData(36, 42)]
        [InlineData(36, 43)]
        [InlineData(36, 45)]
        [InlineData(36, 46)]
        [InlineData(36, 47)]
        [InlineData(59, 44)]
        [InlineData(59, 62)]
        public void MapsSupportedSdkBuildTypes(int sourceTypeId, int targetTypeId)
        {
            var mapped = MapAndProject(sourceTypeId, (ushort?)targetTypeId);
            Assert.Equal((int?)targetTypeId, mapped.MorphTargetUnitId);
            Assert.True(UnitOverlayRules.HasMorphTarget(mapped, Preferences()));
        }

        [Theory]
        [InlineData(36, 0)]
        [InlineData(36, 228)]
        [InlineData(59, 0)]
        [InlineData(59, 42)]
        [InlineData(59, 228)]
        public void PreservesRawUnknownOrInvalidBuildTypeButShowsNoMorphTarget(int sourceTypeId, int rawTargetId)
        {
            var mapped = MapAndProject(sourceTypeId, (ushort?)rawTargetId);

            Assert.Equal((int?)rawTargetId, mapped.MorphTargetUnitId);
            Assert.False(UnitOverlayRules.HasMorphTarget(mapped, Preferences()));
        }

        [Theory]
        [InlineData(36)]
        [InlineData(59)]
        public void MissingBuildTypeRemainsUnknownAndShowsNoMorphTarget(int sourceTypeId)
        {
            var mapped = MapAndProject(sourceTypeId, null);

            Assert.Null(mapped.MorphTargetUnitId);
            Assert.False(UnitOverlayRules.HasMorphTarget(mapped, Preferences()));
        }

        [Fact]
        public void MorphIconPreferenceDefaultsRoundTripsAndControlsViewportDemand()
        {
            var layout = HudLayoutConfig.CreateDefault();
            DisableOtherSpatialOverlays(layout);
            var controller = new SettingsController(layout);
            var initial = controller.Capture();

            Assert.False(initial.ShowMorphTargetIcons);
            Assert.False(HudDisplayPreferences.FromLayout(initial).HasUnitSpatialOverlays);

            var shown = controller.ApplyEdit(SettingsEdit.SetMorphTargetIconsVisible(true));
            Assert.True(shown);
            var shownSnapshot = controller.Capture();
            Assert.True(shownSnapshot.ShowMorphTargetIcons);
            Assert.True(HudDisplayPreferences.FromLayout(shownSnapshot).HasUnitSpatialOverlays);

            var hidden = controller.ApplyEdit(SettingsEdit.SetMorphTargetIconsVisible(false));
            Assert.True(hidden);
            var hiddenSnapshot = controller.Capture();
            Assert.False(hiddenSnapshot.ShowMorphTargetIcons);
            var hiddenPreferences = HudDisplayPreferences.FromLayout(hiddenSnapshot);
            Assert.False(hiddenPreferences.ShowMorphTargetIcons);
            Assert.False(hiddenPreferences.HasUnitSpatialOverlays);
        }

        [Fact]
        public void Schema3WithoutMorphIconFlagLoadsEnabledAndPersistsTheExplicitChoice()
        {
            var temporaryDirectory = Path.Combine(
                Path.GetTempPath(),
                "Malco-Morph-Persistence-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temporaryDirectory);
            try
            {
                var path = Path.Combine(temporaryDirectory, "hud-layout.json");
                var oldSchema3Json = @"{
  ""SchemaVersion"": 3,
  ""Language"": ""en_US"",
  ""ShowLarvaCountdown"": false,
  ""ShowTransportCargo"": false,
  ""Widgets"": {
    ""units"": {
      ""Enabled"": false,
      ""X"": 77.0,
      ""Y"": 38.0,
      ""Width"": 640.0,
      ""Height"": 360.0
    }
  }
}";
                File.WriteAllText(path, oldSchema3Json);

                var loaded = new HudLayoutFileStore(path).Load();
                Assert.Equal(LayoutLoadStatus.Loaded, loaded.Status);
                Assert.True(loaded.Layout.ShowMorphTargetIcons);
                Assert.False(loaded.Layout.ShowLarvaCountdown);
                Assert.False(loaded.Layout.ShowTransportCargo);
                Assert.Equal("en_US", loaded.Layout.Language);
                Assert.False(loaded.Layout.Widgets["units"].Enabled);
                Assert.Equal(77d, loaded.Layout.Widgets["units"].X);
                Assert.Equal(640d, loaded.Layout.Widgets["units"].Width);

                var snapshot = HudLayoutSnapshot.FromLayout(loaded.Layout);
                Assert.True(snapshot.ShowMorphTargetIcons);
                var mutable = snapshot.ToMutable();
                mutable.ShowMorphTargetIcons = false;
                var save = new HudLayoutFileStore(path).Save(HudLayoutSnapshot.FromLayout(mutable));
                Assert.Equal(LayoutSaveStatus.Saved, save.Status);

                var reloaded = new HudLayoutFileStore(path).Load();
                Assert.Equal(LayoutLoadStatus.Loaded, reloaded.Status);
                Assert.False(reloaded.Layout.ShowMorphTargetIcons);
                Assert.False(reloaded.Layout.ShowLarvaCountdown);
                Assert.False(reloaded.Layout.ShowTransportCargo);
                Assert.Equal("en_US", reloaded.Layout.Language);
                Assert.False(reloaded.Layout.Widgets["units"].Enabled);
                Assert.Equal(77d, reloaded.Layout.Widgets["units"].X);
                Assert.Equal(640d, reloaded.Layout.Widgets["units"].Width);
            }
            finally
            {
                if (Directory.Exists(temporaryDirectory))
                {
                    Directory.Delete(temporaryDirectory, recursive: true);
                }
            }
        }

        [Fact]
        public void BrokenSettingsFileIsMovedAsideAndLaterSavesGoThrough()
        {
            var directory = Path.Combine(Path.GetTempPath(), "malco-broken-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var path = Path.Combine(directory, "hud-layout.json");
                File.WriteAllText(path, "{ not json");
                var store = new HudLayoutFileStore(path);

                var loaded = store.Load();
                Assert.Equal(LayoutLoadStatus.ResetToDefaults, loaded.Status);
                Assert.False(File.Exists(path));
                Assert.Equal("{ not json", File.ReadAllText(path + ".broken"));

                Assert.Equal(LayoutSaveStatus.Saved, store.Save(HudLayoutSnapshot.FromLayout(loaded.Layout)).Status);
                Assert.Equal(LayoutLoadStatus.Loaded, new HudLayoutFileStore(path).Load().Status);
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        private static UnitSpatialState MapAndProject(int sourceTypeId, ushort? buildTypeId) =>
            FrameFixtures.SpatialStates(FrameFixtures.Frame(new[] { Unit(sourceTypeId, buildTypeId) })).Single();

        private static FrameUnit Unit(int unitTypeId, ushort? buildTypeId)
        {
            return new FrameUnit
            {
                Owner = 0,
                UnitType = unitTypeId,
                BuildType = buildTypeId,
                HitPoints = 25600,
                Completed = false,
                Hallucination = false
            };
        }

        private static HudDisplayPreferences Preferences()
        {
            var layout = HudLayoutConfig.CreateDefault();
            DisableOtherSpatialOverlays(layout);
            layout.ShowMorphTargetIcons = true;
            return HudDisplayPreferences.FromLayout(HudLayoutSnapshot.FromLayout(layout));
        }

        private static void DisableOtherSpatialOverlays(HudLayoutConfig layout)
        {
            layout.ShowTransportCargo = false;
            layout.ShowLarvaCountdown = false;
            layout.ShowSpellTimers = false;
            layout.ShowBurrowedUnits = false;
            layout.ShowUnexploredTerrain = false;
            foreach (var key in layout.AbilityDisplayModes.Keys.ToArray())
            {
                layout.SetAbilityDisplayMode(key, MalcoPreferenceValues.AbilityHidden);
            }
        }
    }
}
