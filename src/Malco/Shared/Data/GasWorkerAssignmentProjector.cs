using System;
using System.Collections.Generic;
using Malco.Models;

namespace Malco.Data
{
    internal sealed class GasWorkerAssignmentProjector
    {
        private static readonly Comparison<GasWorkerGroup> ById =
            (left, right) => left.GasId.CompareTo(right.GasId);

        private readonly ReusePool<GasWorkerGroup> _groupPool = new ReusePool<GasWorkerGroup>();
        private readonly Dictionary<ulong, GasWorkerGroup> _groups = new Dictionary<ulong, GasWorkerGroup>();
        private readonly HashSet<ulong> _assignedWorkers = new HashSet<ulong>();

        public void Build(
            List<FrameUnit> localUnits,
            List<GasWorkerGroup> output,
            out HashSet<ulong> assignedWorkers)
        {
            output.Clear();
            assignedWorkers = _assignedWorkers;
            _assignedWorkers.Clear();
            _groupPool.Reset();
            _groups.Clear();
            for (var index = 0; index < localUnits.Count; index++)
            {
                var unit = localUnits[index];
                if (unit.Completed != true || !IsGasBuilding(unit.UnitType)) continue;

                var group = _groupPool.Next();
                group.GasId = unit.Id;
                group.UnitId = unit.UnitType;
                group.MapX = unit.X;
                group.MapY = unit.Y;
                group.WorkerCount = 0;
                _groups[unit.Id] = group;
            }

            if (_groups.Count == 0) return;
            for (var index = 0; index < localUnits.Count; index++)
            {
                var worker = localUnits[index];
                if (!worker.IsWorker || worker.GasBuilding == 0 ||
                    !_groups.TryGetValue(worker.GasBuilding, out var group))
                {
                    continue;
                }

                group.WorkerCount++;
                _assignedWorkers.Add(worker.Id);
            }

            foreach (var group in _groups.Values) output.Add(group);
            StableSort.Sort(output, ById);
        }

        private static bool IsGasBuilding(int unitId) => unitId is UnitIds.Refinery or UnitIds.Extractor or UnitIds.Assimilator;
    }
}
