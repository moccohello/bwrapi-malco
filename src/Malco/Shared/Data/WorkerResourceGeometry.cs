using System;
using System.Collections.Generic;

namespace Malco.Data
{
    internal static class WorkerResourceGeometry
    {
        private const long BaseMineralRadiusSquared = 384L * 384L;
        private static readonly Comparison<FrameUnit> ByGroup = (left, right) =>
            left.ResourceGroup != right.ResourceGroup ? left.ResourceGroup.CompareTo(right.ResourceGroup)
            : left.X != right.X ? left.X.CompareTo(right.X)
            : left.Y.CompareTo(right.Y);

        private static readonly Comparison<MineralBaseCandidate> ByOrder =
            (left, right) => left.Order.CompareTo(right.Order);

        public static void BuildMineralClusters(List<FrameUnit> mineralFields, MineralClusterSet set)
        {
            set.Sorted.Clear();
            set.Members.Clear();
            set.Clusters.Clear();
            set.ClusterById.Clear();
            for (var index = 0; index < mineralFields.Count; index++)
            {
                var field = mineralFields[index];
                if (field.ResourceGroup != 0 && IsNonZeroPosition(new MapPoint(field.X, field.Y))) set.Sorted.Add(field);
            }

            set.Sorted.Sort(ByGroup);
            var fields = set.Sorted;
            var start = 0;
            while (start < fields.Count)
            {
                var group = fields[start].ResourceGroup;
                var first = set.Members.Count;
                long sumX = 0;
                long sumY = 0;
                var end = start;
                for (; end < fields.Count && fields[end].ResourceGroup == group; end++)
                {
                    var field = new MapPoint(fields[end].X, fields[end].Y);
                    sumX += field.X;
                    sumY += field.Y;
                    set.Members.Add(field);
                    set.ClusterById[fields[end].Id] = set.Clusters.Count;
                }

                var count = end - start;
                set.Clusters.Add(new MineralCluster
                {
                    Start = first,
                    Count = count,
                    CenterX = (int)Math.Round((double)sumX / count),
                    CenterY = (int)Math.Round((double)sumY / count)
                });
                start = end;
            }
        }

        public static void SelectMineralClusterBases(
            List<MineralBaseCandidate> bases,
            MineralClusterSet set,
            List<MineralBaseCandidate> selected)
        {
            selected.Clear();
            var clusters = set.Clusters;
            if (bases == null || clusters.Count == 0) return;

            if (set.Chosen.Length < clusters.Count) set.Chosen = new int[Math.Max(clusters.Count, 16)];
            Array.Fill(set.Chosen, -1, 0, clusters.Count);

            for (var baseIndex = 0; baseIndex < bases.Count; baseIndex++)
            {
                var baseCandidate = bases[baseIndex];
                if (baseCandidate == null) continue;

                var nearestCluster = -1;
                long nearestCenterDistance = long.MaxValue;
                for (var clusterIndex = 0; clusterIndex < clusters.Count; clusterIndex++)
                {
                    var cluster = clusters[clusterIndex];
                    var nearestPatchDistance = NearestDistanceSquared(
                        new MapPoint(baseCandidate.MapX, baseCandidate.MapY),
                        set.Members,
                        cluster.Start,
                        cluster.Count);
                    if (nearestPatchDistance > BaseMineralRadiusSquared) continue;

                    var centerDistance = DistanceSquared(
                        baseCandidate.MapX,
                        baseCandidate.MapY,
                        cluster.CenterX,
                        cluster.CenterY);
                    if (centerDistance < nearestCenterDistance)
                    {
                        nearestCluster = clusterIndex;
                        nearestCenterDistance = centerDistance;
                    }
                }

                if (nearestCluster < 0) continue;

                var chosen = set.Chosen[nearestCluster];
                if (chosen < 0)
                {
                    baseCandidate.MineralPatchCount = clusters[nearestCluster].Count;
                    set.Chosen[nearestCluster] = selected.Count;
                    selected.Add(baseCandidate);
                }
                else
                {
                    var current = selected[chosen];
                    var cluster = clusters[nearestCluster];
                    if (nearestCenterDistance < DistanceSquared(current.MapX, current.MapY, cluster.CenterX, cluster.CenterY))
                    {
                        baseCandidate.MineralPatchCount = cluster.Count;
                        selected[chosen] = baseCandidate;
                    }
                }
            }

            if (set.ClusterBase.Length < clusters.Count) set.ClusterBase = new MineralBaseCandidate[Math.Max(clusters.Count, 16)];
            for (var clusterIndex = 0; clusterIndex < clusters.Count; clusterIndex++)
            {
                var chosenIndex = set.Chosen[clusterIndex];
                set.ClusterBase[clusterIndex] = chosenIndex < 0 ? null : selected[chosenIndex];
            }

            StableSort.Sort(selected, ByOrder);
        }

        public static long DistanceSquared(int x1, int y1, int x2, int y2)
        {
            var dx = x1 - x2;
            var dy = y1 - y2;
            return ((long)dx * dx) + ((long)dy * dy);
        }

        public static long NearestDistanceSquared(MapPoint position, List<MapPoint> candidates, int start, int count)
        {
            if (!IsNonZeroPosition(position)) return long.MaxValue;

            var nearest = long.MaxValue;
            for (var index = start; index < start + count; index++)
            {
                var candidate = candidates[index];
                if (!IsNonZeroPosition(candidate)) continue;

                var distance = DistanceSquared(position.X, position.Y, candidate.X, candidate.Y);
                if (distance < nearest) nearest = distance;
            }

            return nearest;
        }

        public static bool IsNonZeroPosition(MapPoint position) => position.X != 0 || position.Y != 0;
    }
}
