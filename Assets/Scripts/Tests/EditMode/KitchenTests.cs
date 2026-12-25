using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// The shared kitchen (Formulas.md 51): cooks the staff meals of businesses within reach from food on its shelf. The business
    /// pays less than it pays the caterer outside, the tower is paid for the meals, and the kitchen uses food in step.
    /// </summary>
    public sealed class KitchenTests
    {
        private static long Line(TowerSim sim, LedgerCategory c)
        {
            long sum = 0;
            foreach (LedgerDay d in sim.State.Economy.LedgerDays) sum += d.Amounts[(int)c];
            return sum;
        }

        /// <summary>Offices four to a floor on floors 1 to the given top, an elevator, all let; a kitchen on the ground floor where asked.</summary>
        private static TowerSim Tower(int floors, bool kitchen, out RoomState kitchenRoom)
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            sim.State.Economy.Balance = 500000000;
            TestTower.BuildGround(sim);
            kitchenRoom = null;
            if (kitchen) { TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Kitchen, 2, 0, 0)); kitchenRoom = TestTower.LastRoom(sim); }
            for (int f = 1; f <= floors; f++)
            {
                TestTower.Do(sim, TestTower.UpperFloor(f));
                for (int c = 0; c < 16; c += 4) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, c, 0, f));
            }
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, floors, 2));
            TestTower.OccupyAll(sim);
            return sim;
        }

        private static RoomState FirstOffice(TowerSim sim)
        {
            foreach (RoomState r in sim.State.Rooms) if (r.BlueprintId == TestBlueprints.Office) return r;
            return null;
        }

        [Test]
        public void WithNoKitchenNothingChangesForABusiness()
        {
            RoomState none;
            TowerSim sim = Tower(2, false, out none);
            TestTower.Run(sim, GameClock.TicksPerDay + 1);
            RoomState office = FirstOffice(sim);
            Assert.IsTrue(office.Business.Valid);
            Assert.AreEqual(0f, office.Business.Catered);
            Assert.AreEqual(0, office.Business.CateringSaved);
            Assert.AreEqual(-1, office.Business.Kitchen);
            Assert.AreEqual(SimMath.RoundMoney(office.Business.Staffed * (double)office.Def.SuppliesPerStaff * sim.Balance.TierRentMult(office.Tier)), office.Business.Supplies);
            Assert.AreEqual(0, Line(sim, LedgerCategory.GoodsSales));
        }

        [Test]
        public void AKitchenInReachFeedsTheStaffTheBusinessSavesAndTheTowerIsPaid()
        {
            RoomState kitchen;
            TowerSim sim = Tower(2, true, out kitchen);
            Assert.AreEqual(kitchen.Def.StockCapacity, kitchen.Stock, "It is built with food on the shelf.");
            TestTower.Run(sim, GameClock.TicksPerDay + 1);
            BalanceDef b = sim.Balance;
            double staffed = 0, income = 0;
            foreach (RoomState r in sim.State.Rooms)
            {
                if (r.BlueprintId != TestBlueprints.Office) continue;
                BusinessDay day = r.Business;
                Assert.AreEqual(kitchen.Id, day.Kitchen);
                Assert.Greater(day.Catered, 0.5f);
                Assert.AreEqual(SimMath.RoundMoney(day.Staffed * (double)day.Catered * (b.CateringOutsidePerStaff - b.CateringInsidePerStaff)), day.CateringSaved);
                Assert.Greater(day.CateringSaved, 0);
                staffed += day.Staffed * day.Catered;
                income += day.Staffed * (double)day.Catered * b.CateringInsidePerStaff;
            }
            Assert.AreEqual(staffed, kitchen.MealsYesterday, 0.01);
            Assert.AreEqual(income, Line(sim, LedgerCategory.GoodsSales), 1.0, "The tower is paid the inside price for every meal.");
            Assert.Less(b.CateringInsidePerStaff, b.CateringOutsidePerStaff);

            // The kitchen uses food in step with the meals it cooked, and the tower pays for its deliveries.
            double used = sim.State.Economy.Goods.Used;
            TestTower.Run(sim, 10 * GameClock.TicksPerHour);
            float perHour = kitchen.Def.GoodsPerHour * kitchen.MealsYesterday / kitchen.Def.MealsPerDay;
            Assert.AreEqual(10 * perHour, sim.State.Economy.Goods.Used - used, 0.05);
            TestTower.Run(sim, 3 * GameClock.TicksPerDay);
            Assert.Less(Line(sim, LedgerCategory.FacilitySupplies), 0, "It reorders food like a shop, at the tower's cost.");
            StressTests.AssertSane(sim);
        }

        [Test]
        public void AKitchenSharesItsMealsWhenMoreStaffAskThanItCanFeedAndFeedsFewerWithLittleFood()
        {
            RoomState kitchen;
            TowerSim sim = Tower(12, true, out kitchen);
            TestTower.Run(sim, GameClock.TicksPerDay + 1);
            Assert.AreEqual(kitchen.Def.MealsPerDay, kitchen.MealsYesterday, 0.5f, "It cooks all it can.");
            float low = 1f, high = 0f;
            foreach (RoomState r in sim.State.Rooms)
            {
                if (r.BlueprintId != TestBlueprints.Office) continue;
                low = System.Math.Min(low, r.Business.Catered); high = System.Math.Max(high, r.Business.Catered);
            }
            Assert.Less(high, 1f, "Nobody is fed in full.");
            Assert.Greater(low, 0f, "And nobody in reach goes without: the meals are shared.");

            // Almost out of food it feeds fewer, in proportion, and with none it feeds nobody.
            TestTower.SetStock(sim, kitchen, 0.1f * sim.Balance.LowStockShare * kitchen.Def.StockCapacity);
            float factor = kitchen.StockFactor(sim.Balance);
            Assert.Greater(factor, 0f); Assert.Less(factor, 0.5f);
            foreach (RoomState r in sim.State.Rooms) if (r.Def.Category == RoomCategory.Entrance) r.Def.FreightPerHour = 0;
            TestTower.Run(sim, GameClock.TicksPerDay);
            Assert.Less(kitchen.MealsYesterday, 0.6f * kitchen.Def.MealsPerDay);
            TestTower.Run(sim, 6 * GameClock.TicksPerDay);
            Assert.AreEqual(0f, kitchen.MealsYesterday, 1f, "With no food and no deliveries it cooks nothing.");
            Assert.AreEqual(0f, FirstOffice(sim).Business.Catered, 0.01f);
            Assert.AreEqual(OccupancyState.Occupied, FirstOffice(sim).Occupancy, "The business goes back to its caterer outside; nothing else happens to it.");
            StressTests.AssertSane(sim);
        }

        [Test]
        public void AKitchenTakesTheGrowingBaysFoodSoTheTowerPaysItself()
        {
            RoomState kitchen;
            TowerSim sim = Tower(6, true, out kitchen);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Hydroponics, 8, 0, 0));
            RoomState bay = TestTower.LastRoom(sim);
            bay.Stock = bay.StockInside = 200f; sim.State.Economy.Goods.Made += 200f;
            TestTower.SetStock(sim, kitchen, 20f);
            TestTower.Run(sim, 3 * GameClock.TicksPerHour);
            Assert.Greater(kitchen.StockInside, 0f, "Its food came from the bay.");
            Assert.AreEqual(-Line(sim, LedgerCategory.FacilitySupplies), Line(sim, LedgerCategory.GoodsSales), "What the kitchen pays for the bay's food is the bay's income: the tower pays itself.");
            StressTests.AssertSane(sim);
        }

        [Test]
        public void AKitchenPaysForItselfUnderAFewHundredStaffAndNotUnderAFew()
        {
            long[] net = new long[2];
            int[] floorsOf = { 2, 9 };
            for (int v = 0; v < 2; v++)
            {
                RoomState kitchen;
                TowerSim sim = Tower(floorsOf[v], true, out kitchen);
                TestTower.Run(sim, 10 * GameClock.TicksPerDay + 1);
                long sales = 0, supplies = 0;
                for (int d = 5; d < 10; d++)
                {
                    sales += TuningMeasurement.Line(sim, d, LedgerCategory.GoodsSales);
                    supplies += TuningMeasurement.Line(sim, d, LedgerCategory.FacilitySupplies);
                }
                net[v] = (sales + supplies) / 5 - kitchen.Def.BaseUpkeep;
                TestContext.WriteLine(floorsOf[v] * 4 + " offices: the kitchen nets " + net[v] + " a day after food and upkeep.");
            }
            Assert.Less(net[0], 0, "Eight offices do not keep a kitchen busy enough to cover its upkeep.");
            Assert.Greater(net[1], 30000, "Thirty-six offices do.");
            Assert.Less(net[1], 120000, "Without it being a better earner than letting the space.");
        }

        [Test]
        public void ASaveKeepsTheKitchensMealsAndOlderSavesLoadWithNone()
        {
            RoomState kitchen;
            TowerSim sim = Tower(4, true, out kitchen);
            TestTower.Run(sim, GameClock.TicksPerDay + 3 * GameClock.TicksPerHour);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            Assert.AreEqual(kitchen.MealsYesterday, loaded.FindRoom(kitchen.Id).MealsYesterday);
            TestTower.Run(sim, GameClock.TicksPerDay);
            TestTower.Run(loaded, GameClock.TicksPerDay);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());

            TowerSim old;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format21SmallTower.sav")), TestBlueprints.Build(), out old, out header, out error), error);
            TestTower.Run(old, GameClock.TicksPerDay);
            StressTests.AssertSane(old);
        }
    }
}
