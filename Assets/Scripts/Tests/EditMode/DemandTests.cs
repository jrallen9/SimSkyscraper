using System;
using System.Collections.Generic;
using NUnit.Framework;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;

namespace Game.Tests
{
    /// <summary>Milestone 2, S2-06: R/C/W demand (Formulas.md 8, OD-13 option A).</summary>
    public sealed class DemandTests
    {
        private static TowerSim Ground()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            return sim;
        }

        private static RoomState Place(TowerSim sim, string id, int column)
        {
            TestTower.Do(sim, Command.PlaceRoom(id, column, 0, 0));
            return TestTower.LastRoom(sim);
        }

        private static void Day(TowerSim sim, int days = 1) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        private const int R = 0, C = 1, W = 2;

        [Test]
        public void OutsideWorkersFillJobsSoOfficesKeepGettingTenantsAndHomesStillPullResidents()
        {
            TowerSim sim = Ground();
            // Five offices make 60 jobs. The lobby supplies 1,500 outside workers, so every job fills and the rest are spare.
            for (int i = 0; i < 5; i++) TestTower.Occupy(sim, Place(sim, TestBlueprints.Office, i * 4));
            Day(sim);
            LabourMarket m = sim.State.Demand.Labour;
            Assert.AreEqual(60f, m.Jobs, 1e-3f);
            Assert.AreEqual(0f, m.FilledByResidents, 1e-3f);
            Assert.AreEqual(60f, m.FilledByOutside, 1e-3f);
            Assert.AreEqual(0f, m.Vacant, 1e-3f);
            Assert.Greater(sim.State.Demand.Terms[W].Balance, 0f, "People are there to staff another office.");
            Assert.Greater(sim.State.Demand.Terms[R].Balance, 0f, "Open outside jobs and no jobless residents pull residents.");
        }

        [Test]
        public void ResidentsFillJobsBeforeOutsideWorkersAndEveryPersonIsCountedOnce()
        {
            TowerSim sim = Ground();
            for (int i = 0; i < 2; i++) TestTower.Occupy(sim, Place(sim, TestBlueprints.Office, i * 4));
            for (int i = 0; i < 5; i++) TestTower.Occupy(sim, Place(sim, TestBlueprints.Apartment, 8 + i * 3));
            Day(sim);
            LabourMarket m = sim.State.Demand.Labour;
            Assert.Greater(m.ResidentWorkers, 0f);
            Assert.AreEqual(Math.Min(m.ResidentWorkers, m.Jobs), m.FilledByResidents, 1e-3f, "Residents first.");
            Assert.AreEqual(m.Jobs, m.FilledByResidents + m.FilledByOutside + m.Vacant, 1e-3f);
            Assert.AreEqual(m.ResidentWorkers, m.FilledByResidents + m.WorkOutside + m.Unemployed, 1e-3f);
        }

        [Test]
        public void AnEntranceThatCannotCarryEnoughLeavesJobsVacantAndDemandFallsSmoothly()
        {
            BlueprintDatabase db = TestBlueprints.BuildRich();
            db.Balance.CommutePeakHours = 0.05f; // 20 a tick * 60 ticks * 0.05 = 60 people a day each way
            TowerSim narrow = TestTower.NewSim(1, db);
            TestTower.BuildGround(narrow);
            for (int i = 0; i < 5; i++) TestTower.Occupy(narrow, Place(narrow, TestBlueprints.Office, i * 4));
            Day(narrow);
            Assert.AreEqual(60f, narrow.State.Demand.Labour.CommuteCapacity, 1e-3f);
            Assert.AreEqual(60f, narrow.State.Demand.Labour.FilledByOutside, 1e-3f, "Exactly what the door can carry.");

            db = TestBlueprints.BuildRich();
            db.Balance.CommutePeakHours = 0.03f; // 36 a day: fewer than the 60 jobs
            TowerSim tight = TestTower.NewSim(1, db);
            TestTower.BuildGround(tight);
            for (int i = 0; i < 5; i++) TestTower.Occupy(tight, Place(tight, TestBlueprints.Office, i * 4));
            Day(tight);
            Assert.AreEqual(36f, tight.State.Demand.Labour.FilledByOutside, 1e-3f);
            Assert.AreEqual(tight.State.Demand.Labour.Jobs - 36f, tight.State.Demand.Labour.Vacant, 1e-3f, "Whatever jobs are left, the door carries 36.");
            Assert.Greater(tight.State.Demand.Labour.Vacant, 15f);
            Assert.Less(tight.State.Demand.Terms[W].Balance, 0f, "Jobs nobody can reach to fill give a business nothing to gain.");
        }

        [Test]
        public void ResidentsWithNoJobAnywhereAreJoblessAndSpendLess()
        {
            List<RoomDef> rooms = TestBlueprints.Rooms();
            rooms.Find(r => r.Id == TestBlueprints.Lobby).OutsideJobPool = 0;
            BlueprintDatabase none = new BlueprintDatabase(rooms, TestBlueprints.Transports(), TestBlueprints.Cohorts(), TestBlueprints.Balance());
            TowerSim jobless = TestTower.NewSim(1, none);
            TestTower.BuildGround(jobless);
            TowerSim working = Ground();
            foreach (TowerSim sim in new[] { jobless, working })
            {
                for (int i = 0; i < 6; i++) TestTower.Occupy(sim, Place(sim, TestBlueprints.Apartment, i * 3));
                TestTower.Occupy(sim, Place(sim, TestBlueprints.FoodCounter, 19));
                Day(sim);
            }
            LabourMarket m = jobless.State.Demand.Labour;
            Assert.AreEqual(0f, m.WorkOutside, 1e-3f);
            Assert.AreEqual(m.ResidentWorkers - m.FilledByResidents, m.Unemployed, 1e-3f, "Whoever the shop's jobs could not take has nowhere to work.");
            Assert.Greater(m.Unemployed, 0f);
            Assert.AreEqual(0f, working.State.Demand.Labour.Unemployed, 1e-3f);
            Assert.Less(jobless.State.Demand.Terms[C].Balance, working.State.Demand.Terms[C].Balance, "Less spending, less pull on shops.");
            Assert.Less(jobless.State.Demand.Terms[R].Balance, working.State.Demand.Terms[R].Balance, "Jobless residents pull fewer residents.");
        }

        [Test]
        public void SixteenOfficesAndTenApartmentsNoLongerStallWorkplaceDemand()
        {
            // Measured on the first labour model (PR 53): workplace demand was at or below zero at 16 offices with 10 apartments.
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            int homeFloors = 2, top = 6, homes = 10, offices = 16;
            for (int f = 1; f <= top; f++)
            {
                sim.Enqueue(TestTower.UpperFloor(f));
                if (f <= homeFloors)
                    for (int c = 0; c < 15 && homes > 0; c += 3, homes--) sim.Enqueue(Command.PlaceRoom(TestBlueprints.Apartment, c, 0, f));
                else
                    for (int c = 0; c < 16 && offices > 0; c += 4, offices--) sim.Enqueue(Command.PlaceRoom(TestBlueprints.Office, c, 0, f));
                sim.Tick();
            }
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, top, 4));
            TestTower.OccupyAll(sim);
            Day(sim, 10);
            Assert.Greater(sim.State.Demand.Terms[W].Raw, 0.2f);
            Assert.Greater(sim.State.Demand.Workplace, 0.1f);
        }

        [Test]
        public void SpendingBeyondShopCapacityPullsShopsAndMoreShopsEaseIt()
        {
            TowerSim sim = Ground();
            for (int i = 0; i < 6; i++) TestTower.Occupy(sim, Place(sim, TestBlueprints.Apartment, i * 3));
            Day(sim);
            float noShops = sim.State.Demand.Terms[C].Balance;
            Assert.Greater(noShops, 0f, "Residents spend and nothing sells.");

            RoomState shop = Place(sim, TestBlueprints.FoodCounter, 19);
            TestTower.Occupy(sim, shop);
            Day(sim);
            Assert.Less(sim.State.Demand.Terms[C].Balance, noShops, "A shop soaks up some of the spending.");
        }

        [Test]
        public void ARentSliderAboveFairPressesDemandDown()
        {
            TowerSim sim = Ground();
            TestTower.Occupy(sim, Place(sim, TestBlueprints.Apartment, 0));
            Day(sim);
            Assert.AreEqual(0f, sim.State.Demand.Terms[R].RentPressure, 1e-6f, "No pressure at the default slider.");
            TestTower.Do(sim, Command.SetRentSlider(RoomCategory.Residential, 1.4f));
            Day(sim);
            Assert.Less(sim.State.Demand.Terms[R].RentPressure, 0f);
            Assert.AreEqual(0f, sim.State.Demand.Terms[W].RentPressure, 1e-6f, "Only the category that was raised.");
        }

        [Test]
        public void UnhappyTenantsLowerTheirCategoryAndHappyOnesRaiseIt()
        {
            TowerSim sim = Ground();
            RoomState home = Place(sim, TestBlueprints.Apartment, 0);
            TestTower.Occupy(sim, home);
            Day(sim);
            float baseline = sim.State.Demand.Terms[R].Satisfaction;
            home.Satisfaction = 0.1f;
            sim.State.Demand.Terms[R] = default(DemandTerms);
            // Satisfaction recovers on its own; read the term right after the daily run.
            new Game.Simulation.Economy.DemandSystem().Run(sim);
            Assert.Less(sim.State.Demand.Terms[R].Satisfaction, baseline);
            Assert.Less(sim.State.Demand.Terms[R].Satisfaction, 0f);
        }

        [Test]
        public void TheOutsidePullFadesAsTheTowerFillsAndTermsAddUpToTheRaw()
        {
            TowerSim few = Ground();
            Place(few, TestBlueprints.Apartment, 0);
            Day(few);
            TowerSim many = Ground();
            for (int i = 0; i < 7; i++) Place(many, TestBlueprints.Apartment, i * 3);
            Day(many);
            Assert.Less(many.State.Demand.Terms[R].OutsidePull, few.State.Demand.Terms[R].OutsidePull);
            foreach (TowerSim sim in new[] { few, many })
                for (int c = 0; c < 3; c++)
                {
                    DemandTerms t = sim.State.Demand.Terms[c];
                    Assert.AreEqual(t.Balance + t.Satisfaction + t.RentPressure + t.OutsidePull + t.Profit + t.Levy, t.Raw, 1e-5f);
                }
        }

        [Test]
        public void DemandStaysInRangeAndMovesInTheDirectionOfItsTarget()
        {
            TowerSim sim = Ground();
            for (int i = 0; i < 5; i++) TestTower.Occupy(sim, Place(sim, TestBlueprints.Apartment, i * 3));
            sim.State.Demand.Residential = 0f;
            Day(sim);
            float afterOne = sim.State.Demand.Residential;
            float target = (float)Math.Tanh(sim.State.Demand.Terms[R].Raw);
            Assert.That(afterOne, Is.InRange(-1f, 1f));
            Assert.AreEqual(Math.Sign(target), Math.Sign(afterOne));
            Assert.Less(Math.Abs(afterOne), Math.Abs(target) + 1e-4f, "It approaches rather than jumps.");
        }

        [Test]
        public void HomesAreWantedLessStepByStepAsResidentsOutnumberTheWorkThereIs()
        {
            // The tuning pass of 24 December 2026 (Formulas.md 38): before it, demand for homes sat at its maximum and then fell off a cliff.
            float last = 2f;
            foreach (int homes in new[] { 0, 60, 120, 180 })
            {
                TowerSim sim = TestTower.NewSim();
                TestTower.BuildGround(sim);
                TestTower.Do(sim, Command.PlaceFloor(TestTower.GroundWidth, 0, 0, 96 - TestTower.GroundWidth, 1));
                int left = homes;
                for (int f = 1; left > 0; f++)
                {
                    sim.Enqueue(Command.PlaceFloor(0, 0, f, 96, 1));
                    for (int c = 0; c + 3 <= 96 && left > 0; c += 3)
                    {
                        if (c + 3 > TestTower.ElevatorColumn - 1 && c < TestTower.ElevatorColumn + 2) continue;
                        sim.Enqueue(Command.PlaceRoom(TestBlueprints.Apartment, c, 0, f)); left--;
                    }
                    sim.Tick();
                }
                TestTower.OccupyAll(sim);
                TestTower.Run(sim, GameClock.TicksPerDay);
                float balance = sim.State.Demand.Labour.JobsBalance;
                Assert.Less(balance, last, homes + " homes");
                if (homes > 0) Assert.Greater(last - balance, 0.1f, "Each sixty homes moves it by a clear step, not a cliff: " + homes + " homes");
                Assert.Greater(balance, 0f, "A lobby's outside jobs carry this many homes: " + homes);
                last = balance + (homes == 0 ? 1f : 0f) * 0f;
            }
        }
    }
}