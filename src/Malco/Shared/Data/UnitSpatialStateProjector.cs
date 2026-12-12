using System;
using System.Collections.Generic;
using Malco.Models;

namespace Malco.Data
{
    internal sealed class UnitSpatialStateProjector
    {
        private static readonly Comparison<CargoUnitCount> ByUnitId =
            (left, right) => left.UnitId.CompareTo(right.UnitId);

        private readonly List<FrameUnit> _passengers = new List<FrameUnit>();
        private readonly List<CargoUnitCount> _cargo = new List<CargoUnitCount>();

        public UnitEffectScratch Scratch { get; } = new UnitEffectScratch();

        public void Build(
            List<FrameUnit> localUnits,
            int? nuclearMissiles,
            List<UnitSpatialState> output)
        {
            var units = localUnits;
            Scratch.Reset();
            output.Clear();
            _passengers.Clear();
            for (var index = 0; index < units.Count; index++)
            {
                if (units[index].Transport != 0) _passengers.Add(units[index]);
            }

            for (var index = 0; index < units.Count; index++)
            {
                var unit = units[index];
                if (unit.Hallucination == true || unit.PositionUnknown || unit.Transport != 0) continue;

                _cargo.Clear();
                if (IsTransportUnit(unit.UnitType) && _passengers.Count > 0)
                {
                    FillCargo(unit.Id);
                }

                var spellcaster = AbilityCatalog.Find(unit.UnitType) != null;
                var larvaProducer = unit.IsLarvaProducer;
                var morphContainer = unit.IsMorphContainer && unit.HitPoints > 0 && unit.Loaded != true;
                if (!spellcaster && !larvaProducer && !morphContainer && _cargo.Count == 0)
                {
                    continue;
                }

                var state = Scratch.States.Next();
                state.Reset();
                state.Handle = unit.Id;
                state.Entity = unit.Id;
                state.UnitId = unit.UnitType;
                state.MapX = unit.X;
                state.MapY = unit.Y;
                state.HitPointsRaw = unit.HitPoints;
                state.Energy = unit.Energy / 256;
                state.ShownEnergy = (unit.Energy + 255) / 256;
                state.IsBuilding = unit.IsBuilding;
                state.IsCompleted = unit.Completed;
                state.IsPowered = unit.Powered;
                state.IsInterruptible = unit.Interruptible;
                state.LockdownTimer = unit.LockdownTimer;
                state.MaelstromTimer = unit.MaelstromTimer;
                state.StasisTimer = unit.StasisTimer;
                state.IsLoaded = unit.Loaded;
                state.OrderId = unit.Order;
                state.IsCloaked = unit.Cloaked;
                state.SpiderMineCount = unit.SpiderMines;
                state.LarvaRemainingFrames = unit.LarvaRemainingFrames;
                state.ConnectedLarvaCount = unit.ConnectedLarvaCount;
                state.MorphTargetUnitId = unit.MorphTarget;
                state.CompletedNuclearMissileCount = nuclearMissiles;
                state.Cargo.AddRange(_cargo);
                output.Add(state);
            }
        }

        private void FillCargo(ulong transport)
        {
            foreach (var passenger in _passengers)
            {
                if (passenger.Transport != transport) continue;

                CargoUnitCount entry = null;
                for (var index = 0; index < _cargo.Count; index++)
                {
                    if (_cargo[index].UnitId != passenger.UnitType) continue;
                    entry = _cargo[index];
                    break;
                }

                if (entry == null)
                {
                    entry = Scratch.Cargo.Next();
                    entry.UnitId = passenger.UnitType;
                    entry.Count = 0;
                    _cargo.Add(entry);
                }

                entry.Count++;
            }

            _cargo.Sort(ByUnitId);
        }

        private static bool IsTransportUnit(int unitId)
        {
            return unitId is UnitIds.Dropship or UnitIds.Overlord or UnitIds.Shuttle;
        }
    }
}
