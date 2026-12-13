using System;
using Malco.Models;

namespace Malco.Data
{
    internal sealed class FrameSnapshot
    {
        public bool GameReady { get; set; }

        public bool IsWatching { get; set; }

        public int GameFrame { get; set; }

        public int LocalPlayer { get; set; } = -1;

        public ArraySegment<FramePlayer> Players { get; set; }

        public ArraySegment<FrameUnit> Units { get; set; }

        public ArraySegment<FrameUnitCount> UnitCounts { get; set; }

        public ArraySegment<FrameUpgrade> Upgrades { get; set; }

        public ArraySegment<FrameTech> Techs { get; set; }

        public ArraySegment<FrameBullet> Bullets { get; set; }

        public ushort ViewedPlayers { get; set; }

        public UnitTypeTable UnitTypes { get; set; } = UnitTypeTable.Empty;

        public ushort[] UpgradeTimeBase { get; set; } = Array.Empty<ushort>();

        public ushort[] UpgradeTimeFactor { get; set; } = Array.Empty<ushort>();

        public byte[] UpgradeMaxRepeats { get; set; } = Array.Empty<byte>();

        public ushort[] TechResearchTime { get; set; } = Array.Empty<ushort>();

        public ushort[] TechEnergyCost { get; set; } = Array.Empty<ushort>();

        public ulong[] SelectionIds { get; set; }

        public bool UnitsAvailable => Units.Array != null;

        public bool UpgradeStateReliable => Upgrades.Array != null && Techs.Array != null;
    }

    internal sealed class UnitTypeTable
    {
        public const uint Building = 0x00000001;
        private const uint Worker = 0x00000008;
        private const uint Subunit = 0x00000010;
        private const uint FlyingBuilding = 0x00000020;
        private const uint ResourceDepot = 0x00001000;
        public const uint ResourceContainer = 0x00002000;
        private const uint Organic = 0x00010000;
        private const byte ZergGroup = 1 << 0;
        private const byte TerranGroup = 1 << 1;
        private const byte ProtossGroup = 1 << 2;

        public static readonly UnitTypeTable Empty = new UnitTypeTable(Array.Empty<uint>(), Array.Empty<byte>());

        private readonly uint[] _flags;
        private readonly byte[] _groups;

        public UnitTypeTable(uint[] specialAbilityFlags, byte[] stareditGroupFlags)
        {
            _flags = specialAbilityFlags;
            _groups = stareditGroupFlags;
        }

        public bool IsBuilding(int type) => (Flags(type) & Building) != 0;

        public bool IsWorker(int type) => (Flags(type) & Worker) != 0;

        public bool IsSubunit(int type) => (Flags(type) & Subunit) != 0;

        public bool IsLiftable(int type) => (Flags(type) & FlyingBuilding) != 0;

        public bool IsResourceDepot(int type) => (Flags(type) & ResourceDepot) != 0;

        public bool IsOrganic(int type) => (Flags(type) & Organic) != 0;

        public Race RaceOf(int type)
        {
            var group = (uint)type < (uint)_groups.Length ? _groups[type] : (byte)0;
            return (group & ZergGroup) != 0 ? Race.Zerg
                : (group & TerranGroup) != 0 ? Race.Terran
                : (group & ProtossGroup) != 0 ? Race.Protoss
                : Race.Unknown;
        }

        private uint Flags(int type) => (uint)type < (uint)_flags.Length ? _flags[type] : 0u;
    }

    internal struct FramePlayer
    {
        public int Id { get; set; }

        public byte? Race { get; set; }

        public ushort? SharedVision { get; set; }
    }

    internal sealed class FrameUnit
    {
        public ulong Id { get; set; }

        public int UnitType { get; set; }

        public int Owner { get; set; }

        public int X { get; set; }

        public int Y { get; set; }

        public int HitPoints { get; set; }

        public int? Energy { get; set; }

        public int? Resources { get; set; }

        public int Order { get; set; }

        public ulong OrderTarget { get; set; }

        public bool? Cloaked { get; set; }

        public bool? InAir { get; set; }

        public int ResourceGroup { get; set; }

        public bool? RequiresDetection { get; set; }

        public uint DetectedBy { get; set; }

        public bool? Completed { get; set; }

        public bool? Burrowed { get; set; }

        public bool? Hallucination { get; set; }

        public bool? Interruptible { get; set; }

        public bool? Powered { get; set; }

        public bool? Loaded { get; set; }

        public bool? Researching { get; set; }

        public bool? Upgrading { get; set; }

        public ulong Transport { get; set; }

        public ulong Addon { get; set; }

        public ulong NydusExit { get; set; }

        public ulong GasBuilding { get; set; }

        public bool? HasHatcheryParent { get; set; }

        public ulong Hatchery { get; set; }

        public int? BuildType { get; set; }

        public uint? LarvaFrames { get; set; }

        public byte? SpiderMines { get; set; }

        public byte? LockdownTimer { get; set; }

        public byte? MaelstromTimer { get; set; }

        public byte? StasisTimer { get; set; }

        public byte? IrradiateTimer { get; set; }

        public byte? PlagueTimer { get; set; }

        public byte? EnsnareTimer { get; set; }

        public byte? DefenseMatrixTimer { get; set; }

        public bool? Parasited { get; set; }

        public bool? Blind { get; set; }

        public ushort? RemoveTimer { get; set; }

        public ushort VisibleTo { get; set; }

        public bool IsBuilding { get; set; }

        public bool IsWorker { get; set; }

        public bool IsSubunit { get; set; }

        public bool IsLiftable { get; set; }

        public bool IsResourceDepot { get; set; }

        public bool IsOrganic { get; set; }

        public Race Race { get; set; }

        public bool Visible { get; set; }

        public int? ConnectedLarvaCount { get; set; }

        public bool PositionUnknown => X == short.MinValue || Y == short.MinValue;

        public bool IsLifted => IsLiftable && InAir == true;

        public bool IsMorphContainer => UnitIds.IsMorphContainer(UnitType);

        public int? MorphTarget => IsMorphContainer ? BuildType : null;

        public bool IsLarvaProducer => UnitIds.IsLarvaProducer(UnitType);

        public uint? LarvaRemainingFrames => IsLarvaProducer ? LarvaFrames : null;
    }

    internal struct FrameUnitCount
    {
        public int Player { get; set; }

        public int UnitType { get; set; }

        public uint? Completed { get; set; }
    }

    internal struct FrameUpgrade
    {
        public int Player { get; set; }

        public int UpgradeType { get; set; }

        public byte? Level { get; set; }

        public byte? MaxLevel { get; set; }

        public bool? InProgress { get; set; }

        public uint? RemainingFrames { get; set; }
    }

    internal struct FrameTech
    {
        public int Player { get; set; }

        public int TechType { get; set; }

        public bool? Researched { get; set; }

        public bool? Available { get; set; }

        public bool? InProgress { get; set; }

        public uint? RemainingFrames { get; set; }
    }

    internal struct FrameBullet
    {
        public ulong Id { get; set; }

        public int BulletType { get; set; }

        public int X { get; set; }

        public int Y { get; set; }

        public byte? RemoveTimer { get; set; }

        public uint VisibleTo { get; set; }
    }

    internal struct CommandUnit
    {
        public ulong Id { get; set; }

        public int UnitType { get; set; }

        public int X { get; set; }

        public int Y { get; set; }

        public int Order { get; set; }

        public int? OrderTargetX { get; set; }

        public int? OrderTargetY { get; set; }

        public int? RallyX { get; set; }

        public int? RallyY { get; set; }
    }

    internal struct CommandQueuedOrder
    {
        public int Order { get; set; }

        public int? X { get; set; }

        public int? Y { get; set; }
    }
}
