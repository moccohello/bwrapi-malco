using System;
using System.Collections.Generic;
using Malco.Data;
using Malco.Models;

namespace Malco.ContractTests
{
    internal static class FrameFixtures
    {
        private const uint Building = 0x1;
        private const uint Worker = 0x8;
        private const uint Subunit = 0x10;
        private const uint FlyingBuilding = 0x20;
        private const uint ResourceDepot = 0x1000;
        private const uint Organic = 0x10000;

        public static readonly UnitTypeTable UnitTypes = BuildUnitTypes();

        public static readonly byte[] UpgradeMaxRepeats = BuildUpgradeMaxRepeats();

        public static readonly ushort[] TechEnergyCost =
        {
            0, 100, 100, 0, 50, 0, 100, 75, 150, 25, 25, 0, 0, 150, 100, 150, 0, 75, 75, 75,
            100, 150, 100, 0, 50, 125, 0, 150, 0, 50, 75, 100, 0, 0, 1, 0, 0, 0, 0, 0,
            0, 0, 0, 0
        };

        public static GameSnapshot Snapshot(FrameSnapshot frame) => new GameSnapshotMapper().Build(frame);

        public static List<UnitSpatialState> SpatialStates(FrameSnapshot frame) =>
            new List<UnitSpatialState>(Snapshot(frame).UnitSpatialStates);

        public static void AppendEffects(
            List<UnitSpatialState> states,
            FrameUnit[] units,
            IReadOnlyList<StormArea> storms)
        {
            var perspective = new FramePerspective();
            perspective.Read(Frame(units));
            UnitEffectProjector.Append(states, units, storms, -1, new UnitEffectScratch());
        }

        public static FrameSnapshot Frame(
            FrameUnit[] units,
            byte race = 1,
            FrameUpgrade[] upgrades = null,
            FrameTech[] techs = null,
            FrameUnitCount[] counts = null,
            FramePlayer[] players = null)
        {
            if (units != null)
            {
                for (var index = 0; index < units.Length; index++)
                {
                    if (units[index].Id == 0) units[index].Id = (ulong)(index + 1);
                }
            }

            return new FrameSnapshot
            {
                GameReady = true,
                GameFrame = 10,
                LocalPlayer = 0,
                Players = players ?? new[] { new FramePlayer { Id = 0, Race = race } },
                Units = units,
                UnitCounts = counts ?? Array.Empty<FrameUnitCount>(),
                Upgrades = upgrades ?? Array.Empty<FrameUpgrade>(),
                Techs = techs ?? Array.Empty<FrameTech>(),
                UnitTypes = UnitTypes,
                UpgradeMaxRepeats = UpgradeMaxRepeats,
                TechEnergyCost = TechEnergyCost
            };
        }

        private static UnitTypeTable BuildUnitTypes()
        {
            var flags = new uint[234];
            var groups = new byte[234];
            void Race(byte group, params (int First, int Last)[] ranges)
            {
                foreach (var (first, last) in ranges)
                    for (var type = first; type <= last; type++) groups[type] = group;
            }

            void Flag(uint flag, params (int First, int Last)[] ranges)
            {
                foreach (var (first, last) in ranges)
                    for (var type = first; type <= last; type++) flags[type] |= flag;
            }

            Race(1, (35, 57), (59, 59), (62, 62), (91, 92), (97, 97), (103, 104), (130, 153), (191, 191), (194, 194), (197, 197), (201, 201));
            Race(2, (0, 34), (58, 58), (99, 100), (102, 102), (106, 127), (190, 190), (192, 192), (195, 195), (198, 198), (200, 200));
            Race(4, (60, 61), (63, 88), (98, 98), (154, 175), (189, 189), (193, 193), (196, 196), (199, 199));
            Flag(Building, (106, 127), (130, 201), (214, 214));
            Flag(Worker, (7, 7), (41, 41), (64, 64));
            Flag(Subunit, (4, 4), (6, 6), (18, 18), (24, 24), (26, 26), (31, 31));
            Flag(FlyingBuilding, (106, 106), (111, 111), (113, 114), (116, 116), (122, 122), (130, 130));
            Flag(ResourceDepot, (106, 106), (131, 133), (154, 154), (214, 214));
            Flag(Organic, (0, 1), (7, 7), (10, 10), (15, 16), (20, 20), (32, 32), (34, 57), (59, 59), (61, 62), (65, 65), (67, 67), (74, 75), (77, 77), (79, 79), (87, 87), (89, 90), (93, 97), (99, 100), (103, 104), (130, 144), (146, 152), (201, 201));
            return new UnitTypeTable(flags, groups);
        }

        private static byte[] BuildUpgradeMaxRepeats()
        {
            var repeats = new byte[61];
            for (var index = 0; index < repeats.Length; index++) repeats[index] = (byte)(index <= 15 ? 3 : 1);
            return repeats;
        }
    }
}
