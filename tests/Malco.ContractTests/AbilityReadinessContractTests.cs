using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Malco.Configuration.Models;
using Malco.Data;
using Malco.Models;
using Malco.Scene.Displays;
using Xunit;

namespace Malco.ContractTests
{
    public sealed class AbilityReadinessContractTests
    {
        [Fact]
        public void MapperAndProjectorPreserveUnavailableReadinessFacts()
        {
            var sourceUnit = SemanticUnit(
                8,
                energy: 25,
                completed: null,
                powered: null,
                interruptible: null,
                loaded: null,
                cloaked: null,
                lockdownTimer: null,
                maelstromTimer: null,
                stasisTimer: null,
                spiderMineCount: null);
            var state = FrameFixtures.SpatialStates(FrameFixtures.Frame(new[] { sourceUnit })).Single();

            Assert.Null(state.IsCompleted);
            Assert.Null(state.IsPowered);
            Assert.Null(state.IsInterruptible);
            Assert.Null(state.IsLoaded);
            Assert.Null(state.IsCloaked);
            Assert.Null(state.LockdownTimer);
            Assert.Null(state.MaelstromTimer);
            Assert.Null(state.StasisTimer);
            Assert.Null(state.SpiderMineCount);
            Assert.Null(state.CompletedNuclearMissileCount);
        }

        [Fact]
        public void ScannerSweepRequiresConfirmedCompletionAndPower()
        {
            Assert.True(Ready(SemanticUnit(107, energy: 50, powered: true), 4, researched: false));
            Assert.False(Ready(SemanticUnit(107, energy: 50, powered: false), 4, researched: false));
            Assert.False(Ready(SemanticUnit(107, energy: 50, powered: null), 4, researched: false));
            Assert.False(Ready(SemanticUnit(107, energy: 50, completed: null, powered: true), 4, researched: false));
        }

        [Fact]
        public void CasterReadinessRequiresKnownUnblockedCommandState()
        {
            Assert.True(Ready(SemanticUnit(8, energy: 25), 9));
            Assert.False(Ready(SemanticUnit(8, energy: 25, completed: null), 9));
            Assert.False(Ready(SemanticUnit(8, energy: 25, interruptible: null), 9));
            Assert.False(Ready(SemanticUnit(8, energy: 25, loaded: null), 9));
            Assert.False(Ready(SemanticUnit(8, energy: 25, lockdownTimer: null), 9));
            Assert.False(Ready(SemanticUnit(8, energy: 25, maelstromTimer: 1), 9));
            Assert.False(Ready(SemanticUnit(8, energy: 25, stasisTimer: null), 9));
            Assert.False(Ready(SemanticUnit(8, energy: 25, orderId: 41), 9));
            Assert.False(Ready(SemanticUnit(8, energy: 25, hitPointsRaw: 0), 9));
        }

        [Fact]
        public void CloakingFieldIsReadyOnlyWhenTheUnitIsKnownNotCloaked()
        {
            Assert.True(Ready(SemanticUnit(8, energy: 25, cloaked: false), 9));
            Assert.False(Ready(SemanticUnit(8, energy: 25, cloaked: true), 9));
            Assert.False(Ready(SemanticUnit(8, energy: 25, cloaked: null), 9));
        }

        [Fact]
        public void MineReadinessRequiresAmmoAndSiegeModeIsNoChoice()
        {
            Assert.True(Ready(SemanticUnit(2, energy: null, spiderMineCount: 3), 3));
            Assert.False(Ready(SemanticUnit(2, energy: null, spiderMineCount: 0), 3));
            Assert.False(Ready(SemanticUnit(2, energy: null, spiderMineCount: null), 3));
            Assert.False(Ready(SemanticUnit(2, energy: null, spiderMineCount: 3), 3, researched: false));

            Assert.Null(AbilityCatalog.Find(5));
            var old = HudLayoutConfig.CreateDefault();
            old.AbilityDisplayModes["unit:5"] = "tech:5";
            Assert.DoesNotContain("unit:5", HudLayoutSnapshot.FromLayout(old).AbilityDisplayModes.Keys);
            Assert.True(Ready(SemanticUnit(45, energy: 150), 13));
        }

        [Fact]
        public void EachCasterTakesHiddenOrAnyMixOfEnergyAndItsTechs()
        {
            Assert.Equal("tech:7", MalcoPreferenceValues.AbilityModeFor(9, "tech:7"));
            Assert.Equal("energy,tech:6,tech:7", MalcoPreferenceValues.AbilityModeFor(9, "tech:7, ENERGY,tech:6,tech:6,tech:45"));
            Assert.Equal(MalcoPreferenceValues.AbilityHidden, MalcoPreferenceValues.AbilityModeFor(9, "tech:45"));

            var layout = HudLayoutConfig.CreateDefault();
            Assert.True(layout.SetAbilityDisplayMode("unit:9", "tech:7,energy"));
            Assert.Equal("energy,tech:7", layout.AbilityDisplayModes["unit:9"]);
            var choice = HudDisplayPreferences.FromLayout(HudLayoutSnapshot.FromLayout(layout)).Abilities(9);
            Assert.True(choice.Energy);
            Assert.Equal(new[] { 7 }, choice.Techs.Select(ability => ability.TechId));
            Assert.True(layout.SetAbilityDisplayMode("unit:9", MalcoPreferenceValues.AbilityHidden));
            Assert.True(HudDisplayPreferences.FromLayout(HudLayoutSnapshot.FromLayout(layout)).Abilities(9).IsHidden);
        }

        [Fact]
        public void MarksHoldTheEnergyAndEveryReadyChosenTech()
        {
            var state = FrameFixtures.SpatialStates(FrameFixtures.Frame(new[] { SemanticUnit(9, energy: 120) })).Single();
            var snapshot = SnapshotWith(state, new[] { Researched(2) });
            var layout = new HudLayoutConfig();
            layout.AbilityDisplayModes["unit:9"] = "energy,tech:6,tech:2,tech:7";
            layout.AbilityDisplayPlace = MalcoPreferenceValues.AbilityPlaceUnit;
            var marks = UnitOverlayRules.OnUnit(snapshot, snapshot.UnitSpatialStates.Single(), HudDisplayPreferences.FromLayout(HudLayoutSnapshot.FromLayout(layout)));
            Assert.Equal(120, marks.Energy);
            Assert.Equal(3, marks.Slots);
            Assert.Equal(0b011, marks.Ready);
        }

        [Theory]
        [InlineData(true, 0b1)]
        [InlineData(false, 0b0)]
        public void ResearchReadFromTheFrameDecidesTheReadyMark(bool researched, int ready)
        {
            var frame = FrameFixtures.Frame(
                new[] { SemanticUnit(9, energy: 120) },
                techs: new[] { new FrameTech { Player = 0, TechType = 2, Researched = researched, Available = !researched } });
            var snapshot = FrameFixtures.Snapshot(frame);
            var layout = new HudLayoutConfig();
            layout.AbilityDisplayModes["unit:9"] = "energy,tech:2";
            var marks = UnitOverlayRules.OnUnit(snapshot, snapshot.UnitSpatialStates.Single(), HudDisplayPreferences.FromLayout(HudLayoutSnapshot.FromLayout(layout)));
            Assert.Equal(120, marks.Energy);
            Assert.Equal(ready, marks.Ready);
        }

        [Fact]
        public void NuclearStrikeRequiresAConfirmedCompletedMissileCountWithoutEnergyOrResearch()
        {
            Assert.True(Ready(
                    SemanticUnit(1, energy: null),
                    45,
                    researched: false,
                    includeMissileCount: true,
                    missileCount: 1));
            Assert.False(Ready(SemanticUnit(1, energy: null), 45));
            Assert.False(Ready(
                SemanticUnit(1, energy: null),
                45,
                researched: false,
                includeMissileCount: true,
                missileCount: 0));
        }

        [Fact]
        public void TurningReadinessOffHidesBothPlacesAndKeepsEachUnitsChoice()
        {
            var old = System.Text.Json.JsonSerializer.Deserialize("{}", Malco.Configuration.HudLayoutJson.Default.HudLayoutConfig);
            Assert.True(old.ShowAbilityReadiness);

            var layout = HudLayoutConfig.CreateDefault();
            layout.AbilityDisplayPlace = MalcoPreferenceValues.AbilityPlaceBoth;
            layout.ShowAbilityReadiness = false;
            var preferences = HudDisplayPreferences.FromLayout(HudLayoutSnapshot.FromLayout(layout));

            Assert.False(preferences.AbilitiesOnUnits);
            Assert.False(preferences.AbilitiesInSelection);
            Assert.True(preferences.Abilities(9).Energy);
        }

        [Fact]
        public void EnergyModeOnAUnitWithoutManaReadsAsHidden()
        {
            Assert.Equal(MalcoPreferenceValues.AbilityHidden, MalcoPreferenceValues.AbilityModeFor(5, MalcoPreferenceValues.AbilityEnergy));
            Assert.Equal(MalcoPreferenceValues.AbilityEnergy, MalcoPreferenceValues.AbilityModeFor(1, MalcoPreferenceValues.AbilityEnergy));
        }

        private static bool Ready(
            FrameUnit unit,
            int techId,
            bool researched = true,
            bool includeMissileCount = false,
            uint missileCount = 0)
        {
            var counts = includeMissileCount
                ? new[] { new FrameUnitCount { Player = 0, UnitType = 14, Completed = missileCount } }
                : Array.Empty<FrameUnitCount>();
            var state = FrameFixtures.SpatialStates(FrameFixtures.Frame(new[] { unit }, counts: counts)).Single();
            var upgrades = researched ? new[] { Researched(techId) } : Array.Empty<UpgradeState>();
            var snapshot = SnapshotWith(state, upgrades);
            var layout = new HudLayoutConfig();
            layout.AbilityDisplayModes["unit:" + unit.UnitType] = "tech:" + techId;
            layout.AbilityDisplayPlace = MalcoPreferenceValues.AbilityPlaceUnit;
            return UnitOverlayRules.OnUnit(
                snapshot,
                snapshot.UnitSpatialStates.Single(),
                HudDisplayPreferences.FromLayout(HudLayoutSnapshot.FromLayout(layout))).IsReady(0);
        }

        private static UpgradeState Researched(int tech) =>
            new UpgradeState { Kind = TechTreeItemKind.Tech, Id = tech, Level = 1, MaxLevel = 1, IsComplete = true };

        private static FrameUnit SemanticUnit(
            int unitId,
            int? energy,
            bool? completed = true,
            bool? powered = null,
            bool? interruptible = true,
            bool? loaded = false,
            byte orderId = 3,
            bool? cloaked = false,
            byte? lockdownTimer = 0,
            byte? maelstromTimer = 0,
            byte? stasisTimer = 0,
            byte? spiderMineCount = null,
            int hitPointsRaw = 25600)
        {
            return new FrameUnit
            {
                Owner = 0,
                UnitType = unitId,
                HitPoints = hitPointsRaw,
                Completed = completed,
                Hallucination = false,
                Energy = energy.HasValue ? energy.Value * 256 : (int?)null,
                Order = orderId,
                Cloaked = cloaked,
                Powered = powered,
                Loaded = loaded,
                Interruptible = interruptible,
                LockdownTimer = lockdownTimer,
                MaelstromTimer = maelstromTimer,
                StasisTimer = stasisTimer,
                SpiderMines = spiderMineCount
            };
        }

        private static GameSnapshot SnapshotWith(
            UnitSpatialState unit,
            IEnumerable<UpgradeState> upgrades = null)
        {
            return new GameSnapshot(
                true,
                Race.Terran,
                0,
                0,
                0,
                Array.Empty<UnitCount>(),
                Array.Empty<UnitCount>(),
                Array.Empty<GasWorkerGroup>(),
                Array.Empty<MineralWorkerGroup>(),
                upgrades ?? Array.Empty<UpgradeState>(),
                Array.Empty<UpgradeState>(),
                new[] { unit })
            {
                TechEnergyCost = FrameFixtures.TechEnergyCost
            };
        }
    }
}
