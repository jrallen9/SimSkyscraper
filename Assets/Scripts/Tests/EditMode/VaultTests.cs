using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// The vault and precious resources (Formulas.md 71): bought by the unit into vaults below ground, dearer to keep without a
    /// security post, counted behind the tower's debt and sold before the lender lends.
    /// </summary>
    public sealed class VaultTests
    {
        private const string Bullion = "holding.bullion", Helium = "holding.helium3";

        /// <summary>A lobby, a basement reached by stairs, and plenty of money. Nothing is built below yet.</summary>
        private static TowerSim Tower(ulong seed = 1)
        {
            TowerSim sim = TestTower.NewSim(seed, TestBlueprints.Build());
            sim.State.Economy.Balance = 3000000000;
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceFloor(0, 0, -1, sim.Grid.Columns, 1));
            TestTower.Stairwell(sim, 20, -1, 0);
            return sim;
        }

        private static RoomState Vault(TowerSim sim, int column)
        {
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Vault, column, 0, -1));
            return TestTower.LastRoom(sim);
        }

        private static HoldingDef Kind(TowerSim sim, string id)
        {
            HoldingDef def;
            Assert.IsTrue(sim.Blueprints.TryGetHolding(id, out def), id);
            return def;
        }

        private static void Days(TowerSim sim, int days) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        private static long LedgerToday(TowerSim sim, LedgerCategory line)
        {
            List<LedgerDay> days = sim.State.Economy.LedgerDays;
            return days.Count == 0 ? 0 : days[days.Count - 1].Amounts[(int)line];
        }

        [Test]
        public void PreciousResourcesAreBoughtByTheUnitIntoAVaultBelowGround()
        {
            TowerSim sim = Tower();
            HoldingDef bullion = Kind(sim, Bullion);
            Assert.AreEqual(RejectReason.VaultFull, sim.Validate(Command.BuyPrecious(Bullion, 1)), "With no vault there is nowhere to put it.");
            StringAssert.Contains("Build a vault first", EstateText.WhyNotPrecious(sim, RejectReason.VaultFull));
            Assert.AreEqual(RejectReason.WrongFloor, sim.Validate(Command.PlaceRoom(TestBlueprints.Vault, 0, 0, 0)));
            RoomState vault = Vault(sim, 0);
            Assert.AreEqual(vault.Def.VaultUnits, sim.VaultCapacity);

            long before = sim.State.Economy.Balance, worth = sim.NetWorth, unit = sim.HoldingBuyPrice(bullion);
            TestTower.Do(sim, Command.BuyPrecious(Bullion, 10));
            Assert.AreEqual(10, sim.PreciousUnits(Bullion));
            Assert.AreEqual(before - 10 * unit, sim.State.Economy.Balance);
            Assert.AreEqual(worth - 10 * (unit - sim.HoldingSellPrice(bullion)), sim.NetWorth, "Net worth falls by the two spreads and nothing else.");
            Assert.AreEqual(10, sim.VaultUnitsIn(vault));
            Assert.AreEqual(10 * bullion.Prestige, sim.Standing, "Units in a vault give standing.");

            Assert.AreEqual(RejectReason.VaultFull, sim.Validate(Command.BuyPrecious(Helium, vault.Def.VaultUnits - 9)));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.BuyPrecious(Helium, vault.Def.VaultUnits - 10)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.BuyPrecious(Bullion, 0)));
            Assert.AreEqual(RejectReason.UnknownTarget, sim.Validate(Command.BuyPrecious("holding.tide_clock", 1)), "A named piece is not bought by the unit.");
            Assert.AreEqual(RejectReason.NotOffered, sim.Validate(Command.BuyLot(Bullion)), "Nor is a precious resource ever one of the dealer's lots.");
            var lots = new List<HoldingDef>();
            for (int day = 0; day < 30; day++)
            {
                sim.LotsToday(lots);
                foreach (HoldingDef lot in lots) Assert.AreNotEqual(HoldingClass.Precious, lot.Class);
                Days(sim, 1);
            }

            // Selling part takes its share of what was paid.
            long paid = sim.State.Estate.Stock[0].Paid;
            Assert.AreEqual(RejectReason.UnknownTarget, sim.Validate(Command.SellPrecious(Bullion, 11)));
            long cash = sim.State.Economy.Balance;
            TestTower.Do(sim, Command.SellPrecious(Bullion, 4));
            Assert.AreEqual(6, sim.PreciousUnits(Bullion));
            Assert.AreEqual(cash + 4 * sim.HoldingSellPrice(bullion), sim.State.Economy.Balance);
            Assert.AreEqual(paid - paid * 4 / 10, sim.State.Estate.Stock[0].Paid);
            TestTower.Do(sim, Command.SellPrecious(Bullion, 6));
            Assert.IsEmpty(sim.State.Estate.Stock);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void AnUnguardedVaultCostsTwiceAsMuchToKeepAndASecurityPostBringsItDown()
        {
            TowerSim sim = Tower();
            RoomState vault = Vault(sim, 0);
            TestTower.Do(sim, Command.BuyPrecious(Helium, 20));
            HoldingDef helium = Kind(sim, Helium);
            Days(sim, 1);
            Assert.AreEqual(0f, sim.VaultCover, 1e-6f);
            double plain = (double)sim.HoldingPrice(helium) * 20 * sim.Balance.PreciousCarryPerDay;
            Assert.AreEqual(plain * (1.0 + sim.Balance.UnguardedCarry), sim.PreciousCarryPerDay, 2.0);
            StringAssert.Contains("Security cover 0%", EstateText.VaultSummary(sim));
            StringAssert.Contains("Build a security post", EstateText.VaultRoomLines(sim, vault));

            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.SecurityPost, 6, 0, -1));
            Days(sim, 1);
            Assert.Greater(sim.VaultCover, 0.5f, "A post on the same floor covers the vault.");
            Assert.Less(sim.PreciousCarryPerDay, plain * (1.0 + 0.5 * sim.Balance.UnguardedCarry));
            Assert.GreaterOrEqual(sim.PreciousCarryPerDay, (long)plain - 1);
            long carried = -LedgerToday(sim, LedgerCategory.Carrying);
            Assert.Greater(carried, 0, "It is paid on the carrying line with the rest of the holdings.");
        }

        [Test]
        public void UnitsLeftWithoutAVaultAreKeptButUnguardedAndGiveNoStanding()
        {
            TowerSim sim = Tower();
            RoomState first = Vault(sim, 0), second = Vault(sim, 6);
            TestTower.Do(sim, Command.BuyPrecious(Bullion, 60));
            Assert.AreEqual(40, sim.VaultUnitsIn(first));
            Assert.AreEqual(20, sim.VaultUnitsIn(second));
            int standing = sim.Standing;
            TestTower.Do(sim, Command.Demolish(second.Column, 0, second.Floor, second.Width, 1));
            Assert.AreEqual(60, sim.PreciousUnits(Bullion), "Demolishing a vault destroys nothing.");
            Assert.AreEqual(standing * 40 / 60, sim.Standing);
            StringAssert.Contains("20 units have no vault", EstateText.VaultSummary(sim));
            Assert.AreEqual(RejectReason.VaultFull, sim.Validate(Command.BuyPrecious(Bullion, 1)));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.SellPrecious(Bullion, 60)));
        }

        [Test]
        public void PreciousResourcesRiseWhenTheOutsideEconomyFallsAndStayInsideTheirWander()
        {
            TowerSim sim = Tower();
            HoldingDef bullion = Kind(sim, Bullion);
            BalanceDef b = sim.Balance;
            double low = double.MaxValue, high = double.MinValue;
            double sumCycle = 0, sumPrice = 0, sumBoth = 0, sumCycle2 = 0;
            const int Days_ = 400;
            for (int day = 0; day < Days_; day++)
            {
                double cycle = sim.OutsideCycleOn(day);
                double price = Game.Simulation.Economy.EstateModel.Price(sim, bullion, day) / (double)bullion.BasePrice;
                low = Math.Min(low, price); high = Math.Max(high, price);
                sumCycle += cycle; sumPrice += price; sumBoth += cycle * price; sumCycle2 += cycle * cycle;
            }
            double slope = (sumBoth - sumCycle * sumPrice / Days_) / (sumCycle2 - sumCycle * sumCycle / Days_);
            Assert.Less(slope, 0.0, "The price leans against the cycle.");
            double reach = b.PreciousCycleBeta * b.CycleAmplitudeMax + b.PreciousWander;
            Assert.GreaterOrEqual(low, 1.0 - reach - 1e-6);
            Assert.LessOrEqual(high, 1.0 + reach + 1e-6);
        }

        [Test]
        public void ATraderWhoKnowsTheFutureDoesNotComeOutAheadOnPreciousResources()
        {
            foreach (ulong seed in new ulong[] { 1, 7, 11, 23 })
            {
                TowerSim sim = Tower(seed);
                double best = double.MinValue;
                string bestTrade = "";
                const int Days_ = 365;
                foreach (HoldingDef kind in sim.Blueprints.Precious)
                {
                    var price = new long[Days_];
                    for (int day = 0; day < Days_; day++) price[day] = Game.Simulation.Economy.EstateModel.Price(sim, kind, day);
                    for (int buy = 0; buy < Days_; buy++)
                    {
                        double paid = price[buy] * (1.0 + sim.Balance.DealerSpread), carried = 0;
                        for (int sell = buy + 1; sell < Days_; sell++)
                        {
                            // The best case: full security cover all the while.
                            carried += price[sell - 1] * sim.Balance.PreciousCarryPerDay;
                            double gain = (price[sell] * (1.0 - sim.Balance.DealerSpread) - paid - carried) / paid;
                            if (gain > best) { best = gain; bestTrade = kind.Id + " bought day " + buy + " sold day " + sell; }
                        }
                    }
                }
                Assert.Less(best, 0.0, "Seed " + seed + ": the best trade there was (" + bestTrade + ") still lost money.");
            }
        }

        [Test]
        public void HoldingsStandBehindTheDebtAndPreciousResourcesAreSoldBeforeTheLenderLends()
        {
            TowerSim sim = Tower();
            Vault(sim, 0);
            Days(sim, 1);
            long bare = sim.State.Economy.Solvency.DebtLimit;
            TestTower.Do(sim, Command.BuyPrecious(Helium, 40));
            Days(sim, 1);
            SolvencyState s = sim.State.Economy.Solvency;
            long collateral = sim.DebtLimitFromHoldings;
            Assert.Greater(collateral, 100000000);
            Assert.AreEqual(bare + collateral, s.DebtLimit, 2.0, "Half of what the holdings would sell for is added to the limit.");

            // Held past the limit for the grace days: the vault is emptied first, and here that clears the debt, so no loan is made.
            long worth = sim.PreciousSaleValue;
            for (int day = 0; day <= sim.Balance.InsolvencyGraceDays; day++)
            {
                if (sim.VaultUnitsHeld > 0) sim.State.Economy.Balance = -s.DebtLimit - 5000000;
                Days(sim, 1);
            }
            Assert.AreEqual(0, sim.VaultUnitsHeld, "The precious resources were sold.");
            Assert.AreEqual(0, s.Loan, "Their price covered the debt (" + worth + "), so the lender lent nothing.");
            Assert.AreNotEqual(SolvencyStatus.Receivership, s.Status);
            Assert.Greater(sim.State.Economy.Balance, 0);

            // With nothing left to sell the lender steps in as before.
            for (int day = 0; day <= sim.Balance.InsolvencyGraceDays + 1; day++)
            {
                if (s.Status != SolvencyStatus.Receivership) sim.State.Economy.Balance = -s.DebtLimit - 5000000;
                Days(sim, 1);
            }
            Assert.AreEqual(SolvencyStatus.Receivership, s.Status);
            Assert.AreEqual(RejectReason.Receivership, sim.Validate(Command.BuyPrecious(Bullion, 1)), "Nothing is bought in receivership.");
            StressTests.AssertSane(sim);
        }

        [Test]
        public void TheVaultSurvivesASaveAndAnOlderSaveHoldsNoPreciousResources()
        {
            TowerSim sim = Tower();
            Vault(sim, 0);
            TestTower.Do(sim, Command.BuyPrecious(Bullion, 7));
            TestTower.Do(sim, Command.BuyPrecious(Helium, 3));
            Days(sim, 1);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.5.0", "t", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            Assert.AreEqual(StateHasher.Hash(sim.State), StateHasher.Hash(loaded.State));
            Assert.AreEqual(7, loaded.PreciousUnits(Bullion));
            Assert.AreEqual(sim.NetWorth, loaded.NetWorth);
            Days(sim, 2); Days(loaded, 2);
            Assert.AreEqual(StateHasher.Hash(sim.State), StateHasher.Hash(loaded.State));

            TowerSim old;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format34SmallTower.sav")), TestBlueprints.Build(), out old, out header, out error), error);
            Assert.IsEmpty(old.State.Estate.Stock);
            Assert.AreEqual(2, old.State.Estate.Pieces.Count);
        }

        /// <summary>
        /// Writes the reference save of format 36: the format 34 tower with a basement, a vault and units of two resources in it.
        /// Run on purpose, once: dotnet test Tools/Headless/Game.Tests --filter WriteTheFormat36ReferenceSave
        /// </summary>
        [Test, Explicit("Writes a file into the repository.")]
        public void WriteTheFormat36ReferenceSave()
        {
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format34SmallTower.sav")), TestBlueprints.Build(), out sim, out header, out error), error);
            TestTower.Do(sim, Command.DebugAddCash(400000000));
            if (sim.Validate(Command.PlaceFloor(0, 0, -1, sim.Grid.Columns, 1)) == RejectReason.None) TestTower.Do(sim, Command.PlaceFloor(0, 0, -1, sim.Grid.Columns, 1));
            // A save from before the vault does not have it: the node is researched like any other. Here it is simply handed over.
            TestTower.Do(sim, Command.Unlock(TestBlueprints.UnlockVault));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Vault, 0, 0, -1));
            TestTower.Do(sim, Command.BuyPrecious(Bullion, 12));
            TestTower.Do(sim, Command.BuyPrecious(Helium, 5));
            SaveCodec.WriteFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format36SmallTower.sav"), SaveCodec.Save(sim, "0.5.0", "Format 36 small tower", "2026-12-26T00:00:00Z"));
        }

        [Test]
        public void TheFormat36ReferenceSaveHoldsAVaultWithUnitsInIt()
        {
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format36SmallTower.sav")), TestBlueprints.Build(), out sim, out header, out error), error);
            Assert.AreEqual(17, sim.VaultUnitsHeld);
            Assert.AreEqual(40, sim.VaultCapacity);
            Assert.AreEqual(2, sim.State.Estate.Pieces.Count);
            Days(sim, 1);
            Assert.Less(LedgerToday(sim, LedgerCategory.Carrying), 0);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void TheWindowSaysWhatAUnitCostsAndWhatIsHeld()
        {
            TowerSim sim = Tower();
            StringAssert.Contains("Research \"The vault\"", EstateText.VaultSummary(sim));
            Vault(sim, 0);
            HoldingDef bullion = Kind(sim, Bullion);
            StringAssert.Contains("A unit costs " + EstateText.Money(sim.HoldingBuyPrice(bullion)), EstateText.PreciousLine(sim, bullion));
            TestTower.Do(sim, Command.BuyPrecious(Bullion, 3));
            StringAssert.Contains("You hold 3 units", EstateText.PreciousLine(sim, bullion));
            StringAssert.Contains("a loss of", EstateText.PreciousLine(sim, bullion));
            StringAssert.Contains("3 of 40 units of room filled", EstateText.VaultSummary(sim));
            StringAssert.Contains("Holds 3 of 40 units", EstateText.VaultRoomLines(sim, TestTower.LastRoom(sim)));
            Assert.AreEqual(4, sim.Blueprints.Precious.Count);
            Assert.IsTrue(BuildIcons.HasOwnIcon(TestBlueprints.Vault));
        }
    }
}
