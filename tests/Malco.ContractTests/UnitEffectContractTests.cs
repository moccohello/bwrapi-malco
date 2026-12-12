using System;
using System.Collections.Generic;
using System.Linq;
using Malco.Configuration.Models;
using Malco.Data;
using Malco.Models;
using Malco.Scene.Displays;
using Xunit;

namespace Malco.ContractTests
{
    public sealed class UnitEffectContractTests
    {
        [Fact]
        public void EnemyUnitsNeedDetectionAndVisionWhileOwnUnitsAlwaysShow()
        {
            var units = new[]
            {
                SdkUnit(1, 0, 37, 100, 100, 0),
                SdkUnit(2, 1, 37, 200, 200, 0),
                SdkUnit(3, 1, 37, 300, 300, 1)
            };
            var frame = FrameFixtures.Frame(
                units,
                players: new[]
                {
                    new FramePlayer { Id = 0, Race = 1 },
                    new FramePlayer { Id = 1, Race = 1 }
                });
            new FramePerspective().Read(frame);

            Assert.True(units[0].Visible);
            Assert.False(units[1].Visible);
            // Without a known visibility grid the enemy is treated as unseen.
            Assert.False(units[2].Visible);

            var states = new List<UnitSpatialState>();
            FrameFixtures.AppendEffects(states, units, Array.Empty<StormArea>());
            var group = Assert.Single(states);
            Assert.Equal(37, Assert.Single(group.BurrowedUnits).UnitId);
        }

        [Fact]
        public void BurrowedZergOnTheSameSpotShareOneCountedMarker()
        {
            var states = new List<UnitSpatialState>();
            FrameFixtures.AppendEffects(
                states,
                new[]
                {
                    Burrowed(1, 37, 64, 64),
                    Burrowed(2, 37, 64, 64),
                    Burrowed(3, 103, 64, 64),
                    Burrowed(4, 37, 96, 64),
                    Burrowed(5, 13, 64, 64)
                },
                Array.Empty<StormArea>());

            Assert.Equal(2, states.Count);
            var stacked = states.Single(state => state.MapX == 64);
            Assert.Equal(new[] { "37x2", "103x1" }, stacked.BurrowedUnits.Select(item => item.UnitId + "x" + item.Count));
            Assert.True(UnitOverlayRules.HasBurrowed(stacked, Preferences()));
        }

        [Theory]
        [InlineData(75, 250)]
        [InlineData(30, 100)]
        [InlineData(1, 4)]
        public void IrradiateReportsRemainingDamageAndTime(byte timer, int damage)
        {
            var unit = Unit(1, 0, 0, 0);
            unit.IrradiateTimer = timer;
            var states = new List<UnitSpatialState> { new UnitSpatialState { Handle = 1, Entity = 1 } };
            FrameFixtures.AppendEffects(states, new[] { unit }, Array.Empty<StormArea>());
            var effect = Assert.Single(Assert.Single(states).Effects);
            Assert.Equal(TechIds.Irradiate, effect.Tech);
            Assert.Equal(damage, effect.RemainingDamage);
            Assert.Equal(timer * 8, effect.RemainingFrames);
        }

        [Fact]
        public void EffectsJoinAnExistingBadgeAndAddSpellAreas()
        {
            var vessel = new UnitSpatialState { Handle = 1, Entity = 1, UnitId = 9, Energy = 120 };
            var states = new List<UnitSpatialState> { vessel };
            var lockedDown = Unit(1, 9, 10, 10);
            lockedDown.LockdownTimer = 131;
            var swarm = Unit(2, 202, 50, 50);
            swarm.HitPoints = 0;
            swarm.RemoveTimer = 900;

            FrameFixtures.AppendEffects(
                states,
                new[] { lockedDown, swarm },
                new[] { new StormArea { Id = 7, MapX = 5, MapY = 6, RemainingFrames = 40 } });

            Assert.Equal(3, states.Count);
            Assert.Equal(TechIds.Lockdown, Assert.Single(vessel.Effects).Tech);
            var swarmEffect = Assert.Single(states.Single(state => state.Handle == 2).Effects);
            Assert.Equal((TechIds.DarkSwarm, 38), (swarmEffect.Tech, UnitEffectProjector.DisplaySeconds(swarmEffect)));
            var stormEffect = Assert.Single(states.Single(state => state.Handle == 0 && state.MapX == 5).Effects);
            Assert.Equal((TechIds.PsionicStorm, 2), (stormEffect.Tech, UnitEffectProjector.DisplaySeconds(stormEffect)));
        }

        [Fact]
        public void AnEffectOnlyBadgeFollowsItsUnit()
        {
            var ling = Unit(42, 37, 10, 10);
            ling.EnsnareTimer = 10;
            var states = new List<UnitSpatialState>();
            FrameFixtures.AppendEffects(states, new[] { ling }, Array.Empty<StormArea>());
            Assert.Equal(42UL, Assert.Single(states).Handle);
        }

        [Fact]
        public void IrradiateDamageIsShownOnlyForOrganicTargets()
        {
            var tank = Unit(1, 5, 0, 0);
            tank.IrradiateTimer = 75;
            var states = new List<UnitSpatialState> { new UnitSpatialState { Handle = 1, Entity = 1 } };
            FrameFixtures.AppendEffects(states, new[] { tank }, Array.Empty<StormArea>());
            Assert.Null(Assert.Single(Assert.Single(states).Effects).RemainingDamage);
        }

        private static FrameUnit Burrowed(ulong id, int unitId, int x, int y)
        {
            var unit = Unit(id, unitId, x, y);
            unit.Burrowed = true;
            return unit;
        }

        private static FrameUnit Unit(ulong id, int unitId, int x, int y)
        {
            return new FrameUnit
            {
                Id = id,
                UnitType = unitId,
                HitPoints = 2560,
                X = x,
                Y = y
            };
        }

        private static HudDisplayPreferences Preferences()
        {
            var layout = HudLayoutConfig.CreateDefault();
            layout.ShowSpellTimers = true;
            layout.ShowBurrowedUnits = true;
            return HudDisplayPreferences.FromLayout(HudLayoutSnapshot.FromLayout(layout));
        }

        // A burrowed unit is cloaked; detectedBy is the bitmask of players detecting it.
        private static FrameUnit SdkUnit(ulong id, byte owner, int unitTypeId, short x, short y, uint detectedBy) =>
            new FrameUnit
            {
                Id = id,
                Owner = owner,
                UnitType = unitTypeId,
                X = x,
                Y = y,
                HitPoints = 2560,
                Completed = true,
                Hallucination = false,
                Burrowed = true,
                RequiresDetection = true,
                DetectedBy = detectedBy
            };

    }
}
