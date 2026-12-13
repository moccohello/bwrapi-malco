using System;
using System.Collections.Generic;
using Malco.Models;

namespace Malco.Data
{
    internal sealed class UnitEffectScratch
    {
        internal readonly ReusePool<UnitSpatialState> States = new ReusePool<UnitSpatialState>();
        internal readonly ReusePool<UnitEffect> Effects = new ReusePool<UnitEffect>();
        internal readonly ReusePool<CargoUnitCount> Cargo = new ReusePool<CargoUnitCount>();
        internal readonly List<UnitEffect> EffectBuffer = new List<UnitEffect>();
        internal readonly Dictionary<ulong, UnitSpatialState> ByUnit = new Dictionary<ulong, UnitSpatialState>();
        internal readonly Dictionary<ulong, UnitSpatialState> BurrowGroups = new Dictionary<ulong, UnitSpatialState>();

        public void Reset()
        {
            States.Reset();
            Effects.Reset();
            Cargo.Reset();
        }
    }

    internal static class UnitEffectProjector
    {
        internal const int StatusTimerFrames = 8;
        internal const int IrradiateTotalDamage = 250;
        internal const int IrradiateTotalTicks = 75;
        private const int DarkSwarmUnitId = 202;
        private const int DisruptionWebUnitId = 105;
        private const ulong BurrowEntity = 1UL << 62;
        private const ulong StormEntity = 1UL << 63;
        private static readonly Comparison<CargoUnitCount> ByUnitId =
            (left, right) => left.UnitId.CompareTo(right.UnitId);

        public static void Append(
            List<UnitSpatialState> states,
            ReadOnlySpan<FrameUnit> units,
            IReadOnlyList<StormArea> storms,
            int hiddenParasiteOwner,
            UnitEffectScratch scratch)
        {
            var byUnit = scratch.ByUnit;
            byUnit.Clear();
            for (var index = 0; index < states.Count; index++)
            {
                if (states[index].Handle != 0) byUnit.Add(states[index].Handle, states[index]);
            }

            var burrowGroups = scratch.BurrowGroups;
            burrowGroups.Clear();
            var effects = scratch.EffectBuffer;
            for (var index = 0; index < units.Length; index++)
            {
                var unit = units[index];
                if (!IsPresent(unit)) continue;

                FillEffects(unit, unit.Owner != hiddenParasiteOwner, effects, scratch.Effects);
                if (unit.Burrowed == true && unit.Race == Race.Zerg)
                {
                    var key = BurrowKey(unit);
                    if (!byUnit.TryGetValue(unit.Id, out var group) &&
                        !burrowGroups.TryGetValue(key, out group))
                    {
                        group = NewState(scratch, key, unit);
                        burrowGroups[key] = group;
                        states.Add(group);
                    }
                    AddBurrowedUnit(group, unit, scratch.Cargo);
                    MergeEffects(group, effects);
                    continue;
                }

                if (effects.Count == 0) continue;
                if (!byUnit.TryGetValue(unit.Id, out var state))
                {
                    state = NewState(scratch, unit.Id, unit);
                    state.Handle = unit.Id;
                    byUnit[unit.Id] = state;
                    states.Add(state);
                }
                MergeEffects(state, effects);
            }

            for (var index = 0; index < storms.Count; index++)
            {
                var storm = storms[index];
                var state = scratch.States.Next();
                state.Reset();
                state.Entity = StormEntity | storm.Id;
                state.MapX = storm.MapX;
                state.MapY = storm.MapY;
                var effect = scratch.Effects.Next();
                effect.Tech = TechIds.PsionicStorm;
                effect.Kind = "Psionic Storm";
                effect.RemainingFrames = storm.RemainingFrames;
                effect.RemainingDamage = null;
                state.Effects.Add(effect);
                states.Add(state);
            }
        }

        public static int DisplaySeconds(UnitEffect effect) => (effect.RemainingFrames + 23) / 24;

        private static ulong BurrowKey(FrameUnit unit) =>
            BurrowEntity | ((ulong)(byte)unit.Owner << 32) | ((ulong)(ushort)unit.X << 16) | (ushort)unit.Y;

        private static void FillEffects(FrameUnit unit, bool parasiteShown, List<UnitEffect> effects, ReusePool<UnitEffect> pool)
        {
            effects.Clear();
            AddStatus(effects, pool, TechIds.Lockdown, "Lockdown", unit.LockdownTimer);
            AddStatus(effects, pool, TechIds.StasisField, "Stasis Field", unit.StasisTimer);
            AddStatus(effects, pool, TechIds.Maelstrom, "Maelstrom", unit.MaelstromTimer);
            AddStatus(effects, pool, TechIds.DefensiveMatrix, "Defensive Matrix", unit.DefenseMatrixTimer);
            AddStatus(effects, pool, TechIds.Ensnare, "Ensnare", unit.EnsnareTimer);
            AddStatus(effects, pool, TechIds.Plague, "Plague", unit.PlagueTimer);
            if (parasiteShown) AddMark(effects, pool, TechIds.Parasite, "Parasite", unit.Parasited);
            AddMark(effects, pool, TechIds.OpticalFlare, "Optical Flare", unit.Blind);
            if (unit.IrradiateTimer is byte irradiate && irradiate != 0)
            {
                var effect = pool.Next();
                effect.Tech = TechIds.Irradiate;
                effect.Kind = "Irradiate";
                effect.RemainingFrames = irradiate * StatusTimerFrames;
                effect.RemainingDamage = unit.IsOrganic && !unit.IsBuilding
                    ? (IrradiateTotalDamage * irradiate + IrradiateTotalTicks - 1) / IrradiateTotalTicks
                    : (int?)null;
                effects.Add(effect);
            }
            if ((unit.UnitType == DarkSwarmUnitId || unit.UnitType == DisruptionWebUnitId) &&
                unit.RemoveTimer is ushort remove && remove != 0)
            {
                var swarm = unit.UnitType == DarkSwarmUnitId;
                var effect = pool.Next();
                effect.Tech = swarm ? TechIds.DarkSwarm : TechIds.DisruptionWeb;
                effect.Kind = swarm ? "Dark Swarm" : "Disruption Web";
                effect.RemainingFrames = remove;
                effect.RemainingDamage = null;
                effects.Add(effect);
            }
        }

        private static void AddStatus(List<UnitEffect> effects, ReusePool<UnitEffect> pool, int tech, string kind, byte? timer)
        {
            if (timer is byte ticks && ticks != 0)
            {
                var effect = pool.Next();
                effect.Tech = tech;
                effect.Kind = kind;
                effect.RemainingFrames = ticks * StatusTimerFrames;
                effect.RemainingDamage = null;
                effects.Add(effect);
            }
        }

        private static void AddMark(List<UnitEffect> effects, ReusePool<UnitEffect> pool, int tech, string kind, bool? on)
        {
            if (on != true) return;
            var effect = pool.Next();
            effect.Tech = tech;
            effect.Kind = kind;
            effect.RemainingFrames = 0;
            effect.RemainingDamage = null;
            effects.Add(effect);
        }

        private static bool IsPresent(FrameUnit unit) =>
            !unit.PositionUnknown &&
            unit.Visible &&
            unit.Loaded != true &&
            unit.Transport == 0 &&
            (unit.HitPoints > 0 || unit.UnitType == DarkSwarmUnitId || unit.UnitType == DisruptionWebUnitId);

        private static UnitSpatialState NewState(UnitEffectScratch scratch, ulong entity, FrameUnit unit)
        {
            var state = scratch.States.Next();
            state.Reset();
            state.Entity = entity;
            state.UnitId = unit.UnitType;
            state.MapX = unit.X;
            state.MapY = unit.Y;
            state.HitPointsRaw = unit.HitPoints;
            return state;
        }

        private static void AddBurrowedUnit(UnitSpatialState group, FrameUnit unit, ReusePool<CargoUnitCount> pool)
        {
            var entries = group.BurrowedUnits;
            for (var index = 0; index < entries.Count; index++)
            {
                if (entries[index].UnitId != unit.UnitType) continue;
                entries[index].Count++;
                return;
            }

            var entry = pool.Next();
            entry.UnitId = unit.UnitType;
            entry.Count = 1;
            entries.Add(entry);
            entries.Sort(ByUnitId);
        }

        private static void MergeEffects(UnitSpatialState state, List<UnitEffect> effects)
        {
            for (var index = 0; index < effects.Count; index++)
            {
                var effect = effects[index];
                UnitEffect existing = null;
                for (var position = 0; position < state.Effects.Count; position++)
                {
                    if (state.Effects[position].Tech != effect.Tech) continue;
                    existing = state.Effects[position];
                    break;
                }

                if (existing == null)
                    state.Effects.Add(effect);
                else if (effect.RemainingFrames > existing.RemainingFrames)
                {
                    existing.RemainingFrames = effect.RemainingFrames;
                    existing.RemainingDamage = effect.RemainingDamage;
                }
            }
        }
    }
}
