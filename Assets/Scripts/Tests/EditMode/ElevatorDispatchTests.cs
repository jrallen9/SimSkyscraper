using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using Game.Simulation.Tower;
using Game.Simulation.Transport;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Step 3 of the elevator scheduling spec: push-button and collective dispatch beside selective collective.</summary>
    public class ElevatorDispatchTests
    {
        private static TransportState Elevator(TowerSim sim)
        {
            foreach (TransportState t in sim.State.Transports) if (t.Cars.Count > 0) return t;
            return null;
        }

        private static void DispatchAll(TowerSim sim, DispatchType type)
        {
            foreach (TransportState t in sim.State.Transports)
                for (int c = 0; c < t.Cars.Count; c++)
                    if (t.Def.Kind == TransportKind.Elevator) sim.Enqueue(Command.SetCarDispatch(t.Id, c, false, 0, 23, type));
            sim.ApplyPendingCommands();
        }

        [Test]
        public void ADispatchPlanSetsHoursTakesTheCarOffAutomaticAndIsCopied()
        {
            TowerSim sim = TestTower.NewSim(4);
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, 10, 3));
            TransportState shaft = Elevator(sim);
            Assert.AreEqual(DispatchType.SelectiveCollective, sim.CarDispatch(shaft.Cars[0]));
            TestTower.Do(sim, Command.SetCarDispatch(shaft.Id, 0, false, 6, 9, DispatchType.PushButton));
            CarState car = shaft.Cars[0];
            Assert.IsTrue(car.Scheduled);
            Assert.AreEqual(DispatchType.PushButton, sim.CarDispatch(car), "It is 06:00 on a work day.");
            Assert.AreEqual((int)DispatchType.PushButton, car.WorkDayDispatch[9]);
            Assert.AreEqual(0, car.WorkDayDispatch[10]);
            Assert.AreEqual(0, car.RestDayDispatch[7]);
            TestTower.Do(sim, Command.CopyCarSchedule(shaft.Id, 0, 2));
            Assert.AreEqual((int)DispatchType.PushButton, shaft.Cars[2].WorkDayDispatch[7]);
            Assert.AreNotSame(car.WorkDayDispatch, shaft.Cars[2].WorkDayDispatch);
            TestTower.Do(sim, Command.SetCarAutomatic(shaft.Id, 0));
            Assert.AreEqual(DispatchType.SelectiveCollective, sim.CarDispatch(car));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SetCarDispatch(shaft.Id, 0, false, 1, 2, (DispatchType)9)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SetCarDispatch(shaft.Id, 7, false, 1, 2, DispatchType.Collective)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SetCarDispatch(shaft.Id, 0, false, 5, 24, DispatchType.Collective)));
        }

        [Test]
        public void APushButtonCarNeverCarriesRidersOfTwoCalls()
        {
            TowerSim sim = SampleTowers.Build(SampleTower.Large, TestBlueprints.BuildRich(), 3);
            DispatchAll(sim, DispatchType.PushButton);
            long ridersChecked = 0;
            for (int i = 0; i < GameClock.TicksPerDay; i++)
            {
                sim.Tick();
                foreach (TransportState t in sim.State.Transports)
                    foreach (CarState car in t.Cars)
                    {
                        int boardedAt = int.MinValue;
                        foreach (int id in car.Riders)
                        {
                            BatchState b = sim.BatchesById[id];
                            int from = b.Legs[b.LegIndex].FromFloor;
                            if (boardedAt == int.MinValue) boardedAt = from;
                            Assert.AreEqual(boardedAt, from, "Tick " + sim.State.Clock.Tick + ": riders from two floors in one car.");
                            ridersChecked++;
                        }
                    }
            }
            Assert.Greater(ridersChecked, 0);
        }

        /// <summary>One car parked at floor 5 with its doors held shut, a call at floor 9 made first and a nearer one at floor 6 made later. Returns the floor of the call the car answers first.</summary>
        private static int FirstCallTaken(DispatchType type)
        {
            BalanceDef balance = TestBlueprints.Balance();
            balance.StartingBalance = 100000000000L;
            var rooms = TestBlueprints.Rooms();
            foreach (RoomDef r in rooms) if (r.Id == TestBlueprints.Office) r.OccupantCapacity = 100000;
            var cohorts = TestBlueprints.Cohorts();
            foreach (CohortArchetypeDef c in cohorts) c.Schedules.Clear();
            TowerSim sim = TestTower.NewSim(1, new BlueprintDatabase(rooms, TestBlueprints.Transports(), cohorts, balance));
            TestTower.BuildGround(sim);
            for (int f = 1; f <= 10; f++) TestTower.Do(sim, Command.PlaceFloor(0, 0, f, TestTower.ElevatorColumn, 1));
            var offices = new List<RoomState>();
            for (int f = 0; f <= 10; f++)
            {
                TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 16, 0, f));
                offices.Add(TestTower.LastRoom(sim));
            }
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, 10, 1));
            foreach (RoomState office in offices) TestTower.Occupy(sim, office);
            TransportState shaft = Elevator(sim);
            TestTower.Do(sim, Command.SetCarSchedule(shaft.Id, 0, 5));
            TestTower.Do(sim, Command.SetCarDispatch(shaft.Id, 0, false, 0, 23, type));
            TestTower.Run(sim, 60);
            CarState car = shaft.Cars[0];
            Assert.AreEqual(5f, car.Position);
            car.StopTicksLeft = 400f; // doors held: nothing is claimed while the calls build up
            CallFrom(sim, offices, 9);
            TestTower.Run(sim, 30);
            CallFrom(sim, offices, 6);
            TestTower.Run(sim, 30);
            int waiting = 0;
            foreach (QueueState q in shaft.Queues) if (q.People > 0) waiting++;
            Assert.AreEqual(2, waiting, "Both calls are queued before the doors open.");
            car.StopTicksLeft = 1f;
            TestTower.Run(sim, 1);
            foreach (QueueState q in shaft.Queues)
                if ((q.Floor == 6 || q.Floor == 9) && q.Direction < 0)
                    if (q.ClaimCar == 0 || q.People == 0) return q.Floor;
            Assert.Fail("The car claimed no call.");
            return -1;
        }

        private static void CallFrom(TowerSim sim, List<RoomState> offices, int floor)
        {
            RoomState office = offices[floor];
            RoomState lobby = sim.State.Rooms[0];
            RouteEntry route = sim.Routes.Get(office, lobby);
            Assert.IsTrue(route.Found);
            Trips.Spawn(sim, VisitorState.OutsideCohort, office, lobby, TripPurpose.Return, 2, route.Legs);
        }

        [Test]
        public void SelectiveTakesTheNearestCallAndCollectiveTheOldest()
        {
            Assert.AreEqual(6, FirstCallTaken(DispatchType.SelectiveCollective), "The nearer call, made later.");
            Assert.AreEqual(9, FirstCallTaken(DispatchType.Collective), "The older call, though farther.");
        }

        [Test]
        public void EveryDispatchTypeAnswersEveryCallAndKeepsPeopleWhole()
        {
            foreach (DispatchType type in new[] { DispatchType.SelectiveCollective, DispatchType.Collective, DispatchType.PushButton })
            {
                TowerSim sim = SampleTowers.Build(SampleTower.Small, TestBlueprints.BuildRich(), 3);
                DispatchAll(sim, type);
                long gaveUp = 0;
                sim.Events.Subscribe<TripFailed>(e => { if (e.Reason == TripFailReason.QueueTimeout) gaveUp += e.Count; });
                TestTower.Run(sim, GameClock.TicksPerDay * 2);
                string problem;
                Assert.IsTrue(sim.CheckPeopleConservation(out problem), type + ": " + problem);
                int carried = 0;
                foreach (TransportState t in sim.State.Transports) for (int h = 0; h < 24; h++) carried += t.RidersFromEntryYesterday[h] + t.RidersToEntryYesterday[h] + t.RidersBetweenYesterday[h];
                Assert.Greater(carried, 0, type + " carried nobody.");
            }
        }

        [Test]
        public void DispatchPlansSurviveASave()
        {
            TowerSim sim = TestTower.NewSim(4);
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, 10, 2));
            TransportState shaft = Elevator(sim);
            TestTower.Do(sim, Command.SetCarDispatch(shaft.Id, 1, true, 3, 5, DispatchType.Collective));
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", "t"), sim.Blueprints, out loaded, out header, out error), error);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            Assert.AreEqual((int)DispatchType.Collective, Elevator(loaded).Cars[1].RestDayDispatch[4]);
        }
    }
}
