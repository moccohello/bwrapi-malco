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
    public sealed class LarvaCountdownContractTests
    {
        [Fact]
        public void MapsAllHatcheryTypesAndCountsLiveLarvaeForEachParent()
        {
            var projected = Project(
                Unit(131, 1, remainingTrainFrames: 73),
                Unit(132, 2, remainingTrainFrames: 41),
                Unit(133, 3, remainingTrainFrames: 19),
                Unit(35, 10, hasHatcheryParent: true, hatchery: 1),
                Unit(35, 11, hasHatcheryParent: true, hatchery: 1),
                Unit(35, 12, hasHatcheryParent: true, hatchery: 2),
                Unit(35, 13, hasHatcheryParent: true, hatchery: 3),
                Unit(35, 14, hasHatcheryParent: true, hatchery: 3),
                Unit(35, 15, hitPointsRaw: 0, hasHatcheryParent: true, hatchery: 3),
                Unit(35, 16, ownerId: 1, hasHatcheryParent: true, hatchery: 1),
                Unit(35, 17, isHallucination: true, hasHatcheryParent: true, hatchery: 2));

            var states = projected.ToDictionary(item => item.Entity);
            Assert.Equal(131, states[1].UnitId);
            Assert.Equal(132, states[2].UnitId);
            Assert.Equal(133, states[3].UnitId);
            Assert.Equal((uint?)73, states[1].LarvaRemainingFrames);
            Assert.Equal((uint?)41, states[2].LarvaRemainingFrames);
            Assert.Equal((uint?)19, states[3].LarvaRemainingFrames);
            Assert.Equal((int?)2, states[1].ConnectedLarvaCount);
            Assert.Equal((int?)1, states[2].ConnectedLarvaCount);
            Assert.Equal((int?)2, states[3].ConnectedLarvaCount);
        }

        [Fact]
        public void PreservesKnownZeroSeparatelyFromUnavailableLarvaFacts()
        {
            var knownZero = Project(
                Unit(131, 1, remainingTrainFrames: 0));
            var unknown = Project(
                Unit(131, 1, remainingTrainFrames: null),
                Unit(35, 18, hasHatcheryParent: null));

            var knownState = knownZero.Single(item => item.Entity == 1);
            var unknownState = unknown.Single(item => item.Entity == 1);
            Assert.Equal((uint?)0, knownState.LarvaRemainingFrames);
            Assert.Equal((int?)0, knownState.ConnectedLarvaCount);
            Assert.Null(unknownState.LarvaRemainingFrames);
            Assert.Null(unknownState.ConnectedLarvaCount);
        }

        [Fact]
        public void UnknownLarvaHallucinationKeepsConnectedCountUnknown()
        {
            var projected = Project(
                Unit(131, 1, remainingTrainFrames: 30),
                Unit(35, 19, hasHatcheryParent: true, hatchery: 1),
                Unit(35, 20, isHallucination: null, hasHatcheryParent: true, hatchery: 1));

            var state = projected.Single(item => item.Entity == 1);
            Assert.Equal((uint?)30, state.LarvaRemainingFrames);
            Assert.Null(state.ConnectedLarvaCount);
        }

        [Fact]
        public void IncompleteHatcheryMorphStillCarriesAValidLarvaTimer()
        {
            var projected = Project(
                Unit(132, 1, isCompleted: false, remainingTrainFrames: 27));
            var state = projected.Single(item => item.Entity == 1);

            Assert.Equal((bool?)false, state.IsCompleted);
            Assert.Equal((uint?)27, state.LarvaRemainingFrames);
        }

        [Fact]
        public void LarvaSecondsRoundObservedFramesAndRespectsConnectionAndVisibility()
        {
            Assert.Equal(0, Seconds(131, 0, 0));
            Assert.Equal(1, Seconds(131, 1, 0));
            Assert.Equal(1, Seconds(131, 24, 0));
            Assert.Equal(2, Seconds(131, 25, 0));
            Assert.Equal(1, Seconds(131, 24, null));
            Assert.Equal(0, Seconds(131, null, 0));
            Assert.Equal(0, Seconds(131, 24, 3));
            Assert.Equal(0, Seconds(131, 24, 0, visible: false));
            Assert.Equal(0, UnitOverlayRules.LarvaSeconds(new UnitSpatialState
            {
                UnitId = 131,
                HitPointsRaw = 0,
                IsCompleted = true,
                LarvaRemainingFrames = 24,
                ConnectedLarvaCount = 1
            }, Preferences()));
        }

        [Theory]
        [InlineData(132)]
        [InlineData(133)]
        public void LarvaSecondsRemainAvailableWhileALairOrHiveMorphs(int unitId)
        {
            Assert.Equal(1, Seconds(unitId, 24, 1, completed: false));
        }

        [Fact]
        public void AHatcheryStillBeingBuiltShowsNoLarvaTimeWhateverItsTimerReads()
        {
            for (uint frames = 0; frames < 9; frames++) Assert.Equal(0, Seconds(131, frames, 0, completed: false));
            Assert.Equal(1, Seconds(131, 8, 0));
        }

        [Fact]
        public void LarvaVisibilityDefaultsRoundTripsAndControlsViewportDemand()
        {
            var layout = HudLayoutConfig.CreateDefault();
            layout.ShowTransportCargo = false;
            layout.ShowMorphTargetIcons = false;
            layout.ShowSpellTimers = false;
            layout.ShowBurrowedUnits = false;
            foreach (var key in layout.AbilityDisplayModes.Keys.ToArray())
            {
                layout.SetAbilityDisplayMode(key, MalcoPreferenceValues.AbilityHidden);
            }
            var controller = new SettingsController(layout);
            var initial = controller.Capture();

            Assert.True(initial.ShowLarvaCountdown);
            Assert.True(HudDisplayPreferences.FromLayout(initial).HasUnitSpatialOverlays);

            var hidden = controller.ApplyEdit(SettingsEdit.SetLarvaCountdownVisible(false));
            Assert.True(hidden);
            Assert.False(controller.Capture().ShowLarvaCountdown);
            var hiddenLayout = controller.Capture();
            var hiddenPreferences = HudDisplayPreferences.FromLayout(hiddenLayout);
            Assert.False(hiddenPreferences.ShowLarvaCountdown);
            Assert.False(hiddenPreferences.HasUnitSpatialOverlays);

            var shown = controller.ApplyEdit(SettingsEdit.SetLarvaCountdownVisible(true));
            Assert.True(shown);
            var shownSnapshot = controller.Capture();
            Assert.True(shownSnapshot.ShowLarvaCountdown);
            Assert.True(HudDisplayPreferences.FromLayout(shownSnapshot).HasUnitSpatialOverlays);
        }

        private static int Seconds(int unitId, uint? remainingFrames, int? connectedLarvaCount, bool visible = true, bool completed = true)
        {
            return UnitOverlayRules.LarvaSeconds(new UnitSpatialState
            {
                UnitId = unitId,
                HitPointsRaw = 25600,
                IsCompleted = completed,
                LarvaRemainingFrames = remainingFrames,
                ConnectedLarvaCount = connectedLarvaCount
            }, Preferences(visible));
        }

        private static HudDisplayPreferences Preferences(bool visible = true)
        {
            var layout = HudLayoutConfig.CreateDefault();
            layout.ShowLarvaCountdown = visible;
            layout.ShowTransportCargo = false;
            return HudDisplayPreferences.FromLayout(HudLayoutSnapshot.FromLayout(layout));
        }

        private static List<UnitSpatialState> Project(params FrameUnit[] units) =>
            FrameFixtures.SpatialStates(FrameFixtures.Frame(units));

        private static FrameUnit Unit(
            int unitId,
            ulong id,
            byte ownerId = 0,
            int hitPointsRaw = 25600,
            bool? isCompleted = true,
            bool? isHallucination = false,
            uint? remainingTrainFrames = null,
            bool? hasHatcheryParent = null,
            ulong hatchery = 0)
        {
            return new FrameUnit
            {
                Id = id,
                Owner = ownerId,
                UnitType = unitId,
                HitPoints = hitPointsRaw,
                Completed = isCompleted,
                Hallucination = isHallucination,
                LarvaFrames = remainingTrainFrames,
                HasHatcheryParent = hasHatcheryParent,
                Hatchery = hatchery
            };
        }
    }
}
