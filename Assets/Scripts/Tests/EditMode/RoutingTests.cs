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
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 1, TestTower.ElevatorColumn, 1));
            var changes = TestTower.Record<RoomReachabilityChanged>(sim);
            RoomState office = TestTower.StackOffices(sim, 0, 1);
            Assert.IsFalse(office.Reachable, "It stands on floor, but the floor has no way down.");
            Assert.IsTrue(changes.Exists(e => e.RoomId == office.Id && !e.Reachable));
            Assert.Less(sim.RouteCost(office.Id, Lobby(sim).Id), 0f);

            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, TestTower.ElevatorColumn, 0, 0, 1));
            Assert.IsTrue(office.Reachable);
            Assert.IsTrue(changes.Exists(e => e.RoomId == office.Id && e.Reachable));
            Assert.Greater(sim.RouteCost(office.Id, Lobby(sim).Id), 0f);

            TestTower.Do(sim, Command.Demolish(TestTower.ElevatorColumn, 0, 0));
            Assert.IsFalse(office.Reachable, "Taking the stairs away cuts the floor off again.");
        }

        // The three hand-computed cases use: WalkCellsPerTick 8, TransferPenalty 3, stairs TicksPerFloor 2 and
        // ComfortFloors 2, elevator FloorsPerTick 1, StopTicks 1, ExpectedStopsPerFloor 0.25.

        [Test]
        public void WalkOnlyCostMatchesTheFormula()
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.BuildReference());
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 16, 0, 0));
            RoomState office = TestTower.LastRoom(sim);
            // The office is entered at its door cell, column 17. The lobby is entered at its first cell, column 23.
            // Walk: 6 cells along the floor.
            Assert.AreEqual(6f / 8f, sim.RouteCost(office.Id, Lobby(sim).Id), 1e-5f);
        }

        [Test]
        public void StairsCostUsesTheEffortMultiplier()
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.BuildReference());
            TestTower.BuildGround(sim);
            for (int f = 1; f <= 3; f++) TestTower.Do(sim, Command.PlaceFloor(0, 0, f, TestTower.ElevatorColumn, 1));
            TestTower.Stairwell(sim, TestTower.ElevatorColumn, 0, 3);
            RoomState office = TestTower.StackOffices(sim, 16, 3);
            // Walk from the door at column 17 to the stairs at 24: 7 cells. Three flights of one floor each: 3 * 2 * (1 + (1/2)^2) = 7.5.
            // The flights meet on shared landings, so carrying on down the stairwell is no transfer. Walk from the stairs at 24 to the lobby at 23: 1 cell.
            float expected = 7f / 8f + 7.5f + 1f / 8f;
            Assert.AreEqual(expected, sim.RouteCost(office.Id, Lobby(sim).Id), 1e-4f);
        }

        [Test]
        public void ElevatorCostUsesTheGivenWait()
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.BuildReference());
            TestTower.BuildGround(sim);
            for (int f = 1; f <= 10; f++) TestTower.Do(sim, Command.PlaceFloor(0, 0, f, TestTower.ElevatorColumn, 1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, 10));
            RoomState office = TestTower.StackOffices(sim, 16, 10);
            TransportState elevator = sim.State.Transports[0];
            // Give the queues a known wait: 7 ticks going down from floor 10, 4 ticks going up from the ground.
            elevator.QueueAt(10, -1).RoutingWait = 7;
            elevator.QueueAt(0, 1).RoutingWait = 4;
            sim.Routes.WaitVersion++;
            // Down: walk 7 cells, wait 7, travel 10 floors at 1 per tick, stops 1 * (1 + 0.25 * 9) = 3.25, walk 1 cell.
            Assert.AreEqual(7f / 8f + 7f + 10f + 3.25f + 1f / 8f, sim.RouteCost(office.Id, Lobby(sim).Id), 1e-4f);
            // Up: the same walks, the ground-floor wait.
            Assert.AreEqual(1f / 8f + 4f + 10f + 3.25f + 7f / 8f, sim.RouteCost(Lobby(sim).Id, office.Id), 1e-4f);
        }

        [Test]
        public void ATransferBetweenTwoRidesCostsThePenalty()
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.BuildReference());
            TestTower.BuildGround(sim);
            // Stairs A at column 24 (floors 0-1), stairs B at column 22 (floors 1-2).
            TestTower.Do(sim, TestTower.UpperFloor(1));
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 2, 23, 1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, 24, 0, 0, 1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, 22, 0, 1, 2));
            RoomState office = TestTower.StackOffices(sim, 16, 2);
            // Floor 2: door at 17 to stairs B at 22: 5 cells. One floor of stairs: 2 * (1 + 0.25) = 2.5.
            // Floor 1: stairs B at 22 to stairs A at 24: 2 cells. One floor of stairs: 2.5.
            // Floor 0: stairs A at 24 to the lobby at 23: 1 cell. Two rides with a walk between them: one transfer penalty of 3.
            float expected = 5f / 8f + 2.5f + 2f / 8f + 2.5f + 1f / 8f + 3f;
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
            // Counted around each lookup: other systems look routes up on their own ticks.
            int computed = sim.RouteComputations;
            sim.RouteCost(low.Id, lobby.Id);
            Assert.AreEqual(computed, sim.RouteComputations, "A second lookup is served from the cache.");

            TestTower.Do(sim, Command.Demolish(19, 0, 10)); // a vacant apartment on the top floor
            computed = sim.RouteComputations;
            sim.RouteCost(low.Id, lobby.Id);
            Assert.AreEqual(computed, sim.RouteComputations, "An edit on floor 10 must not invalidate a route on floors 0 to 4.");
            sim.RouteCost(high.Id, lobby.Id);
            Assert.AreEqual(computed + 1, sim.RouteComputations, "The route from floor 10 is recomputed.");

            TestTower.Do(sim, Command.PlaceFloor(TestTower.GroundWidth, 0, 0, 1, 1));
            computed = sim.RouteComputations;
            sim.RouteCost(low.Id, lobby.Id);
            Assert.AreEqual(computed + 1, sim.RouteComputations, "An edit on a floor the route uses does invalidate it.");
        }
    }
}
