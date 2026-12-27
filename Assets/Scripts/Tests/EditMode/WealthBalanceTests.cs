using System.Collections.Generic;
using System.Text;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>
    /// Step F12 of the finance, investments and owner's wealth specification: the whole system on one tower. The milestone 4
    /// reference tower is given the seven rooms and an owner who invests and buys by a simple rule, and is run beside the
    /// same tower left alone. The checks are the spec's bounds; the report is what Formulas.md 79 quotes at its end.
    /// </summary>
    public sealed class WealthBalanceTests
    {
        private const string ReferenceSave = "M5WealthTower.sav";

        private static TowerSim Load(string file)
        {
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), file)), TestBlueprints.Build(), out sim, out header, out error), error);
            return sim;
        }

        private static bool Place(TowerSim sim, string id)
        {
            RoomDef def;
            sim.Blueprints.TryGetRoom(id, out def);
            foreach (string unlock in new[] { TestBlueprints.UnlockEstate, TestBlueprints.UnlockVault, TestBlueprints.UnlockDataHall, TestBlueprints.UnlockBanking, TestBlueprints.UnlockBrokerage, TestBlueprints.UnlockInvestmentHouse })
                if (!sim.State.Unlocked.Contains(unlock)) TestTower.Do(sim, Command.Unlock(unlock));
            int from = (def.PlacementRules & PlacementRules.BelowGroundOnly) != 0 ? -4 : 1, to = (def.PlacementRules & PlacementRules.BelowGroundOnly) != 0 ? -1 : sim.Grid.TopBuiltFloor + 1;
            for (int floor = to; floor >= from; floor--)
                for (int column = 0; column < 60; column++)
                {
                    Command place = Command.PlaceRoom(id, column, 0, floor);
                    if (sim.Validate(place) != RejectReason.None) continue;
                    TestTower.Do(sim, place);
                    RoomState room = TestTower.LastRoom(sim);
                    if (room.Def.BaseRent > 0) TestTower.Occupy(sim, room);
                    return true;
                }
            return false;
        }

        /// <summary>The owner's rule: every fund in full, bonds to the limit, racks to the tower's demand, and any lot or commission that leaves a reserve.</summary>
        private static void Owner(TowerSim sim, List<HoldingDef> lots)
        {
            const long Reserve = 60000000;
            for (int k = 0; k < SectorKinds.Count; k++) if (sim.FundTarget((SectorKind)k) < 1f) sim.Enqueue(Command.SetFundTarget((SectorKind)k, 1f));
            long cash = sim.State.Economy.Balance - Reserve;
            int racks = System.Math.Min(5, System.Math.Min(sim.RackCapacity, (int)sim.ComputeDemand + 1) - sim.Racks);
            if (racks > 0 && cash > racks * sim.Balance.RackPrice && sim.Validate(Command.BuyRacks(racks)) == RejectReason.None) { sim.Enqueue(Command.BuyRacks(racks)); cash -= racks * sim.Balance.RackPrice; }
            foreach (HoldingDef made in sim.Blueprints.MadeToOrder)
                if (cash > sim.CommissionCost(made) && sim.Validate(Command.Commission(made.Id)) == RejectReason.None) { sim.Enqueue(Command.Commission(made.Id)); cash -= sim.CommissionCost(made); }
            sim.LotsToday(lots);
            foreach (HoldingDef lot in lots)
                if (cash > sim.HoldingBuyPrice(lot) && sim.Validate(Command.BuyLot(lot.Id)) == RejectReason.None) { sim.Enqueue(Command.BuyLot(lot.Id)); cash -= sim.HoldingBuyPrice(lot); }
            if (cash > 25000000 && sim.Validate(Command.BuyBonds(25000000)) == RejectReason.None) sim.Enqueue(Command.BuyBonds(25000000));
        }

        private static TowerSim Furnished(StringBuilder report)
        {
            TowerSim sim = Load("M4ResearchTower.sav");
            foreach (string id in new[] { TestBlueprints.OwnersResidence, TestBlueprints.Gallery, TestBlueprints.Gallery, TestBlueprints.Vault, TestBlueprints.DataHall, TestBlueprints.BankBranch, TestBlueprints.Brokerage, TestBlueprints.InvestmentHouse })
            {
                bool placed = Place(sim, id);
                if (report != null) report.Append("  ").Append(id).Append(placed ? " placed\n" : " NOT placed\n");
            }
            return sim;
        }

        private static TowerSim Run(int days, StringBuilder report, out TowerSim alone)
        {
            TowerSim sim = Furnished(report);
            alone = Furnished(null);
            var lots = new List<HoldingDef>();
            long worth0 = sim.NetWorth, lowest = long.MaxValue;
            for (int day = 0; day < days; day++)
            {
                Owner(sim, lots);
                TestTower.Run(sim, GameClock.TicksPerDay);
                TestTower.Run(alone, GameClock.TicksPerDay);
                if (sim.State.Economy.Balance < lowest) lowest = sim.State.Economy.Balance;
                if (report != null && (day + 1) % 20 == 0)
                    report.Append("  day ").Append(day + 1).Append(": cash ").Append(sim.State.Economy.Balance / 1000000).Append("M (alone ").Append(alone.State.Economy.Balance / 1000000)
                          .Append("M), net worth ").Append(sim.NetWorth / 1000000).Append("M (alone ").Append(alone.NetWorth / 1000000).Append("M), standing ").Append(sim.Standing).Append(" rank ").Append(sim.StandingRank)
                          .Append(", pieces ").Append(sim.State.Estate.Pieces.Count).Append(", racks ").Append(sim.Racks).Append(", funds ").Append(sim.FundsSaleValue / 1000000).Append("M, bonds ").Append(sim.Bonds / 1000000)
                          .Append("M, carry ").Append(sim.HoldingsCarryPerDay / 1000).Append("k/day, invest ").Append(sim.InvestmentIncomeYesterday / 1000).Append("k/day, status ").Append(sim.State.Economy.Solvency.Status).Append('\n');
            }
            if (report != null) report.Append("  net worth ").Append(worth0 / 1000000).Append("M to ").Append(sim.NetWorth / 1000000).Append("M; lowest cash ").Append(lowest / 1000000).Append("M\n");
            return sim;
        }

        /// <summary>A tower with a brokerage and an investment house; the trader either holds every fund or moves with the cycle it can see ahead.</summary>
        private static void Trade(int days, int look, StringBuilder report, out long held, out long timed, out long net)
        {
            TowerSim hold = Load("M4ResearchTower.sav"), timer = Load("M4ResearchTower.sav");
            foreach (TowerSim sim in new[] { hold, timer }) { Place(sim, TestBlueprints.Brokerage); Place(sim, TestBlueprints.InvestmentHouse); }
            long start = hold.NetWorth;
            for (int k = 0; k < SectorKinds.Count; k++) hold.Enqueue(Command.SetFundTarget((SectorKind)k, 1f));
            for (int day = 0; day < days; day++)
            {
                // Perfect foresight of the outside cycle: in while it will rise over the look-ahead, out while it will fall.
                float want = timer.OutsideCycleOn(timer.CurrentDay + look) > timer.OutsideCycleOn(timer.CurrentDay) ? 1f : 0f;
                for (int k = 0; k < SectorKinds.Count; k++) if (timer.FundTarget((SectorKind)k) != want) timer.Enqueue(Command.SetFundTarget((SectorKind)k, want));
                TestTower.Run(hold, GameClock.TicksPerDay);
                TestTower.Run(timer, GameClock.TicksPerDay);
                if (report != null && (day + 1) % 10 == 0)
                    report.Append("  day ").Append(day + 1).Append(" look ").Append(look).Append(": cycle ").Append(timer.OutsideCycleOn(timer.CurrentDay).ToString("0.00")).Append(", held ").Append(hold.NetWorth / 1000).Append("k (funds ").Append(hold.FundsSaleValue / 1000)
                          .Append("k), timed ").Append(timer.NetWorth / 1000).Append("k (funds ").Append(timer.FundsSaleValue / 1000).Append("k)\n");
            }
            held = hold.NetWorth; timed = timer.NetWorth; net = hold.NetWorth - start;
        }

        [Test]
        public void ATraderWhoSeesTheCycleDoesNoBetterThanOneWhoHolds()
        {
            long held, timed, net;
            // Twenty-five days, not the measurement's 120: the Unity runner allows a test three minutes and runs these at a third of the speed.
            Trade(25, 15, null, out held, out timed, out net);
            Assert.Greater(net, 0);
            Assert.Less(timed - held, net * 3 / 100, "Moving in and out of the funds with perfect sight of the cycle gains under 3% of the tower's net over simply holding them.");
        }

        [Test, Explicit("A measurement, not a check.")]
        public void MeasureATraderWhoSeesTheCycle()
        {
            var report = new StringBuilder();
            foreach (int look in new[] { 5, 15, 30 })
            {
                long held, timed, net;
                Trade(120, look, look == 15 ? report : null, out held, out timed, out net);
                report.Append("look ").Append(look).Append(": timed minus held ").Append((timed - held) / 1000).Append("k, ").Append((100.0 * (timed - held) / net).ToString("0.00")).Append("% of the tower's net ").Append(net / 1000).Append("k\n");
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tuning-" + TestContext.CurrentContext.Test.Name + ".txt"), report.ToString());
        }

        [Test, Explicit("A measurement, not a check.")]
        public void MeasureTheOwnerOnTheMilestoneFourTower()
        {
            var report = new StringBuilder();
            TowerSim alone;
            Run(120, report, out alone);
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tuning-" + TestContext.CurrentContext.Test.Name + ".txt"), report.ToString());
        }

        /// <summary>
        /// Writes the milestone 5 wealth reference save: the milestone 4 tower with the seven rooms, after forty days of an owner
        /// who invests and buys. Run by hand, once: dotnet test Tools/Headless/Game.Tests --filter WriteTheWealthReferenceSave
        /// </summary>
        [Test, Explicit("Writes a file into the repository.")]
        public void WriteTheWealthReferenceSave()
        {
            TowerSim alone;
            TowerSim sim = Run(40, null, out alone);
            SaveCodec.WriteFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), ReferenceSave), SaveCodec.Save(sim, "0.5.0", "Milestone 5 wealth tower", "2026-12-26T00:00:00Z"));
        }

        [Test]
        public void TheWealthReferenceSaveHoldsFundsHoldingsAndRacksAndKeepsRunning()
        {
            TowerSim sim = Load(ReferenceSave);
            Assert.Greater(sim.FundsSaleValue, 0, "funds");
            Assert.Greater(sim.State.Estate.Pieces.Count, 0, "pieces");
            Assert.Greater(sim.Racks, 0, "racks");
            Assert.Greater(sim.Standing, 0, "standing");
            TestTower.Run(sim, 3 * GameClock.TicksPerDay);
            StressTests.AssertSane(sim);
            Assert.AreNotEqual(SolvencyStatus.Receivership, sim.State.Economy.Solvency.Status);
        }

        [Test]
        public void AnOwnerWhoBuysEverythingStaysSolventAndIsNoRicherForItInCash()
        {
            TowerSim alone;
            TowerSim sim = Run(20, null, out alone);
            Assert.AreEqual(SolvencyStatus.Solvent, sim.State.Economy.Solvency.Status, "The owner's rule keeps a reserve, so the tower never goes to the lender.");
            Assert.Less(sim.State.Economy.Balance, alone.State.Economy.Balance, "Wealth is where the cash went.");
            Assert.Greater(sim.Standing, 0);
            // What was bought is worth less than what was paid for it: spreads, ageing and carrying are the price of the show.
            Assert.Less(sim.NetWorth, alone.NetWorth + alone.NetWorth / 10, "Buying is not a way to get richer than leaving the money alone, beyond what the funds pay.");
            StressTests.AssertSane(sim);
        }
    }
}
