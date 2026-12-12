using System;
using System.Collections.Generic;
using Malco.Models;

namespace Malco.Data
{
    internal static partial class UpgradeAvailabilityPolicy
    {
        private static readonly Comparison<UpgradeState> ByCompletionThenName = (left, right) =>
        {
            var byCompletion = left.IsComplete.CompareTo(right.IsComplete);
            return byCompletion != 0 ? byCompletion : CompareNames(left, right);
        };

        private static readonly Comparison<UpgradeState> ByName = CompareNames;

        internal static void AppendNormalizedUpgradeStates(
            Race race,
            IReadOnlyList<UpgradeState> states,
            UpgradePolicyScratch scratch,
            List<UpgradeState> output)
        {
            var slots = scratch.Slots;
            slots.Clear();
            scratch.GroupIndex.Clear();
            for (var index = 0; index < states.Count; index++)
            {
                var state = states[index];
                if (!IsAllowedForRace(state, race) || IsNonResearchTech(state))
                {
                    continue;
                }

                var group = (state.Code, state.IsComplete);
                if (!scratch.GroupIndex.TryGetValue(group, out var slot))
                {
                    scratch.GroupIndex[group] = slots.Count;
                    slots.Add(state);
                }
                else if (state.SecondsRemainingPrecise > slots[slot].SecondsRemainingPrecise)
                {
                    slots[slot] = state;
                }
            }

            StableSort.Sort(slots, ByCompletionThenName);
            output.AddRange(slots);
        }

        internal static void AppendNormalizedAvailableUpgradeStates(
            Race race,
            IReadOnlyList<UpgradeState> states,
            IReadOnlyList<UpgradeState> knownStates,
            UpgradePolicyScratch scratch,
            List<UpgradeState> output)
        {
            BuildBlockedAvailableCodes(knownStates, scratch.Blocked);
            var slots = scratch.Slots;
            slots.Clear();
            scratch.CodeIndex.Clear();
            for (var index = 0; index < states.Count; index++)
            {
                var state = states[index];
                if (state.IsComplete || !state.IsAvailable)
                {
                    continue;
                }

                var code = state.Code;
                if (!IsAllowedForRace(state, race) ||
                    IsNonResearchTech(state) ||
                    scratch.Blocked.Contains(code))
                {
                    continue;
                }

                if (scratch.CodeIndex.TryGetValue(code, out var slot))
                {
                    slots[slot] = state;
                }
                else
                {
                    scratch.CodeIndex[code] = slots.Count;
                    slots.Add(state);
                }
            }

            StableSort.Sort(slots, ByName);
            output.AddRange(slots);
        }

        internal static void DistinctUpgradeStates(List<UpgradeState> states, UpgradePolicyScratch scratch)
        {
            scratch.Seen.Clear();
            var kept = 0;
            for (var index = 0; index < states.Count; index++)
            {
                var state = states[index];
                if (!scratch.Seen.Add((state.Code, state.IsComplete))) continue;

                states[kept++] = state;
            }

            states.RemoveRange(kept, states.Count - kept);
        }

        private static int CompareNames(UpgradeState left, UpgradeState right)
        {
            var byKind = KindOrder(left.Kind).CompareTo(KindOrder(right.Kind));
            if (byKind != 0) return byKind;
            var byName = string.CompareOrdinal(
                BwapiBroodWarTables.ResearchName(left.Kind, left.Id),
                BwapiBroodWarTables.ResearchName(right.Kind, right.Id));
            if (byName != 0) return byName;
            var bySuffix = left.ShowsLevel.CompareTo(right.ShowsLevel);
            return bySuffix != 0 || !left.ShowsLevel ? bySuffix : left.Level.CompareTo(right.Level);
        }

        private static int KindOrder(TechTreeItemKind kind) => kind switch
        {
            TechTreeItemKind.Unit => 0,
            TechTreeItemKind.Tech => 1,
            _ => 2
        };

        private static void BuildBlockedAvailableCodes(IReadOnlyList<UpgradeState> knownStates, HashSet<int> blocked)
        {
            blocked.Clear();
            for (var index = 0; index < knownStates.Count; index++)
            {
                var state = knownStates[index];
                if (state.IsInProgress ||
                    state.SecondsRemainingPrecise > 0d ||
                    state.SecondsRemaining > 0 ||
                    (state.IsComplete && IsAtMaxLevel(state)))
                {
                    blocked.Add(state.Code);
                }
            }
        }

        private static bool IsAtMaxLevel(UpgradeState state) => state.Kind switch
        {
            TechTreeItemKind.Tech => state.Level >= 1,
            TechTreeItemKind.Upgrade => state.Level >= state.MaxLevel,
            _ => false
        };

        private static bool IsAllowedForRace(UpgradeState state, Race race)
        {
            if (race == Race.Unknown)
            {
                return true;
            }
            if (UpgradeOpportunityRaceByCode.TryGetValue(state.Code, out var stateRace))
            {
                return stateRace == race;
            }
            return !IsCanonicalBwapiId(state);
        }

        private static bool IsNonResearchTech(UpgradeState state) =>
            state.Kind == TechTreeItemKind.Tech && NonResearchTechTypeIds.Contains(state.Id);

        private static bool IsCanonicalBwapiId(UpgradeState state) => state.Kind switch
        {
            TechTreeItemKind.Upgrade => state.Id >= 0 && state.Id <= BwapiBroodWarTables.UpgradeTypeLastDataIndex,
            TechTreeItemKind.Tech => state.Id >= 0 && state.Id <= BwapiBroodWarTables.TechTypeLastDataIndex,
            _ => true
        };
    }
}
