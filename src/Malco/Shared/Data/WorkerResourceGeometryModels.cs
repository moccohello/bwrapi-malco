using System;
using System.Collections.Generic;

namespace Malco.Data
{
    internal sealed class MineralBaseCandidate
    {
        public ulong Id { get; set; }
        public int UnitId { get; set; }
        public int MapX { get; set; }
        public int MapY { get; set; }
        public int Order { get; set; }
        public int MineralPatchCount { get; set; }
    }

    internal struct MineralCluster
    {
        public int Start;
        public int Count;
        public int CenterX;
        public int CenterY;
    }

    internal sealed class MineralClusterSet
    {
        internal readonly List<FrameUnit> Sorted = new List<FrameUnit>();
        internal readonly List<MapPoint> Members = new List<MapPoint>();
        internal readonly List<MineralCluster> Clusters = new List<MineralCluster>();
        internal readonly Dictionary<ulong, int> ClusterById = new Dictionary<ulong, int>();
        internal int[] Chosen = Array.Empty<int>();
        internal MineralBaseCandidate[] ClusterBase = Array.Empty<MineralBaseCandidate>();
    }
}
