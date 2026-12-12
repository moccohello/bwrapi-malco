using System;
using System.Collections.Generic;
using System.Linq;
using Malco.Models;

namespace Malco.Data
{
    internal static partial class UpgradeAvailabilityPolicy
    {
        private static readonly HashSet<int> NonResearchTechTypeIds = new HashSet<int>
        {
            4,  // Scanner Sweep
            6,  // Defensive Matrix
            12, // Infestation
            14, // Dark Swarm
            18, // Parasite
            23, // Archon Warp
            28, // Dark Archon Meld
            29, // Feedback
            34, // Healing
            44, // None
            45  // Nuclear Strike
        };

        private static readonly UpgradeOpportunityRule[] UpgradeOpportunityRules =
        {
            new UpgradeOpportunityRule(true, 0, Race.Terran, UnitIds.EngineeringBay),
            new UpgradeOpportunityRule(true, 7, Race.Terran, UnitIds.EngineeringBay),
            new UpgradeOpportunityRule(true, 1, Race.Terran, UnitIds.Armory),
            new UpgradeOpportunityRule(true, 2, Race.Terran, UnitIds.Armory),
            new UpgradeOpportunityRule(true, 8, Race.Terran, UnitIds.Armory),
            new UpgradeOpportunityRule(true, 9, Race.Terran, UnitIds.Armory),
            new UpgradeOpportunityRule(true, 16, Race.Terran, UnitIds.Academy),
            new UpgradeOpportunityRule(true, 17, Race.Terran, new[] { UnitIds.Factory }, new[] { UnitIds.MachineShop }),
            new UpgradeOpportunityRule(true, 19, Race.Terran, UnitIds.ScienceFacility),
            new UpgradeOpportunityRule(true, 20, Race.Terran, new[] { UnitIds.ScienceFacility }, new[] { UnitIds.CovertOps }),
            new UpgradeOpportunityRule(true, 21, Race.Terran, new[] { UnitIds.ScienceFacility }, new[] { UnitIds.CovertOps }),
            new UpgradeOpportunityRule(true, 22, Race.Terran, new[] { UnitIds.Starport }, new[] { UnitIds.ControlTower }),
            new UpgradeOpportunityRule(true, 23, Race.Terran, new[] { UnitIds.ScienceFacility }, new[] { UnitIds.PhysicsLab }),
            new UpgradeOpportunityRule(true, 51, Race.Terran, UnitIds.Academy),
            new UpgradeOpportunityRule(true, 54, Race.Terran, new[] { UnitIds.Factory }, new[] { UnitIds.MachineShop }, new[] { UnitIds.Armory }),
            new UpgradeOpportunityRule(false, 0, Race.Terran, UnitIds.Academy),
            new UpgradeOpportunityRule(false, 1, Race.Terran, new[] { UnitIds.ScienceFacility }, new[] { UnitIds.CovertOps }),
            new UpgradeOpportunityRule(false, 2, Race.Terran, UnitIds.ScienceFacility),
            new UpgradeOpportunityRule(false, 3, Race.Terran, new[] { UnitIds.Factory }, new[] { UnitIds.MachineShop }),
            new UpgradeOpportunityRule(false, 5, Race.Terran, new[] { UnitIds.Factory }, new[] { UnitIds.MachineShop }),
            new UpgradeOpportunityRule(false, 7, Race.Terran, UnitIds.ScienceFacility),
            new UpgradeOpportunityRule(false, 8, Race.Terran, new[] { UnitIds.ScienceFacility }, new[] { UnitIds.PhysicsLab }),
            new UpgradeOpportunityRule(false, 9, Race.Terran, new[] { UnitIds.Starport }, new[] { UnitIds.ControlTower }),
            new UpgradeOpportunityRule(false, 10, Race.Terran, new[] { UnitIds.ScienceFacility }, new[] { UnitIds.CovertOps }),
            new UpgradeOpportunityRule(false, 24, Race.Terran, UnitIds.Academy),
            new UpgradeOpportunityRule(false, 30, Race.Terran, UnitIds.Academy),
            new UpgradeOpportunityRule(true, 3, Race.Zerg, UnitIds.EvolutionChamber),
            new UpgradeOpportunityRule(true, 10, Race.Zerg, UnitIds.EvolutionChamber),
            new UpgradeOpportunityRule(true, 11, Race.Zerg, UnitIds.EvolutionChamber),
            new UpgradeOpportunityRule(true, 4, Race.Zerg, UnitIds.Spire, UnitIds.GreaterSpire),
            new UpgradeOpportunityRule(true, 12, Race.Zerg, UnitIds.Spire, UnitIds.GreaterSpire),
            new UpgradeOpportunityRule(true, 24, Race.Zerg, UnitIds.Lair, UnitIds.Hive),
            new UpgradeOpportunityRule(true, 25, Race.Zerg, UnitIds.Lair, UnitIds.Hive),
            new UpgradeOpportunityRule(true, 26, Race.Zerg, UnitIds.Lair, UnitIds.Hive),
            new UpgradeOpportunityRule(true, 27, Race.Zerg, UnitIds.SpawningPool),
            new UpgradeOpportunityRule(true, 28, Race.Zerg, new[] { UnitIds.SpawningPool }, new[] { UnitIds.Hive }),
            new UpgradeOpportunityRule(true, 29, Race.Zerg, UnitIds.HydraliskDen),
            new UpgradeOpportunityRule(true, 30, Race.Zerg, UnitIds.HydraliskDen),
            new UpgradeOpportunityRule(true, 31, Race.Zerg, UnitIds.QueensNest),
            new UpgradeOpportunityRule(true, 32, Race.Zerg, UnitIds.DefilerMound),
            new UpgradeOpportunityRule(true, 52, Race.Zerg, UnitIds.UltraliskCavern),
            new UpgradeOpportunityRule(true, 53, Race.Zerg, UnitIds.UltraliskCavern),
            UpgradeOpportunityRule.UnitMorph(UnitIds.Lair, Race.Zerg, new[] { UnitIds.Hatchery }, new[] { UnitIds.SpawningPool }),
            UpgradeOpportunityRule.UnitMorph(UnitIds.Hive, Race.Zerg, new[] { UnitIds.Lair }, new[] { UnitIds.QueensNest }),
            new UpgradeOpportunityRule(false, 11, Race.Zerg, UnitIds.Hatchery, UnitIds.Lair, UnitIds.Hive),
            new UpgradeOpportunityRule(false, 13, Race.Zerg, UnitIds.QueensNest),
            new UpgradeOpportunityRule(false, 15, Race.Zerg, UnitIds.DefilerMound),
            new UpgradeOpportunityRule(false, 16, Race.Zerg, UnitIds.DefilerMound),
            new UpgradeOpportunityRule(false, 17, Race.Zerg, UnitIds.QueensNest),
            new UpgradeOpportunityRule(false, 32, Race.Zerg, new[] { UnitIds.HydraliskDen }, new[] { UnitIds.Lair, UnitIds.Hive }),
            new UpgradeOpportunityRule(true, 5, Race.Protoss, UnitIds.Forge),
            new UpgradeOpportunityRule(true, 13, Race.Protoss, UnitIds.Forge),
            new UpgradeOpportunityRule(true, 15, Race.Protoss, UnitIds.Forge),
            new UpgradeOpportunityRule(true, 6, Race.Protoss, UnitIds.CyberneticsCore),
            new UpgradeOpportunityRule(true, 14, Race.Protoss, UnitIds.CyberneticsCore),
            new UpgradeOpportunityRule(true, 33, Race.Protoss, UnitIds.CyberneticsCore),
            new UpgradeOpportunityRule(true, 34, Race.Protoss, UnitIds.CitadelOfAdun),
            new UpgradeOpportunityRule(true, 35, Race.Protoss, UnitIds.RoboticsSupportBay),
            new UpgradeOpportunityRule(true, 36, Race.Protoss, UnitIds.RoboticsSupportBay),
            new UpgradeOpportunityRule(true, 37, Race.Protoss, UnitIds.RoboticsSupportBay),
            new UpgradeOpportunityRule(true, 38, Race.Protoss, UnitIds.Observatory),
            new UpgradeOpportunityRule(true, 39, Race.Protoss, UnitIds.Observatory),
            new UpgradeOpportunityRule(true, 40, Race.Protoss, UnitIds.TemplarArchives),
            new UpgradeOpportunityRule(true, 41, Race.Protoss, UnitIds.FleetBeacon),
            new UpgradeOpportunityRule(true, 42, Race.Protoss, UnitIds.FleetBeacon),
            new UpgradeOpportunityRule(true, 43, Race.Protoss, UnitIds.FleetBeacon),
            new UpgradeOpportunityRule(true, 44, Race.Protoss, UnitIds.ArbiterTribunal),
            new UpgradeOpportunityRule(true, 47, Race.Protoss, UnitIds.FleetBeacon),
            new UpgradeOpportunityRule(true, 49, Race.Protoss, UnitIds.TemplarArchives),
            new UpgradeOpportunityRule(false, 19, Race.Protoss, UnitIds.TemplarArchives),
            new UpgradeOpportunityRule(false, 20, Race.Protoss, UnitIds.TemplarArchives),
            new UpgradeOpportunityRule(false, 21, Race.Protoss, UnitIds.ArbiterTribunal),
            new UpgradeOpportunityRule(false, 22, Race.Protoss, UnitIds.ArbiterTribunal),
            new UpgradeOpportunityRule(false, 25, Race.Protoss, UnitIds.FleetBeacon),
            new UpgradeOpportunityRule(false, 27, Race.Protoss, UnitIds.TemplarArchives),
            new UpgradeOpportunityRule(false, 31, Race.Protoss, UnitIds.TemplarArchives)
        };

        private static readonly Dictionary<int, Race> UpgradeOpportunityRaceByCode =
            UpgradeOpportunityRules
                .GroupBy(rule => rule.Code)
                .ToDictionary(group => group.Key, group => group.First().Race);

        internal static bool IsResearchTechTypeId(int techTypeId)
        {
            return !NonResearchTechTypeIds.Contains(techTypeId);
        }

        private sealed class UpgradeOpportunityRule
        {
            public static UpgradeOpportunityRule UnitMorph(int unitId, Race race, params int[][] requiredBuildingGroups)
            {
                return new UpgradeOpportunityRule(TechTreeItemKind.Unit, unitId, race, requiredBuildingGroups);
            }

            public UpgradeOpportunityRule(bool isUpgrade, int index, Race race, params int[] requiredBuildings)
                : this(isUpgrade, index, race, new[] { requiredBuildings })
            {
            }

            public UpgradeOpportunityRule(bool isUpgrade, int index, Race race, params int[][] requiredBuildingGroups)
                : this(isUpgrade ? TechTreeItemKind.Upgrade : TechTreeItemKind.Tech, index, race, requiredBuildingGroups)
            {
            }

            private UpgradeOpportunityRule(TechTreeItemKind kind, int index, Race race, int[][] requiredBuildingGroups)
            {
                Kind = kind;
                Index = index;
                Race = race;
                RequiredBuildingGroups = requiredBuildingGroups.Where(group => group.Length > 0).ToArray();
                Code = UpgradeState.CodeOf(kind, index);
                ProducerGroup = RequiredBuildingGroups.Length == 0
                    ? Array.Empty<int>()
                    : RequiredBuildingGroups[race == Race.Terran && RequiredBuildingGroups.Length > 1 ? 1 : 0];
            }

            public TechTreeItemKind Kind { get; }
            public int Index { get; }
            public Race Race { get; }
            public int[][] RequiredBuildingGroups { get; }
            public int Code { get; }
            public int[] ProducerGroup { get; }
        }
    }
}
