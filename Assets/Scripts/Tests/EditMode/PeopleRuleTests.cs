using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using Game.Simulation.Transport;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>How people choose their way: lobbies, stairs before elevators, and visitors from outside.</summary>
    public class PeopleRuleTests
    {
        private const int Top = 6;

        /// <summary>Ground floor to column 33, floors 1 to Top to column 23, an office per floor at column 16. No lobby, no transport.</summary>
        private static TowerSim Shell(out List<RoomState> offices)
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.BuildReference());
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 0, TestTower.GroundWidth, 1));
            for (int f = 1; f <= Top; f++) TestTower.Do(sim, Command.PlaceFloor(0, 0, f, TestTower.ElevatorColumn, 1));
            offices = new List<RoomState>();
            for (int f = 0; f <= Top; f++)
            {
                TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 16, 0, f));
                offices.Add(TestTower.LastRoom(sim));
            }
            return sim;
        }

        private static int Rides(TowerSim sim, RoomState from, RoomState to, TransportKind kind)
        {
            RouteEntry route = sim.Routes.Get(from, to);
            Assert.IsTrue(route.Found, "No route from room " + from.Id + " to room " + to.Id);
            int n = 0;
            foreach (RouteLeg leg in route.Legs)
                if (leg.Kind == LegKind.Ride && sim.FindTransport(leg.TransportId).Def.Kind == kind) n += System.Math.Abs(leg.ToFloor - leg.FromFloor);
            return n;
        }

        [Test]
        public void AnElevatorOpensOnTheGroundFloorOnlyWhereItStandsInALobby()
        {
            List<RoomState> offices;
            TowerSim sim = Shell(out offices);
            // The lobby stands two cells away from the shaft.
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Lobby, 26, 0, 0));
            RoomState far = TestTower.LastRoom(sim);
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, Top));
            TransportState shaft = sim.State.Transports[0];
            Assert.IsFalse(TransportGraph.OpensAt(sim, shaft, 0));
            Assert.IsTrue(TransportGraph.OpensAt(sim, shaft, 1));
            Assert.IsFalse(offices[Top].Reachable, "Nobody can board on the ground floor, so the upper floors are cut off.");
            Assert.IsTrue(offices[0].Reachable, "The ground floor is walked to.");
            Assert.Less(sim.RouteCost(far.Id, offices[Top].Id), 0f);

            // A second, narrow lobby around the shaft opens the stop.
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Lobby, 23, 0, 0, 0, 3));
            Assert.IsTrue(TransportGraph.OpensAt(sim, shaft, 0));
            Assert.IsTrue(offices[Top].Reachable);
            Assert.Greater(sim.RouteCost(far.Id, offices[Top].Id), 0f, "Routes worked out before the lobby came are worked out again.");

            // Taking it away shuts the stop again.
            TestTower.Do(sim, Command.Demolish(23, 0, 0));
            Assert.IsFalse(offices[Top].Reachable);
            Assert.Less(sim.RouteCost(far.Id, offices[Top].Id), 0f);

            // Stairs up to the first floor make the shaft useful from there: only its ground stop is shut.
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, TestTower.StairsColumn, 0, 0, 1));
            Assert.IsTrue(offices[Top].Reachable);
            Assert.AreEqual(1, Rides(sim, far, offices[Top], TransportKind.Stairs));
            Assert.AreEqual(Top - 1, Rides(sim, far, offices[Top], TransportKind.Elevator));
        }

        [Test]
        public void PeopleTakeTheStairsForUpToThreeFlightsAndTheElevatorBeyond()
        {
            List<RoomState> offices;
            TowerSim sim = Shell(out offices);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Lobby, TestTower.LobbyColumn, 0, 0));
            RoomState lobby = TestTower.LastRoom(sim);
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, Top));
            TestTower.Stairwell(sim, TestTower.StairsColumn, 0, Top);
            for (int f = 1; f <= Top; f++)
            {
                int stairs = Rides(sim, lobby, offices[f], TransportKind.Stairs);
                int lift = Rides(sim, lobby, offices[f], TransportKind.Elevator);
                if (f <= 3)
                {
                    Assert.AreEqual(f, stairs, "Floor " + f + " is within three flights: stairs all the way.");
                    Assert.AreEqual(0, lift);
                }
                else
                {
                    Assert.LessOrEqual(stairs, 3, "Floor " + f + ": never more than three flights when an elevator can do the rest.");
                    Assert.Greater(lift, 0);
                }
                Assert.AreEqual(Rides(sim, offices[f], lobby, TransportKind.Stairs), stairs, "The same choice on the way down.");
            }
            // Between two upper floors the rule is the same.
            Assert.AreEqual(3, Rides(sim, offices[2], offices[5], TransportKind.Stairs));
            Assert.AreEqual(0, Rides(sim, offices[1], offices[5], TransportKind.Stairs));
        }

        [Test]
        public void StairsCarryPeopleToAnElevatorThatStartsHigherUpButNeverForMoreThanThreeFlights()
        {
            List<RoomState> offices;
            TowerSim sim = Shell(out offices);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Lobby, TestTower.LobbyColumn, 0, 0));
            RoomState lobby = TestTower.LastRoom(sim);
            TestTower.Stairwell(sim, TestTower.StairsColumn, 0, Top);
            // With stairs alone the top floor is still reached: nobody is stranded for want of an elevator.
            Assert.AreEqual(Top, Rides(sim, lobby, offices[Top], TransportKind.Stairs));

            // The shaft lays its own floor from the second floor up; the tile under it on the first floor is what holds the top up.
            TestTower.Do(sim, Command.PlaceFloor(TestTower.ElevatorColumn, 0, 1, 1, 1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 2, Top));
            Assert.AreEqual(2, Rides(sim, lobby, offices[Top], TransportKind.Stairs), "Two flights up to where the elevator starts.");
            Assert.AreEqual(Top - 2, Rides(sim, lobby, offices[Top], TransportKind.Elevator));
            Assert.AreEqual(3, Rides(sim, lobby, offices[3], TransportKind.Stairs), "Three flights are still walked.");
        }

        [Test]
        public void AnEscalatorIsTakenInPlaceOfTheStairsBesideItAndCostsMoreToKeep()
        {
            List<RoomState> offices;
            TowerSim sim = Shell(out offices);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Lobby, TestTower.LobbyColumn, 0, 0));
            RoomState lobby = TestTower.LastRoom(sim);
            TestTower.Stairwell(sim, TestTower.StairsColumn, 0, 3);
            float byStairs = sim.RouteCost(lobby.Id, offices[3].Id);
            Assert.Greater(byStairs, 0f);

            // Two cells wide, one flight each, end to end like a stairwell.
            const int column = 12;
            TransportDef stairs, escalator;
            Assert.IsTrue(sim.Blueprints.TryGetTransport(TestBlueprints.Stairs, out stairs));
            Assert.IsTrue(sim.Blueprints.TryGetTransport(TestBlueprints.Escalator, out escalator));
            Assert.AreEqual(2, escalator.Width);
            for (int f = 0; f < 3; f++) TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Escalator, column, 0, f, f + 1));
            RouteEntry route = sim.Routes.Get(lobby, offices[3]);
            Assert.IsTrue(route.Found);
            int flights = 0;
            foreach (RouteLeg leg in route.Legs)
            {
                if (leg.Kind != LegKind.Ride) continue;
                Assert.AreEqual(TestBlueprints.Escalator, sim.FindTransport(leg.TransportId).Def.Id, "Every flight is ridden, none climbed.");
                flights += System.Math.Abs(leg.ToFloor - leg.FromFloor);
            }
            Assert.AreEqual(3, flights);
            Assert.Less(sim.RouteCost(lobby.Id, offices[3].Id), byStairs, "The ride is quicker than the climb.");

            Assert.Greater(escalator.UpkeepBase + escalator.UpkeepPerFloor, 2 * (stairs.UpkeepBase + stairs.UpkeepPerFloor), "The sink that pays for it.");
            Assert.Greater(escalator.FlowPerTick, stairs.FlowPerTick);

            // A day of people riding it, then the same tower from a save.
            for (int i = 0; i < GameClock.TicksPerDay; i++)
            {
                sim.Tick();
                if (i % 120 == 0) StressTests.AssertSane(sim);
            }
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.2.0", "t", "t"), sim.Blueprints, out loaded, out header, out error), error);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
        }

        private static void AssertConserved(TowerSim sim)
        {
            string problem;
            Assert.IsTrue(sim.CheckPeopleConservation(out problem), problem);
        }

        [Test]
        public void VisitorsFromOutsideComeToEatAndLeaveAgain()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildScripted(sim, 5);
            TestTower.OccupyAll(sim);
            VisitorState v = sim.State.Visitors;
            BalanceDef b = sim.Balance;
            int peak = 0;
            bool checkedPool = false;
            for (int i = 0; i < GameClock.TicksPerDay; i++)
            {
                sim.Tick();
                AssertConserved(sim);
                if (v.Inside > peak) peak = v.Inside;
                if (!checkedPool && GameClock.Hour(sim.State.Clock.Tick) == 12)
                {
                    checkedPool = true;
                    Assert.AreEqual(DayType.WorkDay, sim.CurrentDayType);
                    Assert.Greater(v.Workers, 0);
                    Assert.Greater(v.Residents, 0);
                    Assert.AreEqual(1, v.ShopKinds);
                    Assert.AreEqual(1, v.Connections);
                    float expected = b.VisitorBasePerDay + v.Residents * b.VisitorsPerResidentWorkDay + v.Workers * b.VisitorsPerWorkerWorkDay;
                    Assert.AreEqual(expected, v.PoolToday, 1e-3f);
                }
            }
            Assert.IsTrue(checkedPool);
            Assert.Greater(peak, 0, "Visitors were in the tower at some point.");
            Assert.AreEqual(0, v.Inside, "By the next morning every visitor has left.");
            int entered = v.EnteredToday + v.EnteredYesterday;
            Assert.Greater(entered, 0);
            Assert.LessOrEqual(entered, (int)v.PoolToday + 1, "No more come than the pool holds.");
            Assert.GreaterOrEqual(entered, (int)(v.PoolToday * 0.8f), "With room in the shops, nearly the whole pool comes.");
        }

        [Test]
        public void MoreVisitorsComeOnARestDayWhenPeopleLiveInTheTower()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildScripted(sim, 5);
            TestTower.OccupyAll(sim);
            VisitorState v = sim.State.Visitors;
            BalanceDef b = sim.Balance;
            while (sim.CurrentDayType == DayType.WorkDay || GameClock.Hour(sim.State.Clock.Tick) != 12) sim.Tick();
            float expected = b.VisitorBasePerDay + v.Residents * b.VisitorsPerResidentRestDay + v.Workers * b.VisitorsPerWorkerRestDay;
            Assert.AreEqual(expected, v.PoolToday, 1e-3f);
            Assert.Greater(v.Residents * b.VisitorsPerResidentRestDay, v.Residents * b.VisitorsPerResidentWorkDay, "Family and friends call on days off.");
            AssertConserved(sim);
        }

        [Test]
        public void NoShopsMeansNoVisitors()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 0, 0, 0));
            TestTower.OccupyAll(sim);
            TestTower.Run(sim, GameClock.TicksPerDay);
            Assert.AreEqual(0f, sim.State.Visitors.PoolToday);
            Assert.AreEqual(0, sim.State.Visitors.EnteredToday + sim.State.Visitors.EnteredYesterday);
        }

        [Test]
        public void VisitorsSurviveASaveAndTheLossOfTheLobby()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildScripted(sim, 5);
            TestTower.OccupyAll(sim);
            VisitorState v = sim.State.Visitors;
            while (v.Inside < 3) sim.Tick();

            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", "t"), sim.Blueprints, out loaded, out header, out error), error);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            for (int i = 0; i < 200; i++) { sim.Tick(); loaded.Tick(); }
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash(), "A loaded game carries on exactly as the original does.");

            // The only lobby goes while visitors are inside: they wait, and leave once there is a way out again.
            while (v.Inside < 3) sim.Tick();
            TestTower.Do(sim, Command.Demolish(TestTower.LobbyColumn, 0, 0));
            Assert.AreEqual(0, sim.Entrances.Count);
            for (int i = 0; i < 200; i++) { sim.Tick(); AssertConserved(sim); }
            Assert.Greater(v.Inside, 0, "Nobody vanishes for want of a door.");
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Lobby, TestTower.LobbyColumn, 0, 0));
            for (int i = 0; i < GameClock.TicksPerDay; i++)
            {
                sim.Tick();
                AssertConserved(sim);
                if (GameClock.Hour(sim.State.Clock.Tick) == 4 && v.Inside == 0) break;
            }
            Assert.AreEqual(0, v.Inside);
        }
    }
}
