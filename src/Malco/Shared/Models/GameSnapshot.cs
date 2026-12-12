using System;
using System.Collections.Generic;
using Malco.Data;

namespace Malco.Models
{
    internal sealed class GameSnapshot
    {
        public GameSnapshot()
            : this(false, Race.Unknown, -1, 0, 0, null, null, null, null, null, null, null)
        {
        }

        internal GameSnapshot(
            bool isInMatch,
            Race race,
            int localPlayerId,
            int workersTotal,
            int workersIdle,
            IEnumerable<UnitCount> unitCounts,
            IEnumerable<UnitCount> buildingCounts,
            IEnumerable<GasWorkerGroup> gasWorkerGroups,
            IEnumerable<MineralWorkerGroup> mineralWorkerGroups,
            IEnumerable<UpgradeState> upgrades,
            IEnumerable<UpgradeState> availableUpgrades,
            IEnumerable<UnitSpatialState> unitSpatialStates)
        {
            Set(isInMatch, race, localPlayerId, workersTotal, workersIdle);
            UnitCountList = Copy(unitCounts);
            BuildingCountList = Copy(buildingCounts);
            GasWorkerGroupList = Copy(gasWorkerGroups);
            MineralWorkerGroupList = Copy(mineralWorkerGroups);
            UpgradeList = Copy(upgrades);
            AvailableUpgradeList = Copy(availableUpgrades);
            UnitSpatialStateList = Copy(unitSpatialStates);
            OwnedTechnologyRacePolicy.Resolve(race, 0, RaceList);
        }

        public bool IsInMatch { get; private set; }

        public Race Race { get; private set; }

        public int LocalPlayerId { get; private set; }

        public int WorkersTotal { get; private set; }

        public int WorkersIdle { get; private set; }

        public IReadOnlyList<UnitCount> UnitCounts => UnitCountList;

        public IReadOnlyList<UnitCount> BuildingCounts => BuildingCountList;

        public IReadOnlyList<GasWorkerGroup> GasWorkerGroups => GasWorkerGroupList;

        public IReadOnlyList<MineralWorkerGroup> MineralWorkerGroups => MineralWorkerGroupList;

        public IReadOnlyList<UpgradeState> Upgrades => UpgradeList;

        public IReadOnlyList<UpgradeState> AvailableUpgrades => AvailableUpgradeList;

        public IReadOnlyList<UnitSpatialState> UnitSpatialStates => UnitSpatialStateList;

        public IReadOnlyList<Race> Races => RaceList;

        internal List<UnitCount> UnitCountList { get; }

        internal List<UnitCount> BuildingCountList { get; }

        internal List<GasWorkerGroup> GasWorkerGroupList { get; }

        internal List<MineralWorkerGroup> MineralWorkerGroupList { get; }

        internal List<UpgradeState> UpgradeList { get; }

        internal List<UpgradeState> AvailableUpgradeList { get; }

        internal List<UnitSpatialState> UnitSpatialStateList { get; }

        internal List<Race> RaceList { get; } = new List<Race>();

        internal byte[] UpgradeMaxRepeats { get; set; } = Array.Empty<byte>();

        internal ushort[] TechEnergyCost { get; set; } = Array.Empty<ushort>();

        internal UnitTypeTable UnitTypes { get; set; } = UnitTypeTable.Empty;

        public int MaxLevelOf(int upgrade) =>
            (uint)upgrade < (uint)UpgradeMaxRepeats.Length ? UpgradeMaxRepeats[upgrade] : 0;

        public int EnergyCostOf(int tech) =>
            (uint)tech < (uint)TechEnergyCost.Length ? TechEnergyCost[tech] : ushort.MaxValue;

        internal void Set(bool isInMatch, Race race, int localPlayerId, int workersTotal, int workersIdle)
        {
            IsInMatch = isInMatch;
            Race = race;
            LocalPlayerId = localPlayerId;
            WorkersTotal = workersTotal;
            WorkersIdle = workersIdle;
        }

        private static List<T> Copy<T>(IEnumerable<T> values) =>
            values == null ? new List<T>() : new List<T>(values);
    }
}
