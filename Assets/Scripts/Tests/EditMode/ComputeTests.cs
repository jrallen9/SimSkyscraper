using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// The data hall (Formulas.md 78): racks of compute the owner buys. The tower's own software, laboratory and finance
    /// staff use it first, the rest sells outside for much less, laboratories it covers research faster, and racks lose
    /// output and value every day.
    /// </summary>
    public sealed class ComputeTests
    {
        private static TowerSim Tower(string office = TestBlueprints.SoftwareSystems, int offices = 4, bool hall = true)
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            sim.State.Economy.Balance = 2000000000;
            TestTower.BuildGround(sim);
            for (int i = 0; i < offices; i++) Let(sim, office, i * 4);
            if (hall) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.DataHall, 16, 0, 0));
            Days(sim, 2);
            return sim;
        }

        private static RoomState Let(TowerSim sim, string id, int column)
        {
            TestTower.Do(sim, Command.PlaceRoom(id, column, 0, 0));
            RoomState room = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, room);
            return room;
        }

        private static RoomState Hall(TowerSim sim) { return sim.State.Rooms.Find(r => r.Def.RackSlots > 0); }

        private static void Days(TowerSim sim, int days) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        private static long LedgerToday(TowerSim sim, LedgerCategory line)
        {
            List<LedgerDay> days = sim.State.Economy.LedgerDays;
            return days.Count == 0 ? 0 : days[days.Count - 1].Amounts[(int)line];
        }

        [Test]
        public void RacksNeedAPlaceInAHallAndAreBoughtNewAtAFixedPrice()
        {
            TowerSim sim = Tower(hall: false);
            Assert.AreEqual(0, sim.RackCapacity);
            Assert.AreEqual(RejectReason.NoRackSpace, sim.Validate(Command.BuyRacks(1)));
            StringAssert.Contains("Research \"The data hall\"", EstateText.ComputeSummary(sim));
            Assert.AreEqual("Build a data hall first", EstateText.WhyNotRacks(sim, RejectReason.NoRackSpace));

            sim = Tower();
            BalanceDef b = sim.Balance;
            RoomState hall = Hall(sim);
            Assert.AreEqual(hall.Def.RackSlots, sim.RackCapacity);
            long cash = sim.State.Economy.Balance, worth = sim.NetWorth;
            TestTower.Do(sim, Command.BuyRacks(10));
            Assert.AreEqual(10, sim.Racks);
            Assert.AreEqual(10, sim.RacksIn(hall));
            Assert.AreEqual(1f, sim.RackHealth, 1e-6);
            Assert.AreEqual(cash - 10 * b.RackPrice, sim.State.Economy.Balance);
            Assert.AreEqual(worth - 10 * b.RackPrice + sim.RackSellPrice(10), sim.NetWorth, "A new rack is worth its resale price the moment it is bought.");
            Assert.AreEqual(10 * b.RackPrice * b.RackResaleShare, sim.RackSellPrice(10), 1.0);
            Assert.AreEqual(RejectReason.NoRackSpace, sim.Validate(Command.BuyRacks(31)));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.BuyRacks(30)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.BuyRacks(0)));
            Assert.AreEqual(RejectReason.UnknownTarget, sim.Validate(Command.SellRacks(11)));
            Assert.AreEqual("The data halls are full", EstateText.WhyNotRacks(sim, RejectReason.NoRackSpace));
            Assert.AreEqual((int)(10 * b.RackPrestige), sim.RackStanding);
            Assert.AreEqual(sim.RackStanding, sim.Standing, "Racks in a hall count toward the owner's standing.");
        }

        [Test]
        public void ComputeIsUsedInsideFirstTheRestSellsOutsideForLessAndRacksAge()
        {
            TowerSim sim = Tower();
            BalanceDef b = sim.Balance;
            float demand = sim.ComputeDemand;
            Assert.Greater(demand, 1f, "Four software offices want some compute.");
            Assert.Less(demand, 10f);
            TestTower.Do(sim, Command.BuyRacks(10));
            Assert.AreEqual(10f, sim.ComputeOutputNow, 1e-4, "Power and water reach the ground floor in full.");

            Days(sim, 1);
            demand = sim.ComputeDemand;
            float inside = Math.Min(10f, demand);
            double expected = inside * (double)b.ComputeInsidePrice + (10f - inside) * (double)b.ComputeOutsidePrice * (1.0 + b.ComputeCycleGain * sim.State.Economy.Outside.Cycle);
            long income = LedgerToday(sim, LedgerCategory.ComputeSales);
            Assert.AreEqual(expected, income, expected * 0.02);
            Assert.Less(income, 10 * b.ComputeInsidePrice, "What the tower cannot use sells for much less.");
            Assert.AreEqual(1f, sim.ComputeCover, 1e-4, "Ten racks cover all the tower wants.");
            Assert.AreEqual(1f - b.RackAgeingPerDay, sim.RackHealth, 1e-5);

            Days(sim, 9);
            Assert.AreEqual(Math.Pow(1.0 - b.RackAgeingPerDay, 10), sim.RackHealth, 1e-4);
            Assert.Less(LedgerToday(sim, LedgerCategory.ComputeSales), income + income / 5, "Older racks make less.");
            Assert.AreEqual(10 * sim.RackHealth, sim.ComputeOutputNow, 1e-3);
            StringAssert.Contains("10 of 40 places filled", EstateText.ComputeSummary(sim));
            StringAssert.Contains("Health 96%", EstateText.ComputeSummary(sim));
            StressTests.AssertSane(sim);
        }

        [Test]
        public void ARackUsedInsideEarnsBackItsPriceInAboutTwoHundredDaysAndOneSoldOutsideNeverDoes()
        {
            BalanceDef b = TestBlueprints.Balance();
            double insideTotal = 0, outsideTotal = 0, health = 1.0;
            for (int day = 0; day < 2000; day++)
            {
                insideTotal += health * b.ComputeInsidePrice;
                outsideTotal += health * b.ComputeOutsidePrice;
                health *= 1.0 - b.RackAgeingPerDay;
            }
            // Over its whole life a rack makes 1 / RackAgeingPerDay rack-days.
            Assert.Greater(insideTotal, b.RackPrice, "Used by the tower's own businesses a rack pays for itself in the end.");
            Assert.Less(insideTotal, 1.5 * b.RackPrice, "But never by much.");
            Assert.Less(outsideTotal, b.RackPrice, "Sold outside it never does.");
        }

        [Test]
        public void LaboratoriesWhoseComputeIsCoveredResearchFaster()
        {
            TowerSim with = Tower(TestBlueprints.Laboratory), without = Tower(TestBlueprints.Laboratory);
            TestTower.Do(with, Command.BuyRacks(10));
            Days(with, 2);
            Days(without, 2);
            Assert.AreEqual(1f, with.ComputeCover, 1e-4);
            Assert.AreEqual(0f, without.ComputeCover);
            Assert.Greater(without.State.Research.PerDay, 0f);
            Assert.AreEqual(without.State.Research.PerDay * (1f + with.Balance.ComputeResearchGain), with.State.Research.PerDay, without.State.Research.PerDay * 0.01f);

            // Half the demand covered gives half the gain.
            TowerSim half = Tower(TestBlueprints.Laboratory);
            int racks = Math.Max(1, (int)(half.ComputeDemand / 2f));
            TestTower.Do(half, Command.BuyRacks(racks));
            Days(half, 2);
            Assert.Greater(half.ComputeCover, 0.2f);
            Assert.Less(half.ComputeCover, 0.8f);
            Assert.AreEqual(without.State.Research.PerDay * (1f + half.Balance.ComputeResearchGain * half.ComputeCover), half.State.Research.PerDay, without.State.Research.PerDay * 0.02f);
        }

        [Test]
        public void SellingRacksReturnsHalfTheirPriceByTheirHealth()
        {
            TowerSim sim = Tower();
            BalanceDef b = sim.Balance;
            TestTower.Do(sim, Command.BuyRacks(20));
            Days(sim, 30);
            float health = sim.RackHealth;
            Assert.AreEqual(Math.Pow(1.0 - b.RackAgeingPerDay, 30), health, 1e-3);
            long cash = sim.State.Economy.Balance;
            long price = sim.RackSellPrice(5);
            Assert.AreEqual(5 * health * b.RackPrice * b.RackResaleShare, price, 2.0);
            TestTower.Do(sim, Command.SellRacks(5));
            Assert.AreEqual(cash + price, sim.State.Economy.Balance);
            Assert.AreEqual(15, sim.Racks);
            Assert.AreEqual(health, sim.RackHealth, 1e-5, "The racks that are left are as healthy as before.");
            TestTower.Do(sim, Command.SellRacks(15));
            Assert.AreEqual(0, sim.Racks);
            Assert.AreEqual(0f, sim.State.Estate.RackHealth);
            Days(sim, 1);
            Assert.AreEqual(0, LedgerToday(sim, LedgerCategory.ComputeSales));
            Assert.AreEqual(0f, sim.ComputeCover);
        }

        [Test]
        public void AHallOutOfOrderOrShortOfPowerMakesLessAndTheRacksAgeAllTheSame()
        {
            TowerSim sim = Tower();
            BalanceDef b = sim.Balance;
            TestTower.Do(sim, Command.BuyRacks(10));
            RoomState hall = Hall(sim);
            hall.Fault = 1f;
            Assert.AreEqual(0f, sim.ComputeOutputNow);
            StringAssert.Contains("Some racks are not running at full", EstateText.ComputeSummary(sim));
            StringAssert.Contains("out of order", EstateText.HallRoomLines(sim, hall));
            float before = sim.State.Estate.RackHealth;
            Days(sim, 1);
            Assert.AreEqual(0, LedgerToday(sim, LedgerCategory.ComputeSales), "Nothing made, nothing sold.");
            Assert.AreEqual(before * (1f - b.RackAgeingPerDay), sim.State.Estate.RackHealth, 1e-4, "Racks age whether or not they ran.");

            // Short power gives proportionally less.
            sim = Tower();
            TestTower.Do(sim, Command.BuyRacks(10));
            sim.State.Economy.Utilities.Buffer[(int)UtilityKind.Power] = 0f;
            sim.State.Economy.Utilities.Ratio[(int)UtilityKind.Power] = 0.5f;
            Assert.AreEqual(5f, sim.ComputeOutputNow, 1e-3);
            StringAssert.Contains("reaching it: 50%", EstateText.HallRoomLines(sim, Hall(sim)));
        }

        [Test]
        public void RacksSurviveASaveAndTheTwoTowersStayInStep()
        {
            TowerSim sim = Tower();
            TestTower.Do(sim, Command.BuyRacks(12));
            Days(sim, 3);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.5.0", "t", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            Assert.AreEqual(12, loaded.Racks);
            Assert.AreEqual(sim.State.Estate.RackHealth, loaded.State.Estate.RackHealth);
            Assert.AreEqual(sim.ComputeCover, loaded.ComputeCover);
            Days(sim, 3);
            Days(loaded, 3);
            Assert.AreEqual(sim.State.Economy.Balance, loaded.State.Economy.Balance);
            Assert.AreEqual(sim.State.Estate.RackHealth, loaded.State.Estate.RackHealth);
        }

        /// <summary>
        /// Writes the reference save of format 42: the format 41 tower with a data hall and racks in it.
        /// Run on purpose, once: dotnet test Tools/Headless/Game.Tests --filter WriteTheFormat42ReferenceSave
        /// </summary>
        [Test, Explicit("Writes a file into the repository.")]
        public void WriteTheFormat42ReferenceSave()
        {
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format41SmallTower.sav")), TestBlueprints.Build(), out sim, out header, out error), error);
            TestTower.Do(sim, Command.Unlock(TestBlueprints.UnlockDataHall));
            sim.State.Economy.Balance += 100000000;
            bool placed = false;
            for (int floor = -1; floor >= -3 && !placed; floor--)
                for (int column = 0; column < 40 && !placed; column++)
                    if (sim.Validate(Command.PlaceRoom(TestBlueprints.DataHall, column, 0, floor)) == RejectReason.None) { TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.DataHall, column, 0, floor)); placed = true; }
            Assert.IsTrue(placed, "No place for a data hall in the reference tower.");
            TestTower.Do(sim, Command.BuyRacks(8));
            sim.State.Estate.RackHealth = 6f;
            SaveCodec.WriteFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format42SmallTower.sav"), SaveCodec.Save(sim, "0.5.0", "Format 42 small tower", "2026-12-26T00:00:00Z"));
        }

        [Test]
        public void TheFormat42ReferenceSaveHoldsRacksAndOlderSavesHoldNone()
        {
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format42SmallTower.sav")), TestBlueprints.Build(), out sim, out header, out error), error);
            Assert.AreEqual(8, sim.Racks);
            Assert.AreEqual(0.75f, sim.RackHealth, 1e-5);
            Assert.AreEqual(40, sim.RackCapacity);
            Days(sim, 2);
            Assert.Greater(LedgerToday(sim, LedgerCategory.ComputeSales), 0);
            StressTests.AssertSane(sim);

            TowerSim old;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format41SmallTower.sav")), TestBlueprints.Build(), out old, out header, out error), error);
            Assert.AreEqual(0, old.Racks);
            Assert.AreEqual(0, old.RackCapacity);
        }
    }
}
