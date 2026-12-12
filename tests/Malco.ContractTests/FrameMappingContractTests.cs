using System;
using System.Linq;
using Malco.Data;
using Xunit;

namespace Malco.ContractTests
{
    public sealed class FrameMappingContractTests
    {
        [Fact]
        public void EnemyIsVisibleWhenItsSpriteIsSeenByThePlayerOrASharingAllyAndDetected()
        {
            const ulong PlainSeen = 1;
            const ulong PlainFog = 2;
            const ulong CloakedDetected = 3;
            const ulong CloakedUndetected = 4;
            const ulong CloakedUnknownMask = 5;
            const ulong SeenBySharingAlly = 6;
            const ulong CloakedDetectedBySharingAlly = 7;
            const ulong SeenByAllyNotSharing = 8;
            FrameUnit Enemy(ulong id, bool requiresDetection, uint detectedBy, ushort visibleTo) => new FrameUnit
            {
                Id = id, Owner = 1, UnitType = 37, X = 40, Y = 40, HitPoints = 2560,
                RequiresDetection = requiresDetection, DetectedBy = detectedBy, VisibleTo = visibleTo
            };

            var frame = FrameFixtures.Frame(
                new[]
                {
                    Enemy(PlainSeen, false, uint.MaxValue, 3),
                    Enemy(PlainFog, false, uint.MaxValue, 2),
                    Enemy(CloakedDetected, true, 1, 1),
                    Enemy(CloakedUndetected, true, 2, 1),
                    Enemy(CloakedUnknownMask, true, uint.MaxValue, 1),
                    Enemy(SeenBySharingAlly, false, uint.MaxValue, 4),
                    Enemy(CloakedDetectedBySharingAlly, true, 4, 4),
                    Enemy(SeenByAllyNotSharing, false, uint.MaxValue, 8)
                },
                players: new[]
                {
                    new FramePlayer { Id = 0, Race = 1 },
                    new FramePlayer { Id = 1, Race = 1 },
                    new FramePlayer { Id = 2, Race = 1, SharedVision = 1 },
                    new FramePlayer { Id = 3, Race = 1, SharedVision = 4 }
                });

            new FramePerspective().Read(frame);
            var visible = frame.Units.ToDictionary(unit => unit.Id, unit => unit.Visible);

            Assert.True(visible[PlainSeen]);
            Assert.False(visible[PlainFog]);
            Assert.True(visible[CloakedDetected]);
            Assert.False(visible[CloakedUndetected]);
            Assert.True(visible[CloakedUnknownMask]);
            Assert.True(visible[SeenBySharingAlly]);
            Assert.True(visible[CloakedDetectedBySharingAlly]);
            Assert.False(visible[SeenByAllyNotSharing]);
        }

        [Fact]
        public void UnitWithUnknownPositionIsMarkedAndNotProjected()
        {
            var frame = FrameFixtures.Frame(new[]
            {
                new FrameUnit { Id = 1, UnitType = 131, Owner = 0, X = short.MinValue, Y = 10, HitPoints = 2560 },
                new FrameUnit { Id = 2, UnitType = 131, Owner = 0, X = 20, Y = 10, HitPoints = 2560 }
            });

            Assert.True(frame.Units[0].PositionUnknown);
            Assert.False(frame.Units[1].PositionUnknown);
            Assert.Equal(2UL, Assert.Single(FrameFixtures.SpatialStates(frame)).Entity);
        }

        [Fact]
        public void ReplayFollowsTheOneViewedPlayerElseTheSelectedOwner()
        {
            var frame = FrameFixtures.Frame(
                new[]
                {
                    new FrameUnit { Id = 1, Owner = 0, UnitType = 37, HitPoints = 2560 },
                    new FrameUnit { Id = 2, Owner = 1, UnitType = 37, HitPoints = 2560 }
                },
                players: new[]
                {
                    new FramePlayer { Id = 0, Race = 1 },
                    new FramePlayer { Id = 1, Race = 2 }
                });
            frame.IsWatching = true;
            frame.ViewedPlayers = 3;
            frame.SelectionIds = new ulong[] { 2 };

            var perspective = new FramePerspective();
            perspective.Read(frame);

            Assert.Equal(1, perspective.PlayerId);
            Assert.Equal(Malco.Models.Race.Protoss, perspective.Race);
            Assert.True(frame.Units[0].Visible);

            // Without a selected owner the previous perspective is kept.
            frame.SelectionIds = Array.Empty<ulong>();
            perspective.Read(frame);
            Assert.Equal(1, perspective.PlayerId);

            frame.ViewedPlayers = 1;
            perspective.Read(frame);
            Assert.Equal(0, perspective.PlayerId);
            frame.ViewedPlayers = 3;
            frame.SelectionIds = new ulong[] { 2 };
            perspective.Read(frame);
            Assert.Equal(1, perspective.PlayerId);
        }

        [Fact]
        public void CommandLinesChainRallyCurrentAndQueuedOrders()
        {
            var lines = Lines(
                (new CommandUnit
                {
                    Id = 100, UnitType = 43, X = 10, Y = 10, Order = 6,
                    OrderTargetX = 20, OrderTargetY = 20,
                    RallyX = 5, RallyY = 6
                },
                new[]
                {
                    new CommandQueuedOrder { Order = 6, X = 30, Y = 30 },
                    new CommandQueuedOrder { Order = 10, X = 40, Y = 40 },
                    new CommandQueuedOrder { Order = 6, X = 50, Y = 50 }
                }));

            Assert.Equal(
                new[] { (LineKind.Rally, 0), (LineKind.Move, 0), (LineKind.Move, 1), (LineKind.Attack, 2), (LineKind.Move, 3) },
                lines.Select(line => (line.Kind, line.Sequence)));
            Assert.Equal((10, 10, 5, 6), (lines[0].SourceMapX, lines[0].SourceMapY, lines[0].TargetMapX, lines[0].TargetMapY));
            Assert.Equal((10, 10, 20, 20), (lines[1].SourceMapX, lines[1].SourceMapY, lines[1].TargetMapX, lines[1].TargetMapY));
            Assert.Equal((20, 20, 30, 30), (lines[2].SourceMapX, lines[2].SourceMapY, lines[2].TargetMapX, lines[2].TargetMapY));
            Assert.Equal((30, 30, 40, 40), (lines[3].SourceMapX, lines[3].SourceMapY, lines[3].TargetMapX, lines[3].TargetMapY));
        }

        [Fact]
        public void UnsupportedOrdersAreOmittedAndUnsupportedQueuedOrderEndsTheQueue()
        {
            var lines = Lines(
                (new CommandUnit
                {
                    Id = 100, UnitType = 43, X = 10, Y = 10,
                    Order = 3, // not a command order
                    OrderTargetX = 20, OrderTargetY = 20
                },
                new[]
                {
                    new CommandQueuedOrder { Order = 6, X = 30, Y = 30 },
                    new CommandQueuedOrder { Order = 3, X = 40, Y = 40 },
                    new CommandQueuedOrder { Order = 6, X = 50, Y = 50 }
                }),
                (new CommandUnit { Id = 101, UnitType = 43, X = 1, Y = 1, Order = 6 }, Array.Empty<CommandQueuedOrder>()));

            var only = Assert.Single(lines);
            Assert.Equal((LineKind.Move, 1), (only.Kind, only.Sequence));
            Assert.Equal((10, 10, 30, 30), (only.SourceMapX, only.SourceMapY, only.TargetMapX, only.TargetMapY));
        }

        [Fact]
        public void AUnitIsCountedOnceWhateverFormOrPartsItHas()
        {
            FrameUnit Own(ulong id, int type, ulong nydusExit = 0) =>
                new FrameUnit { Id = id, UnitType = type, Completed = true, HitPoints = 2560, NydusExit = nydusExit };

            var snapshot = FrameFixtures.Snapshot(FrameFixtures.Frame(new[]
            {
                Own(1, 5), Own(2, 6), Own(3, 30), Own(4, 31), Own(5, 3), Own(6, 4),
                Own(7, 38), Own(8, 97), Own(9, 43), Own(10, 59), Own(11, 36), Own(12, 33),
                Own(20, 134, 21), Own(21, 134, 20), Own(22, 134)
            }));

            Assert.Equal(
                new[] { (3, 1), (5, 2), (38, 2), (43, 2) },
                snapshot.UnitCounts.Select(count => (count.UnitId, count.Count)).OrderBy(count => count.UnitId));
            Assert.Equal((134, 2), snapshot.BuildingCounts.Select(count => (count.UnitId, count.Count)).Single());
        }

        [Fact]
        public void AWorkerInsideATransportIsCountedButNotIdle()
        {
            FrameUnit Scv(ulong id, int order, bool loaded) =>
                new FrameUnit { Id = id, UnitType = 7, Completed = true, HitPoints = 15360, Order = order, Loaded = loaded };

            var snapshot = FrameFixtures.Snapshot(FrameFixtures.Frame(new[]
            {
                Scv(1, 3, false), Scv(2, 3, true), Scv(3, 23, true), Scv(4, 33, false)
            }));

            Assert.Equal((4, 1), (snapshot.WorkersTotal, snapshot.WorkersIdle));
        }

        private static SpatialLine[] Lines(params (CommandUnit Unit, CommandQueuedOrder[] Queue)[] units)
        {
            var lines = new SelectedCommandLines();
            lines.Begin();
            foreach (var (unit, queue) in units) lines.AddUnit(unit, queue);
            return lines.Lines.ToArray();
        }
    }
}
