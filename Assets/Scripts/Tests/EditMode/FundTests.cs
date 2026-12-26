using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Economy;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Sector funds (Formulas.md 75): the owner buys a share of a sector's businesses, slowly and with cash in hand, and is
    /// paid that share of their profit less duty. What is held is backed jobs, so new businesses are not owned for free.
    /// </summary>
    public sealed class FundTests
    {
        private const SectorKind Sector = SectorKind.Software;

        private static TowerSim Tower(int offices = 4, long balance = 500000000)
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            sim.State.Economy.Balance = balance;
            TestTower.BuildGround(sim);
            for (int i = 0; i < offices; i++) Let(sim, TestBlueprints.SoftwareSystems, i * 4);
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

        private static TowerSim Copy(TowerSim sim)
        {
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.5.0", "t", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            return loaded;
        }

        private static void Days(TowerSim sim, int days) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        private static long LedgerToday(TowerSim sim, LedgerCategory line)
        {
            List<LedgerDay> days = sim.State.Economy.LedgerDays;
            return days.Count == 0 ? 0 : days[days.Count - 1].Amounts[(int)line];
        }

        [Test]
        public void NothingIsHeldOrPaidUntilTheOwnerAsks()
        {
            TowerSim sim = Tower();
            FundDay day = sim.FundToday(Sector);
            Assert.AreEqual(4, day.Businesses);
            Assert.Greater(day.Jobs, 0);
            Assert.Greater(day.Profit, 0, "The test tower's software offices make a profit.");
            Days(sim, 3);
            Assert.AreEqual(0f, sim.FundShare(Sector));
            Assert.AreEqual(0, sim.FundsSaleValue);
            Assert.AreEqual(0, LedgerToday(sim, LedgerCategory.Investments));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SetFundTarget(Sector, 1.5f)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SetFundTarget(Sector, -0.1f)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SetFundTarget((SectorKind)42, 0.1f)));
        }

        [Test]
        public void AShareIsBuiltTwoPointsADayUpToTheCapAndPaidForAtThePricePlusTheSpread()
        {
            TowerSim sim = Tower();
            BalanceDef b = sim.Balance;
            int jobs = sim.FundToday(Sector).Jobs;
            TestTower.Do(sim, Command.SetFundTarget(Sector, 1f));
            Assert.AreEqual(0f, sim.FundShare(Sector), "Nothing changes hands until the day is settled.");

            long price = sim.FundPricePerJob(Sector);
            Days(sim, 1);
            Assert.AreEqual(b.StakeStepPerDay, sim.FundShare(Sector), 1e-5);
            long paid = -LedgerToday(sim, LedgerCategory.Holdings);
            Assert.AreEqual(b.StakeStepPerDay * jobs * price * (1.0 + b.FundSpreadOutside), paid, paid * 0.01, "Bought at the day's price plus the spread.");
            Assert.GreaterOrEqual(price, (long)(b.ValuationDays * b.FundFloorPerJob));

            Days(sim, 10);
            Assert.AreEqual(b.StakeCapOutside, sim.FundShare(Sector), 1e-5, "The share stops at the cap whatever was asked.");
            Assert.AreEqual(1f, sim.FundTarget(Sector));
            Assert.AreEqual(0, LedgerToday(sim, LedgerCategory.Holdings), "Nothing more is bought at the cap.");
            StressTests.AssertSane(sim);
        }

        [Test]
        public void TheDividendIsTheShareOfProfitLessDutyAndALossPaysNothing()
        {
            TowerSim sim = Tower();
            BalanceDef b = sim.Balance;
            TestTower.Do(sim, Command.SetFundTarget(Sector, 0.1f));
            Days(sim, 6);
            float share = sim.FundShare(Sector);
            Assert.AreEqual(0.1f, share, 1e-5);
            Days(sim, 1);
            long profit = sim.FundToday(Sector).Profit;
            Assert.Greater(profit, 0);
            long paid = LedgerToday(sim, LedgerCategory.Investments);
            Assert.AreEqual(share * profit * (1.0 - b.DividendDuty), paid, 2.0);
            Assert.AreEqual(paid, sim.FundDividend(Sector), "The window shows what was paid.");

            // A sector at a loss pays nothing and asks for nothing.
            foreach (RoomState room in sim.State.Rooms)
                if (room.Def.Sector == Sector) { BusinessDay day = room.Business; day.Profit = -100000; room.Business = day; }
            Assert.AreEqual(0, sim.FundDividend(Sector));
            StringAssert.Contains("a sector at a loss pays nothing", FundText.Line(sim, Sector));
        }

        [Test]
        public void NewBusinessesAreNotOwnedForFree()
        {
            TowerSim sim = Tower(2);
            TestTower.Do(sim, Command.SetFundTarget(Sector, 0.1f));
            Days(sim, 6);
            float backed = sim.FundBackedJobs(Sector);
            Assert.AreEqual(0.1f, sim.FundShare(Sector), 1e-5);
            Let(sim, TestBlueprints.SoftwareSystems, 8);
            Let(sim, TestBlueprints.SoftwareSystems, 12);
            Assert.AreEqual(backed, sim.FundBackedJobs(Sector));
            Assert.AreEqual(0.05f, sim.FundShare(Sector), 1e-5, "Twice the jobs, half the share.");
        }

        [Test]
        public void WhatIsOverTheCapWhenBusinessesLeaveIsSoldDownAndWhatCannotBeSoldIsWrittenOffAfterAWeek()
        {
            TowerSim sim = Tower();
            BalanceDef b = sim.Balance;
            TestTower.Do(sim, Command.SetFundTarget(Sector, 0.1f));
            Days(sim, 6);
            float backed = sim.FundBackedJobs(Sector);

            // Half the businesses go: the part over the cap is sold at the daily step, and letting again stops it.
            TowerSim half = Copy(sim);
            TestTower.Do(half, Command.Demolish(0, 0, 0));
            TestTower.Do(half, Command.Demolish(4, 0, 0));
            int jobs = half.FundToday(Sector).Jobs;
            Assert.Greater(backed, b.StakeCapOutside * jobs);
            Days(half, 1);
            Assert.AreEqual(1, half.FundOverCapDays(Sector));
            Assert.AreEqual(backed - b.StakeStepPerDay * jobs, half.FundBackedJobs(Sector), 1e-3);
            Assert.Greater(LedgerToday(half, LedgerCategory.Holdings), 0, "What is sold down is paid for.");
            StringAssert.Contains("you hold more than is allowed", FundText.Line(half, Sector));
            Let(half, TestBlueprints.SoftwareSystems, 0);
            Let(half, TestBlueprints.SoftwareSystems, 4);
            float before = half.FundBackedJobs(Sector);
            Days(half, 1);
            Assert.AreEqual(0, half.FundOverCapDays(Sector));
            Assert.GreaterOrEqual(half.FundBackedJobs(Sector), before);

            // All of them go: there is no one to sell to, so the stake is kept for the grace days and then written off.
            for (int i = 0; i < 4; i++) TestTower.Do(sim, Command.Demolish(i * 4, 0, 0));
            Assert.AreEqual(0, sim.FundToday(Sector).Jobs);
            Assert.AreEqual(0, sim.FundSaleValue(Sector));
            Days(sim, b.BackedGraceDays);
            Assert.AreEqual(backed, sim.FundBackedJobs(Sector), 1e-3, "Kept through the grace days.");
            StringAssert.Contains("No business of this sector is let", FundText.Line(sim, Sector));
            Days(sim, 3);
            Assert.AreEqual(backed * Math.Pow(1.0 - b.BackedDecayPerDay, 3), sim.FundBackedJobs(Sector), 1e-2);
            Assert.AreEqual(0, LedgerToday(sim, LedgerCategory.Holdings), "A write-off pays nothing.");
            StringAssert.Contains("written off", FundText.Line(sim, Sector));
            StressTests.AssertSane(sim);
        }

        [Test]
        public void BuyingAndSellingStraightBackLosesBothSpreads()
        {
            TowerSim sim = Tower();
            BalanceDef b = sim.Balance;
            long worth = sim.NetWorth;
            TestTower.Do(sim, Command.SetFundTarget(Sector, 0.1f));
            long spent = 0, got = 0;
            for (int d = 0; d < 5; d++) { Days(sim, 1); spent -= LedgerToday(sim, LedgerCategory.Holdings); }
            Assert.Greater(spent, 0);
            Assert.AreEqual(spent * (1.0 - b.FundSpreadOutside) / (1.0 + b.FundSpreadOutside), sim.FundsSaleValue, spent * 0.03, "Net worth counts a fund at what it would sell for.");
            TestTower.Do(sim, Command.SetFundTarget(Sector, 0f));
            for (int d = 0; d < 5; d++) { Days(sim, 1); got += LedgerToday(sim, LedgerCategory.Holdings); }
            Assert.AreEqual(0f, sim.FundBackedJobs(Sector));
            Assert.Less(got, spent * (1.0 - b.FundSpreadOutside), "A round trip costs the spread both ways, less whatever the price moved.");
            Assert.Greater(got, spent * 0.75);
        }

        [Test]
        public void AFundIsNeverBoughtOnDebtAndIsSoldBeforeTheLenderLends()
        {
            TowerSim sim = Tower();
            sim.State.Economy.Balance = -50000000;
            TestTower.Do(sim, Command.SetFundTarget(Sector, 0.1f));
            Days(sim, 1);
            Assert.Less(sim.State.Economy.Balance, 0);
            Assert.AreEqual(0f, sim.FundBackedJobs(Sector), "No cash, no purchase.");
            Assert.AreEqual(0, LedgerToday(sim, LedgerCategory.Holdings));

            sim = Tower();
            TestTower.Do(sim, Command.SetFundTarget(Sector, 0.1f));
            Days(sim, 6);
            Assert.Greater(sim.FundsSaleValue, 0);
            long value = sim.FundsSaleValue;
            long before = sim.State.Economy.Balance;
            FundModel.SellEverything(sim);
            Assert.AreEqual(0f, sim.FundBackedJobs(Sector));
            Assert.AreEqual(0f, sim.FundTarget(Sector), "The target is cleared so that nothing is bought straight back.");
            Assert.AreEqual(before + value, sim.State.Economy.Balance);
        }

        [Test]
        public void FundsSurviveASaveAndTheTwoTowersStayInStep()
        {
            TowerSim sim = Tower();
            TestTower.Do(sim, Command.SetFundTarget(Sector, 0.08f));
            Days(sim, 3);
            TowerSim loaded = Copy(sim);
            Assert.AreEqual(sim.FundBackedJobs(Sector), loaded.FundBackedJobs(Sector));
            Assert.AreEqual(sim.FundTarget(Sector), loaded.FundTarget(Sector));
            Assert.AreEqual(sim.FundPricePerJob(Sector), loaded.FundPricePerJob(Sector));
            Days(sim, 4);
            Days(loaded, 4);
            Assert.AreEqual(sim.State.Economy.Balance, loaded.State.Economy.Balance);
            Assert.AreEqual(sim.FundBackedJobs(Sector), loaded.FundBackedJobs(Sector));
            Assert.AreEqual(sim.NetWorth, loaded.NetWorth);
        }

        [Test]
        public void TheWindowListsTheSectorsWithBusinessesAndSaysWhatAShareCostsAndPays()
        {
            TowerSim sim = Tower();
            var listed = new List<SectorKind>();
            FundText.Listed(sim, listed);
            CollectionAssert.Contains(listed, Sector);
            CollectionAssert.DoesNotContain(listed, SectorKind.Automotive);
            StringAssert.Contains("Software and systems: 4 businesses", FundText.Line(sim, Sector));
            StringAssert.Contains("Held 0%, aiming for 0% (the most allowed is 10%)", FundText.Line(sim, Sector));
            TestTower.Do(sim, Command.SetFundTarget(Sector, 0.5f));
            Days(sim, 2);
            StringAssert.Contains("Held 4%, aiming for 10%", FundText.Line(sim, Sector));
            StringAssert.Contains("duty of 25%", FundText.Summary(sim));
        }

        /// <summary>
        /// Writes the reference save of format 40: the format 39 tower with four points of its plain offices held and ten aimed for.
        /// Run on purpose, once: dotnet test Tools/Headless/Game.Tests --filter WriteTheFormat40ReferenceSave
        /// </summary>
        [Test, Explicit("Writes a file into the repository.")]
        public void WriteTheFormat40ReferenceSave()
        {
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format39SmallTower.sav")), TestBlueprints.Build(), out sim, out header, out error), error);
            TestTower.Do(sim, Command.SetFundTarget(SectorKind.None, 0.1f));
            // The reference towers are all saved on day 3, so the stake is put in place and not bought over days.
            sim.State.Economy.Finance.Backed[(int)SectorKind.None] = 0.04f * sim.FundToday(SectorKind.None).Jobs;
            SaveCodec.WriteFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format40SmallTower.sav"), SaveCodec.Save(sim, "0.5.0", "Format 40 small tower", "2026-12-26T00:00:00Z"));
        }

        [Test]
        public void TheFormat40ReferenceSaveHoldsAFundAndOlderSavesHoldNone()
        {
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format40SmallTower.sav")), TestBlueprints.Build(), out sim, out header, out error), error);
            Assert.Greater(sim.FundBackedJobs(SectorKind.None), 0f);
            Assert.AreEqual(0.1f, sim.FundTarget(SectorKind.None));
            Days(sim, 2);
            StressTests.AssertSane(sim);

            TowerSim old;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format39SmallTower.sav")), TestBlueprints.Build(), out old, out header, out error), error);
            Assert.AreEqual(0, old.FundsSaleValue);
            for (int k = 0; k < SectorKinds.Count; k++) Assert.AreEqual(0f, old.FundTarget((SectorKind)k));
        }
    }
}
