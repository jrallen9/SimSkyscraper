using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Commissions (Formulas.md 77): the owner orders a piece from one of the tower's own sectors. The price is paid at
    /// once and reaches the sector's businesses as revenue over the days of work; the piece arrives on the last of them.
    /// </summary>
    public sealed class CommissionTests
    {
        private const string Piece = "holding.household_system";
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

        private static void Days(TowerSim sim, int days) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        private static long LedgerToday(TowerSim sim, LedgerCategory line)
        {
            List<LedgerDay> days = sim.State.Economy.LedgerDays;
            return days.Count == 0 ? 0 : days[days.Count - 1].Amounts[(int)line];
        }

        private static HoldingDef Def(TowerSim sim, string id = Piece)
        {
            HoldingDef def;
            Assert.IsTrue(sim.Blueprints.TryGetHolding(id, out def));
            return def;
        }

        private static long SectorRevenue(TowerSim sim, out long commission, out long levy)
        {
            long revenue = 0; commission = 0; levy = 0;
            foreach (RoomState room in sim.State.Rooms)
                if (room.Def.Sector == Sector && room.Business.Valid) { revenue += room.Business.Revenue; commission += room.Business.Commission; levy += room.Business.Levy; }
            return revenue;
        }

        [Test]
        public void TheDealerNeverOffersAMadeToOrderPieceAndTheCatalogueListsSix()
        {
            TowerSim sim = Tower();
            Assert.AreEqual(6, sim.Blueprints.MadeToOrder.Count);
            foreach (HoldingDef made in sim.Blueprints.MadeToOrder)
            {
                Assert.Greater(made.MakeDays, 0);
                CollectionAssert.DoesNotContain(sim.Blueprints.Pieces, made);
                Assert.AreEqual(RejectReason.NotOffered, sim.Validate(Command.BuyLot(made.Id)), made.Id);
            }
            Assert.AreEqual(RejectReason.NotOffered, sim.Validate(Command.Commission("holding.tide_clock")), "A dealer's piece cannot be commissioned.");
            Assert.AreEqual(RejectReason.UnknownTarget, sim.Validate(Command.Commission("holding.nothing")));
        }

        [Test]
        public void ACommissionIsPaidAtOnceMadeOverItsDaysAndDeliveredAsAHolding()
        {
            TowerSim sim = Tower();
            HoldingDef def = Def(sim);
            BalanceDef b = sim.Balance;
            Assert.GreaterOrEqual(sim.SectorStaffAtWork(Sector), b.CommissionMinStaff);
            long cost = sim.CommissionCost(def);
            Assert.AreEqual(sim.HoldingPrice(def) * (1.0 + b.DealerSpread) * b.CommissionDiscount, cost, 1.0);
            Assert.Less(cost, sim.HoldingPrice(def) * (1.0 + b.DealerSpread), "Cheaper than the dealer outside would be.");
            Assert.Greater(cost, sim.HoldingSellPrice(def), "And dearer than it sells for: ordering to sell is a loss.");

            long cash = sim.State.Economy.Balance, worth = sim.NetWorth;
            TestTower.Do(sim, Command.Commission(Piece));
            Assert.AreEqual(cash - cost, sim.State.Economy.Balance);
            Assert.AreEqual(worth, sim.NetWorth, "Until work starts all of it would come back.");
            Assert.AreEqual(1, sim.State.Estate.Orders.Count);
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.Commission(Piece)), "One of each.");
            StringAssert.Contains("On order: 5 days of work left of 5", EstateText.CommissionLine(sim, def));

            long baseline, none, levyBefore;
            baseline = SectorRevenue(sim, out none, out levyBefore);
            Assert.AreEqual(0, none);
            long credited = 0;
            for (int day = 1; day <= def.MakeDays; day++)
            {
                Days(sim, 1);
                long commission, levy;
                SectorRevenue(sim, out commission, out levy);
                credited += commission;
                if (day < def.MakeDays)
                {
                    Assert.AreEqual(def.MakeDays - day, sim.State.Estate.Orders[0].DaysLeft);
                    Assert.AreEqual(cost / def.MakeDays, commission, def.MakeDays, "An equal share each day.");
                    Assert.Greater(levy, levyBefore, "The levy is taken on it like any revenue.");
                }
            }
            Assert.AreEqual(cost, credited, "All of the price reached the businesses, and no more.");
            Assert.AreEqual(0, sim.State.Estate.Orders.Count);
            Assert.IsTrue(sim.State.Estate.Pieces.Exists(p => p.Id == Piece && p.Paid == cost));
            StringAssert.Contains("Yours.", EstateText.CommissionLine(sim, def));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.Commission(Piece)));

            Days(sim, 1);
            long after, gone, unused;
            after = SectorRevenue(sim, out gone, out unused);
            Assert.AreEqual(0, gone, "Once delivered the sector earns as before.");
            Assert.Greater(baseline, 0);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void ASectorWithoutTheStaffWaitsAndLosesNothingAndAnOrderCanBeCalledOff()
        {
            TowerSim sim = Tower(1);
            HoldingDef def = Def(sim);
            Assert.Less(sim.SectorStaffAtWork(Sector), sim.Balance.CommissionMinStaff);
            Assert.AreEqual(RejectReason.NotOffered, sim.Validate(Command.Commission(Piece)));
            StringAssert.Contains("needs 36 to take the order", EstateText.CommissionLine(sim, def));

            sim = Tower();
            TestTower.Do(sim, Command.Commission(Piece));
            long cost = sim.State.Estate.Orders[0].Paid;
            Days(sim, 2);
            Assert.AreEqual(3, sim.State.Estate.Orders[0].DaysLeft);
            // Three of the four offices go: too few staff, so the work stops where it is.
            for (int i = 1; i < 4; i++) TestTower.Do(sim, Command.Demolish(i * 4, 0, 0));
            Days(sim, 3);
            OpenOrder order = sim.State.Estate.Orders[0];
            Assert.AreEqual(3, order.DaysLeft, "No staff, no work, and nothing is taken.");
            Assert.IsFalse(sim.CommissionAtWork(order));
            StringAssert.Contains("Waiting: Software and systems has", EstateText.CommissionLine(sim, def));

            long cash = sim.State.Economy.Balance, back = order.Paid - order.Credited;
            Assert.AreEqual(sim.CommissionsRefundable, back);
            Assert.AreEqual(cost - 2 * (cost / 5), back, 5);
            TestTower.Do(sim, Command.CancelCommission(Piece));
            Assert.AreEqual(cash + back, sim.State.Economy.Balance, "What has not been worked comes back.");
            Assert.AreEqual(0, sim.State.Estate.Orders.Count);
            Assert.AreEqual(RejectReason.UnknownTarget, sim.Validate(Command.CancelCommission(Piece)));
        }

        [Test]
        public void ACommissionReturnsFarLessThanItCostsEvenWithTheLargestStake()
        {
            // The same tower twice: one orders the piece. The owner holds as much of the sector as a managed fund allows.
            TowerSim with = Tower(), without = Tower();
            foreach (TowerSim sim in new[] { with, without })
            {
                Let(sim, TestBlueprints.InvestmentHouse, 16);
                TestTower.Do(sim, Command.SetFundTarget(Sector, 1f));
                Days(sim, 20);
                Assert.AreEqual(sim.Balance.StakeCapManaged, sim.FundShare(Sector), 1e-3);
            }
            HoldingDef def = Def(with);
            long cost = with.CommissionCost(def), priceThen = with.HoldingPrice(def);
            TestTower.Do(with, Command.Commission(Piece));
            long extra = 0;
            for (int day = 0; day < def.MakeDays + 1; day++)
            {
                Days(with, 1);
                Days(without, 1);
                extra += LedgerToday(with, LedgerCategory.BusinessLevy) - LedgerToday(without, LedgerCategory.BusinessLevy);
                extra += LedgerToday(with, LedgerCategory.Investments) - LedgerToday(without, LedgerCategory.Investments);
            }
            Assert.Greater(extra, 0, "Some of it comes back as levy and dividend.");
            Assert.Less(extra, cost / 3, "Never more than a third.");
            Assert.Less(extra, cost * 0.13, "About a tenth at the very most: the levy, and the owner's share of the makers' margin after duty.");
            // Ordering a piece to sell it loses money on the whole, even at a brokerage's spread.
            // (At the price of the day it was ordered: what the market does in between is the owner's luck either way.)
            Assert.Less(priceThen * (1.0 - 0.07) + extra, cost);
            TestContext.Out.WriteLine("returned " + (100.0 * extra / cost).ToString("0.0") + "% of the price");
        }

        [Test]
        public void ASectorMakesOnePieceAtATimeAndOrdersSurviveASave()
        {
            TowerSim sim = Tower(2);
            for (int i = 0; i < 3; i++) Let(sim, TestBlueprints.Laboratory, 8 + i * 4);
            Days(sim, 2);
            Assert.GreaterOrEqual(sim.SectorStaffAtWork(SectorKind.Laboratory), sim.Balance.CommissionMinStaff);
            Assert.Less(sim.SectorStaffAtWork(Sector), sim.Balance.CommissionMinStaff);
            TestTower.Do(sim, Command.Commission("holding.first_prototype"));
            Days(sim, 3);

            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.5.0", "t", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            Assert.AreEqual(1, loaded.State.Estate.Orders.Count);
            Assert.AreEqual(sim.State.Estate.Orders[0].DaysLeft, loaded.State.Estate.Orders[0].DaysLeft);
            Assert.AreEqual(sim.State.Estate.Orders[0].Credited, loaded.State.Estate.Orders[0].Credited);
            Days(sim, 13);
            Days(loaded, 13);
            Assert.AreEqual(sim.State.Economy.Balance, loaded.State.Economy.Balance);
            Assert.AreEqual(0, loaded.State.Estate.Orders.Count);
            Assert.IsTrue(loaded.State.Estate.Pieces.Exists(p => p.Id == "holding.first_prototype"));
            StressTests.AssertSane(loaded);
        }

        /// <summary>
        /// Writes the reference save of format 41: the format 40 tower with a piece on order.
        /// Run on purpose, once: dotnet test Tools/Headless/Game.Tests --filter WriteTheFormat41ReferenceSave
        /// </summary>
        [Test, Explicit("Writes a file into the repository.")]
        public void WriteTheFormat41ReferenceSave()
        {
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format40SmallTower.sav")), TestBlueprints.Build(), out sim, out header, out error), error);
            // The reference towers are all saved on day 3 and this one has no sector large enough to take an order, so the
            // order is put in place as if two of its five days were done.
            sim.State.Estate.Orders.Add(new OpenOrder { Id = Piece, OrderedDay = 1, DaysLeft = 3, Paid = 10000000, Credited = 4000000 });
            SaveCodec.WriteFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format41SmallTower.sav"), SaveCodec.Save(sim, "0.5.0", "Format 41 small tower", "2026-12-26T00:00:00Z"));
        }

        [Test]
        public void TheFormat41ReferenceSaveHoldsAnOrderAndOlderSavesHoldNone()
        {
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format41SmallTower.sav")), TestBlueprints.Build(), out sim, out header, out error), error);
            Assert.AreEqual(1, sim.State.Estate.Orders.Count);
            Assert.AreEqual(6000000, sim.CommissionsRefundable);
            Days(sim, 2);
            StressTests.AssertSane(sim);

            TowerSim old;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format40SmallTower.sav")), TestBlueprints.Build(), out old, out header, out error), error);
            Assert.AreEqual(0, old.State.Estate.Orders.Count);
        }
    }
}
