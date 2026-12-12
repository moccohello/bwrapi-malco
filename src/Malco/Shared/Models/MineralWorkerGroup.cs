namespace Malco.Models
{
    internal sealed class MineralWorkerGroup
    {
        public ulong BaseId { get; set; }

        public int UnitId { get; set; }

        public int MapX { get; set; }

        public int MapY { get; set; }

        public int WorkerCount { get; set; }

        public int MineralPatchCount { get; set; }
    }
}
