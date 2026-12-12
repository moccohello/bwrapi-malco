using System.Collections.Generic;
using Malco.Models;

namespace Malco.Data
{
    internal sealed class MineralWorkerAssignmentProjector
    {
        private const int MiningOrderId = 90;
        private const int AssignmentRetentionFrames = 6;

        private readonly WorkerResourceAssignmentTracker _assignments = new WorkerResourceAssignmentTracker();
        private readonly MineralClusterSet _clusters = new MineralClusterSet();
        private readonly ReusePool<MineralBaseCandidate> _candidatePool = new ReusePool<MineralBaseCandidate>();
        private readonly ReusePool<MineralWorkerGroup> _groupPool = new ReusePool<MineralWorkerGroup>();
        private readonly List<MineralBaseCandidate> _bases = new List<MineralBaseCandidate>();
        private readonly List<MineralBaseCandidate> _primaryBases = new List<MineralBaseCandidate>();
        private readonly Dictionary<ulong, MineralBaseCandidate> _basesById = new Dictionary<ulong, MineralBaseCandidate>();
        private readonly Dictionary<ulong, int> _workerCountsByBase = new Dictionary<ulong, int>();
        private readonly HashSet<ulong> _observedWorkers = new HashSet<ulong>();

        public void Build(
            List<FrameUnit> localUnits,
            List<FrameUnit> mineralFields,
            int gameFrame,
            HashSet<ulong> gasWorkers,
            List<MineralWorkerGroup> output)
        {
            output.Clear();
            _candidatePool.Reset();
            _groupPool.Reset();
            _bases.Clear();
            var order = 0;
            for (var index = 0; index < localUnits.Count; index++)
            {
                var unit = localUnits[index];
                if (!unit.IsResourceDepot || unit.IsLifted) continue;

                var candidateOrder = order++;
                var position = new MapPoint(unit.X, unit.Y);
                if (!WorkerResourceGeometry.IsNonZeroPosition(position))
                {
                    continue;
                }

                var candidate = _candidatePool.Next();
                candidate.Id = unit.Id;
                candidate.UnitId = unit.UnitType;
                candidate.MapX = position.X;
                candidate.MapY = position.Y;
                candidate.Order = candidateOrder;
                candidate.MineralPatchCount = 0;
                _bases.Add(candidate);
            }

            WorkerResourceGeometry.BuildMineralClusters(mineralFields, _clusters);
            WorkerResourceGeometry.SelectMineralClusterBases(_bases, _clusters, _primaryBases);
            if (_primaryBases.Count == 0)
            {
                _assignments.Clear();
                return;
            }

            _workerCountsByBase.Clear();
            _basesById.Clear();
            for (var index = 0; index < _primaryBases.Count; index++)
            {
                _basesById[_primaryBases[index].Id] = _primaryBases[index];
            }

            _observedWorkers.Clear();
            for (var index = 0; index < localUnits.Count; index++)
            {
                var worker = localUnits[index];
                if (!worker.IsWorker) continue;

                _observedWorkers.Add(worker.Id);
                if (IsOnGas(worker, gasWorkers) || !WorkerOrderSemantics.IsMineral(worker.Order))
                {
                    if (!IsOnGas(worker, gasWorkers) && KeepsAssignmentWhileTransitioning(worker)) continue;
                    _assignments.Remove(worker.Id);
                    continue;
                }

                var resource = ResolveBase(worker);
                if (resource == 0 || !_basesById.ContainsKey(resource)) continue;

                _assignments.Set(worker.Id, resource, gameFrame);
            }
            _assignments.PruneMissing(
                _observedWorkers,
                gameFrame,
                AssignmentRetentionFrames);
            foreach (var assignment in _assignments.Assignments)
            {
                var resource = assignment.Resource;
                if (!_basesById.ContainsKey(resource)) continue;
                _workerCountsByBase.TryGetValue(resource, out var count);
                _workerCountsByBase[resource] = count + 1;
            }

            for (var index = 0; index < _primaryBases.Count; index++)
            {
                var baseCandidate = _primaryBases[index];
                _workerCountsByBase.TryGetValue(baseCandidate.Id, out var workerCount);
                var group = _groupPool.Next();
                group.BaseId = baseCandidate.Id;
                group.UnitId = baseCandidate.UnitId;
                group.MapX = baseCandidate.MapX;
                group.MapY = baseCandidate.MapY;
                group.WorkerCount = workerCount;
                group.MineralPatchCount = baseCandidate.MineralPatchCount;
                output.Add(group);
            }
        }

        private static bool IsOnGas(FrameUnit worker, HashSet<ulong> gasWorkers) =>
            WorkerOrderSemantics.IsGas(worker.Order) ||
            (WorkerOrderSemantics.IsGenericHarvest(worker.Order) && gasWorkers.Contains(worker.Id));

        private bool KeepsAssignmentWhileTransitioning(FrameUnit worker) =>
            WorkerOrderSemantics.IsResourceTransition(worker.Order) && _assignments.TryGet(worker.Id, out _);

        private ulong ResolveBase(FrameUnit worker)
        {
            var hasPrevious = _assignments.TryGet(worker.Id, out var previous) &&
                              _basesById.ContainsKey(previous);
            if (worker.Order == MiningOrderId && hasPrevious) return previous;

            var resource = WorkerResourceTargetResolver.ResolveMineralBase(worker, _clusters, _primaryBases)?.Id ?? 0;
            return resource == 0 && hasPrevious ? previous : resource;
        }

        public void ResetSessionState()
        {
            _assignments.Clear();
        }
    }
}
