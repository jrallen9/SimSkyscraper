using System.Collections.Generic;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Step 1 of the elevator scheduling spec: a car off Automatic can have a waiting floor.</summary>
    public class ElevatorScheduleTests
    {
        private static TowerSim Tower(out TransportState shaft, int topFloor = 8, int cars = 2)
        {
            TowerSim sim = TestTower.NewSim(4);
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, topFloor, cars));
            shaft = sim.State.Transports[sim.State.Transports.Count - 1];
            return sim;
        }

        [Test]
        public void ANewCarIsOnAutomaticAndStaysWhereItIs()
        {
            TransportState shaft;
            TowerSim sim = Tower(out shaft);
            TestTower.Run(sim, 50);
            foreach (CarState car in shaft.Cars)
            {
                Assert.IsFalse(car.Scheduled);
                Assert.IsFalse(car.HasWaitingFloor);
                Assert.AreEqual(0f, car.Position);
            }
        }

        [Test]
        public void AScheduledCarWithNoCallTravelsToItsWaitingFloorAndParksThere()
        {
            TransportState shaft;
            TowerSim sim = Tower(out shaft);
            List<TransportScheduleChanged> events = TestTower.Record<TransportScheduleChanged>(sim);
            TestTower.Do(sim, Command.SetCarSchedule(shaft.Id, 1, 6));
            Assert.AreEqual(1, events.Count);
            Assert.AreEqual(6, events[0].WaitingFloor);
            TestTower.Run(sim, 20);
            Assert.AreEqual(6f, shaft.Cars[1].Position, "The scheduled car went to floor 6 with nobody in the tower.");
            Assert.AreEqual(0, shaft.Cars[1].Direction);
            Assert.AreEqual(0f, shaft.Cars[0].Position, "The car on Automatic did not move.");
            ulong parked = sim.ComputeStateHash();
            TestTower.Run(sim, 20);
            Assert.AreEqual(6f, shaft.Cars[1].Position);
            Assert.AreNotEqual(parked, sim.ComputeStateHash(), "The clock still runs.");
        }

        [Test]
        public void BackOnAutomaticTheCarForgetsItsWaitingFloorAndStaysPut()
        {
            TransportState shaft;
            TowerSim sim = Tower(out shaft);
            TestTower.Do(sim, Command.SetCarSchedule(shaft.Id, 0, 5));
            TestTower.Run(sim, 20);
            TestTower.Do(sim, Command.SetCarAutomatic(shaft.Id, 0));
            Assert.IsFalse(shaft.Cars[0].Scheduled);
            Assert.IsFalse(shaft.Cars[0].HasWaitingFloor);
            TestTower.Run(sim, 20);
            Assert.AreEqual(5f, shaft.Cars[0].Position);
        }

        [Test]
        public void AScheduledCarWithoutAWaitingFloorStaysWhereItStopped()
        {
            TransportState shaft;
            TowerSim sim = Tower(out shaft);
            TestTower.Do(sim, Command.SetCarSchedule(shaft.Id, 0, null));
            Assert.IsTrue(shaft.Cars[0].Scheduled);
            TestTower.Run(sim, 20);
            Assert.AreEqual(0f, shaft.Cars[0].Position);
        }

        [Test]
        public void WaitingFloorsOutsideTheShaftAndUnknownCarsAreRefused()
        {
            TransportState shaft;
            TowerSim sim = Tower(out shaft);
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SetCarSchedule(shaft.Id, 0, 9)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SetCarSchedule(shaft.Id, 0, -1)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SetCarSchedule(shaft.Id, 2, 3)));
            Assert.AreEqual(RejectReason.UnknownTarget, sim.Validate(Command.SetCarSchedule(9999, 0, 3)));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.SetCarSchedule(shaft.Id, 0, 8)));
        }

        [Test]
        public void ACarWaitingUpstairsStillAnswersCallsAndThenGoesBack()
        {
            TowerSim sim = TestTower.NewSim(4);
            TestTower.BuildScripted(sim, 8, 1);
            TransportState shaft = null;
            foreach (TransportState t in sim.State.Transports) if (t.Cars.Count > 0) shaft = t;
            TestTower.Do(sim, Command.SetCarSchedule(shaft.Id, 0, 8));
            TestTower.OccupyAll(sim);
            bool wasAway = false, cameBack = false;
            for (int i = 0; i < 2 * GameClock.TicksPerDay; i++)
            {
                sim.Tick();
                bool atWait = shaft.Cars[0].Position == 8f && shaft.Cars[0].RiderCount == 0;
                if (!atWait) wasAway = true;
                else if (wasAway) cameBack = true;
            }
            Assert.IsTrue(wasAway, "The car left its waiting floor to carry people.");
            Assert.IsTrue(cameBack, "And returned to it when idle.");
            string problem;
            Assert.IsTrue(sim.CheckPeopleConservation(out problem), problem);
            int let = 0;
            foreach (RoomState r in sim.State.Rooms) if (r.Occupancy == OccupancyState.Occupied) let++;
            Assert.Greater(let, 0);
        }

        [Test]
        public void SchedulesSurviveASaveAndTheRunStaysDeterministic()
        {
            TransportState shaft;
            TowerSim sim = Tower(out shaft);
            TestTower.Do(sim, Command.SetCarSchedule(shaft.Id, 1, 4));
            TestTower.Run(sim, 1); // saved mid-journey
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", "t"), sim.Blueprints, out loaded, out header, out error), error);
            Assert.AreEqual(SaveCodec.CurrentFormatVersion, header.SaveFormatVersion);
            CarState car = loaded.State.Transports[loaded.State.Transports.Count - 1].Cars[1];
            Assert.IsTrue(car.Scheduled && car.HasWaitingFloor);
            Assert.AreEqual(4, car.WaitingFloor);
            TestTower.Run(sim, 30);
            TestTower.Run(loaded, 30);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            Assert.AreEqual(4f, car.Position);
        }
    }
}
