using System.Collections.Generic;

namespace Malco.Data
{
    internal static class WorkerResourceTargetResolver
    {
        public static MineralBaseCandidate ResolveMineralBase(
            FrameUnit worker,
            MineralClusterSet clusters,
            List<MineralBaseCandidate> primaryBases)
        {
            var target = worker.OrderTarget;
            if (target == 0) return null;
            if (clusters.ClusterById.TryGetValue(target, out var cluster)) return clusters.ClusterBase[cluster];
            for (var index = 0; index < primaryBases.Count; index++)
            {
                if (primaryBases[index].Id == target) return primaryBases[index];
            }

            return null;
        }
    }
}
