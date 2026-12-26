using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// The brokerage's doors (Formulas.md 74): a narrower spread on everything the owner buys and sells, more lots a day,
    /// and Seawall bonds that pay a coupon. All of it only while a brokerage is staffed.
    /// </summary>
    public sealed class BrokerTests
    {
        private static TowerSim Ground(ulong seed = 1)
        {
            TowerSim sim = TestTower.NewSim(seed, TestBlueprints.Build());
            sim.State.Economy.Balance = 2000000000;
            TestTower.BuildGround(sim);
            return sim;
        }

        private static RoomState Brokerage(TowerSim sim, int column = 0)
        {
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Brokerage, column, 0, 0));
            RoomState room = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, room);
            return room;
        }

        private static List<HoldingDef> Lots(TowerSim sim)
        {
            var lots = new List<HoldingDef>();
            sim.LotsToday(lots);
            return lots;
        }

        private static void Days(TowerSim sim, int days) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        private static long LedgerToday(TowerSim sim, LedgerCategory line)
        {
            List<LedgerDay> days = sim.State.Economy.LedgerDays;
            return days.Count == 0 ? 0 : days[days.Count - 1].Amounts[(int)line];
        }

        [Test]
        public void AStaffedBrokerageNarrowsTheSpreadAndAddsLotsWithoutChangingTheDealers()
        {
            TowerSim sim = Ground();
            List<HoldingDef> before = Lots(sim);
            HoldingDef lot = before[0];
            Assert.AreEqual(sim.Balance.DealerSpread, sim.DealerSpreadNow, 1e-9);
            long price = sim.HoldingPrice(lot);
            Assert.AreEqual(price * (1.0 + sim.Balance.DealerSpread), sim.HoldingBuyPrice(lot), 1.0);

            RoomState broker = Brokerage(sim);
            Assert.AreEqual(broker.Def.BrokerSpread, sim.DealerSpreadNow, 1e-6);
            Assert.Less(sim.DealerSpreadNow, sim.Balance.DealerSpread);
            Assert.AreEqual(price * (1.0 + broker.Def.BrokerSpread), sim.HoldingBuyPrice(lot), 1.0);
            Assert.AreEqual(price * (1.0 - broker.Def.BrokerSpread), sim.HoldingSellPrice(lot), 1.0);

            List<HoldingDef> after = Lots(sim);
            Assert.AreEqual(sim.Balance.DealerLotsPerDay + broker.Def.BrokerLots, after.Count);
            for (int i = 0; i < before.Count; i++) Assert.AreSame(before[i], after[i], "The dealer's own lots are the same pieces.");
            Assert.AreEqual(after.Count, new HashSet<HoldingDef>(after).Count, "No piece comes up twice.");

            // Buying a brokerage lot leaves the rest of the day's sale as it was.
            TestTower.Do(sim, Command.BuyLot(after[4].Id));
            List<HoldingDef> left = Lots(sim);
            Assert.AreEqual(after.Count - 1, left.Count);
            CollectionAssert.DoesNotContain(left, after[4]);
            for (int i = 0; i < 4; i++) Assert.AreSame(after[i], left[i]);

            // The brokerage closes: the outside dealer's terms are back at once.
            TestTower.Do(sim, Command.Demolish(broker.Column, 0, broker.Floor, broker.Width, 1));
            Assert.AreEqual(sim.Balance.DealerSpread, sim.DealerSpreadNow, 1e-9);
            Assert.LessOrEqual(Lots(sim).Count, sim.Balance.DealerLotsPerDay);
            StringAssert.Contains("Research \"Brokerages\"", EstateText.BrokerSummary(sim));
        }

        [Test]
        public void SeawallBondsAreBoughtAtParThroughABrokerageAndPayACouponEveryDay()
        {
            TowerSim sim = Ground();
            Assert.AreEqual(RejectReason.BondLimit, sim.Validate(Command.BuyBonds(1000000)), "No brokerage, no bonds.");
            StringAssert.Contains("No staffed brokerage", EstateText.WhyNotBonds(sim, RejectReason.BondLimit));
            RoomState broker = Brokerage(sim);
            Assert.AreEqual(broker.Def.BondCap, sim.BondCap);
            long cash = sim.State.Economy.Balance, worth = sim.NetWorth;
            TestTower.Do(sim, Command.BuyBonds(60000000));
            Assert.AreEqual(60000000, sim.Bonds);
            Assert.AreEqual(cash - 60000000, sim.State.Economy.Balance);
            Assert.AreEqual(worth, sim.NetWorth, "At par: buying a bond costs nothing in net worth.");
            Assert.AreEqual(0, sim.Standing, "Bonds are not for show.");
            Assert.AreEqual(RejectReason.BondLimit, sim.Validate(Command.BuyBonds(40000001)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SellBonds(60000001)));

            List<DaySettled> settled = TestTower.Record<DaySettled>(sim);
            Days(sim, 1);
            long coupon = LedgerToday(sim, LedgerCategory.Investments);
            Assert.AreEqual(18000, coupon);
            Assert.AreEqual(0, LedgerToday(sim, LedgerCategory.Carrying), "They cost nothing to keep.");
            Assert.GreaterOrEqual(settled[0].Income, coupon, "The coupon is income.");
            Assert.Less(sim.Balance.BondCoupon, sim.Balance.CreditInterestPerDay, "Borrowing from the bank to buy bonds loses money.");

            // The brokerage closes: the bonds are kept and still pay; no more can be bought.
            TestTower.Do(sim, Command.Demolish(broker.Column, 0, broker.Floor, broker.Width, 1));
            Assert.AreEqual(RejectReason.BondLimit, sim.Validate(Command.BuyBonds(1)));
            Days(sim, 1);
            Assert.AreEqual(18000, LedgerToday(sim, LedgerCategory.Investments));
            TestTower.Do(sim, Command.SellBonds(60000000));
            Assert.AreEqual(0, sim.Bonds);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void BondsStandBehindTheDebtAndAreSoldBeforeTheLenderLends()
        {
            TowerSim sim = Ground();
            Brokerage(sim);
            Days(sim, 1);
            SolvencyState s = sim.State.Economy.Solvency;
            long bare = s.DebtLimit;
            TestTower.Do(sim, Command.BuyBonds(100000000));
            Days(sim, 1);
            Assert.AreEqual(bare + 50000000, s.DebtLimit, 2.0);
            for (int day = 0; day <= sim.Balance.InsolvencyGraceDays; day++)
            {
                if (sim.Bonds > 0) sim.State.Economy.Balance = -s.DebtLimit - 5000000;
                Days(sim, 1);
            }
            Assert.AreEqual(0, sim.Bonds);
            Assert.AreEqual(0, s.Loan);
            Assert.AreNotEqual(SolvencyStatus.Receivership, s.Status);
        }

        /// <summary>
        /// The owner's ruling as read on 26 December 2026: trading is break-even at best. Through a brokerage a trader who knew
        /// every future price could clear a little on the single best trade of a year; one who only buys low and sells high
        /// by rule, as a player can, does not come out ahead.
        /// </summary>
        [Test]
        public void ThroughABrokerageATraderByRuleStillDoesNotComeOutAhead()
        {
            double worstBest = 0, ruleTotal = 0;
            foreach (ulong seed in new ulong[] { 1, 7, 11, 23 })
            {
                TowerSim sim = Ground(seed);
                RoomDef broker;
                sim.Blueprints.TryGetRoom(TestBlueprints.Brokerage, out broker);
                double spread = broker.BrokerSpread;
                const int Span = 365;
                foreach (HoldingDef def in sim.Blueprints.Holdings)
                {
                    double rate = Game.Simulation.Economy.EstateModel.CarryRate(sim.Balance, def.Class);
                    var index = new double[Span];
                    for (int day = 0; day < Span; day++) index[day] = Game.Simulation.Economy.EstateModel.Index(sim, def.Class, day);
                    // Perfect foresight: the best single round trip.
                    for (int buy = 0; buy < Span; buy++)
                    {
                        double paid = index[buy] * (1.0 + spread), carried = 0;
                        for (int sell = buy + 1; sell < Span; sell++)
                        {
                            carried += index[sell - 1] * rate;
                            worstBest = Math.Max(worstBest, (index[sell] * (1.0 - spread) - paid - carried) / paid);
                        }
                    }
                    // By rule: buy when the price is 6% under its start, sell when it is 6% over, as often as it happens.
                    double trend = def.Class == HoldingClass.Art ? sim.Balance.ArtDriftPerDay : def.Class == HoldingClass.Luxury ? -sim.Balance.LuxuryFadePerDay : 0.0;
                    double cash = 0, heldAt = -1;
                    for (int day = 0; day < Span; day++)
                    {
                        double level = index[day] / Math.Pow(1.0 + trend, day);
                        if (heldAt < 0 && level < 0.94) { heldAt = index[day] * (1.0 + spread); cash -= heldAt; }
                        else if (heldAt >= 0)
                        {
                            cash -= index[day] * rate;
                            if (level > 1.06) { cash += index[day] * (1.0 - spread); heldAt = -1; }
                        }
                    }
                    if (heldAt >= 0) cash += index[Span - 1] * (1.0 - spread);
                    ruleTotal += cash;
                }
            }
            Assert.Less(worstBest, 0.08, "Even knowing every price, the best trade of a year clears less than 8%.");
            Assert.LessOrEqual(ruleTotal, 0.0, "Buying low and selling high by rule loses to the spread and the carrying cost.");
        }

        [Test]
        public void BondsSurviveASaveAndAnOlderSaveHoldsNone()
        {
            TowerSim sim = Ground();
            Brokerage(sim);
            TestTower.Do(sim, Command.BuyBonds(30000000));
            Days(sim, 1);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.5.0", "t", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            Assert.AreEqual(StateHasher.Hash(sim.State), StateHasher.Hash(loaded.State));
            Assert.AreEqual(30000000, loaded.Bonds);
            Assert.AreEqual(sim.DealerSpreadNow, loaded.DealerSpreadNow, 1e-9);
            Days(sim, 2); Days(loaded, 2);
            Assert.AreEqual(StateHasher.Hash(sim.State), StateHasher.Hash(loaded.State));

            TowerSim old;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format37SmallTower.sav")), TestBlueprints.Build(), out old, out header, out error), error);
            Assert.AreEqual(0, old.Bonds);
        }

        /// <summary>
        /// Writes the reference save of format 39: the format 37 tower with a let brokerage and bonds held.
        /// Run on purpose, once: dotnet test Tools/Headless/Game.Tests --filter WriteTheFormat39ReferenceSave
        /// </summary>
        [Test, Explicit("Writes a file into the repository.")]
        public void WriteTheFormat39ReferenceSave()
        {
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format37SmallTower.sav")), TestBlueprints.Build(), out sim, out header, out error), error);
            TestTower.Do(sim, Command.Unlock(TestBlueprints.UnlockBrokerage));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Brokerage, 10, 0, -1));
            TestTower.Occupy(sim, TestTower.LastRoom(sim));
            TestTower.Do(sim, Command.BuyBonds(20000000));
            SaveCodec.WriteFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format39SmallTower.sav"), SaveCodec.Save(sim, "0.5.0", "Format 39 small tower", "2026-12-26T00:00:00Z"));
        }

        [Test]
        public void TheFormat39ReferenceSaveHoldsBondsThatPay()
        {
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format39SmallTower.sav")), TestBlueprints.Build(), out sim, out header, out error), error);
            Assert.AreEqual(20000000, sim.Bonds);
            Days(sim, 1);
            Assert.AreEqual(6000, LedgerToday(sim, LedgerCategory.Investments));
            StressTests.AssertSane(sim);
        }
    }
}
