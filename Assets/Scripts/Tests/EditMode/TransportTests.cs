using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Transport;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>S1-07: cohorts, trip generation and elevator simulation.</summary>
    public class TransportTests
    {
        /// <summary>A blueprint set whose offices hold many people and never travel on their own, so a test can inject trips at a fixed rate.</summary>
        private static BlueprintDatabase QuietDatabase()
        {
            var rooms = TestBlueprints.Rooms();
            foreach (RoomDef r in rooms) if (r.Id == TestBlueprints.Office) r.OccupantCapacity = 100000;
            var cohorts = TestBlueprints.Cohorts();
            foreach (CohortArchetypeDef c in cohorts) c.Schedules.Clear();
            BalanceDef balance = TestBlueprints.Balance();
            balance.StartingBalance = 100000000000L;
            balance.SkyLobbyEveryFloors = 0;
            return new BlueprintDatabase(rooms, TestBlueprints.Transports(), cohorts, balance);
        }

        /// <summary>Lobby, corridors, one office per floor (index = floor) and an elevator bank over the full height.</summary>
        private static TowerSim Shaft(int topFloor, int cars, out RoomState lobby, out List<RoomState> offices, bool elevator = true)
        {
            TowerSim sim = TestTower.NewSim(1, QuietDatabase());
            TestTower.BuildGround(sim);
            for (int f = 1; f <= topFloor; f++) TestTower.Do(sim, Command.PlaceFloor(0, 0, f, TestTower.ElevatorColumn, 1));
            offices = new List<RoomState>();
            for (int f = 0; f <= topFloor; f++)
            {
                TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 16, 0, f));
                offices.Add(TestTower.LastRoom(sim));
            }
            if (elevator) TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, topFloor, cars));
            lobby = sim.State.Rooms[0];
            foreach (RoomState office in offices) TestTower.Occupy(sim, office);
            return sim;
        }

        /// <summary>Sends n of an office's people from outside, through the lobby, to the office.</summary>
        private static void Send(TowerSim sim, RoomState lobby, RoomState office, int n)
        {
            RouteEntry route = sim.Routes.Get(lobby, office);
            Assert.IsTrue(route.Found);
            office.Outside -= n;
            Trips.Spawn(sim, office, lobby, office, TripPurpose.ToWork, n, route.Legs);
        }

        private static void AssertConserved(TowerSim sim)
        {
            string problem;
            Assert.IsTrue(sim.CheckPeopleConservation(out problem), "Tick " + sim.State.Clock.Tick + ": " + problem);
        }

        [Test]
        public void PeopleAreConservedAndNobodyChangesFloorWithoutATransportOverTenThousandTicks()
        {
            TowerSim sim = TestTower.NewSim(3);
            TestTower.BuildScripted(sim, 19, 2);
            TestTower.OccupyAll(sim);
            var floorOf = new Dictionary<int, int>();
            var wasRiding = new Dictionary<int, bool>();
            long completed = 0;
            int maxBatches = 0;
            for (int i = 0; i < 10000; i++)
            {
                sim.Tick();
                AssertConserved(sim);
                foreach (BatchState b in sim.State.Batches)
                {
                    int before;
                    if (floorOf.TryGetValue(b.Id, out before) && before != b.Floor)
                        Assert.IsTrue(wasRiding[b.Id], "Batch " + b.Id + " moved from floor " + before + " to " + b.Floor + " without riding.");
                    floorOf[b.Id] = b.Floor;
                    wasRiding[b.Id] = b.Phase == BatchPhase.Riding;
                    if (b.Phase == BatchPhase.Riding)
                    {
                        RouteLeg leg = b.Legs[b.LegIndex];
                        Assert.AreEqual(LegKind.Ride, leg.Kind);
                        Assert.IsNotNull(sim.FindTransport(leg.TransportId), "A riding batch is always in a transport that exists.");
                    }
                }
                if (sim.State.Batches.Count > maxBatches) maxBatches = sim.State.Batches.Count;
                foreach (RoomState r in sim.State.Rooms) completed += r.TripsCompleted;
            }
            Assert.Greater(completed, 0, "The test is only meaningful if people travelled.");
            Assert.Greater(maxBatches, 10);
            // Every elevator rider is in exactly one car, and car loads never exceed capacity.
            foreach (TransportState t in sim.State.Transports)
                foreach (CarState car in t.Cars) Assert.LessOrEqual(car.RiderCount, t.Def.CarCapacity);
        }

        [Test]
        public void MeasuredWaitBelowCapacityIsNearThePlanningEstimate()
        {
            RoomState lobby; List<RoomState> offices;
            TowerSim sim = Shaft(10, 1, out lobby, out offices);
            TransportState elevator = sim.State.Transports[0];
            ElevatorEstimate estimate = ElevatorPlanning.Estimate(elevator.Def, 1, 10, sim.Balance);
            float rate = 0.25f; // one person every four ticks, about half the bank's capacity
            Assert.Less(rate, estimate.Capacity);
            float expected = ElevatorPlanning.ExpectWaitAt(estimate, rate);
            var overflow = TestTower.Record<QueueOverflow>(sim);
            var failed = TestTower.Record<TripFailed>(sim);

            double sum = 0; int samples = 0;
            QueueState ground = elevator.QueueAt(0, 1);
            for (int i = 0; i < 4000; i++)
            {
                if (i % 4 == 0) Send(sim, lobby, offices[1 + (i / 4) % 10], 1);
                sim.Tick();
                if (i >= 1000) { sum += ground.WaitEma; samples++; }
            }
            float measured = (float)(sum / samples);
            // Stated tolerance (Formulas.md section 2): the measured average is within 50% of the estimate.
            Assert.That(measured, Is.InRange(expected * 0.5f, expected * 1.5f), "Estimate " + expected + ", measured " + measured);
            Assert.AreEqual(0, overflow.Count);
            Assert.AreEqual(0, failed.Count);
            Assert.Less(ground.People, 30, "Below capacity the queue stays short.");
        }

        [Test]
        public void AboveCapacityTheQueueGrowsAndOverflowIsRaised()
        {
            RoomState lobby; List<RoomState> offices;
            TowerSim sim = Shaft(10, 1, out lobby, out offices);
            TransportState elevator = sim.State.Transports[0];
            ElevatorEstimate estimate = ElevatorPlanning.Estimate(elevator.Def, 1, 10, sim.Balance);
            Assert.Less(ElevatorPlanning.ExpectWaitAt(estimate, 3f), 0f, "The planning estimate reports over capacity.");
            var overflow = TestTower.Record<QueueOverflow>(sim);
            QueueState ground = elevator.QueueAt(0, 1);
            int early = 0;
            for (int i = 0; i < 60; i++)
            {
                Send(sim, lobby, offices[1 + i % 10], 3);
                sim.Tick();
                if (i == 10) early = ground.People;
                AssertConserved(sim);
            }
            Assert.Greater(ground.People, early);
            Assert.GreaterOrEqual(overflow.Count, 1);
            Assert.AreEqual(elevator.Id, overflow[0].TransportId);
            Assert.AreEqual(0, overflow[0].Floor);
            Assert.Greater(overflow[0].QueueLength, sim.Balance.QueueOverflowPeople);
        }

        [Test]
        public void ABuiltElevatorCanBeExtendedUpwardAndGivenMoreCars()
        {
            RoomState lobby; List<RoomState> offices;
            TowerSim sim = Shaft(2, 1, out lobby, out offices);
            TransportState shaft = sim.State.Transports[0];
            TransportDef def = shaft.Def;

            // Two more floors with an office each, not yet served.
            for (int f = 3; f <= 4; f++)
            {
                TestTower.Do(sim, Command.PlaceFloor(0, 0, f, TestTower.ElevatorColumn, 1));
                TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 16, 0, f));
            }
            RoomState top = TestTower.LastRoom(sim);
            Assert.IsFalse(top.Reachable);

            long cost;
            Assert.AreEqual(RejectReason.InvalidSpan, sim.Validate(Command.ExtendTransport(shaft.Id, 2)), "Not higher than it is.");
            Assert.AreEqual(RejectReason.InvalidSpan, sim.Validate(Command.ExtendTransport(shaft.Id, def.MaxFloorsSpanned + 1)));
            Assert.AreEqual(RejectReason.UnknownTarget, sim.Validate(Command.ExtendTransport(999, 4)));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.ExtendTransport(shaft.Id, 4), out cost));
            Assert.AreEqual(2 * def.BuildCostPerFloor + 2 * sim.Balance.FloorBuildCost, cost, "Two floors of shaft and the two floor tiles it lays under itself.");

            var changed = TestTower.Record<TransportChanged>(sim);
            long before = sim.State.Economy.Balance;
            TestTower.Do(sim, Command.ExtendTransport(shaft.Id, 4));
            Assert.AreEqual(before - cost, sim.State.Economy.Balance);
            Assert.AreEqual(4, shaft.TopFloor);
            Assert.AreEqual(10, shaft.Queues.Count, "Two queues for each of five floors.");
            Assert.AreEqual(4, shaft.QueueAt(4, -1).Floor);
            Assert.AreSame(shaft, sim.TransportAt(TestTower.ElevatorColumn, 0, 4));
            Assert.IsTrue(sim.Grid.Plate[sim.Grid.Index(TestTower.ElevatorColumn, 0, 4)], "The shaft laid its own floor tile.");
            Assert.AreEqual(4, changed[0].TopFloor);
            Assert.IsTrue(top.Reachable, "The new top floor is served.");

            Assert.AreEqual(RejectReason.InvalidCarCount, sim.Validate(Command.AddTransportCars(shaft.Id, def.MaxCars)), "One over the limit.");
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.AddTransportCars(shaft.Id, 2), out cost));
            Assert.AreEqual(2 * def.BuildCostPerCar, cost);
            TestTower.Do(sim, Command.AddTransportCars(shaft.Id, 2));
            Assert.AreEqual(3, shaft.CarCount);
            Assert.AreEqual(3, shaft.Cars.Count);
            Assert.AreEqual(3, changed[1].CarCount);

            // People ride to the new top floor, and the extended shaft survives a save.
            TestTower.Occupy(sim, top);
            Send(sim, lobby, top, 10);
            for (int i = 0; i < 200; i++) { sim.Tick(); AssertConserved(sim); }
            Assert.AreEqual(10, top.Present);
            TowerSim loaded; Game.Simulation.Save.SaveHeader header; string error;
            Assert.IsTrue(Game.Simulation.Save.SaveCodec.TryLoad(Game.Simulation.Save.SaveCodec.Save(sim, "0.1.0", "t", "t"), sim.Blueprints, out loaded, out header, out error), error);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
        }

        [Test]
        public void RemovingTheOnlyElevatorMidTripFailsTheTripsOfEveryoneNotAboard()
        {
            RoomState lobby; List<RoomState> offices;
            TowerSim sim = Shaft(5, 1, out lobby, out offices);
            RoomState office = offices[5];
            int total = office.OccupantCount;
            var failed = TestTower.Record<TripFailed>(sim);
            var removed = TestTower.Record<TransportRemoved>(sim);
            Send(sim, lobby, office, 30);
            // Walk to the shaft, the car loads a full car and leaves; the rest are still waiting.
            int aboard = 0;
            for (int i = 0; i < 40 && aboard == 0; i++)
            {
                sim.Tick();
                CarState car = sim.State.Transports[0].Cars[0];
                if (car.RiderCount > 0 && car.Position > 0.5f) aboard = car.RiderCount;
            }
            Assert.AreEqual(sim.State.Transports[0].Def.CarCapacity, aboard);
            TestTower.Do(sim, Command.Demolish(TestTower.ElevatorColumn, 0, 3));
            Assert.AreEqual(0, removed.Count, "It cannot vanish with people in it.");
            for (int i = 0; i < 300; i++) { sim.Tick(); AssertConserved(sim); }

            Assert.AreEqual(1, removed.Count, "It is removed once it is empty.");
            Assert.AreEqual(0, sim.State.Batches.Count);
            Assert.AreEqual(aboard, office.Present, "Only the people already in the car arrive.");
            Assert.AreEqual(total - aboard, office.Outside, "Everyone else is back outside.");
            int failedPeople = 0;
            foreach (TripFailed f in failed) { failedPeople += f.Count; Assert.AreEqual(TripFailReason.NoRoute, f.Reason); }
            Assert.AreEqual(30 - aboard, failedPeople);
        }

        [Test]
        public void RemovingAnElevatorMidTripReroutesToTheStairs()
        {
            RoomState lobby; List<RoomState> offices;
            // Four floors up is one flight more than people climb by choice, so they start with the elevator.
            TowerSim sim = Shaft(4, 1, out lobby, out offices);
            TestTower.Stairwell(sim, TestTower.StairsColumn, 0, 4);
            RoomState office = offices[4];
            var failed = TestTower.Record<TripFailed>(sim);
            Send(sim, lobby, office, 30);
            bool queued = false;
            for (int i = 0; i < 40 && !queued; i++)
            {
                sim.Tick();
                queued = sim.State.Transports[0].QueueAt(0, 1).People > 0 && sim.State.Transports[0].Cars[0].RiderCount > 0;
            }
            Assert.IsTrue(queued, "Some people ride while others still wait for the elevator.");
            TestTower.Do(sim, Command.Demolish(TestTower.ElevatorColumn, 0, 0));
            bool sawClimbers = false;
            for (int i = 0; i < 300; i++)
            {
                sim.Tick();
                AssertConserved(sim);
                foreach (TransportState t in sim.State.Transports) if (t.Climbers.Count > 0) sawClimbers = true;
            }
            Assert.IsTrue(sawClimbers, "The people left waiting took the stairs.");
            foreach (TripFailed f in failed) Assert.Fail("Trip failed: " + f.Reason + " x" + f.Count + " from " + f.OriginRoomId + " to " + f.DestinationRoomId);
            Assert.AreEqual(30, office.Present);
            Assert.AreEqual(4, sim.State.Transports.Count, "The elevator is gone; the four flights of stairs remain.");
        }

        [Test]
        public void ABatchThatGivesUpReturnsToItsOriginAndCountsAsAFailedTrip()
        {
            RoomState lobby; List<RoomState> offices;
            TowerSim sim = Shaft(20, 1, out lobby, out offices);
            RoomState office = offices[20];
            int total = office.OccupantCount;
            var failed = TestTower.Record<TripFailed>(sim);
            // Far more people than one car can carry within their patience.
            for (int i = 0; i < 10; i++) { Send(sim, lobby, office, 40); sim.Tick(); }
            bool sawReturning = false, sawQueued = false, sawImpatient = false;
            for (int i = 0; i < 1500; i++)
            {
                sim.Tick();
                AssertConserved(sim);
                foreach (BatchState b in sim.State.Batches)
                {
                    if (b.Phase == BatchPhase.Queued) { sawQueued = true; if (sim.WaitedShare(b) > 1f) sawImpatient = true; Assert.GreaterOrEqual(sim.WaitedShare(b), 0f); }
                    else Assert.AreEqual(0f, sim.WaitedShare(b), "Only queued people are waiting.");
                    if (b.Returning) { sawReturning = true; Assert.AreEqual(0, b.Floor, "People who give up in the lobby queue stay on the ground floor."); }
                }
            }
            int failedPeople = 0;
            foreach (TripFailed f in failed)
            {
                Assert.AreEqual(TripFailReason.QueueTimeout, f.Reason);
                Assert.AreEqual(lobby.Id, f.OriginRoomId);
                Assert.AreEqual(office.Id, f.DestinationRoomId);
                failedPeople += f.Count;
            }
            Assert.Greater(failedPeople, 0);
            Assert.IsTrue(sawReturning);
            Assert.IsTrue(sawQueued && sawImpatient, "Some people waited past their patience before giving up.");
            Assert.AreEqual(0, sim.State.Batches.Count, "Everyone ended up somewhere.");
            Assert.AreEqual(400 - failedPeople, office.Present, "Those who did not give up arrived.");
            Assert.AreEqual(total - office.Present, office.Outside, "Those who gave up are back where they started: outside.");
            Assert.IsTrue(office.HasTripStats);
            Assert.Greater(office.FailedTripShare, 0f);
        }

        [Test]
        public void StairsCarryNoMoreThanTheirFlowPerTick()
        {
            RoomState lobby; List<RoomState> offices;
            TowerSim sim = Shaft(2, 1, out lobby, out offices, false);
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, TestTower.ElevatorColumn, 0, 0, 1));
            TransportState stairs = sim.State.Transports[0];
            RoomState office = offices[1];
            Send(sim, lobby, office, 40);
            int maxStarted = 0, last = 0;
            for (int i = 0; i < 60; i++)
            {
                sim.Tick();
                AssertConserved(sim);
                int climbing = 0;
                foreach (ClimbState c in stairs.Climbers) climbing += sim.BatchesById[c.BatchId].Count;
                int started = climbing + office.Present - last;
                last = climbing + office.Present;
                if (started > maxStarted) maxStarted = started;
            }
            Assert.AreEqual(stairs.Def.FlowPerTick, maxStarted);
            Assert.AreEqual(40, office.Present);
        }

        [Test]
        public void TwoCarsDoNotAnswerTheSameCall()
        {
            RoomState lobby; List<RoomState> offices;
            TowerSim sim = Shaft(10, 2, out lobby, out offices);
            TransportState elevator = sim.State.Transports[0];
            // Park both cars high up by sending one rider each, then call from the ground.
            Send(sim, lobby, offices[10], 1);
            TestTower.Run(sim, 40);
            Send(sim, lobby, offices[9], 1);
            TestTower.Run(sim, 40);
            Assert.AreEqual(2, offices[10].Present + offices[9].Present);
            Send(sim, lobby, offices[5], 1);
            int movingTogether = 0;
            for (int i = 0; i < 30; i++)
            {
                sim.Tick();
                if (elevator.Cars[0].Direction != 0 && elevator.Cars[1].Direction != 0) movingTogether++;
            }
            Assert.AreEqual(0, movingTogether, "Only one car answers a single call.");
            Assert.AreEqual(1, offices[5].Present);
        }

        [Test]
        public void SmallBatchesFromTheSameRoomMergeAndBigOnesSplit()
        {
            RoomState lobby; List<RoomState> offices;
            TowerSim sim = Shaft(3, 1, out lobby, out offices);
            Send(sim, lobby, offices[3], 5);
            Send(sim, lobby, offices[3], 5);
            Assert.AreEqual(1, sim.State.Batches.Count);
            Assert.AreEqual(10, sim.State.Batches[0].Count);
            Send(sim, lobby, offices[3], 100);
            foreach (BatchState b in sim.State.Batches) Assert.LessOrEqual(b.Count, sim.Balance.MaxBatchSize);
            AssertConserved(sim);
        }

        [Test]
        public void FoodVisitsHappenAndVisitorsGoHomeAgain()
        {
            TowerSim sim = TestTower.NewSim(5);
            TestTower.BuildScripted(sim, 4, 1);
            TestTower.OccupyAll(sim);
            int peakVisitors = 0;
            for (int i = 0; i < 3 * GameClock.TicksPerDay; i++)
            {
                sim.Tick();
                foreach (RoomState r in sim.State.Rooms)
                {
                    if (r.Def.VisitorCapacity <= 0) continue;
                    Assert.LessOrEqual(r.Visitors, r.Def.VisitorCapacity);
                    if (r.Visitors > peakVisitors) peakVisitors = r.Visitors;
                }
            }
            Assert.Greater(peakVisitors, 0);
            int visits = 0;
            foreach (RoomState r in sim.State.Rooms) visits += r.VisitsYesterday;
            Assert.Greater(visits, 0);
            AssertConserved(sim);
        }
    }
}
