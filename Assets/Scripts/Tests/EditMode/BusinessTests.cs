using System;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Outside economy spec step 2: tenant businesses, the levy and hiring (Formulas.md 29).</summary>
    public sealed class BusinessTests
    {
        private static TowerSim OneOffice(out RoomState office)
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 0, 0, 0));
            office = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, office);
            return sim;
        }

        private static void Days(TowerSim sim, int days) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        [Test]
        public void AFullyStaffedOfficeEarnsPaysAndIsLevied()
        {
            RoomState office;
            TowerSim sim = OneOffice(out office);
            Days(sim, 1);
            BusinessDay b = office.Business;
            Assert.IsTrue(b.Valid);
            Assert.AreEqual(12f, b.Staffed, 1e-3f);
            Assert.AreEqual(156000, b.Revenue);
            Assert.AreEqual(48000, b.Wages);
            Assert.AreEqual(18000, b.Supplies);
            Assert.AreEqual(60000, b.Rent);
            Assert.AreEqual(7800, b.Levy, "5 percent of 156,000.");
            Assert.AreEqual(22200, b.Profit);
            Assert.AreEqual(22200f / 156000f, b.Margin, 1e-4f);
            Assert.AreEqual(b.Margin, b.FullMargin, 1e-4f, "Fully hired and fully filled, so the two margins agree.");
        }

        [Test]
        public void TheLevyRateSetsWhatTheTowerTakesAndWhatTheBusinessKeeps()
        {
            RoomState office;
            TowerSim sim = OneOffice(out office);
            TestTower.Do(sim, Command.SetLevyRate(LevyKind.Services, 0.2f));
            long before = sim.State.Economy.Balance;
            Days(sim, 1);
            Assert.AreEqual(31200, office.Business.Levy);
            Assert.AreEqual(156000 - 48000 - 18000 - 60000 - 31200, office.Business.Profit);
            long levyBooked = 0;
            foreach (LedgerDay d in sim.State.Economy.LedgerDays) levyBooked += d.Amounts[(int)LedgerCategory.BusinessLevy];
            Assert.AreEqual(31200, levyBooked, "The ledger line equals the levy the business paid.");
            Assert.AreNotEqual(before, sim.State.Economy.Balance);
        }

        [Test]
        public void ARateOutsideTheRangeIsRefused()
        {
            TowerSim sim = TestTower.NewSim();
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SetLevyRate(LevyKind.Sales, -0.1f)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SetLevyRate(LevyKind.Sales, sim.Balance.LevyRateMax + 0.01f)));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.SetLevyRate(LevyKind.Subscriptions, 0.1f)));
        }

        [Test]
        public void ShopsPayTheSalesLevyOnWhatTheyTookYesterday()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.FoodCounter, 0, 0, 0));
            RoomState shop = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, shop);
            shop.VisitsToday = 40;
            TestTower.Do(sim, Command.SetLevyRate(LevyKind.Sales, 0.1f));
            Days(sim, 1);
            // The rollover moves 40 visits to yesterday; the levy reads them at the daily run.
            Assert.IsTrue(shop.Business.Valid);
            Assert.AreEqual(shop.VisitsYesterday * shop.Def.SpendPerVisit, shop.Business.Revenue);
            Assert.AreEqual((long)Math.Round(shop.Business.Revenue * 0.1), shop.Business.Levy);
        }

        [Test]
        public void ARentTheBusinessCannotCarryMakesItLetStaffGoGraduallyAndALowerRentBringsThemBack()
        {
            RoomState office;
            TowerSim sim = OneOffice(out office);
            // Hiring alone: with the loss rule on, a business this far under would give the room up first (Formulas.md 82, LossTests).
            sim.Balance.LossGraceDays = 0f;
            TestTower.Do(sim, Command.SetRentSlider(RoomCategory.Workplace, 1.6f));
            Days(sim, 1);
            Assert.Less(office.Business.FullMargin, 0f);
            Assert.Greater(office.Unhired, 0f);
            Assert.Less(office.Unhired, 0.06f, "One day lets a few go, not everyone.");
            Days(sim, 30);
            Assert.AreEqual(1f - sim.Balance.MinHeadcountShare, office.Unhired, 1e-4f, "It stops at the floor.");
            Assert.AreEqual(6f, office.Headcount, 1e-3f);

            TestTower.Do(sim, Command.SetRentSlider(RoomCategory.Workplace, 1f));
            Days(sim, 20);
            Assert.AreEqual(0f, office.Unhired, 1e-4f, "At a fair rent it hires everyone back, even from the floor.");
        }

        [Test]
        public void ABusinessWhoseMarginSitsBetweenLettingGoAndHiringChangesNothing()
        {
            RoomState office;
            TowerSim sim = OneOffice(out office);
            // Full-staff margin 3.5 percent: rent 76,740 with the default 5 percent levy.
            TestTower.Do(sim, Command.SetRentSlider(RoomCategory.Workplace, 76740f / 60000f));
            Days(sim, 1);
            Assert.That(office.Business.FullMargin, Is.InRange(sim.Balance.MarginFireHigh, sim.Balance.MarginHireLow));
            // Inside the quiet first week, before the outside cycle moves revenue (Formulas.md 31).
            Days(sim, 5);
            Assert.AreEqual(0f, office.Unhired, 1e-6f);
        }

        [Test]
        public void JobsFollowTheHeadcountAndSoDoesTheLabourMarket()
        {
            RoomState office;
            TowerSim sim = OneOffice(out office);
            Days(sim, 1);
            Assert.AreEqual(12f, sim.State.Demand.Labour.Jobs, 1e-3f);
            office.Unhired = 0.5f;
            Days(sim, 1);
            Assert.That(sim.State.Demand.Labour.Jobs, Is.LessThan(12f));
        }

        [Test]
        public void AHighLevyOnSalesPressesCommercialDemandAndOnServicesPressesOfficeDemand()
        {
            RoomState office;
            TowerSim low = OneOffice(out office);
            TowerSim high = OneOffice(out office);
            TestTower.Do(high, Command.SetLevyRate(LevyKind.Sales, 0.3f));
            TestTower.Do(high, Command.SetLevyRate(LevyKind.Services, 0.3f));
            Days(low, 1);
            Days(high, 1);
            Assert.Less(high.State.Demand.Terms[1].Levy, low.State.Demand.Terms[1].Levy, "Shops press harder when the sales levy is high.");
            Assert.AreEqual(0f, low.State.Demand.Terms[1].Levy, 1e-6f, "No pressure at the default rate.");
            Assert.Less(high.State.Demand.Terms[2].Profit, low.State.Demand.Terms[2].Profit, "Offices that keep less want fewer new offices.");
        }

        [Test]
        public void UnhiredSurvivesASaveAndLoad()
        {
            RoomState office;
            TowerSim sim = OneOffice(out office);
            office.Unhired = 0.3f;
            TestTower.Do(sim, Command.SetLevyRate(LevyKind.Sales, 0.12f));
            string json = Game.Simulation.Save.SaveCodec.Save(sim, "0.1.0", "t", "");
            TowerSim again; Game.Simulation.Save.SaveHeader header; string error;
            Assert.IsTrue(Game.Simulation.Save.SaveCodec.TryLoad(json, TestBlueprints.BuildRich(), out again, out header, out error), error);
            Assert.AreEqual(sim.ComputeStateHash(), again.ComputeStateHash());
            Assert.AreEqual(0.12f, again.State.Economy.LevyRates[(int)LevyKind.Sales], 1e-6f);
            Assert.AreEqual(0.3f, again.State.Rooms.Find(r => r.Id == office.Id).Unhired, 1e-6f);
        }
    }
}
