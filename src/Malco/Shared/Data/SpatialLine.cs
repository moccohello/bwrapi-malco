namespace Malco.Data
{
    internal enum LineKind
    {
        Attack,
        Patrol,
        Resource,
        Build,
        Spell,
        Move,
        Rally
    }

    internal sealed class SpatialLine
    {
        public ulong Source { get; private set; }
        public int UnitId { get; private set; }
        public LineKind Kind { get; private set; }
        public int Sequence { get; private set; }
        public int SourceMapX { get; private set; }
        public int SourceMapY { get; private set; }
        public int TargetMapX { get; private set; }
        public int TargetMapY { get; private set; }

        internal void Set(
            ulong source,
            int unitId,
            LineKind kind,
            int sequence,
            int sourceMapX,
            int sourceMapY,
            int targetMapX,
            int targetMapY)
        {
            Source = source;
            UnitId = unitId;
            Kind = kind;
            Sequence = sequence;
            SourceMapX = sourceMapX;
            SourceMapY = sourceMapY;
            TargetMapX = targetMapX;
            TargetMapY = targetMapY;
        }
    }
}
