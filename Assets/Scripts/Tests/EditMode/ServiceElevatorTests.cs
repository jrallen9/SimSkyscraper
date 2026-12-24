using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Milestone 3 step S3-06, second part: the service elevator, which only porters ride (Formulas.md 35).</summary>
    public sealed class ServiceElevatorTests
    {
        private const int ServiceColumn = 21;
        private const int Top = 5;

        private sealed class Stage
        {
            public TowerSim Sim;
            public RoomState Shop;
            public int ServiceId = -1, PassengerId = -1;
        }

        /// <summary>A shop and three homes on the fifth floor. A passenger elevator, a service elevator, or both run up to it.</summary>
        private static Stage Build(bool passenger, bool service)
        {
            var s = new Stage { Sim = TestTower.NewSim() };
            TowerSim sim = s.Sim;
            TestTower.BuildGround(sim);
            for (int f = 1; f <= Top; f++) TestTower.Do(sim, TestTower.UpperFloor(f));
            if (passenger)
            {
                TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, Top, 1));
                s.PassengerId = sim.State.Transports[sim.State.Transports.Count - 1].Id;
            }
            if (service)
            {
                TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.ServiceElevator, ServiceColumn, 0, 0, Top, 1));
                s.ServiceId = sim.State.Transports[sim.State.Transports.Count - 1].Id;
            }
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.FoodCounter, 2, 0, Top));
            s.Shop = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, s.Shop);
            for (int i = 0; i < 3; i++)
            {
                TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Apartment, 6 + i * 3, 0, Top));
                TestTower.Occupy(sim, TestTower.LastRoom(sim));
            }
            return s;
        }

        /// <summary>Runs the tower and counts who was seen on a ride leg of each elevator.</summary>
        private static void Watch(Stage s, int ticks, out int portersOnService, out int peopleOnService, out int portersOnPassenger, out int peopleOnPassenger)
        {
            portersOnService = peopleOnService = portersOnPassenger = peopleOnPassenger = 0;
            for (int i = 0; i < ticks; i++)
            {
                s.Sim.Tick();
                foreach (BatchState b in s.Sim.State.Batches)
                {
                    if (b.Count <= 0 || b.LegIndex >= b.Legs.Count) continue;
                    RouteLeg leg = b.Legs[b.LegIndex];
                    if (leg.Kind != LegKind.Ride) continue;
                    bool porter = b.CohortRoomId == VisitorState.FreightCohort;
                    if (leg.TransportId == s.ServiceId) { if (porter) portersOnService++; else peopleOnService++; }
                    else if (leg.TransportId == s.PassengerId) { if (porter) portersOnPassenger++; else peopleOnPassenger++; }
                }
            }
        }

        [Test]
        public void PortersTakeTheServiceElevatorAndPeopleNeverDo()
        {
            Stage s = Build(true, true);
            TestTower.SetStock(s.Sim, s.Shop, 10f);
            int ps, hs, pp, hp;
            Watch(s, 2 * GameClock.TicksPerDay, out ps, out hs, out pp, out hp);
            Assert.Greater(ps, 0, "Porters rode the service elevator.");
            Assert.AreEqual(0, hs, "Nobody else did.");
            Assert.AreEqual(0, pp, "With a service elevator there, porters kept out of the passenger car.");
            Assert.Greater(hp, 0, "People rode the passenger elevator.");
            Assert.Greater(s.Shop.Stock, 10f, "The goods arrived.");
            StressTests.AssertSane(s.Sim);
        }

        [Test]
        public void WithNoServiceElevatorPortersShareThePassengerCar()
        {
            Stage s = Build(true, false);
            TestTower.SetStock(s.Sim, s.Shop, 10f);
            int ps, hs, pp, hp;
            Watch(s, GameClock.TicksPerDay, out ps, out hs, out pp, out hp);
            Assert.Greater(pp, 0);
            Assert.Greater(s.Shop.Stock, 10f);
        }

        [Test]
        public void AServiceElevatorAloneBringsGoodsButDoesNotMakeAFloorReachableForPeople()
        {
            Stage s = Build(false, true);
            TestTower.SetStock(s.Sim, s.Shop, 10f);
            Assert.IsFalse(s.Shop.Reachable, "People cannot get to the fifth floor.");
            TestTower.Run(s.Sim, 6 * GameClock.TicksPerHour);
            Assert.Greater(s.Shop.Stock, 10f, "Porters can.");
            foreach (RoomState room in s.Sim.State.Rooms)
                if (room.Floor == Top) Assert.IsFalse(room.Reachable);
        }

        [Test]
        public void ADeliveryInTheServiceElevatorSurvivesASaveAndContinuesExactly()
        {
            Stage a = Build(true, true), b = Build(true, true);
            TestTower.SetStock(a.Sim, a.Shop, 10f); TestTower.SetStock(b.Sim, b.Shop, 10f);
            TestTower.Run(a.Sim, GameClock.TicksPerHour + 8);
            TestTower.Run(b.Sim, GameClock.TicksPerHour + 8);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(a.Sim, "0.1.0", "service", "t"), a.Sim.Blueprints, out loaded, out header, out error), error);
            TestTower.Run(b.Sim, GameClock.TicksPerDay);
            TestTower.Run(loaded, GameClock.TicksPerDay);
            Assert.AreEqual(b.Sim.ComputeStateHash(), loaded.ComputeStateHash());
        }
    }
}
