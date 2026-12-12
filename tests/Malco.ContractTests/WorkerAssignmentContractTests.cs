using System.Collections.Generic;
using System.Linq;
using Malco.Data;
using Malco.Models;
using Xunit;

namespace Malco.ContractTests
{
    public sealed class WorkerAssignmentContractTests
    {
        private const int MineralOrder = 89;
        private const int GenericHarvestOrder = 80;
        private const int IdleOrder = 3;
        private const ulong Patch0 = 10;

        [Fact]
        public void MiningWorkerIsAssignedToTheBaseOfItsPatch()
        {
            var snapshot = Build(new GameSnapshotMapper(), Layout(Worker(100, MineralOrder, Patch0)));

            Assert.Equal(1, Assert.Single(snapshot.MineralWorkerGroups).WorkerCount);
            Assert.Equal(8, snapshot.MineralWorkerGroups[0].MineralPatchCount);
        }

        [Fact]
        public void WorkerTrackedOnGasIsNotCountedAsMiningDuringTheGenericHarvestOrder()
        {
            var refinery = Unit(UnitIds.Refinery, 50, 560, 500);
            var worker = Worker(100, GenericHarvestOrder, Patch0);
            worker.GasBuilding = 50;

            var snapshot = Build(new GameSnapshotMapper(), Layout(refinery, worker));

            Assert.Equal(1, Assert.Single(snapshot.GasWorkerGroups).WorkerCount);
            Assert.Equal(0, Assert.Single(snapshot.MineralWorkerGroups).WorkerCount);
        }

        [Fact]
        public void AssignmentOutlivesAMissingWorkerOnlyForAShortTime()
        {
            var mapper = new GameSnapshotMapper();
            Build(mapper, Layout(Worker(100, MineralOrder, Patch0)), 100);

            Assert.Equal(1, Assert.Single(Build(mapper, Layout(), 106).MineralWorkerGroups).WorkerCount);
            Assert.Equal(0, Assert.Single(Build(mapper, Layout(), 107).MineralWorkerGroups).WorkerCount);
        }

        [Fact]
        public void WorkerWhoStopsMiningIsDroppedAtOnce()
        {
            var mapper = new GameSnapshotMapper();
            Build(mapper, Layout(Worker(100, MineralOrder, Patch0)));

            var snapshot = Build(mapper, Layout(Worker(100, IdleOrder, 0)));

            Assert.Equal(0, Assert.Single(snapshot.MineralWorkerGroups).WorkerCount);
        }

        [Fact]
        public void WorkerInsideATransportIsNotIdle()
        {
            var idle = Worker(100, IdleOrder, 0);
            var loaded = Worker(101, IdleOrder, 0);
            loaded.Loaded = true;

            var snapshot = Build(new GameSnapshotMapper(), Layout(idle, loaded));

            Assert.Equal(2, snapshot.WorkersTotal);
            Assert.Equal(1, snapshot.WorkersIdle);
        }

        private static GameSnapshot Build(GameSnapshotMapper mapper, FrameUnit[] units, int gameFrame = 10)
        {
            var frame = FrameFixtures.Frame(units);
            frame.GameFrame = gameFrame;
            return mapper.Build(frame);
        }

        private static FrameUnit[] Layout(params FrameUnit[] extra)
        {
            var units = new List<FrameUnit> { Unit(UnitIds.CommandCenter, 1, 500, 500) };
            for (var index = 0; index < 8; index++)
            {
                var patch = Unit(UnitIds.MineralFieldA, Patch0 + (ulong)index, 440 + index * 4, 440 + (index % 2) * 6);
                patch.Resources = 1500;
                patch.ResourceGroup = 1;
                units.Add(patch);
            }

            units.AddRange(extra);
            return units.ToArray();
        }

        private static FrameUnit Worker(ulong id, int order, ulong target)
        {
            var worker = Unit(UnitIds.Scv, id, 470, 470);
            worker.Order = (byte)order;
            worker.OrderTarget = target;
            return worker;
        }

        private static FrameUnit Unit(int type, ulong id, int x, int y) => new FrameUnit
        {
            Id = id,
            UnitType = type,
            Owner = 0,
            X = (short)x,
            Y = (short)y,
            HitPoints = 2560,
            Completed = true
        };
    }
}
