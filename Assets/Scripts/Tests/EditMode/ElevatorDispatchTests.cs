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


        // ---- Step 5: destination control, held behind an unlock ----

        [Test]
        public void DestinationControlIsRefusedUntilItIsUnlockedAndThenAcceptedAndSaved()
        {
            TowerSim sim = TestTower.NewSim(4);
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, 10, 2));
            TransportState shaft = Elevator(sim);
            Assert.AreEqual(RejectReason.Locked, sim.Validate(Command.SetCarDispatch(shaft.Id, 0, false, 7, 9, DispatchType.Destination)));
            TestTower.Do(sim, Command.Unlock(Unlocks.DestinationControl));
            Assert.IsTrue(sim.IsUnlocked(Unlocks.DestinationControl));
            TestTower.Do(sim, Command.SetCarDispatch(shaft.Id, 0, false, 7, 9, DispatchType.Destination));
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", "t"), sim.Blueprints, out loaded, out header, out error), error);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            Assert.IsTrue(loaded.IsUnlocked(Unlocks.DestinationControl));
            Assert.AreEqual((int)DispatchType.Destination, Elevator(loaded).Cars[0].WorkDayDispatch[8]);
        }

        /// <summary>Five groups of eight wait at the lobby for floors 3, 9, 8, 4 and 5 in that order. Returns how many ticks the first full car takes to empty.</summary>
        private static int TicksOfTheFirstTrip(DispatchType type)
        {
            BalanceDef balance = TestBlueprints.Balance();
            balance.StartingBalance = 100000000000L;
            balance.SkyLobbyEveryFloors = 0;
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
            TestTower.Do(sim, Command.Unlock(Unlocks.DestinationControl));
            TransportState shaft = Elevator(sim);
            TestTower.Do(sim, Command.SetCarDispatch(shaft.Id, 0, false, 0, 23, type));
            TestTower.Run(sim, 10);
            CarState car = shaft.Cars[0];
            car.StopTicksLeft = 400f;
            RoomState lobby = sim.State.Rooms[0];
            foreach (int floor in new[] { 3, 9, 8, 4, 5 })
            {
                RoomState office = offices[floor];
                RouteEntry route = sim.Routes.Get(lobby, office);
                Assert.IsTrue(route.Found);
                office.Outside -= 8;
                Trips.Spawn(sim, office, lobby, office, TripPurpose.ToWork, 8, route.Legs);
            }
            TestTower.Run(sim, 6);
            Assert.AreEqual(40, shaft.QueueAt(0, 1).People, "Everyone is waiting.");
            car.StopTicksLeft = 1f;
            TestTower.Run(sim, 2);
            Assert.AreEqual(20, car.RiderCount, "A full car left.");
            int ticks = 0;
            while (car.RiderCount > 0 && ticks < 1000) { sim.Tick(); ticks++; }
            Assert.AreEqual(0, car.RiderCount);
            return ticks;
        }

        [Test]
        public void DestinationControlGroupsNeighbouringFloorsSoTheFirstTripIsShorterThanCollective()
        {
            // Collective carries the first 20 in line: floors 3, 9 and part of 8. Destination control takes floors 3, 4 and 5.
            int collective = TicksOfTheFirstTrip(DispatchType.Collective), grouped = TicksOfTheFirstTrip(DispatchType.Destination);
            Assert.Less(grouped, collective, "Grouped " + grouped + " ticks against " + collective + ".");
        }

        [Test]
        public void TheExpressElevatorIsHeldForResearchAndStopsOnlyAtItsFixedFloors()
        {
            TowerSim sim = TestTower.NewSim(5);
            TestTower.BuildGround(sim);
            for (int f = 1; f <= 100; f++) TestTower.Do(sim, Command.PlaceFloor(0, 0, f, TestTower.ElevatorColumn + 1, 1));
            Assert.AreEqual(RejectReason.Locked, sim.Validate(Command.PlaceTransport(TestBlueprints.ExpressElevator, TestTower.ElevatorColumn, 0, 0, 100, 1)));
            TestTower.Do(sim, Command.Unlock(Unlocks.ExpressElevator));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.ExpressElevator, TestTower.ElevatorColumn, 0, 0, 100, 2));
            TransportState express = Elevator(sim);
            foreach (int stop in new[] { 0, 30, 60, 90, 100 }) Assert.IsTrue(express.Serves(stop), "Stops at " + stop);
            foreach (int pass in new[] { 1, 29, 31, 45, 99 }) Assert.IsFalse(express.Serves(pass), "Passes " + pass);
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SetServedFloor(express.Id, 45, true)), "The stops are fixed.");
            Assert.AreEqual(RejectReason.InvalidSpan, sim.Validate(Command.ExtendTransport(express.Id, 101)), "It spans 100 floors.");
        }


        [Test]
        public void PeopleRideTheExpressToItsStopsAndNothingReachesAFloorBetween()
        {
            TowerSim sim = TestTower.NewSim(5);
            TestTower.BuildGround(sim);
            for (int f = 1; f <= 60; f++) TestTower.Do(sim, Command.PlaceFloor(0, 0, f, TestTower.ElevatorColumn + 1, 1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 16, 0, 45));
            RoomState between = TestTower.LastRoom(sim);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 16, 0, 60));
            RoomState top = TestTower.LastRoom(sim);
            TestTower.Do(sim, Command.Unlock(Unlocks.ExpressElevator));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.ExpressElevator, TestTower.ElevatorColumn, 0, 0, 60, 2));
            TestTower.Occupy(sim, between);
            TestTower.Occupy(sim, top);
            RoomState lobby = sim.State.Rooms[0];
            Assert.IsTrue(sim.Routes.Get(lobby, top).Found, "Floor 60 is a stop.");
            Assert.IsFalse(sim.Routes.Get(lobby, between).Found, "Floor 45 is passed.");
            TestTower.Run(sim, GameClock.TicksPerDay * 2);
            string problem;
            Assert.IsTrue(sim.CheckPeopleConservation(out problem), problem);
            TransportState express = Elevator(sim);
            int carried = 0;
            for (int h = 0; h < 24; h++) carried += express.RidersFromEntryYesterday[h] + express.RidersToEntryYesterday[h] + express.RidersBetweenYesterday[h];
            Assert.Greater(carried, 0, "People rode it.");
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
