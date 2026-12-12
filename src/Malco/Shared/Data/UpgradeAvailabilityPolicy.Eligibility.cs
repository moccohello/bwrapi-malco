using System;
using System.Collections.Generic;
using Malco.Models;

namespace Malco.Data
{
    internal sealed class UpgradePolicyScratch
    {
        internal readonly ReusePool<UpgradeState> States = new ReusePool<UpgradeState>();
        internal readonly HashSet<int> CompletedBuildings = new HashSet<int>();
        internal readonly Dictionary<int, int> CompletedLevels = new Dictionary<int, int>();
        internal readonly List<FrameUnit> Producers = new List<FrameUnit>();
        internal readonly HashSet<(int ParentType, ulong Addon)> AddonParents = new HashSet<(int, ulong)>();
        internal readonly HashSet<int> Blocked = new HashSet<int>();
        internal readonly Dictionary<int, int> CodeIndex = new Dictionary<int, int>();
        internal readonly Dictionary<(int Code, bool Complete), int> GroupIndex =
            new Dictionary<(int, bool), int>();
        internal readonly List<UpgradeState> Slots = new List<UpgradeState>();
        internal readonly HashSet<(int Code, bool Complete)> Seen = new HashSet<(int, bool)>();

        public void Reset() => States.Reset();
    }

    internal static partial class UpgradeAvailabilityPolicy
    {
        internal static void AppendPrerequisiteAvailableUpgradeStates(
            Race race,
            IReadOnlyList<UnitCount> buildingCounts,
            IReadOnlyList<UpgradeState> knownStates,
            FramePerspective perspective,
            FrameSnapshot frame,
            List<FrameUnit> localUnits,
            UpgradePolicyScratch scratch,
            List<UpgradeState> output)
        {
            var completedBuildings = scratch.CompletedBuildings;
            completedBuildings.Clear();
            for (var index = 0; index < buildingCounts.Count; index++)
            {
                var count = buildingCounts[index];
                if (count.CompletedCount > 0) completedBuildings.Add(count.UnitId);
            }

            if (completedBuildings.Count == 0)
            {
                return;
            }

            BuildCompletedUpgradeLevels(knownStates, scratch.CompletedLevels);
            var producers = scratch.Producers;
            producers.Clear();
            scratch.AddonParents.Clear();
            for (var index = 0; index < localUnits.Count; index++)
            {
                var unit = localUnits[index];
                if (unit.Completed == true && unit.IsBuilding &&
                    unit.Hallucination != true && !unit.IsLifted)
                {
                    producers.Add(unit);
                    if (unit.Addon != 0) scratch.AddonParents.Add((unit.UnitType, unit.Addon));
                }
            }

            for (var index = 0; index < UpgradeOpportunityRules.Length; index++)
            {
                var rule = UpgradeOpportunityRules[index];
                if (rule.Race != race || !HasRequiredBuildings(rule, completedBuildings)) continue;

                var state = BuildPrerequisiteAvailableUpgradeState(rule, completedBuildings, scratch, perspective, frame);
                if (state != null) output.Add(state);
            }
        }

        private static UpgradeState BuildPrerequisiteAvailableUpgradeState(
            UpgradeOpportunityRule rule,
            HashSet<int> completedBuildings,
            UpgradePolicyScratch scratch,
            FramePerspective perspective,
            FrameSnapshot frame)
        {
            if (rule.Kind == TechTreeItemKind.Tech && NonResearchTechTypeIds.Contains(rule.Index))
            {
                return null;
            }

            var level = 0;
            var displayLevel = 0;
            var maxLevel = 1;
            if (rule.Kind == TechTreeItemKind.Upgrade)
            {
                scratch.CompletedLevels.TryGetValue(rule.Index, out level);
                perspective.UpgradeMaxLevels.TryGetValue(rule.Index, out var mapMaxLevel);
                maxLevel = mapMaxLevel ?? FramePerspective.MaxRepeats(frame, rule.Index);
                if (level >= maxLevel)
                {
                    return null;
                }
                var nextLevel = level + 1;
                if (!HasUpgradeTierRequirement(rule, nextLevel, completedBuildings))
                {
                    return null;
                }
                displayLevel = level > 0 ? nextLevel : 0;
            }
            else if (rule.Kind == TechTreeItemKind.Unit && HasCompletedMorphTarget(rule, completedBuildings))
            {
                return null;
            }
            else if (rule.Kind == TechTreeItemKind.Tech &&
                     perspective.TechAvailability.TryGetValue(rule.Index, out bool? permitted) &&
                     permitted == false)
            {
                return null;
            }

            var state = scratch.States.Next();
            state.Kind = rule.Kind;
            state.Id = rule.Index;
            state.Level = displayLevel;
            state.MaxLevel = maxLevel;
            state.ProgressPercent = 0d;
            state.SecondsRemaining = 0;
            state.SecondsRemainingPrecise = 0d;
            state.IsComplete = false;
            state.IsInProgress = false;
            state.IsAvailable = true;
            state.IsBlocked = !HasUsableProducer(rule, scratch);
            return state;
        }

        private static bool HasUsableProducer(UpgradeOpportunityRule rule, UpgradePolicyScratch scratch)
        {
            var units = scratch.Producers;
            const int researchTechOrder = 75;
            const int upgradeOrder = 76;
            var producerTypes = rule.ProducerGroup;
            for (var index = 0; index < units.Count; index++)
            {
                var producer = units[index];
                if (Array.IndexOf(producerTypes, producer.UnitType) < 0 ||
                    producer.Researching != false || producer.Upgrading != false ||
                    producer.Order == researchTechOrder || producer.Order == upgradeOrder ||
                    (rule.Race == Race.Protoss && producer.Powered != true))
                {
                    continue;
                }

                if (rule.Race != Race.Terran || rule.RequiredBuildingGroups.Length < 2)
                {
                    return true;
                }

                foreach (var parentType in rule.RequiredBuildingGroups[0])
                {
                    if (scratch.AddonParents.Contains((parentType, producer.Id))) return true;
                }
            }

            return false;
        }

        private static bool HasCompletedMorphTarget(UpgradeOpportunityRule rule, HashSet<int> completedBuildings)
        {
            if (rule.Index == UnitIds.Lair)
            {
                return completedBuildings.Contains(UnitIds.Lair) || completedBuildings.Contains(UnitIds.Hive);
            }
            return completedBuildings.Contains(rule.Index);
        }

        private static void BuildCompletedUpgradeLevels(IReadOnlyList<UpgradeState> knownStates, Dictionary<int, int> levels)
        {
            levels.Clear();
            for (var index = 0; index < knownStates.Count; index++)
            {
                var state = knownStates[index];
                if (!state.IsComplete || state.Kind != TechTreeItemKind.Upgrade)
                {
                    continue;
                }
                if (!levels.TryGetValue(state.Id, out var current) || state.Level > current)
                {
                    levels[state.Id] = state.Level;
                }
            }
        }

        private static bool HasUpgradeTierRequirement(
            UpgradeOpportunityRule rule,
            int nextLevel,
            HashSet<int> completedBuildings)
        {
            if (nextLevel <= 1)
            {
                return true;
            }

            switch (rule.Index)
            {
                case 0: case 1: case 2: case 7: case 8: case 9:
                    return completedBuildings.Contains(UnitIds.ScienceFacility);
                case 3: case 4: case 10: case 11: case 12:
                    return completedBuildings.Contains(UnitIds.Hive) ||
                           (nextLevel == 2 && completedBuildings.Contains(UnitIds.Lair));
                case 5: case 13:
                    return completedBuildings.Contains(UnitIds.TemplarArchives);
                case 6: case 14:
                    return completedBuildings.Contains(UnitIds.FleetBeacon);
                case 15:
                    return completedBuildings.Contains(UnitIds.CyberneticsCore);
                default:
                    return false;
            }
        }

        private static bool HasRequiredBuildings(UpgradeOpportunityRule rule, HashSet<int> completedBuildings)
        {
            if (rule.RequiredBuildingGroups.Length == 0)
            {
                return false;
            }

            foreach (var group in rule.RequiredBuildingGroups)
            {
                var found = false;
                for (var index = 0; index < group.Length; index++)
                {
                    if (completedBuildings.Contains(group[index]))
                    {
                        found = true;
                        break;
                    }
                }

                if (!found) return false;
            }

            return true;
        }
    }
}
