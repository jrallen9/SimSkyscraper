using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// The bank's doors (Formulas.md 73): a credit line drawn and repaid by choice while branches are staffed, cheaper than
    /// debt, and working capital that slows the letting go of staff in the businesses a branch reaches.
    /// </summary>
    public sealed class BankTests
    {
        private static TowerSim Ground(long balance = 100000000)
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            sim.State.Economy.Balance = balance;
            TestTower.BuildGround(sim);
            return sim;
        }

        private static RoomState Let(TowerSim sim, string id, int column)
        {
            TestTower.Do(sim, Command.PlaceRoom(id, column, 0, 0));
            RoomState room = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, room);
            return room;
        }

        private static void Days(TowerSim sim, int days) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        private static long LedgerToday(TowerSim sim, LedgerCategory line)
        {
            List<LedgerDay> days = sim.State.Economy.LedgerDays;
            return days.Count == 0 ? 0 : days[days.Count - 1].Amounts[(int)line];
        }

        [Test]
        public void CreditIsDrawnAndRepaidByChoiceUpToWhatTheStaffedBranchesAllow()
        {
            TowerSim sim = Ground();
            Assert.AreEqual(0, sim.CreditLimit);
            Assert.AreEqual(RejectReason.CreditLimit, sim.Validate(Command.Borrow(1000000)), "No branch, no credit.");
            StringAssert.Contains("Research \"Bank branches\"", EstateText.BankSummary(sim));
            RoomState branch = Let(sim, TestBlueprints.BankBranch, 0);
            Assert.AreEqual(branch.Def.CreditLine, sim.CreditLimit);
            Assert.AreEqual(1, sim.BankBranches);

            long cash = sim.State.Economy.Balance, worth = sim.NetWorth;
            TestTower.Do(sim, Command.Borrow(20000000));
            Assert.AreEqual(20000000, sim.Credit);
            Assert.AreEqual(cash + 20000000, sim.State.Economy.Balance);
            Assert.AreEqual(worth, sim.NetWorth, "Borrowing changes cash, not net worth.");
            Assert.AreEqual(RejectReason.CreditLimit, sim.Validate(Command.Borrow(10000001)));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.Borrow(10000000)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.Borrow(0)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.Repay(20000001)), "No more can be repaid than is drawn.");

            // A second branch raises the limit.
            Let(sim, TestBlueprints.BankBranch, 4);
            Assert.AreEqual(2 * branch.Def.CreditLine, sim.CreditLimit);

            TestTower.Do(sim, Command.Repay(5000000));
            Assert.AreEqual(15000000, sim.Credit);
            sim.State.Economy.Balance = 1000;
            Assert.AreEqual(RejectReason.InsufficientFunds, sim.Validate(Command.Repay(5000000)));
            StringAssert.Contains("Credit drawn 15,000,000 of 60,000,000 (2 staffed branches)", EstateText.BankSummary(sim));
        }

        [Test]
        public void CreditCostsHalfWhatADebtCostsAndIsPaidEveryDay()
        {
            TowerSim sim = Ground();
            Let(sim, TestBlueprints.BankBranch, 0);
            BalanceDef b = sim.Balance;
            Assert.Less(b.CreditInterestPerDay, b.DebtInterestPerDay);
            Assert.Less(b.DebtInterestPerDay, b.LoanInterestPerDay);
            TestTower.Do(sim, Command.Borrow(30000000));
            Assert.AreEqual(30000000, LedgerToday(sim, LedgerCategory.Credit), "On its own line, apart from income.");
            Days(sim, 1);
            long interest = -LedgerToday(sim, LedgerCategory.Interest);
            Assert.AreEqual(30000, interest);
            Assert.AreEqual(sim.CreditInterestPerDay, interest);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void ABranchThatClosesCallsNothingInButNoMoreCanBeDrawn()
        {
            TowerSim sim = Ground();
            RoomState branch = Let(sim, TestBlueprints.BankBranch, 0);
            TestTower.Do(sim, Command.Borrow(25000000));
            TestTower.Do(sim, Command.Demolish(branch.Column, 0, branch.Floor, branch.Width, 1));
            Assert.AreEqual(0, sim.CreditLimit);
            Assert.AreEqual(25000000, sim.Credit, "What was drawn stays drawn.");
            Assert.AreEqual(RejectReason.CreditLimit, sim.Validate(Command.Borrow(1)));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.Repay(25000000)));
            StringAssert.Contains("The limit has fallen below what is drawn", EstateText.BankSummary(sim));
            Days(sim, 1);
            Assert.Less(LedgerToday(sim, LedgerCategory.Interest), 0, "It still costs its interest.");
        }

        [Test]
        public void NothingIsDrawnInReceivership()
        {
            TowerSim sim = Ground();
            Let(sim, TestBlueprints.BankBranch, 0);
            sim.State.Economy.Solvency.Status = SolvencyStatus.Receivership;
            Assert.AreEqual(RejectReason.Receivership, sim.Validate(Command.Borrow(1000000)));
        }

        /// <summary>Two towers with the same failing office; one has a bank branch beside it.</summary>
        private static float UnhiredAfterASlump(bool withBank, out float cover)
        {
            TowerSim sim = Ground(500000000);
            RoomState office = Let(sim, TestBlueprints.Construction, 6);
            if (withBank) Let(sim, TestBlueprints.BankBranch, 10);
            // A levy so high that no business would do well fully staffed: every one lets staff go at the full step.
            TestTower.Do(sim, Command.SetLevyRate(LevyKind.Services, sim.Balance.LevyMax));
            Days(sim, 6);
            cover = office.Business.BankCover;
            return office.Unhired;
        }

        [Test]
        public void ABusinessInReachOfABranchLetsStaffGoMoreSlowly()
        {
            float coverWithout, coverWith;
            float without = UnhiredAfterASlump(false, out coverWithout), with = UnhiredAfterASlump(true, out coverWith);
            Assert.AreEqual(0f, coverWithout);
            Assert.Greater(coverWith, 0.9f, "One client beside the branch is fully covered.");
            Assert.Greater(without, 0f, "The office lets staff go in the slump.");
            Assert.Less(with, without * 0.75f, "With working capital it has let far fewer go.");
            Assert.Greater(with, 0f, "It still lets some go: the relief is a half, not a shield.");
        }

        [Test]
        public void ABranchWithMoreClientsThanItCanCarryCoversEachInPart()
        {
            TowerSim sim = Ground(500000000);
            RoomDef branchDef;
            sim.Blueprints.TryGetRoom(TestBlueprints.BankBranch, out branchDef);
            branchDef.BankClients = 2f;
            var offices = new List<RoomState>();
            Let(sim, TestBlueprints.BankBranch, 0);
            foreach (int column in new[] { 4, 8, 12, 16 }) offices.Add(Let(sim, TestBlueprints.Office, column));
            Days(sim, 1);
            foreach (RoomState office in offices)
            {
                Assert.Greater(office.Business.BankCover, 0.3f);
                Assert.Less(office.Business.BankCover, 0.75f, "Two clients' worth of cover shared among four.");
            }
        }

        [Test]
        public void CreditSurvivesASaveAndAnOlderSaveHasDrawnNothing()
        {
            TowerSim sim = Ground();
            Let(sim, TestBlueprints.BankBranch, 0);
            TestTower.Do(sim, Command.Borrow(12000000));
            Days(sim, 1);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.5.0", "t", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            Assert.AreEqual(StateHasher.Hash(sim.State), StateHasher.Hash(loaded.State));
            Assert.AreEqual(12000000, loaded.Credit);
            Days(sim, 2); Days(loaded, 2);
            Assert.AreEqual(StateHasher.Hash(sim.State), StateHasher.Hash(loaded.State));

            TowerSim old;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format36SmallTower.sav")), TestBlueprints.Build(), out old, out header, out error), error);
            Assert.AreEqual(0, old.Credit);
            Days(old, 1);
            StressTests.AssertSane(old);
        }

        /// <summary>
        /// Writes the reference save of format 37: the format 36 tower with a let bank branch and credit drawn on it.
        /// Run on purpose, once: dotnet test Tools/Headless/Game.Tests --filter WriteTheFormat37ReferenceSave
        /// </summary>
        [Test, Explicit("Writes a file into the repository.")]
        public void WriteTheFormat37ReferenceSave()
        {
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format36SmallTower.sav")), TestBlueprints.Build(), out sim, out header, out error), error);
            TestTower.Do(sim, Command.Unlock(TestBlueprints.UnlockBanking));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.BankBranch, 6, 0, -1));
            TestTower.Occupy(sim, TestTower.LastRoom(sim));
            TestTower.Do(sim, Command.Borrow(8000000));
            SaveCodec.WriteFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format37SmallTower.sav"), SaveCodec.Save(sim, "0.5.0", "Format 37 small tower", "2026-12-26T00:00:00Z"));
        }

        [Test]
        public void TheFormat37ReferenceSaveOwesTheBank()
        {
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format37SmallTower.sav")), TestBlueprints.Build(), out sim, out header, out error), error);
            Assert.AreEqual(8000000, sim.Credit);
            Days(sim, 1);
            Assert.Less(LedgerToday(sim, LedgerCategory.Interest), 0);
            StressTests.AssertSane(sim);
        }
    }
}
