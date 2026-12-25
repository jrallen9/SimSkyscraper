using System;
using NUnit.Framework;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;

namespace Game.Tests
{
    /// <summary>Milestone 3: elevator cars wear, break down and are mended like rooms (Formulas.md 48).</summary>
    public sealed class ElevatorFaultTests
    {
        private static TowerSim Tower(float carChance = 0f, int cars = 1, bool bay = false, bool techs = false)
        {
            BalanceDef balance = TestBlueprints.Balance();
            balance.StartingBalance = 100000000000L;
            balance.BreakdownBasePerDay = 0f;
            balance.ElevatorBreakdownPerDay = carChance;
            TowerSim sim = TestTower.NewSim(1, new BlueprintDatabase(TestBlueprints.Rooms(), TestBlueprints.Transports(), TestBlueprints.Cohorts(), balance));
            TestTower.BuildScripted(sim, 8, cars);
            if (bay) { TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.MaintenanceBay, 31, 0, 0)); }
            TestTower.OccupyAll(sim);
            return sim;
        }

        private static void Days(TowerSim sim, int n) { TestTower.Run(sim, n * GameClock.TicksPerDay); }

        private static CarState Car(TowerSim sim)
        {
            foreach (TransportState t in sim.State.Transports) if (t.Def.Kind == TransportKind.Elevator) return t.Cars[0];
            throw new InvalidOperationException("no elevator");
        }

        private static float Travelled(TowerSim sim, CarState car, int ticks)
        {
            float total = 0f, last = car.Position;
            for (int i = 0; i < ticks; i++)
            {
                sim.Tick();
                total += Math.Abs(car.Position - last);
                last = car.Position;
            }
            return total;
        }

        [Test]
        public void AWornBusyCarBreaksAtTheChanceTheFormulaGives()
        {
            TowerSim sim = Tower(0.02f);
            int broke = 0;
            sim.Events.Subscribe<CarFaultChanged>(e => { if (e.Broken) broke++; });
            for (int d = 0; d < 80; d++) { Days(sim, 1); Car(sim).Wear = 1f; }
            // 0.02 * (1 + 6) = 0.14 a day while it works; it is down for a few days each time.
            Assert.That(broke, Is.InRange(3, 30));
        }

        [Test]
        public void ABrokenCarCrawlsButNeverStopsSoALoneShaftIsSlowedNotStranded()
        {
            TowerSim healthy = Tower();
            TowerSim hurt = Tower();
            Days(healthy, 1); Days(hurt, 1);
            Car(hurt).Fault = 100f; Car(hurt).FaultWork = 100f;
            float fast = Travelled(healthy, Car(healthy), 600);
            float slow = Travelled(hurt, Car(hurt), 600);
            Assert.Greater(fast, 0f);
            Assert.Greater(slow, 0f, "A lone broken car still moves.");
            Assert.Less(slow, fast * 0.8f, "But it is slower.");
            string problem;
            Assert.IsTrue(hurt.CheckPeopleConservation(out problem), problem);
        }

        [Test]
        public void WithNobodyToMendItAnOutsideCrewComesAfterTheWaitAndTheBillIsOnTheLedger()
        {
            TowerSim sim = Tower();
            Days(sim, 1);
            CarState car = Car(sim);
            car.Fault = 1f; car.FaultWork = 1f; car.FaultDays = 0f;
            Days(sim, sim.Balance.OutsideCallDays);
            Assert.AreEqual(1f, car.Fault, 1e-4f);
            Days(sim, 4);
            Assert.AreEqual(0f, car.Fault);
            long bill = 0;
            foreach (LedgerDay d in sim.State.Economy.LedgerDays) bill += d.Amounts[(int)LedgerCategory.Repairs];
            Assert.Less(bill, 0L);
        }

        [Test]
        public void ABayInReachOfTheShaftMendsItForNothingAndKeepsWearDown()
        {
            TowerSim sim = Tower(0f, 1, true);
            Days(sim, 1);
            CarState car = Car(sim);
            car.Wear = 0.5f;
            car.Fault = 2f; car.FaultWork = 2f; car.FaultDays = 1f;
            long before = 0;
            foreach (LedgerDay d in sim.State.Economy.LedgerDays) before += d.Amounts[(int)LedgerCategory.Repairs];
            Days(sim, 3);
            Assert.AreEqual(0f, car.Fault);
            long after = 0;
            foreach (LedgerDay d in sim.State.Economy.LedgerDays) after += d.Amounts[(int)LedgerCategory.Repairs];
            Assert.AreEqual(before, after, "Bay repairs cost nothing beyond upkeep.");
            Assert.Less(car.Wear, 0.5f);
        }

        [Test]
        public void AFaultSurvivesASaveAndAnOlderSaveReadsAsRunning()
        {
            TowerSim sim = Tower();
            Days(sim, 1);
            CarState car = Car(sim);
            car.Fault = 2.5f; car.FaultWork = 2.5f; car.Wear = 0.3f;
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", "t"), sim.Blueprints, out loaded, out header, out error), error);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            Assert.AreEqual(2.5f, Car(loaded).Fault, 1e-6f);
            Days(sim, 5); Days(loaded, 5);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
        }
    }
}
