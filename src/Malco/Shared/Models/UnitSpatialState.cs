using System.Collections.Generic;

namespace Malco.Models
{
    internal sealed class CargoUnitCount
    {
        public int UnitId { get; set; }
        public int Count { get; set; }
    }

    internal sealed class UnitEffect
    {
        public int Tech { get; set; }
        public string Kind { get; set; }
        public int RemainingFrames { get; set; }
        public int? RemainingDamage { get; set; }

        public bool Timed => RemainingFrames > 0;
    }

    internal sealed class UnitSpatialState
    {
        public UnitSpatialState()
        {
            Cargo = new List<CargoUnitCount>();
            Effects = new List<UnitEffect>();
            BurrowedUnits = new List<CargoUnitCount>();
        }

        public void Reset()
        {
            Handle = 0;
            Entity = 0;
            UnitId = 0;
            MapX = 0;
            MapY = 0;
            HitPointsRaw = 0;
            Energy = null;
            IsBuilding = false;
            IsCompleted = null;
            IsPowered = null;
            IsInterruptible = null;
            LockdownTimer = null;
            MaelstromTimer = null;
            StasisTimer = null;
            IsLoaded = null;
            OrderId = 0;
            IsCloaked = null;
            ShownEnergy = null;
            SpiderMineCount = null;
            LarvaRemainingFrames = null;
            ConnectedLarvaCount = null;
            MorphTargetUnitId = null;
            CompletedNuclearMissileCount = null;
            Cargo.Clear();
            Effects.Clear();
            BurrowedUnits.Clear();
        }

        public ulong Handle { get; set; }
        public ulong Entity { get; set; }
        public int UnitId { get; set; }
        public int MapX { get; set; }
        public int MapY { get; set; }
        public int HitPointsRaw { get; set; }
        public int? Energy { get; set; }
        public int? ShownEnergy { get; set; }
        public bool IsBuilding { get; set; }
        public bool? IsCompleted { get; set; }
        public bool? IsPowered { get; set; }
        public bool? IsInterruptible { get; set; }
        public byte? LockdownTimer { get; set; }
        public byte? MaelstromTimer { get; set; }
        public byte? StasisTimer { get; set; }
        public bool? IsLoaded { get; set; }
        public int OrderId { get; set; }
        public bool? IsCloaked { get; set; }
        public byte? SpiderMineCount { get; set; }

        public uint? LarvaRemainingFrames { get; set; }

        public int? ConnectedLarvaCount { get; set; }
        public int? MorphTargetUnitId { get; set; }
        public int? CompletedNuclearMissileCount { get; set; }
        public List<CargoUnitCount> Cargo { get; set; }
        public List<UnitEffect> Effects { get; set; }
        public List<CargoUnitCount> BurrowedUnits { get; set; }
    }
}
