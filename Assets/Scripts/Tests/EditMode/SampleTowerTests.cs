using Game.Simulation.Core;
using Game.Simulation.Save;
using Game.Simulation.Tower;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>The two towers a player can load from the test menu.</summary>
    public class SampleTowerTests
    {
        private static TowerSim Build(SampleTower kind)
        {
            return SampleTowers.Build(kind, TestBlueprints.BuildRich(), 3);
        }

        private static int Count(TowerSim sim, string blueprintId, int floor)
        {
            int n = 0;
            foreach (RoomState r in sim.State.Rooms) if (r.Floor == floor && r.Def.Id == blueprintId) n++;
            return n;
        }

        [TestCase(SampleTower.Small)]
        [TestCase(SampleTower.Large)]
        public void TheTowerBuildsWithTheShippedNumbersIncludingTheHeightGate(SampleTower kind)
        {
            // The game loads these from its menu with the real balance, where floors above 15 need a sky lobby.
            TowerSim sim = SampleTowers.Build(kind, TestBlueprints.Build(), 3);
            Assert.Greater(sim.Balance.SkyLobbyEveryFloors, 0);
            Assert.AreEqual(kind == SampleTower.Small ? SampleTowers.SmallTopFloor : SampleTowers.LargeTopFloor, sim.Grid.TopBuiltFloor);
            foreach (RoomState r in sim.State.Rooms) Assert.IsTrue(r.Reachable, "Room " + r.Id + " on floor " + r.Floor + " is cut off.");
            TestTower.Run(sim, GameClock.TicksPerDay);
            Assert.AreEqual(1, sim.CurrentDay);
        }

        [TestCase(SampleTower.Small)]
        [TestCase(SampleTower.Large)]
        public void EveryRoomIsInReachAndLetOnTheFirstMorning(SampleTower kind)
        {
            TowerSim sim = Build(kind);
            foreach (RoomState r in sim.State.Rooms)
            {
                Assert.IsTrue(r.Reachable, "Room " + r.Id + " on floor " + r.Floor + " is cut off.");
                if (r.Def.BaseRent > 0) Assert.AreEqual(OccupancyState.Occupied, r.Occupancy);
            }
            Assert.AreEqual(sim.Balance.StartHour, GameClock.Hour(sim.State.Clock.Tick));
            Assert.AreEqual(0, sim.CurrentDay);
            string problem;
            Assert.IsTrue(sim.CheckPeopleConservation(out problem), problem);
        }

        [Test]
        public void TheSmallTowerIsSixFloorsAndSevenToNineRoomsWide()
        {
            TowerSim sim = Build(SampleTower.Small);
            for (int f = 0; f <= SampleTowers.SmallTopFloor; f++)
            {
                int rooms = 0;
                foreach (RoomState r in sim.State.Rooms) if (r.Floor == f) rooms++;
                Assert.That(rooms, Is.InRange(7, 9), "Rooms on floor " + f);
            }
            Assert.AreEqual(1, Count(sim, SampleTowers.Lobby, 0));
        }

        [Test]
        public void TheLargeTowerIsThirtyFiveFloorsWithTwoElevatorShaftsAndEveryKindOfRoom()
        {
            TowerSim sim = Build(SampleTower.Large);
            int shafts = 0, top = 0;
            foreach (TransportState t in sim.State.Transports)
            {
                if (t.Def.Kind != Game.Simulation.Blueprints.TransportKind.Elevator) continue;
                shafts++;
                if (t.TopFloor > top) top = t.TopFloor;
            }
            Assert.AreEqual(2, shafts);
            Assert.AreEqual(34, top);
            Assert.Greater(Count(sim, SampleTowers.FoodCounter, 0), 0);
            Assert.Greater(Count(sim, SampleTowers.Office, 10), 0);
            Assert.Greater(Count(sim, SampleTowers.Apartment, 30), 0);
        }

        [TestCase(SampleTower.Small)]
        [TestCase(SampleTower.Large)]
        public void ASampleTowerRunsThreeDaysSavesAndLoads(SampleTower kind)
        {
            TowerSim sim = Build(kind);
            TestTower.Run(sim, 3 * GameClock.TicksPerDay);
            string problem;
            Assert.IsTrue(sim.CheckPeopleConservation(out problem), problem);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "sample", "t"), sim.Blueprints, out loaded, out header, out error), error);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
        }
    }
}
