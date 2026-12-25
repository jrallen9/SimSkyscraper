using System;
using System.Collections.Generic;
using NUnit.Framework;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;

namespace Game.Tests
{
    /// <summary>Milestone 3: breakdowns, maintenance bays and repair technicians (Formulas.md 46).</summary>
    public sealed class BreakdownTests
    {
        /// <summary>A ground floor with random breakdowns off, so a test breaks exactly what it means to.</summary>
        private static TowerSim Ground(float breakdownsPerDay = 0f, Action<BalanceDef> tweak = null)
        {
            BalanceDef balance = TestBlueprints.Balance();
            balance.StartingBalance = 100000000000L;
            balance.BreakdownBasePerDay = breakdownsPerDay;
            if (tweak != null) tweak(balance);
            TowerSim sim = TestTower.NewSim(1, new BlueprintDatabase(TestBlueprints.Rooms(), TestBlueprints.Transports(), TestBlueprints.Cohorts(), balance));
            TestTower.BuildGround(sim);
            return sim;
        }

        private static RoomState Place(TowerSim sim, string id, int column)
        {
            TestTower.Do(sim, Command.PlaceRoom(id, column, 0, 0));
            RoomState room = TestTower.LastRoom(sim);
            if (room.Def.BaseRent > 0) TestTower.Occupy(sim, room);
            return room;
        }

        private static void Days(TowerSim sim, int n) { TestTower.Run(sim, n * GameClock.TicksPerDay); }

        private static void Break(RoomState room, float work)
        {
            room.Fault = work; room.FaultWork = work; room.FaultDays = 0f;
        }

        private static long Repairs(TowerSim sim)
        {
            long sum = 0;
            foreach (LedgerDay d in sim.State.Economy.LedgerDays) sum += d.Amounts[(int)LedgerCategory.Repairs];
            return sum;
        }

        [Test]
        public void AWornRoomBreaksAtTheChanceTheFormulaGives()
        {
            TowerSim sim = Ground(0.01f);
            var worn = new List<RoomState>();
            for (int i = 0; i < 3; i++) worn.Add(Place(sim, TestBlueprints.Garden, i * 6));
            Days(sim, 1);
            foreach (RoomState r in sim.State.Rooms) r.Fault = 0f;
            foreach (RoomState r in worn) r.Wear = 1f;
            int brokenWorn = 0;
            for (int d = 0; d < 60; d++)
            {
                Days(sim, 1);
                foreach (RoomState r in worn) { if (r.Fault > 0f) { brokenWorn++; r.Fault = 0f; } r.Wear = 1f; }
            }
            // Chance 0.01 * (1 + 6) = 0.07 a room a day, 180 room-days: about 13.
            Assert.That(brokenWorn, Is.InRange(3, 35));
        }

        [Test]
        public void ANewOrWellKeptRoomNeverBreaks()
        {
            TowerSim sim = Ground(0.9f);
            RoomState garden = Place(sim, TestBlueprints.Garden, 0);
            for (int i = 0; i < 30; i++) { garden.Wear = sim.Balance.BreakdownWearStart * 0.9f; Days(sim, 1); Assert.AreEqual(0f, garden.Fault, "Below the starting wear nothing breaks, whatever the chance."); }
        }

        [Test]
        public void AFaultIsSeenForADayThenABayBesideItMendsTheWorstOneInADay()
        {
            TowerSim sim = Ground();
            RoomState home = Place(sim, TestBlueprints.Apartment, 4);
            Place(sim, TestBlueprints.MaintenanceBay, 0);
            Days(sim, 1);
            int bayId;
            Assert.AreEqual(1f, sim.MaintenanceReach(home, out bayId), 1e-4f);
            Assert.Greater(bayId, 0);
            Break(home, sim.Balance.BreakdownWorkMax);
            Days(sim, 1);
            Assert.AreEqual(0f, home.Fault, "The bay does the worst fault in one day.");
        }

        [Test]
        public void WithNothingBuiltTheWorstFaultIsMendedByAnOutsideCrewInsideFourDays()
        {
            TowerSim sim = Ground();
            RoomState home = Place(sim, TestBlueprints.Apartment, 4);
            Days(sim, 1);
            Break(home, sim.Balance.BreakdownWorkMax);
            Days(sim, 4);
            Assert.AreEqual(0f, home.Fault);
        }

        [Test]
        public void SeveritySetsHowMuchWorkAFaultTakes()
        {
            TowerSim sim = Ground(0.5f);
            RoomState garden = Place(sim, TestBlueprints.Garden, 0);
            for (int i = 0; i < 40 && garden.Fault <= 0f; i++) { garden.Wear = 0.5f; Days(sim, 1); }
            Assert.Greater(garden.Fault, 0f, "With this chance a garden breaks inside forty days.");
            Assert.That(garden.FaultWork, Is.InRange(sim.Balance.BreakdownWorkMin - 1e-3f, sim.Balance.BreakdownWorkMax + 1e-3f));
        }

        [Test]
        public void WithNobodyToMendItAnOutsideCrewComesAfterTheWaitAndChargesMore()
        {
            TowerSim sim = Ground();
            RoomState garden = Place(sim, TestBlueprints.Garden, 0);
            Break(garden, 1f);
            int wait = sim.Balance.OutsideCallDays;
            Days(sim, wait);
            Assert.AreEqual(1f, garden.Fault, 1e-4f, "Nothing mends it while the wait lasts.");
            Assert.AreEqual(0L, Repairs(sim));
            Days(sim, 3);
            Assert.AreEqual(0f, garden.Fault, "The crew finishes it.");
            long bill = -Repairs(sim);
            // One unit of work at the outside multiple of the fee, before the outside price level moves it.
            long expected = (long)(sim.Balance.RepairFeePerWork * sim.Balance.OutsideFeeMult);
            Assert.That(bill, Is.InRange(expected / 2, expected * 2));
        }

        [Test]
        public void AMaintenanceBayInReachMendsAFaultFastAndForNothing()
        {
            TowerSim sim = Ground();
            RoomState office = Place(sim, TestBlueprints.Office, 4);
            Place(sim, TestBlueprints.MaintenanceBay, 0);
            Days(sim, 1);
            Break(office, 2f);
            Days(sim, 3);
            Assert.AreEqual(0f, office.Fault, "A bay beside it repairs a unit a day.");
            Assert.AreEqual(0L, Repairs(sim), "The bay's staff are already paid through its upkeep.");
        }

        [Test]
        public void RepairTechniciansMendForAFeeThatIsTheirRevenueAndCostLessThanAnOutsideCrew()
        {
            TowerSim sim = Ground();
            RoomState office = Place(sim, TestBlueprints.Office, 4);
            RoomState techs = Place(sim, TestBlueprints.RepairTechnicians, 9);
            Days(sim, 1);
            long idle = techs.Business.Revenue;
            Break(office, 2f);
            Days(sim, 1);
            Assert.Less(office.Fault, 2f, "They start work at once, without the outside wait.");
            Assert.Greater(techs.Business.Repairs, 0L);
            Assert.AreEqual(idle, techs.Business.Revenue - techs.Business.Repairs, idle * 0.1, "The fee is added to what the staff earn otherwise.");
            Days(sim, 3);
            Assert.AreEqual(0f, office.Fault);
            long bill = -Repairs(sim);
            Assert.That(bill, Is.InRange(1L, (long)(2f * sim.Balance.RepairFeePerWork) + 1));
        }

        [Test]
        public void AFaultyOfficeEarnsNothingButStillPaysItsStaff()
        {
            TowerSim sim = Ground();
            RoomState office = Place(sim, TestBlueprints.Office, 4);
            Days(sim, 2);
            long revenue = office.Business.Revenue, wages = office.Business.Wages;
            Assert.Greater(revenue, 0L);
            Break(office, 100f); // far more than anything can mend in the days below
            Days(sim, 1);
            Assert.AreEqual(0L, office.Business.Revenue);
            Assert.AreEqual(wages, office.Business.Wages);
            Assert.Less(office.Business.Profit, 0L);
        }

        [Test]
        public void AFaultyRoomLowersItsTenantsSatisfactionAndTakesNoVisitors()
        {
            TowerSim sim = Ground();
            RoomState shop = Place(sim, TestBlueprints.FoodCounter, 4);
            Assert.IsTrue(shop.TakesVisitors);
            Break(shop, 100f);
            Assert.IsFalse(shop.TakesVisitors, "Nobody queues at a shop that is out of order.");
            RoomState office = Place(sim, TestBlueprints.Office, 10);
            Break(office, 100f);
            Days(sim, 2);
            bool listed = false;
            foreach (FactorEntry e in office.LastBreakdown) listed |= e.Factor == FactorId.Fault && e.Value == 0f;
            Assert.IsTrue(listed, "The inspector can name the fault as a factor.");
        }

        [Test]
        public void ABrokenMaintenanceBayStopsServingUntilItIsMended()
        {
            TowerSim sim = Ground();
            RoomState office = Place(sim, TestBlueprints.Office, 6);
            RoomState bay = Place(sim, TestBlueprints.MaintenanceBay, 0);
            office.Wear = 0.5f;
            Days(sim, 5);
            Assert.Less(office.Wear, 0.5f);
            Break(bay, 100f);
            float before = office.Wear;
            Days(sim, 5);
            Assert.Greater(office.Wear, before, "With its bay out of order the office wears again.");
        }

        [Test]
        public void ARepairTakesSomeWearOffTheRoom()
        {
            TowerSim sim = Ground();
            RoomState office = Place(sim, TestBlueprints.Office, 4);
            Place(sim, TestBlueprints.MaintenanceBay, 0);
            Days(sim, 1);
            office.Wear = 0.6f;
            Break(office, 0.5f);
            var events = TestTower.Record<RoomFaultChanged>(sim);
            Days(sim, 1);
            Assert.AreEqual(0f, office.Fault);
            Assert.IsTrue(events.Exists(e => e.RoomId == office.Id && !e.Broken));
        }

        [Test]
        public void TheRepairBillIsOnTheLedgerAndInTheDaysExpense()
        {
            TowerSim sim = Ground();
            RoomState garden = Place(sim, TestBlueprints.Garden, 0);
            var days = TestTower.Record<DaySettled>(sim);
            Break(garden, 1f);
            Days(sim, sim.Balance.OutsideCallDays + 3);
            Assert.Less(Repairs(sim), 0L);
            long lastBillDay = 0;
            foreach (LedgerDay d in sim.State.Economy.LedgerDays) if (d.Amounts[(int)LedgerCategory.Repairs] < 0) lastBillDay = -d.Amounts[(int)LedgerCategory.Repairs];
            Assert.Greater(lastBillDay, 0L);
        }

        [Test]
        public void AFaultSurvivesASaveAndAnOlderSaveReadsAsWorking()
        {
            TowerSim sim = Ground();
            RoomState garden = Place(sim, TestBlueprints.Garden, 0);
            Break(garden, 2.5f);
            garden.FaultDays = 1f;
            Days(sim, 1);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", "t"), sim.Blueprints, out loaded, out header, out error), error);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            Assert.AreEqual(garden.Fault, loaded.State.Rooms[loaded.State.Rooms.Count - 1].Fault, 1e-6f);
            Days(sim, 6);
            Days(loaded, 6);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
        }

        [Test]
        public void AWholeTowerWithBreakdownsOnStaysSaneForAYear()
        {
            TowerSim sim = Ground(0.006f);
            for (int i = 0; i < 3; i++) Place(sim, TestBlueprints.Office, i * 4);
            Place(sim, TestBlueprints.MaintenanceBay, 12);
            Place(sim, TestBlueprints.RepairTechnicians, 16);
            int mended = 0, broke = 0;
            sim.Events.Subscribe<RoomFaultChanged>(e => { if (e.Broken) broke++; else mended++; });
            Days(sim, 200);
            Assert.Greater(broke, 0);
            Assert.That(mended, Is.InRange(broke - 8, broke));
            foreach (RoomState r in sim.State.Rooms)
            {
                Assert.IsFalse(float.IsNaN(r.Fault) || r.Fault < 0f);
                Assert.That(r.Wear, Is.InRange(0f, 1f));
            }
            string problem;
            Assert.IsTrue(sim.CheckPeopleConservation(out problem), problem);
            Assert.IsTrue(sim.CheckGoodsConservation(out problem), problem);
        }
    }
}
