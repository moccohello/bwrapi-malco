using System;
using System.Collections.Generic;
using Malco.Models;

namespace Malco.Data
{
    internal sealed class GameSnapshotMapper
    {
        private readonly FramePerspective _perspective = new FramePerspective();
        private readonly GasWorkerAssignmentProjector _gasWorkerProjector =
            new GasWorkerAssignmentProjector();
        private readonly MineralWorkerAssignmentProjector _mineralWorkerProjector =
            new MineralWorkerAssignmentProjector();
        private readonly UnitSpatialStateProjector _unitSpatialStateProjector =
            new UnitSpatialStateProjector();
        private readonly GameSnapshot _snapshot = new GameSnapshot();
        private readonly List<FrameUnit> _localUnits = new List<FrameUnit>();
        private readonly List<FrameUnit> _countableUnits = new List<FrameUnit>();
        private readonly List<FrameUnit> _mineralFields = new List<FrameUnit>();
        private readonly ReusePool<UnitCount> _unitCountPool = new ReusePool<UnitCount>();
        private readonly List<UpgradeState> _prerequisiteUpgrades = new List<UpgradeState>();
        private readonly Dictionary<int, int> _countIndexByUnitId = new Dictionary<int, int>();
        private readonly UpgradePolicyScratch _upgradeScratch = new UpgradePolicyScratch();

        public FramePerspective Perspective => _perspective;

        public void ResetSessionState()
        {
            _perspective.ResetSessionState();
            _mineralWorkerProjector.ResetSessionState();
        }

        public GameSnapshot Build(FrameSnapshot frame)
        {
            _perspective.Read(frame);
            var perspective = _perspective;
            var snapshot = _snapshot;
            ReadOnlySpan<FrameUnit> units = frame.Units;
            var player = perspective.PlayerId;
            var hasPerspectivePlayer = player >= 0;
            _unitCountPool.Reset();
            _upgradeScratch.Reset();
            _localUnits.Clear();
            _countableUnits.Clear();
            _mineralFields.Clear();
            for (var index = 0; index < units.Length; index++)
            {
                var unit = units[index];
                if (hasPerspectivePlayer && unit.Owner == player)
                {
                    _localUnits.Add(unit);
                    if (!IsAuxiliarySubunit(unit) && unit.Hallucination != true)
                    {
                        _countableUnits.Add(unit);
                    }
                }

                if (WorkerResourceSemantics.IsLiveMineralField(unit)) _mineralFields.Add(unit);
            }

            var countableUnits = _countableUnits;
            var race = perspective.Race;
            var workersTotal = 0;
            var workersIdle = 0;
            for (var index = 0; index < countableUnits.Count; index++)
            {
                var unit = countableUnits[index];
                if (!unit.IsWorker || !IsCompletedForPrerequisite(unit)) continue;

                workersTotal++;
                if (unit.Loaded != true && WorkerOrderSemantics.IsIdle(unit.Order)) workersIdle++;
            }

            var owned = 0;
            var unitCounts = snapshot.UnitCountList;
            BuildUnitCounts(countableUnits, false, unitCounts, ref owned);
            var buildingCounts = snapshot.BuildingCountList;
            BuildUnitCounts(countableUnits, true, buildingCounts, ref owned);
            _gasWorkerProjector.Build(
                countableUnits,
                snapshot.GasWorkerGroupList,
                out var gasWorkers);
            _mineralWorkerProjector.Build(
                countableUnits,
                _mineralFields,
                frame.GameFrame,
                gasWorkers,
                snapshot.MineralWorkerGroupList);
            _unitSpatialStateProjector.Build(
                _localUnits,
                perspective.NuclearMissiles,
                snapshot.UnitSpatialStateList);
            UnitEffectProjector.Append(
                snapshot.UnitSpatialStateList,
                units,
                perspective.Storms,
                frame.IsWatching ? -1 : frame.LocalPlayer,
                _unitSpatialStateProjector.Scratch);
            var races = snapshot.RaceList;
            OwnedTechnologyRacePolicy.Resolve(race, owned, races);
            var upgrades = snapshot.UpgradeList;
            upgrades.Clear();
            for (var index = 0; index < races.Count; index++)
            {
                UpgradeAvailabilityPolicy.AppendNormalizedUpgradeStates(
                    races[index],
                    perspective.Researches,
                    _upgradeScratch,
                    upgrades);
            }
            UpgradeAvailabilityPolicy.DistinctUpgradeStates(upgrades, _upgradeScratch);
            _prerequisiteUpgrades.Clear();
            if (perspective.HasReliableUpgradeState)
            {
                for (var index = 0; index < races.Count; index++)
                {
                    UpgradeAvailabilityPolicy.AppendPrerequisiteAvailableUpgradeStates(
                        races[index],
                        buildingCounts,
                        upgrades,
                        perspective,
                        frame,
                        _localUnits,
                        _upgradeScratch,
                        _prerequisiteUpgrades);
                }
            }
            var availableUpgrades = snapshot.AvailableUpgradeList;
            availableUpgrades.Clear();
            for (var index = 0; index < races.Count; index++)
            {
                UpgradeAvailabilityPolicy.AppendNormalizedAvailableUpgradeStates(
                    races[index],
                    _prerequisiteUpgrades,
                    upgrades,
                    _upgradeScratch,
                    availableUpgrades);
            }
            UpgradeAvailabilityPolicy.DistinctUpgradeStates(availableUpgrades, _upgradeScratch);
            snapshot.Set(
                frame.GameReady,
                race,
                hasPerspectivePlayer ? player : -1,
                workersTotal,
                workersIdle);
            snapshot.UpgradeMaxRepeats = frame.UpgradeMaxRepeats;
            snapshot.TechEnergyCost = frame.TechEnergyCost;
            snapshot.UnitTypes = frame.UnitTypes;
            return snapshot;
        }

        private void BuildUnitCounts(List<FrameUnit> units, bool buildings, List<UnitCount> counts, ref int owned)
        {
            counts.Clear();
            _countIndexByUnitId.Clear();
            for (var index = 0; index < units.Count; index++)
            {
                var unit = units[index];
                if (unit.IsBuilding != buildings || IsSecondNydusOfPair(unit)) continue;

                var unitId = BwapiBroodWarTables.CountedUnitType(unit.UnitType);
                if (!buildings && !TechTreeCatalog.IsDisplayUnit(unitId)) continue;
                UnitCount count;
                if (_countIndexByUnitId.TryGetValue(unitId, out var slot))
                {
                    count = counts[slot];
                }
                else
                {
                    count = _unitCountPool.Next();
                    count.UnitId = unitId;
                    count.Count = 0;
                    count.CompletedCount = 0;
                    _countIndexByUnitId[unitId] = counts.Count;
                    counts.Add(count);
                }

                if (IsCompletedForPrerequisite(unit) || unitId != unit.UnitType)
                {
                    count.CompletedCount++;
                    if (!buildings)
                    {
                        count.Count++;
                        if (unit.IsWorker) owned |= OwnedTechnologyRacePolicy.Bit(unit.Race);
                    }
                }
                if (buildings)
                {
                    count.Count++;
                    owned |= OwnedTechnologyRacePolicy.Bit(unit.Race);
                }
            }
        }

        private static bool IsAuxiliarySubunit(FrameUnit unit) =>
            unit.IsSubunit || unit.UnitType is UnitIds.Interceptor or UnitIds.Scarab;

        private static bool IsSecondNydusOfPair(FrameUnit unit) =>
            unit.NydusExit != 0 && unit.NydusExit < unit.Id;

        private static bool IsCompletedForPrerequisite(FrameUnit unit) =>
            unit.Completed == true && !unit.IsLifted;
    }
}
