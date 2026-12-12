using System;
using System.Linq;
using Malco.Data;
using Malco.Models;
using Xunit;

namespace Malco.ContractTests
{
    public sealed class GameplayAvailabilityContractTests
    {
        [Theory]
        [InlineData(false, false)]
        [InlineData(true, true)]
        [InlineData(null, true)]
        public void MapTechPermissionSurvivesPrerequisiteInference(bool? permission, bool expected)
        {
            var source = Source(Race.Terran,
                new[] { Unit(112) },
                techs: new[] { Tech(0, 0, false, permission, false, 0) });
            Assert.Equal(expected, Snapshot(source).AvailableUpgrades.Any(item => Is(item, TechTreeItemKind.Tech, 0)));
        }

        [Theory]
        [InlineData(0, 0, false)]
        [InlineData(1, 1, false)]
        [InlineData(1, 0, true)]
        [InlineData(null, 1, true)]
        public void MapUpgradeLimitSurvivesPrerequisiteInference(int? maxLevel, int level, bool expected)
        {
            var source = Source(Race.Terran,
                new[] { Unit(122), Unit(116) },
                upgrades: new[] { Upgrade(0, 0, (byte)level,
                    maxLevel.HasValue ? (byte?)maxLevel.Value : null, false, 0) });
            Assert.Equal(expected, Snapshot(source).AvailableUpgrades.Any(item => Is(item, TechTreeItemKind.Upgrade, 0)));
        }

        [Theory]
        [InlineData(false, true)]
        [InlineData(null, true)]
        [InlineData(true, false)]
        public void ForgeOpportunityDoesNotClaimUnconfirmedPowerIsReady(bool? powered, bool blocked)
        {
            var source = Source(Race.Protoss,
                new[] { Unit(166, powered: powered) });
            Assert.Equal(blocked, Snapshot(source).AvailableUpgrades.Single(item => Is(item, TechTreeItemKind.Upgrade, 5)).IsBlocked);
        }

        [Theory]
        [InlineData(0UL, true)]
        [InlineData(9UL, true)]
        [InlineData(2UL, false)]
        public void MachineShopRequiresAttachmentToItsOwnCompletedFactory(ulong attached, bool blocked)
        {
            var source = Source(Race.Terran,
                new[] { Unit(113, 1, addon: attached), Unit(120, 2) });
            Assert.Equal(blocked, Snapshot(source).AvailableUpgrades.Single(item => Is(item, TechTreeItemKind.Upgrade, 17)).IsBlocked);
        }

        [Fact]
        public void ASecondPoweredProducerKeepsOpportunityUsable()
        {
            var source = Source(Race.Protoss,
                new[] { Unit(166, powered: false), Unit(166, powered: true) });
            Assert.False(Snapshot(source).AvailableUpgrades.Single(item => Is(item, TechTreeItemKind.Upgrade, 5)).IsBlocked);
        }

        [Theory]
        [InlineData(false, true)]
        [InlineData(true, false)]
        public void ForgeRequiresOneProducerThatIsBothPoweredAndFree(bool idlePowered, bool blocked)
        {
            var source = Source(Race.Protoss,
                new[]
                {
                    Unit(166, powered: true, upgrading: true),
                    Unit(166, powered: idlePowered, upgrading: false)
                }, upgrades: new[] { Upgrade(0, 13, 0, 3, true, 24) });
            Assert.Equal(blocked, Snapshot(source).AvailableUpgrades.Single(item => Is(item, TechTreeItemKind.Upgrade, 5)).IsBlocked);
        }

        [Theory]
        [InlineData(false, true)]
        [InlineData(true, false)]
        public void MachineShopRequiresOneProducerThatIsBothAttachedAndFree(bool idleAttached, bool blocked)
        {
            var source = Source(Race.Terran,
                new[]
                {
                    Unit(113, 1, addon: 2),
                    Unit(120, 2, researching: true),
                    Unit(113, 3, addon: idleAttached ? 4UL : 0UL),
                    Unit(120, 4, researching: false)
                }, techs: new[] { Tech(0, 3, false, true, true, 24) });
            Assert.Equal(blocked, Snapshot(source).AvailableUpgrades.Single(item => Is(item, TechTreeItemKind.Upgrade, 17)).IsBlocked);
        }

        [Theory]
        [InlineData(75)]
        [InlineData(76)]
        public void ResearchAndUpgradeOrdersBlockProducerWhenOptionalActivityFactsAreUnknown(int order)
        {
            var source = Source(Race.Terran,
                new[] { Unit(112, researching: null, upgrading: null, order: order) });
            Assert.True(Snapshot(source).AvailableUpgrades.Single(item => Is(item, TechTreeItemKind.Upgrade, 16)).IsBlocked);
        }

        [Theory]
        [InlineData(null, false)]
        [InlineData(false, null)]
        public void UnconfirmedProducerActivityCannotBePresentedAsFree(bool? researching, bool? upgrading)
        {
            var source = Source(Race.Terran,
                new[] { Unit(112, researching: researching, upgrading: upgrading, order: 3) });
            Assert.True(Snapshot(source).AvailableUpgrades.Single(item => Is(item, TechTreeItemKind.Upgrade, 16)).IsBlocked);
        }

        [Theory]
        [InlineData(142, true)]
        [InlineData(139, false)]
        public void LairNeedsASpawningPool(int secondBuilding, bool offered)
        {
            var source = Source(Race.Zerg,
                new[] { Unit(131), Unit(secondBuilding) });
            Assert.Equal(offered, Snapshot(source).AvailableUpgrades.Any(item => Is(item, TechTreeItemKind.Unit, 132)));
        }

        [Theory]
        [InlineData(138, true)]
        [InlineData(136, false)]
        public void HiveNeedsAQueensNest(int secondBuilding, bool offered)
        {
            var source = Source(Race.Zerg,
                new[] { Unit(132), Unit(secondBuilding) });
            Assert.Equal(offered, Snapshot(source).AvailableUpgrades.Any(item => Is(item, TechTreeItemKind.Unit, 133)));
        }

        [Fact]
        public void TitanReactorIsResearchedAtTheScienceFacilityItself()
        {
            var source = Source(Race.Terran,
                new[] { Unit(116) });
            Assert.False(Snapshot(source).AvailableUpgrades.Single(item => Is(item, TechTreeItemKind.Upgrade, 19)).IsBlocked);
        }

        [Theory]
        [InlineData(164, true)]
        [InlineData(165, false)]
        public void PlasmaShieldsLevelTwoNeedsACyberneticsCore(int secondBuilding, bool offered)
        {
            var source = Source(Race.Protoss,
                new[] { Unit(166, powered: true), Unit(secondBuilding, powered: true) },
                upgrades: new[] { Upgrade(0, 15, 1, 3, false, 0) });
            Assert.Equal(offered, Snapshot(source).AvailableUpgrades.Any(item => Is(item, TechTreeItemKind.Upgrade, 15)));
        }

        [Fact]
        public void CompletedLevelAndRunningNextLevelAreBothShown()
        {
            var source = Source(Race.Terran,
                new[] { Unit(122) },
                upgrades: new[] { Upgrade(0, 0, 1, 3, true, 2400) });
            var upgrades = Snapshot(source).Upgrades.Where(item => Is(item, TechTreeItemKind.Upgrade, 0)).ToArray();
            Assert.Contains(upgrades, item => item.IsComplete && item.Level == 1);
            Assert.Contains(upgrades, item => item.IsInProgress && item.Level == 2);
        }

        private static GameSnapshot Snapshot(FrameSnapshot source) => FrameFixtures.Snapshot(source);

        private static bool Is(UpgradeState state, TechTreeItemKind kind, int id) => state.Kind == kind && state.Id == id;

        private static FrameSnapshot Source(
            Race race,
            FrameUnit[] units,
            FrameUpgrade[] upgrades = null,
            FrameTech[] techs = null,
            bool? unitsAvailable = true)
        {
            byte raceId = race == Race.Terran ? (byte)1 : race == Race.Protoss ? (byte)2 : (byte)0;
            return FrameFixtures.Frame(
                unitsAvailable == true ? units : null,
                raceId,
                upgrades,
                techs);
        }

        private static FrameTech Tech(
            int player, int type, bool? researched, bool? available, bool? inProgress, uint remaining) =>
            new FrameTech
            {
                Player = player, TechType = type, Researched = researched, Available = available,
                InProgress = inProgress, RemainingFrames = remaining
            };

        private static FrameUpgrade Upgrade(
            int player, int type, byte level, byte? maxLevel, bool inProgress, uint remaining) =>
            new FrameUpgrade
            {
                Player = player, UpgradeType = type, Level = level, MaxLevel = maxLevel,
                InProgress = inProgress, RemainingFrames = remaining
            };

        private static FrameUnit Unit(
            int type, ulong id = 0, bool? powered = null, ulong addon = 0,
            bool? researching = false, bool? upgrading = false, int order = 3) =>
            new FrameUnit
            {
                Id = id, UnitType = type, Completed = true, Powered = powered, Addon = addon,
                Researching = researching, Upgrading = upgrading, Order = order
            };
    }
}
