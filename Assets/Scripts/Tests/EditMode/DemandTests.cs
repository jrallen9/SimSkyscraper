using System;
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
        public void UnfilledJobsPullResidentsAndSurplusLabourPullsWorkplaces()
        {
            TowerSim sim = Ground();
            // Five offices make 60 jobs; the lobby's catchment supplies 36 workers (60 at 0.6), so jobs go unfilled.
            for (int i = 0; i < 5; i++) TestTower.Occupy(sim, Place(sim, TestBlueprints.Office, i * 4));
            Day(sim);
            DemandTerms r = sim.State.Demand.Terms[R], w = sim.State.Demand.Terms[W];
            Assert.Greater(r.Balance, 0f, "Jobs with nobody to fill them pull residents.");
            Assert.Less(w.Balance, 0f, "...and give workplaces nothing to gain.");

            TowerSim homes = Ground();
            for (int i = 0; i < 6; i++) TestTower.Occupy(homes, Place(homes, TestBlueprints.Apartment, i * 3));
            Day(homes);
            Assert.Less(homes.State.Demand.Terms[R].Balance, sim.State.Demand.Terms[R].Balance, "Residents with no jobs pull residents less.");
            Assert.Greater(homes.State.Demand.Terms[W].Balance, 0f, "Surplus labour pulls workplaces.");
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
                    Assert.AreEqual(t.Balance + t.Satisfaction + t.RentPressure + t.OutsidePull, t.Raw, 1e-5f);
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
    }
}
