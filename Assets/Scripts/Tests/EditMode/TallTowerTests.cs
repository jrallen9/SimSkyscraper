using Game.Simulation.Core;
using Game.Simulation.Save;
using Game.Simulation.Tower;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Step 4 of the elevator scheduling spec: 130 floors, the sky lobby and its height gate, served floors.</summary>
    public class TallTowerTests
    {
        private static TowerSim Gated()
        {
            return TestTower.NewSim(2, TestBlueprints.BuildGated());
        }

        /// <summary>Bare floor plate from the ground up to the given floor, one floor at a time.</summary>
        private static void Plate(TowerSim sim, int topFloor)
        {
            for (int f = 0; f <= topFloor; f++) TestTower.Do(sim, Command.PlaceFloor(0, 0, f, 30, 1));
        }

        [Test]
        public void ANewTowerHas130FloorsAndAStandardElevatorSpans30()
        {
            TowerSim sim = TestTower.NewSim();
            Assert.AreEqual(130, sim.Grid.MaxFloor);
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, 30, 2));
            Assert.AreEqual(RejectReason.InvalidSpan, sim.Validate(Command.ExtendTransport(sim.State.Transports[0].Id, 31)));
        }

        [Test]
        public void FloorPlateAbove15NeedsASkyLobbyOnTheTopFloorOfTheBlockBelow()
        {
            TowerSim sim = Gated();
            Plate(sim, 15);
            Assert.AreEqual(RejectReason.NeedsSkyLobby, sim.Validate(Command.PlaceFloor(0, 0, 16, 30, 1)));
            Assert.AreEqual(RejectReason.WrongFloor, sim.Validate(Command.PlaceRoom(TestBlueprints.SkyLobby, 0, 0, 14)), "Sky lobbies stand on multiples of 15 only.");
            Assert.AreEqual(RejectReason.WrongFloor, sim.Validate(Command.PlaceRoom(TestBlueprints.SkyLobby, 0, 0, 0)), "The ground floor has its lobby.");
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.SkyLobby, 0, 0, 15));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceFloor(0, 0, 16, 30, 1)));
            for (int f = 16; f <= 30; f++) TestTower.Do(sim, Command.PlaceFloor(0, 0, f, 30, 1));
            Assert.AreEqual(RejectReason.NeedsSkyLobby, sim.Validate(Command.PlaceFloor(0, 0, 31, 30, 1)), "The next block needs its own.");
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.SkyLobby, 0, 0, 30));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceFloor(0, 0, 31, 30, 1)));
        }

        [Test]
        public void BasementsAreNotGatedAndTheGateCanBeSwitchedOff()
        {
            TowerSim sim = Gated();
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 0, 30, 1));
            TestTower.Do(sim, Command.PlaceFloor(0, 0, -1, 30, 1));
            for (int f = -2; f >= -10; f--) TestTower.Do(sim, Command.PlaceFloor(0, 0, f, 30, 1));
            TowerSim open = TestTower.NewSim(); // the test set turns the rule off
            Plate(open, 20);
        }

        [Test]
        public void AShaftThroughAnUnopenedBlockIsRefusedUntilTheSkyLobbyStands()
        {
            TowerSim sim = Gated();
            Plate(sim, 15);
            Assert.AreEqual(RejectReason.NeedsSkyLobby, sim.Validate(Command.PlaceTransport(TestBlueprints.Elevator, 24, 0, 0, 20, 1)));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Lobby, 23, 0, 0));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.SkyLobby, 0, 0, 15));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, 24, 0, 0, 15, 1));
            TransportState shaft = sim.State.Transports[0];
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.ExtendTransport(shaft.Id, 20)), "Extending lays plate above 15, which the lobby now allows.");
        }

        [Test]
        public void ASkyLobbyThatFloorsAboveRelyOnCannotBeDemolishedAndHasNoTenant()
        {
            TowerSim sim = Gated();
            Plate(sim, 15);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.SkyLobby, 0, 0, 15));
            RoomState lobby = TestTower.LastRoom(sim);
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 16, 30, 1));
            Assert.AreEqual(RejectReason.WouldRemoveSupport, sim.Validate(Command.Demolish(0, 0, 15)));
            TestTower.Run(sim, GameClock.TicksPerDay * 3);
            Assert.AreEqual(OccupancyState.Vacant, lobby.Occupancy, "A sky lobby is structure: nobody rents it.");
            Assert.Less(sim.State.Economy.Balance, 100000000000L - 4000000, "It costs to build and to keep.");
        }

        [Test]
        public void AnOlderTowerKeepsWhatItBuiltAndGainsRoomAbove()
        {
            TowerSim sim = StressTests.BuildStressTower(7);
            TestTower.Run(sim, 50);
            string json = SaveCodec.Save(sim, "0.1.0", "t", "t");
            // The same tower as a save made before the grid grew: 40 floors.
            json = json.Replace("\"MaxFloor\": 130", "\"MaxFloor\": 40").Replace("\"SaveFormatVersion\": " + SaveCodec.CurrentFormatVersion, "\"SaveFormatVersion\": 5");
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(json, sim.Blueprints, out loaded, out header, out error), error);
            Assert.AreEqual(130, loaded.Grid.MaxFloor);
            Assert.AreEqual(sim.State.FloorCells.Count, loaded.State.FloorCells.Count);
            Assert.AreEqual(sim.State.Rooms.Count, loaded.State.Rooms.Count);
        }

        private static TransportState ElevatorOf(TowerSim sim)
        {
            foreach (TransportState t in sim.State.Transports) if (t.Cars.Count > 0) return t;
            return null;
        }

        [Test]
        public void ASkippedFloorHasNoStopAndNoRouteThroughTheShaft()
        {
            TowerSim sim = TestTower.NewSim(5);
            TestTower.BuildScripted(sim, 12, 2);
            TestTower.OccupyAll(sim);
            TransportState shaft = ElevatorOf(sim);
            RoomState lobby = null, office = null;
            foreach (RoomState r in sim.State.Rooms)
            {
                if (r.Def.Category == Game.Simulation.Blueprints.RoomCategory.Entrance) lobby = r;
                if (r.Floor == 8 && r.Def.Id == TestBlueprints.Office) office = r;
            }
            Assert.IsTrue(sim.Routes.Get(lobby, office).Found);
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SetServedFloor(shaft.Id, 0, false)), "The entry floor always stops.");
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SetServedFloor(shaft.Id, 12, false)), "So does the top.");
            Assert.AreEqual(RejectReason.UnknownTarget, sim.Validate(Command.SetServedFloor(999, 5, false)));
            TestTower.Do(sim, Command.SetServedFloor(shaft.Id, 8, false));
            Assert.IsFalse(shaft.Serves(8));
            Assert.IsFalse(sim.Routes.Get(lobby, office).Found, "Nothing else reaches floor 8.");
            for (int i = 0; i < GameClock.TicksPerDay; i++)
            {
                sim.Tick();
                foreach (CarState car in shaft.Cars)
                    if (car.StopTicksLeft > 0f && System.Math.Abs(car.Position - 8f) < 0.001f) Assert.Fail("A car stopped at the skipped floor on tick " + sim.State.Clock.Tick);
            }
            string problem;
            Assert.IsTrue(sim.CheckPeopleConservation(out problem), problem);
            TestTower.Do(sim, Command.SetServedFloor(shaft.Id, 8, true));
            Assert.IsTrue(sim.Routes.Get(lobby, office).Found, "The stop is back.");
        }

        [Test]
        public void PeopleWaitingAtAFloorThatStopsBeingServedReplanAndNobodyIsLost()
        {
            TowerSim sim = TestTower.NewSim(6);
            TestTower.BuildScripted(sim, 12, 1);
            TestTower.OccupyAll(sim);
            TransportState shaft = ElevatorOf(sim);
            // Run into the morning rush until someone waits at floor 6, then skip it.
            bool waiting = false;
            for (int i = 0; i < GameClock.TicksPerDay && !waiting; i++)
            {
                sim.Tick();
                waiting = shaft.QueueAt(6, 1).People + shaft.QueueAt(6, -1).People > 0;
            }
            Assert.IsTrue(waiting, "Somebody queued at floor 6.");
            TestTower.Do(sim, Command.SetServedFloor(shaft.Id, 6, false));
            Assert.AreEqual(0, shaft.QueueAt(6, 1).People + shaft.QueueAt(6, -1).People);
            for (int i = 0; i < 600; i++)
            {
                sim.Tick();
                string problem;
                Assert.IsTrue(sim.CheckPeopleConservation(out problem), problem);
            }
        }


        [Test]
        public void ASixtyFloorTowerOfTwoBanksAndSkyLobbiesRunsThreeDaysWithPeopleKept()
        {
            TowerSim sim = Gated();
            int column = TestTower.ElevatorColumn;
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 0, TestTower.GroundWidth, 1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Lobby, TestTower.LobbyColumn, 0, 0));
            for (int f = 1; f <= 60; f++)
            {
                sim.Enqueue(Command.PlaceFloor(0, 0, f, column + 2, 1));
                sim.Tick();
                if (f % 15 == 0) sim.Enqueue(Command.PlaceRoom(TestBlueprints.SkyLobby, 0, 0, f));
                else
                {
                    sim.Enqueue(Command.PlaceRoom(TestBlueprints.Office, 16, 0, f));
                    sim.Enqueue(Command.PlaceRoom(TestBlueprints.Apartment, 20, 0, f));
                }
                sim.Tick();
            }
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, column, 0, 0, 30, 5));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, column + 1, 0, 30, 60, 5));
            TestTower.OccupyAll(sim);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            long carried = 0;
            for (int i = 0; i < GameClock.TicksPerDay * 3; i++)
            {
                sim.Tick();
                if (i % 200 == 0)
                {
                    string problem;
                    Assert.IsTrue(sim.CheckPeopleConservation(out problem), "Tick " + sim.State.Clock.Tick + ": " + problem);
                }
            }
            foreach (TransportState t in sim.State.Transports)
                for (int h = 0; h < 24; h++) carried += t.RidersFromEntryYesterday[h] + t.RidersToEntryYesterday[h] + t.RidersBetweenYesterday[h];
            Assert.Greater(carried, 0, "People rode the banks.");
            TestContext.WriteLine("Three days of a 60-floor tower: " + clock.ElapsedMilliseconds + " ms, " + sim.State.Rooms.Count + " rooms, " + carried + " riders yesterday.");
            Assert.Less(clock.ElapsedMilliseconds, 120000, "Three game days should take well under two minutes headless.");
        }

        [Test]
        public void SkippedFloorsSurviveASave()
        {
            TowerSim sim = TestTower.NewSim(5);
            TestTower.BuildScripted(sim, 12, 2);
            TransportState shaft = ElevatorOf(sim);
            TestTower.Do(sim, Command.SetServedFloor(shaft.Id, 4, false));
            TestTower.Do(sim, Command.SetServedFloor(shaft.Id, 9, false));
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", "t"), sim.Blueprints, out loaded, out header, out error), error);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            TransportState again = ElevatorOf(loaded);
            Assert.IsFalse(again.Serves(4));
            Assert.IsFalse(again.Serves(9));
            Assert.IsTrue(again.Serves(5));
        }
    }
}
