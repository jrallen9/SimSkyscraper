using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>S1-06: transport graph, reachability and routing.</summary>
    public class RoutingTests
    {
        private static RoomState Lobby(TowerSim sim) { return sim.State.Rooms[0]; }

        [Test]
        public void ARoomOnAFloorWithNoStairsOrElevatorIsUnreachableUntilStairsAreAdded()
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.BuildReference());
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceCorridor(0, TestTower.CorridorRow, 1, TestTower.ElevatorColumn, 1));
            var changes = TestTower.Record<RoomReachabilityChanged>(sim);
            RoomState office = TestTower.StackOffices(sim, 0, 1);
            Assert.IsFalse(office.Reachable, "Its door touches a corridor, but the floor has no way down.");
            Assert.IsTrue(changes.Exists(e => e.RoomId == office.Id && !e.Reachable));
            Assert.Less(sim.RouteCost(office.Id, Lobby(sim).Id), 0f);

            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, TestTower.ElevatorColumn, TestTower.CorridorRow, 0, 1));
            Assert.IsTrue(office.Reachable);
            Assert.IsTrue(changes.Exists(e => e.RoomId == office.Id && e.Reachable));
            Assert.Greater(sim.RouteCost(office.Id, Lobby(sim).Id), 0f);

            TestTower.Do(sim, Command.Demolish(TestTower.ElevatorColumn, TestTower.CorridorRow, 0));
            Assert.IsFalse(office.Reachable, "Taking the stairs away cuts the floor off again.");
        }

        // The three hand-computed cases use: WalkCellsPerTick 8, TransferPenalty 3, stairs TicksPerFloor 2 and
        // ComfortFloors 2, elevator FloorsPerTick 1, StopTicks 1, ExpectedStopsPerFloor 0.25.

        [Test]
        public void WalkOnlyCostMatchesTheFormula()
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.BuildReference());
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 16, TestTower.RoomRow, 0));
            RoomState office = TestTower.LastRoom(sim);
            // Office door cell is (17,5); it opens onto corridor cell (17,4). Lobby access is its origin (0,0).
            // Walk: 17 columns along the corridor to (0,4), then 4 rows down through the lobby to (0,0) = 21 cells.
            Assert.AreEqual(21f / 8f, sim.RouteCost(office.Id, Lobby(sim).Id), 1e-5f);
        }

        [Test]
        public void StairsCostUsesTheEffortMultiplier()
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.BuildReference());
            TestTower.BuildGround(sim);
            for (int f = 1; f <= 3; f++) TestTower.Do(sim, Command.PlaceCorridor(0, TestTower.CorridorRow, f, TestTower.ElevatorColumn, 1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, TestTower.ElevatorColumn, TestTower.CorridorRow, 0, 3));
            RoomState office = TestTower.StackOffices(sim, 16, 3);
            // The door opens onto (17,4). Walk (17,4) -> stairs (24,4): 7 cells. Stairs 3 floors: 3 * 2 * (1 + (3/2)^2) = 19.5.
            // Walk stairs (24,4) -> lobby origin (0,0): 24 + 4 = 28 cells. One ride, so no transfer penalty.
            float expected = 7f / 8f + 19.5f + 28f / 8f;
            Assert.AreEqual(expected, sim.RouteCost(office.Id, Lobby(sim).Id), 1e-4f);
        }

        [Test]
        public void ElevatorCostUsesTheGivenWait()
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.BuildReference());
            TestTower.BuildGround(sim);
            for (int f = 1; f <= 10; f++) TestTower.Do(sim, Command.PlaceCorridor(0, TestTower.CorridorRow, f, TestTower.ElevatorColumn, 1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, TestTower.CorridorRow, 0, 10));
            RoomState office = TestTower.StackOffices(sim, 16, 10);
            TransportState elevator = sim.State.Transports[0];
            // Give the queues a known wait: 7 ticks going down from floor 10, 4 ticks going up from the ground.
            elevator.QueueAt(10, -1).RoutingWait = 7;
            elevator.QueueAt(0, 1).RoutingWait = 4;
            sim.Routes.WaitVersion++;
            // Down: walk 7 cells, wait 7, travel 10 floors at 1 per tick, stops 1 * (1 + 0.25 * 9) = 3.25, walk 28 cells.
            Assert.AreEqual(7f / 8f + 7f + 10f + 3.25f + 28f / 8f, sim.RouteCost(office.Id, Lobby(sim).Id), 1e-4f);
            // Up: the same walks, the ground-floor wait.
            Assert.AreEqual(28f / 8f + 4f + 10f + 3.25f + 7f / 8f, sim.RouteCost(Lobby(sim).Id, office.Id), 1e-4f);
        }

        [Test]
        public void ATransferBetweenTwoRidesCostsThePenalty()
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.BuildReference());
            TestTower.BuildGround(sim);
            // Ground: corridor to column 26, stairs A at column 27 (floors 0-1), a corridor cell at 28 to carry stairs B.
            TestTower.Do(sim, Command.PlaceCorridor(24, TestTower.CorridorRow, 0, 3, 1));
            TestTower.Do(sim, Command.PlaceCorridor(28, TestTower.CorridorRow, 0, 1, 1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, 27, TestTower.CorridorRow, 0, 1));
            TestTower.Do(sim, Command.PlaceCorridor(0, TestTower.CorridorRow, 1, 27, 1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, 28, TestTower.CorridorRow, 1, 2)); // stairs B, floors 1-2
            TestTower.Do(sim, Command.PlaceCorridor(0, TestTower.CorridorRow, 2, 28, 1));
            RoomState office = TestTower.StackOffices(sim, 16, 2);
            // Floor 2: (17,4) -> stairs B (28,4): 11 cells. One floor of stairs: 2 * (1 + 0.25) = 2.5.
            // Floor 1: (28,4) -> stairs A (27,4): 1 cell. One floor of stairs: 2.5.
            // Floor 0: (27,4) -> lobby origin (0,0): 27 + 4 = 31 cells. Two rides: one transfer penalty of 3.
            float expected = 11f / 8f + 2.5f + 1f / 8f + 2.5f + 31f / 8f + 3f;
            Assert.AreEqual(expected, sim.RouteCost(office.Id, Lobby(sim).Id), 1e-4f);
        }

        [Test]
        public void EditingFloorTenDoesNotRecomputeRoutesThatUseOnlyLowFloors()
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.BuildReference());
            TestTower.BuildScripted(sim, 10, 1);
            RoomState lobby = Lobby(sim);
            RoomState low = null, high = null;
            foreach (RoomState room in sim.State.Rooms)
            {
                if (room.Floor == 4 && low == null) low = room;
                if (room.Floor == 10 && high == null) high = room;
            }
            Assert.Greater(sim.RouteCost(low.Id, lobby.Id), 0f);
            Assert.Greater(sim.RouteCost(high.Id, lobby.Id), 0f);
            int computed = sim.RouteComputations;
            sim.RouteCost(low.Id, lobby.Id);
            Assert.AreEqual(computed, sim.RouteComputations, "A second lookup is served from the cache.");

            TestTower.Do(sim, Command.Demolish(19, TestTower.RoomRow, 10)); // a vacant apartment on the top floor
            sim.RouteCost(low.Id, lobby.Id);
            Assert.AreEqual(computed, sim.RouteComputations, "An edit on floor 10 must not invalidate a route on floors 0 to 4.");
            sim.RouteCost(high.Id, lobby.Id);
            Assert.AreEqual(computed + 1, sim.RouteComputations, "The route from floor 10 is recomputed.");

            TestTower.Do(sim, Command.PlaceCorridor(30, TestTower.CorridorRow, 0, 1, 1));
            sim.RouteCost(low.Id, lobby.Id);
            Assert.AreEqual(computed + 2, sim.RouteComputations, "An edit on a floor the route uses does invalidate it.");
        }
    }
}
