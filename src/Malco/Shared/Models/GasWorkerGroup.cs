namespace Malco.Models
{
    internal sealed class GasWorkerGroup
    {
        public ulong GasId { get; set; }

        public int UnitId { get; set; }

        public int MapX { get; set; }

        public int MapY { get; set; }

        public int WorkerCount { get; set; }
    }
}
