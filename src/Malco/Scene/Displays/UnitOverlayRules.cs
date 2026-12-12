using System;
using Malco.Configuration.Models;
using Malco.Data;
using Malco.Models;

namespace Malco.Scene.Displays
{
    internal readonly struct AbilityMarks
    {
        public AbilityMarks(int? energy, int slots, int ready)
        {
            Energy = energy;
            Slots = slots;
            Ready = ready;
        }

        public int? Energy { get; }

        public int Slots { get; }

        public int Ready { get; }

        public bool IsEmpty => !Energy.HasValue && Ready == 0;

        public bool IsReady(int slot) => (Ready & (1 << slot)) != 0;
    }

    internal static class UnitOverlayRules
    {
        public static AbilityMarks OnUnit(GameSnapshot snapshot, UnitSpatialState state, HudDisplayPreferences preferences) =>
            preferences.AbilitiesOnUnits ? Marks(snapshot, state, preferences) : default;

        public static AbilityMarks InSelection(GameSnapshot snapshot, UnitSpatialState state, HudDisplayPreferences preferences) =>
            preferences.AbilitiesInSelection ? Marks(snapshot, state, preferences) : default;

        private static AbilityMarks Marks(GameSnapshot snapshot, UnitSpatialState state, HudDisplayPreferences preferences)
        {
            var choice = preferences.Abilities(state.UnitId);
            var ready = 0;
            for (var slot = 0; slot < choice.Techs.Count; slot++)
            {
                if (IsReady(snapshot, state, choice.Techs[slot])) ready |= 1 << slot;
            }

            return new AbilityMarks(choice.Energy ? state.ShownEnergy : null, choice.Techs.Count, ready);
        }

        public static bool HasMorphTarget(UnitSpatialState state, HudDisplayPreferences preferences)
        {
            if (!preferences.ShowMorphTargetIcons || state.HitPointsRaw <= 0 ||
                !state.MorphTargetUnitId.HasValue) return false;
            var target = state.MorphTargetUnitId.Value;
            return state.UnitId == UnitIds.Egg
                ? target is UnitIds.Zergling or UnitIds.Hydralisk or UnitIds.Ultralisk or UnitIds.Drone or UnitIds.Overlord or
                  UnitIds.Mutalisk or UnitIds.Queen or UnitIds.Defiler or UnitIds.Scourge
                : state.UnitId == UnitIds.MutaliskCocoon && target is UnitIds.Guardian or UnitIds.Devourer;
        }

        public static int LarvaSeconds(UnitSpatialState state, HudDisplayPreferences preferences)
        {
            if (!preferences.ShowLarvaCountdown ||
                state.HitPointsRaw <= 0 || !SpawnsLarva(state) ||
                !state.LarvaRemainingFrames.HasValue || state.LarvaRemainingFrames.Value == 0 ||
                state.ConnectedLarvaCount >= 3)
                return 0;
            return (int)((state.LarvaRemainingFrames.Value + 23UL) / 24UL);
        }

        // A Lair or Hive in its morph keeps the Hatchery's larvae coming; a Hatchery not yet complete is a Drone's building and has none.
        private static bool SpawnsLarva(UnitSpatialState state) =>
            UnitIds.IsLarvaProducer(state.UnitId) && (state.UnitId != UnitIds.Hatchery || state.IsCompleted == true);

        public static bool HasCargo(UnitSpatialState state, HudDisplayPreferences preferences) =>
            preferences.ShowTransportCargo && state.Cargo != null && state.Cargo.Count != 0;

        public static bool HasBurrowed(UnitSpatialState state, HudDisplayPreferences preferences) =>
            preferences.ShowBurrowedUnits && state.BurrowedUnits != null && state.BurrowedUnits.Count != 0;

        public static bool HasEffects(UnitSpatialState state, HudDisplayPreferences preferences) =>
            preferences.ShowSpellTimers && state.Effects != null && state.Effects.Count != 0;

        private static bool IsReady(GameSnapshot snapshot, UnitSpatialState state, UnitAbilityDefinition ability)
        {
            if (!HasObservedCasterEligibility(state)) return false;
            if (ability.UsesEnergy &&
                (!state.Energy.HasValue || state.Energy.Value < snapshot.EnergyCostOf(ability.TechId)))
                return false;
            if (ability.RequiresResearch && !IsResearched(snapshot, ability.TechId)) return false;
            if ((ability.TechId == TechIds.CloakingField || ability.TechId == TechIds.PersonnelCloaking) &&
                state.IsCloaked != false)
                return false;
            if (ability.TechId == TechIds.SpiderMines && (!state.SpiderMineCount.HasValue || state.SpiderMineCount.Value == 0))
                return false;
            if (ability.TechId == TechIds.NuclearStrike &&
                (!state.CompletedNuclearMissileCount.HasValue || state.CompletedNuclearMissileCount.Value == 0))
                return false;
            return true;
        }

        private static bool IsResearched(GameSnapshot snapshot, int tech)
        {
            var upgrades = snapshot.Upgrades;
            for (var index = 0; index < upgrades.Count; index++)
            {
                var item = upgrades[index];
                if (item.IsComplete && item.Kind == TechTreeItemKind.Tech && item.Id == tech)
                    return true;
            }

            return false;
        }

        private static bool HasObservedCasterEligibility(UnitSpatialState state)
        {
            if (state.HitPointsRaw <= 0 ||
                state.IsCompleted != true ||
                state.IsLoaded != false ||
                state.OrderId == 41 ||
                state.LockdownTimer != 0 ||
                state.MaelstromTimer != 0 ||
                state.StasisTimer != 0)
                return false;
            if (state.IsPowered == false || (state.IsBuilding && state.IsPowered != true))
                return false;
            return state.IsBuilding || state.IsInterruptible == true;
        }
    }
}
