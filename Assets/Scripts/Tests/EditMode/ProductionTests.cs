using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Milestone 3 step S3-07: goods made in the tower, what shops pay, spoilage, waste and the goods ledger (Formulas.md 37).</summary>
    public sealed class ProductionTests
    {
        private static RoomState Place(TowerSim sim, string id, int column, bool occupy = true)
        {
            TestTower.Do(sim, Command.PlaceRoom(id, column, 0, 0));
            RoomState room = TestTower.LastRoom(sim);
            if (occupy) TestTower.Occupy(sim, room);
            return room;
        }

        /// <summary>Three apartments and a food counter on the ground floor beside the lobby, and a hydroponics bay if asked.</summary>
        private static TowerSim Tower(bool farm, out RoomState shop, out RoomState bay)
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            for (int i = 0; i < 3; i++) Place(sim, TestBlueprints.Apartment, i * 3);
            shop = Place(sim, TestBlueprints.FoodCounter, 9);
            bay = farm ? Place(sim, TestBlueprints.Hydroponics, 13, false) : null;
            return sim;
        }

        private static long Ledger(TowerSim sim, LedgerCategory category)
        {
            long sum = 0;
            foreach (LedgerDay d in sim.State.Economy.LedgerDays) sum += d.Amounts[(int)category];
            return sum;
        }

        [Test]
        public void AHydroponicsBayMakesGoodsEachHourUpToItsCapacity()
        {
            RoomState shop, bay;
            TowerSim sim = Tower(true, out shop, out bay);
            Assert.AreEqual(0f, bay.Stock, 1e-3f);
            TestTower.Run(sim, 2 * GameClock.TicksPerHour);
            Assert.Greater(bay.Stock, 20f);
            Assert.AreEqual(bay.Stock, bay.StockInside, 1e-2f, "All of it was made here.");
            TestTower.Run(sim, 3 * GameClock.TicksPerDay);
            Assert.LessOrEqual(bay.Stock, bay.Def.StockCapacity + 1e-3f);
            Assert.Greater(sim.State.Economy.Goods.Made, 100.0);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void AShopThatBuysTowerMadeGoodsPaysTheTowerAndOneThatBuysOutsideDoesNot()
        {
            RoomState shop, bay;
            TowerSim with = Tower(true, out shop, out bay);
            TestTower.SetStock(with, bay, 200f);
            bay.StockInside = 200f;
            TestTower.SetStock(with, shop, 20f);
            TestTower.Run(with, 3 * GameClock.TicksPerHour);
            Assert.Greater(shop.Stock, 60f);
            Assert.Greater(shop.StockInside, 40f, "The shelves hold goods made in the tower.");
            Assert.Greater(Ledger(with, LedgerCategory.GoodsSales), 0, "The tower was paid.");
            Assert.AreEqual(Ledger(with, LedgerCategory.GoodsSales), shop.GoodsCostToday + shop.GoodsCostYesterday, "Everything the shop paid went to the tower.");

            RoomState shop2, none;
            TowerSim without = Tower(false, out shop2, out none);
            TestTower.SetStock(without, shop2, 20f);
            TestTower.Run(without, 3 * GameClock.TicksPerHour);
            Assert.Greater(shop2.Stock, 60f);
            Assert.AreEqual(0, Ledger(without, LedgerCategory.GoodsSales));
            Assert.Greater(shop2.GoodsCostToday + shop2.GoodsCostYesterday, 0, "The shop still paid, to the outside.");
            Assert.AreEqual(0f, shop2.StockInside, 1e-3f);
        }

        [Test]
        public void GoodsSpoilALittleEveryHourAndTheSpoiledGoodsBecomeWaste()
        {
            RoomState shop, bay;
            TowerSim sim = Tower(false, out shop, out bay);
            float before = shop.Stock;
            double spoiled = sim.State.Economy.Goods.Spoiled;
            TestTower.Run(sim, GameClock.TicksPerHour);
            Assert.Greater(sim.State.Economy.Goods.Spoiled, spoiled);
            Assert.Less(sim.State.Economy.Goods.Spoiled - spoiled, 0.02 * before, "A tenth a day is well under a fiftieth in an hour.");
            Assert.Greater(shop.Waste, 0f);
        }

        [Test]
        public void ReturningPortersCartTheWasteOutThroughTheLobby()
        {
            RoomState shop, bay;
            TowerSim sim = Tower(false, out shop, out bay);
            shop.Waste = 50f;
            sim.State.Economy.Goods.WasteMade += 50.0;
            TestTower.SetStock(sim, shop, 20f);
            TestTower.Run(sim, 4 * GameClock.TicksPerHour);
            Assert.Less(shop.Waste, 20f, "The carts that brought goods took waste away.");
            Assert.Greater(sim.State.Economy.Goods.WasteHauled, 30.0);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void WastePilingUpPutsCustomersOffProgressively()
        {
            RoomState shop, bay;
            TowerSim sim = Tower(false, out shop, out bay);
            BalanceDef b = sim.Balance;
            float cap = shop.Def.WasteCapacity;
            shop.Waste = 0.4f * cap;
            Assert.AreEqual(1f, shop.CleanFactor(b), 1e-4f, "Below the start share nothing happens.");
            shop.Waste = 1.0f * cap;
            float mid = shop.CleanFactor(b);
            Assert.Less(mid, 1f);
            Assert.Greater(mid, 1f - b.DirtyMaxPenalty);
            shop.Waste = 5f * cap;
            Assert.AreEqual(1f - b.DirtyMaxPenalty, shop.CleanFactor(b), 1e-4f, "It never drives everyone away.");
            shop.Waste = 0f;
        }

        [Test]
        public void TheGoodsBooksAddUpOverThirtyDaysInTheStressTower()
        {
            TowerSim sim = StressTests.BuildStressTower(7);
            for (int i = 0; i < 30 * GameClock.TicksPerDay; i++)
            {
                sim.Tick();
                if (i % 240 == 0) StressTests.AssertSane(sim);
            }
            GoodsLedger g = sim.State.Economy.Goods;
            Assert.Greater(g.Used, 0.0);
            Assert.Greater(g.Spoiled, 0.0);
            Assert.Greater(g.WasteHauled, 0.0);
            float worst = 0f;
            foreach (RoomState r in sim.State.Rooms)
                if (r.Def.WasteCapacity > 0f && r.Waste / r.Def.WasteCapacity > worst) worst = r.Waste / r.Def.WasteCapacity;
            Assert.Less(worst, 1.5f, "Waste does not run away in an ordinary tower.");
        }

        [Test]
        public void RemovingARoomWritesItsGoodsOffAndTheBooksStillAddUp()
        {
            RoomState shop, bay;
            TowerSim sim = Tower(true, out shop, out bay);
            TestTower.Run(sim, 5 * GameClock.TicksPerHour);
            TestTower.Do(sim, Command.Demolish(bay.Column, bay.Row, bay.Floor, bay.Width, 1));
            StressTests.AssertSane(sim);
            TestTower.Run(sim, 5 * GameClock.TicksPerHour);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void ProductionSurvivesASaveAndContinuesExactly()
        {
            RoomState sa, ba, sb, bb;
            TowerSim a = Tower(true, out sa, out ba), b = Tower(true, out sb, out bb);
            TestTower.SetStock(a, sa, 20f); TestTower.SetStock(b, sb, 20f);
            TestTower.Run(a, 3 * GameClock.TicksPerHour + 7);
            TestTower.Run(b, 3 * GameClock.TicksPerHour + 7);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(a, "0.1.0", "production", "t"), a.Blueprints, out loaded, out header, out error), error);
            TestTower.Run(b, GameClock.TicksPerDay);
            TestTower.Run(loaded, GameClock.TicksPerDay);
            Assert.AreEqual(b.ComputeStateHash(), loaded.ComputeStateHash());
        }
    }
}
