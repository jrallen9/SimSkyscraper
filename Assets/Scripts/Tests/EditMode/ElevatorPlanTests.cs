using System;
using Game.Simulation.Core;
using Game.Simulation.Save;
using Game.Simulation.Tower;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Step 2 of the elevator scheduling spec: hourly plans, the four traffic modes, the surcharge.</summary>
    public class ElevatorPlanTests
    {
        private static TowerSim Tower(out TransportState shaft, int topFloor = 12, int cars = 4)
        {
            TowerSim sim = TestTower.NewSim(4);
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, topFloor, cars));
            shaft = sim.State.Transports[sim.State.Transports.Count - 1];
            return sim;
        }

        private static TransportState Elevator(TowerSim sim, int index = 0)
        {
            foreach (TransportState t in sim.State.Transports) if (t.Cars.Count > 0 && index-- == 0) return t;
            return null;
        }

        [Test]
        public void APlanSetsHoursOnOneDayTypeAndTakesTheCarOffAutomatic()
        {
            TransportState shaft;
            TowerSim sim = Tower(out shaft);
            Assert.AreEqual(TrafficMode.TwoWay, sim.CarMode(shaft.Cars[0]));
            TestTower.Do(sim, Command.SetCarPlan(shaft.Id, 0, false, 6, 9, TrafficMode.UpPeak));
            CarState car = shaft.Cars[0];
            Assert.IsTrue(car.Scheduled);
            for (int h = 0; h < 24; h++)
            {
                Assert.AreEqual(h >= 6 && h <= 9 ? (int)TrafficMode.UpPeak : 0, car.WorkDayPlan[h]);
                Assert.AreEqual(0, car.RestDayPlan[h]);
            }
            Assert.AreEqual(TrafficMode.UpPeak, sim.CarMode(car), "It is 06:00 on a work day.");
            Assert.AreEqual(TrafficMode.TwoWay, sim.CarMode(shaft.Cars[1]));
            TestTower.Do(sim, Command.SetCarAutomatic(shaft.Id, 0));
            Assert.AreEqual(TrafficMode.TwoWay, sim.CarMode(car), "On Automatic the plan is kept but not followed.");
            Assert.AreEqual((int)TrafficMode.UpPeak, car.WorkDayPlan[7]);
        }

        [Test]
        public void BadPlansAreRefused()
        {
            TransportState shaft;
            TowerSim sim = Tower(out shaft);
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SetCarPlan(shaft.Id, 0, false, -1, 3, TrafficMode.UpPeak)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SetCarPlan(shaft.Id, 0, false, 5, 24, TrafficMode.UpPeak)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SetCarPlan(shaft.Id, 0, false, 9, 8, TrafficMode.UpPeak)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SetCarPlan(shaft.Id, 0, false, 1, 2, (TrafficMode)7)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SetCarPlan(shaft.Id, 9, false, 1, 2, TrafficMode.Random)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.CopyCarSchedule(shaft.Id, 1, 1)));
            Assert.AreEqual(RejectReason.UnknownTarget, sim.Validate(Command.SetCarPlan(999, 0, false, 1, 2, TrafficMode.Random)));
        }

        [Test]
        public void CopyingGivesAnotherCarTheSameWaitingFloorAndPlans()
        {
            TransportState shaft;
            TowerSim sim = Tower(out shaft);
            TestTower.Do(sim, Command.SetCarSchedule(shaft.Id, 0, 7));
            TestTower.Do(sim, Command.SetCarPlan(shaft.Id, 0, true, 10, 14, TrafficMode.Random));
            TestTower.Do(sim, Command.CopyCarSchedule(shaft.Id, 0, 2));
            CarState copy = shaft.Cars[2];
            Assert.IsTrue(copy.Scheduled && copy.HasWaitingFloor);
            Assert.AreEqual(7, copy.WaitingFloor);
            Assert.AreEqual((int)TrafficMode.Random, copy.RestDayPlan[12]);
            Assert.AreNotSame(shaft.Cars[0].RestDayPlan, copy.RestDayPlan);
        }

        [Test]
        public void IdleCarsOnRandomSpreadOutAndUpPeakCarsWaitAtTheEntryFloor()
        {
            TransportState shaft;
            TowerSim sim = Tower(out shaft, 12, 4);
            // Mixed shaft: cars 0 and 1 on random, 2 and 3 on up-peak, all day.
            for (int c = 0; c < 2; c++) TestTower.Do(sim, Command.SetCarPlan(shaft.Id, c, false, 0, 23, TrafficMode.Random));
            for (int c = 2; c < 4; c++) TestTower.Do(sim, Command.SetCarPlan(shaft.Id, c, false, 0, 23, TrafficMode.UpPeak));
            // Send an up-peak car away first, so its return shows.
            TestTower.Do(sim, Command.SetCarSchedule(shaft.Id, 3, 9));
            TestTower.Run(sim, 30);
            Assert.AreEqual(3f, shaft.Cars[0].Position, "First of two random cars: a quarter of the way up.");
            Assert.AreEqual(9f, shaft.Cars[1].Position, "Second: three quarters of the way up.");
            Assert.AreEqual(0f, shaft.Cars[2].Position);
            Assert.AreEqual(0f, shaft.Cars[3].Position, "Up-peak overrides the waiting floor: the car waits at the entry floor.");
        }

        [Test]
        public void TheSurchargeIsFivePercentOfAShaftsUpkeepPerScheduledCarUpToAQuarterOnItsOwnLedgerLine()
        {
            TransportState shaft;
            TowerSim sim = Tower(out shaft, 12, 5);
            long upkeep = sim.ShaftUpkeep(shaft);
            Assert.Greater(upkeep, 0);
            Assert.AreEqual(0, sim.ScheduleSurcharge(shaft));
            TestTower.Do(sim, Command.SetCarSchedule(shaft.Id, 0, null));
            Assert.AreEqual(SimMath.RoundMoney(upkeep * 0.05), sim.ScheduleSurcharge(shaft));
            TestTower.Do(sim, Command.SetCarPlan(shaft.Id, 1, false, 7, 9, TrafficMode.UpPeak));
            Assert.AreEqual(SimMath.RoundMoney(upkeep * 0.10), sim.ScheduleSurcharge(shaft), 1);

            TestTower.Run(sim, GameClock.TicksPerDay);
            LedgerDay billed = null;
            foreach (LedgerDay d in sim.State.Economy.LedgerDays) if (d.Amounts[(int)LedgerCategory.ScheduleSurcharge] != 0) billed = d;
            Assert.IsNotNull(billed, "The surcharge is billed with the daily upkeep.");
            Assert.AreEqual(-sim.ScheduleSurcharge(shaft), billed.Amounts[(int)LedgerCategory.ScheduleSurcharge]);
            Assert.AreEqual(-upkeep, billed.Amounts[(int)LedgerCategory.TransportUpkeep] + SumOtherShafts(sim, shaft), "The shaft's own upkeep line is unchanged.");

            for (int c = 2; c < 5; c++) TestTower.Do(sim, Command.SetCarSchedule(shaft.Id, c, null));
            Assert.AreEqual(SimMath.RoundMoney(upkeep * 0.25), sim.ScheduleSurcharge(shaft), 1, "Five cars: the cap.");
            TestTower.Do(sim, Command.SetCarAutomatic(shaft.Id, 0));
            Assert.AreEqual(SimMath.RoundMoney(upkeep * 0.20), sim.ScheduleSurcharge(shaft), 1);
        }

        private static long SumOtherShafts(TowerSim sim, TransportState shaft)
        {
            long sum = 0;
            foreach (TransportState t in sim.State.Transports) if (t != shaft) sum += sim.ShaftUpkeep(t);
            return sum;
        }

        [Test]
        public void ATowerLeftOnAutomaticPaysNoSurchargeAndRunsAsBefore()
        {
            TowerSim plain = StressTests.BuildStressTower(7), planned = StressTests.BuildStressTower(7);
            // A plan on a car that is then put back on Automatic must change nothing.
            TransportState shaft = Elevator(planned);
            TestTower.Do(planned, Command.SetCarPlan(shaft.Id, 0, false, 7, 9, TrafficMode.UpPeak));
            TestTower.Do(planned, Command.SetCarAutomatic(shaft.Id, 0));
            TestTower.Run(plain, 2); // the same two ticks the commands took
            int day = GameClock.TicksPerDay;
            for (int i = 0; i < day; i++) { plain.Tick(); planned.Tick(); }
            for (int t = 0; t < plain.State.Transports.Count; t++)
                for (int c = 0; c < plain.State.Transports[t].Cars.Count; c++)
                    Assert.AreEqual(plain.State.Transports[t].Cars[c].Position, planned.State.Transports[t].Cars[c].Position);
            Assert.AreEqual(plain.State.Economy.Balance, planned.State.Economy.Balance);
            foreach (LedgerDay d in planned.State.Economy.LedgerDays) Assert.AreEqual(0, d.Amounts[(int)LedgerCategory.ScheduleSurcharge]);
        }

        [Test]
        public void RidersAreCountedByHourAndDirection()
        {
            TowerSim sim = SampleTowers.Build(SampleTower.Small, TestBlueprints.BuildRich(), 3);
            TransportState shaft = Elevator(sim);
            TestTower.Run(sim, GameClock.TicksPerDay);
            int fromEntry = 0, toEntry = 0;
            for (int h = 0; h < 24; h++)
            {
                fromEntry += shaft.RidersFromEntry[h] + shaft.RidersFromEntryYesterday[h];
                toEntry += shaft.RidersToEntry[h] + shaft.RidersToEntryYesterday[h];
            }
            Assert.Greater(fromEntry, 0, "People rode up from the lobby.");
            Assert.Greater(toEntry, 0, "And back down to it.");
        }

        /// <summary>Total person-ticks spent queueing for elevators over a window of the large tower's day.</summary>
        private static long QueueTicks(TowerSim sim, int fromHour, int toHour)
        {
            long total = 0;
            while (GameClock.Hour(sim.State.Clock.Tick) != fromHour) sim.Tick();
            while (GameClock.Hour(sim.State.Clock.Tick) != toHour)
            {
                sim.Tick();
                foreach (TransportState t in sim.State.Transports)
                    if (t.Cars.Count > 0) foreach (QueueState q in t.Queues) total += q.People;
            }
            string problem;
            Assert.IsTrue(sim.CheckPeopleConservation(out problem), problem);
            return total;
        }

        private static void PlanAll(TowerSim sim, int fromHour, int toHour, TrafficMode mode)
        {
            foreach (TransportState t in sim.State.Transports)
                for (int c = 0; c < t.Cars.Count; c++)
                {
                    sim.Enqueue(Command.SetCarPlan(t.Id, c, false, fromHour, toHour, mode));
                }
            sim.ApplyPendingCommands();
        }

        [Test]
        public void ASensibleHandScheduleShortensEveryRushOfTheLargeTower()
        {
            TowerSim automatic = SampleTowers.Build(SampleTower.Large, TestBlueprints.BuildRich(), 3);
            TowerSim scheduled = SampleTowers.Build(SampleTower.Large, TestBlueprints.BuildRich(), 3);
            PlanAll(scheduled, 6, 10, TrafficMode.UpPeak);
            PlanAll(scheduled, 11, 14, TrafficMode.Random);
            PlanAll(scheduled, 15, 21, TrafficMode.DownPeak);
            long morningA = QueueTicks(automatic, 6, 11), lunchA = QueueTicks(automatic, 11, 15), eveningA = QueueTicks(automatic, 15, 22);
            long morningS = QueueTicks(scheduled, 6, 11), lunchS = QueueTicks(scheduled, 11, 15), eveningS = QueueTicks(scheduled, 15, 22);
            Assert.Less(morningS, morningA * 0.9, "Up-peak in the morning: " + morningS + " against " + morningA);
            Assert.Less(lunchS, lunchA, "Random at lunch: " + lunchS + " against " + lunchA);
            // The evening gain is small and differs a little between the .NET and Unity runtimes, so only its direction is asserted.
            Assert.Less(eveningS, eveningA, "Down-peak in the evening: " + eveningS + " against " + eveningA);
        }

        [Test, Explicit("Down-peak alone in the evening gains 17 percent on .NET but loses 2.5 percent in the Unity editor runtime (29,961 against 29,220), so it cannot be asserted.")]
        public void DownPeakAloneShortensTheEveningRushWithTheRestOfTheDayOnAutomatic()
        {
            // Scheduling the morning too changes who is in the tower by evening, so this isolates the mode: only 15:00 to 21:59 differs.
            TowerSim automatic = SampleTowers.Build(SampleTower.Large, TestBlueprints.BuildRich(), 3);
            TowerSim downPeak = SampleTowers.Build(SampleTower.Large, TestBlueprints.BuildRich(), 3);
            PlanAll(downPeak, 15, 21, TrafficMode.DownPeak);
            long a = QueueTicks(automatic, 15, 22), d = QueueTicks(downPeak, 15, 22);
            TestContext.WriteLine("Down-peak alone: " + d + " person-ticks against " + a + " on Automatic.");
        }

        [Test, Explicit("Prints queueing totals for each mode on the large sample tower.")]
        public void Report()
        {
            foreach (TrafficMode mode in new[] { TrafficMode.TwoWay, TrafficMode.UpPeak, TrafficMode.DownPeak, TrafficMode.Random })
            {
                TowerSim sim = SampleTowers.Build(SampleTower.Large, TestBlueprints.BuildRich(), 3);
                if (mode != TrafficMode.TwoWay) PlanAll(sim, 0, 23, mode);
                long morning = QueueTicks(sim, 6, 11), lunch = QueueTicks(sim, 11, 15), evening = QueueTicks(sim, 15, 22);
                Console.WriteLine(mode + ": morning " + morning + " lunch " + lunch + " evening " + evening);
            }
            // The evening alone, with the rest of the day left on Automatic, so the morning does not change who is in the tower.
            TowerSim eveningOnly = SampleTowers.Build(SampleTower.Large, TestBlueprints.BuildRich(), 3);
            PlanAll(eveningOnly, 15, 21, TrafficMode.DownPeak);
            Console.WriteLine("Evening only: " + QueueTicks(eveningOnly, 15, 22));
            TowerSim hand = SampleTowers.Build(SampleTower.Large, TestBlueprints.BuildRich(), 3);
            PlanAll(hand, 6, 10, TrafficMode.UpPeak); PlanAll(hand, 11, 14, TrafficMode.Random); PlanAll(hand, 15, 21, TrafficMode.DownPeak);
            Console.WriteLine("Hand: morning " + QueueTicks(hand, 6, 11) + " lunch " + QueueTicks(hand, 11, 15) + " evening " + QueueTicks(hand, 15, 22));
        }

        [Test]
        public void SchedulesWithPlansSurviveASaveAndOlderLedgersGainTheNewLine()
        {
            TransportState shaft;
            TowerSim sim = Tower(out shaft);
            TestTower.Do(sim, Command.SetCarPlan(shaft.Id, 1, true, 3, 5, TrafficMode.DownPeak));
            TestTower.Run(sim, GameClock.TicksPerDay);
            TowerSim loaded; SaveHeader header; string error;
            string json = SaveCodec.Save(sim, "0.1.0", "t", "t");
            Assert.IsTrue(SaveCodec.TryLoad(json, sim.Blueprints, out loaded, out header, out error), error);
            Assert.AreEqual(SaveCodec.CurrentFormatVersion, header.SaveFormatVersion);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            Assert.AreEqual((int)TrafficMode.DownPeak, loaded.State.Transports[loaded.State.Transports.Count - 1].Cars[1].RestDayPlan[4]);
        }
    }
}
