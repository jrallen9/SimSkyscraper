using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Solvency (Formulas.md 52): debt is a warning first, receivership only after the grace days past the debt limit, and
    /// receivership has a way back. By the owner's ruling of 25 December 2026 a game is lost only in scenarios.
    /// </summary>
    public sealed class SolvencyTests
    {
        private static long Line(TowerSim sim, LedgerCategory c)
        {
            long sum = 0;
            foreach (LedgerDay d in sim.State.Economy.LedgerDays) sum += d.Amounts[(int)c];
            return sum;
        }

        /// <summary>Offices four to a floor on the given number of floors, an elevator, all let, run for a day so it earns.</summary>
        private static TowerSim Tower(int floors, bool let = true)
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            sim.State.Economy.Balance = 500000000;
            TestTower.BuildGround(sim);
            for (int f = 1; f <= floors; f++)
            {
                TestTower.Do(sim, TestTower.UpperFloor(f));
                for (int c = 0; c < 16; c += 4) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, c, 0, f));
            }
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, floors, 2));
            if (let) TestTower.OccupyAll(sim);
            TestTower.Run(sim, GameClock.TicksPerDay + 1);
            return sim;
        }

        private static void Days(TowerSim sim, int days) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        private static long Limit(TowerSim sim) { return sim.Balance.DebtLimitBase + sim.Balance.DebtLimitPerCell * sim.Grid.BuiltCells; }

        [Test]
        public void DebtIsAWarningThatRestrictsNothingAndLiftsOnlyAboveTheCushion()
        {
            TowerSim sim = Tower(3);
            List<SolvencyChanged> changes = TestTower.Record<SolvencyChanged>(sim);
            SolvencyState s = sim.State.Economy.Solvency;
            Assert.AreEqual(SolvencyStatus.Solvent, s.Status);
            sim.State.Economy.Balance = -1000000;
            Days(sim, 1);
            Assert.AreEqual(SolvencyStatus.Warning, s.Status);
            Assert.AreEqual(1, changes.Count);
            Assert.Less(Line(sim, LedgerCategory.Interest), 0, "Debt costs interest.");
            Assert.AreEqual(0, s.Loan);
            Assert.AreEqual(Limit(sim), s.DebtLimit);

            // Above zero but under the cushion it is still a warning: the state does not flicker around zero.
            sim.State.Economy.Balance = sim.Balance.SolvencyRecoverBalance / 5;
            Assert.AreEqual(RejectReason.None, sim.Validate(TestTower.UpperFloor(4)), "A warning does not stop building.");
            sim.State.Economy.Balance = -400000;
            Days(sim, 1);
            Assert.AreEqual(SolvencyStatus.Warning, s.Status);
            sim.State.Economy.Balance = sim.Balance.SolvencyRecoverBalance / 2;
            // The tower earns, so by the next settlement it may be over the cushion; hold it under to see the hysteresis.
            long earnsADay = 0;
            Days(sim, 1);
            earnsADay = sim.State.Economy.Balance - sim.Balance.SolvencyRecoverBalance / 2;
            Assert.Greater(earnsADay, 0, "The test tower earns.");
            if (sim.State.Economy.Balance < sim.Balance.SolvencyRecoverBalance) Assert.AreEqual(SolvencyStatus.Warning, s.Status);
            sim.State.Economy.Balance = sim.Balance.SolvencyRecoverBalance;
            Days(sim, 1);
            Assert.AreEqual(SolvencyStatus.Solvent, s.Status);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void ReceivershipComesOnlyAfterTheGraceDaysPastTheLimitAndADayInsideTheLimitTakesOneBack()
        {
            TowerSim sim = Tower(3, false);
            BalanceDef b = sim.Balance;
            SolvencyState s = sim.State.Economy.Solvency;
            long deep = -Limit(sim) - 50000000;
            sim.State.Economy.Balance = deep;
            Days(sim, 1);
            Assert.AreEqual(SolvencyStatus.Warning, s.Status, "The first day in debt is the warning.");
            for (int day = 1; day < b.InsolvencyGraceDays; day++)
            {
                Days(sim, 1);
                Assert.AreEqual(SolvencyStatus.Warning, s.Status, "Day " + day + " past the limit: still only a warning.");
                Assert.AreEqual(day, s.DaysOverLimit);
            }
            // A day back inside the limit takes one day off the count; it does not clear it.
            long was = sim.State.Economy.Balance;
            sim.State.Economy.Balance = -Limit(sim) / 2;
            Days(sim, 1);
            Assert.AreEqual(b.InsolvencyGraceDays - 2, s.DaysOverLimit);
            sim.State.Economy.Balance = was;
            Days(sim, 1);
            Assert.AreEqual(SolvencyStatus.Warning, s.Status);
            long before = sim.State.Economy.Balance;
            Days(sim, 1);
            Assert.AreEqual(SolvencyStatus.Receivership, s.Status);
            Assert.AreEqual(b.SolvencyRecoverBalance, sim.State.Economy.Balance, "The loan clears the debt and leaves the cushion.");
            Assert.Greater(s.Loan, -before, "It covers the debt, that day's losses and the cushion.");
            Assert.AreEqual(s.Loan, Line(sim, LedgerCategory.Loan));
            StressTests.AssertSane(sim);
        }

        [Test]
        public void ALargerTowerMayCarryMoreDebt()
        {
            TowerSim small = Tower(1, false), large = Tower(8, false);
            Assert.Greater(Limit(large), Limit(small) + 1000000);
        }

        private static TowerSim InReceivership(int floors, long debt, bool let = true, bool failureEnds = false)
        {
            TowerSim sim = Tower(floors, let);
            sim.State.Economy.Solvency.FailureEnds = failureEnds;
            // Held past the limit each day, whatever the tower earns meanwhile.
            sim.State.Economy.Balance = -Limit(sim) - debt - 3000000;
            Days(sim, 1);
            for (int day = 0; day < sim.Balance.InsolvencyGraceDays; day++)
            {
                sim.State.Economy.Balance = -Limit(sim) - debt - 3000000;
                Days(sim, 1);
            }
            Assert.AreEqual(SolvencyStatus.Receivership, sim.State.Economy.Solvency.Status);
            return sim;
        }

        [Test]
        public void InReceivershipBuildingIsLimitedToADailyAllowance()
        {
            TowerSim sim = InReceivership(3, 2000000);
            BalanceDef b = sim.Balance;
            sim.State.Economy.Balance = 20000000;
            RoomDef office; TestBlueprints.Build().TryGetRoom(TestBlueprints.Office, out office);
            Assert.LessOrEqual(office.BuildCost, b.ReceivershipSpendPerDay, "The allowance covers one ordinary room a day.");
            Assert.Less(b.ReceivershipSpendPerDay, 2 * office.BuildCost);
            TestTower.Do(sim, TestTower.UpperFloor(4));
            long left = b.ReceivershipSpendPerDay - sim.State.Economy.Solvency.SpentToday;
            Command room = Command.PlaceRoom(TestBlueprints.Office, 0, 0, 4);
            if (office.BuildCost <= left)
            {
                TestTower.Do(sim, room);
                room = Command.PlaceRoom(TestBlueprints.Office, 4, 0, 4);
            }
            Assert.AreEqual(RejectReason.Receivership, sim.Validate(room), "Money in hand is not enough: the allowance is spent.");
            Days(sim, 1);
            if (sim.State.Economy.Solvency.Status == SolvencyStatus.Receivership)
            {
                sim.State.Economy.Balance = 20000000;
                Assert.AreEqual(RejectReason.None, sim.Validate(room), "The allowance is a day's.");
            }
            StressTests.AssertSane(sim);
        }

        [Test]
        public void ATowerThatEarnsRepaysTheLoanFromWhatItEarnsAboveTheCushionAndIsSolventAgain()
        {
            TowerSim sim = InReceivership(6, 1000000);
            BalanceDef b = sim.Balance;
            SolvencyState s = sim.State.Economy.Solvency;
            List<SolvencyChanged> changes = TestTower.Record<SolvencyChanged>(sim);
            long loan = s.Loan;
            Assert.Greater(loan, 0);
            long interest = Line(sim, LedgerCategory.Interest);
            Days(sim, 1);
            Assert.Less(s.Loan, loan, "The day's earnings above the cushion went to the loan.");
            Assert.AreEqual(b.SolvencyRecoverBalance, sim.State.Economy.Balance);
            Assert.AreEqual(-SimMath.RoundMoney(loan * (double)b.LoanInterestPerDay), Line(sim, LedgerCategory.Interest) - interest, "The loan costs interest.");
            int days = 1;
            while (s.Status == SolvencyStatus.Receivership && days < b.ReceivershipTermDays) { Days(sim, 1); days++; }
            Assert.AreEqual(SolvencyStatus.Solvent, s.Status, "Repaid inside the term.");
            Assert.AreEqual(0, s.Loan);
            Assert.AreEqual(0, Line(sim, LedgerCategory.Loan), "Everything lent was repaid.");
            Assert.AreEqual(SolvencyStatus.Solvent, changes[changes.Count - 1].To);
            sim.State.Economy.Balance = 20000000;
            TestTower.Do(sim, TestTower.UpperFloor(7));
            for (int c = 0; c < 16; c += 4) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, c, 0, 7));
            StressTests.AssertSane(sim);
        }

        [Test]
        public void InASandboxAFailedTermStartsAgainAtAHigherRateAndTheTowerIsNeverClosed()
        {
            // A tower that loses money every day and can never repay.
            TowerSim sim = InReceivership(3, 1000000, false);
            BalanceDef b = sim.Balance;
            SolvencyState s = sim.State.Economy.Solvency;
            long loan = s.Loan;
            LosingDays(sim, b.ReceivershipTermDays);
            Assert.AreEqual(SolvencyStatus.Receivership, s.Status);
            Assert.AreEqual(1, s.FailedTerms);
            Assert.Greater(s.Loan, loan, "The lender covered each day's losses.");
            Assert.GreaterOrEqual(sim.State.Economy.Balance, 0);
            Assert.AreEqual(b.LoanInterestPerDay * (1.0 + b.LoanInterestStep), SolvencyModelRate(sim), 1e-9);
            LosingDays(sim, 2 * b.ReceivershipTermDays);
            Assert.AreEqual(SolvencyStatus.Receivership, s.Status, "A sandbox does not end.");
            Assert.AreEqual(3, s.FailedTerms);
            sim.State.Economy.Balance = 20000000;
            Assert.AreEqual(RejectReason.None, sim.Validate(TestTower.UpperFloor(4)), "And the player can still act.");

            // Let the rooms and it climbs out.
            TestTower.OccupyAll(sim);
            sim.State.Economy.Balance = 2 * s.Loan + b.SolvencyRecoverBalance;
            Days(sim, 1);
            Assert.AreEqual(SolvencyStatus.Solvent, s.Status);
            Assert.AreEqual(0, s.FailedTerms);
            StressTests.AssertSane(sim);
        }

        /// <summary>Days on which the tower goes into the day's settlement three million short, as a tower that cannot pay its way does.</summary>
        private static void LosingDays(TowerSim sim, int days)
        {
            for (int d = 0; d < days; d++)
            {
                sim.State.Economy.Balance = -3000000;
                TestTower.Run(sim, GameClock.TicksPerDay);
            }
        }

        private static double SolvencyModelRate(TowerSim sim)
        {
            return sim.Balance.LoanInterestPerDay * (1.0 + sim.Balance.LoanInterestStep * sim.State.Economy.Solvency.FailedTerms);
        }

        [Test]
        public void WhereTheGameSaysSoAFailedTermClosesTheTower()
        {
            TowerSim sim = InReceivership(3, 1000000, false, true);
            SolvencyState s = sim.State.Economy.Solvency;
            List<SolvencyChanged> changes = TestTower.Record<SolvencyChanged>(sim);
            LosingDays(sim, sim.Balance.ReceivershipTermDays - 1);
            Assert.AreEqual(SolvencyStatus.Receivership, s.Status, "Not before the term is up.");
            LosingDays(sim, 1);
            Assert.AreEqual(SolvencyStatus.Failed, s.Status);
            Assert.AreEqual(SolvencyStatus.Failed, changes[changes.Count - 1].To);
            sim.State.Economy.Balance = 20000000;
            Assert.AreEqual(RejectReason.TowerClosed, sim.Validate(TestTower.UpperFloor(4)));
            long loan = s.Loan;
            Days(sim, 3);
            Assert.AreEqual(loan, s.Loan, "Nothing more is lent or charged.");
            StressTests.AssertSane(sim);
        }

        [Test]
        public void ASaveKeepsReceivershipAndOlderSavesAreSolvent()
        {
            TowerSim sim = InReceivership(4, 1000000);
            Days(sim, 2);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            SolvencyState a = sim.State.Economy.Solvency, b = loaded.State.Economy.Solvency;
            Assert.AreEqual(a.Status, b.Status); Assert.AreEqual(a.Loan, b.Loan); Assert.AreEqual(a.TermDay, b.TermDay);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            Days(sim, 3); Days(loaded, 3);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash(), "The loaded game runs on as the saved one does.");
            Assert.AreEqual(sim.State.Economy.Solvency.Loan, loaded.State.Economy.Solvency.Loan);

            TowerSim old;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format25SmallTower.sav")), TestBlueprints.Build(), out old, out header, out error), error);
            Assert.AreEqual(SolvencyStatus.Solvent, old.State.Economy.Solvency.Status);
            Assert.AreEqual(0, old.State.Economy.Solvency.Loan);
            Days(old, 1);
            StressTests.AssertSane(old);
        }
    }
}
