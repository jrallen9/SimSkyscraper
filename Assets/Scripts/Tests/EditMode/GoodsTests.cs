using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Milestone 3 step S3-06, first part: shop stock, reordering and freight carried through the tower (Formulas.md 34).</summary>
    public sealed class GoodsTests
    {
        private static RoomState Place(TowerSim sim, string id, int column, bool occupy = true)
        {
            TestTower.Do(sim, Command.PlaceRoom(id, column, 0, 0));
            RoomState room = TestTower.LastRoom(sim);
            if (occupy) TestTower.Occupy(sim, room);
            return room;
        }

        /// <summary>Five apartments and a food counter on the ground floor beside the lobby.</summary>
        private static TowerSim Tower(out RoomState shop)
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            for (int i = 0; i < 5; i++) Place(sim, TestBlueprints.Apartment, i * 3);
            shop = Place(sim, TestBlueprints.FoodCounter, 15);
            return sim;
        }

        private static void Hours(TowerSim sim, int hours) { TestTower.Run(sim, hours * GameClock.TicksPerHour); }

        private static int FreightBatches(TowerSim sim)
        {
            int n = 0;
            foreach (BatchState b in sim.State.Batches) if (b.CohortRoomId == VisitorState.FreightCohort) n += b.Count;
            return n;
        }

        [Test]
        public void ANewTenantStartsWithFullShelvesAndEachCustomerUsesGoods()
        {
            RoomState shop;
            TowerSim sim = Tower(out shop);
            Assert.AreEqual(120f, shop.Stock, 1e-3f);
            int visits = 0;
            float least = shop.Stock;
            for (int h = 0; h < 48; h++)
            {
                int before = shop.VisitsToday;
                Hours(sim, 1);
                if (shop.VisitsToday > before) visits += shop.VisitsToday - before;
                if (shop.Stock < least) least = shop.Stock;
            }
            Assert.Greater(visits, 0);
            Assert.Less(least, 120f, "Customers used goods.");
        }

        [Test]
        public void AShopThatRunsLowOrdersAndPortersCarryTheGoodsFromTheLobby()
        {
            RoomState shop;
            TowerSim sim = Tower(out shop);
            TestTower.SetStock(sim, shop, 30f); // below half of 120
            Hours(sim, 1);
            bool sawPorters = FreightBatches(sim) > 0 || shop.Stock > 30f;
            float seenOnOrder = shop.OnOrder;
            for (int i = 0; i < 3 && shop.Stock <= 31f; i++) { Hours(sim, 1); sawPorters |= FreightBatches(sim) > 0; }
            Assert.IsTrue(sawPorters || seenOnOrder > 0f, "An order went out.");
            Assert.Greater(shop.Stock, 60f, "The goods arrived.");
            Assert.LessOrEqual(shop.Stock, 120f);
            Hours(sim, 3);
            Assert.AreEqual(0, FreightBatches(sim), "The porters went back out.");
            Assert.AreEqual(0f, shop.OnOrder, 1e-3f);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void EmptyShelvesDrawNobodyAndThinShelvesDrawFewer()
        {
            RoomState shop;
            TowerSim sim = Tower(out shop);
            BalanceDef b = sim.Balance;
            TestTower.SetStock(sim, shop, 0f);
            Assert.AreEqual(0f, shop.StockFactor(b));
            shop.Stock = 120f * b.LowStockShare * 0.5f;
            Assert.That(shop.StockFactor(b), Is.InRange(0.3f, 0.7f));
            TestTower.SetStock(sim, shop, 120f);
            Assert.AreEqual(1f, shop.StockFactor(b));
        }

        [Test]
        public void AShopNoDockCanReachRunsDownAndRecoversWhenTheRouteIsBack()
        {
            // The shop is upstairs; the only way up is one flight of stairs.
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            for (int i = 0; i < 5; i++) Place(sim, TestBlueprints.Apartment, i * 3);
            TestTower.Do(sim, TestTower.UpperFloor(1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, TestTower.StairsColumn, 0, 0, 1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.FoodCounter, 2, 0, 1));
            RoomState shop = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, shop);
            TestTower.SetStock(sim, shop, 5f);

            // Cut the route: the last goods sell or sit, and nothing comes.
            TestTower.Do(sim, Command.Demolish(TestTower.StairsColumn, 0, 0));
            Hours(sim, 30);
            Assert.LessOrEqual(shop.Stock, 5f, "No delivery reached it.");
            Assert.AreEqual(0f, shop.OnOrder, 1e-3f, "Nothing is on its way either.");
            Assert.AreEqual(OccupancyState.Occupied, shop.Occupancy, "It has not moved out in a day: a grace period, not a cliff.");

            // Put the stairs back: the next hourly order gets through and the shelves fill.
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, TestTower.StairsColumn, 0, 0, 1));
            Hours(sim, 4);
            Assert.Greater(shop.Stock, 60f);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void ALoadingDockSendsMoreCartsAnHourThanTheLobby()
        {
            int Delivered(bool dock)
            {
                TowerSim sim = TestTower.NewSim();
                TestTower.BuildGround(sim);
                if (dock) Place(sim, TestBlueprints.LoadingDock, 0, false);
                var shops = new RoomState[4];
                for (int i = 0; i < 4; i++) { shops[i] = Place(sim, TestBlueprints.FoodCounter, 6 + i * 3); shops[i].Stock = 0f; }
                Hours(sim, 2);
                float total = 0f;
                foreach (RoomState s in shops) total += s.Stock + s.OnOrder;
                return (int)total;
            }
            int lobbyOnly = Delivered(false), withDock = Delivered(true);
            Assert.Greater(lobbyOnly, 0, "The lobby works as a poor dock.");
            Assert.Greater(withDock, lobbyOnly * 2);
        }

        [Test]
        public void GoodsInTransitSurviveASaveAndTheRunContinuesExactly()
        {
            RoomState shop;
            TowerSim a = Tower(out shop);
            TestTower.SetStock(a, shop, 10f);
            RoomState shopB;
            TowerSim b = Tower(out shopB);
            TestTower.SetStock(b, shopB, 10f);
            TestTower.Run(a, GameClock.TicksPerHour + 5);
            TestTower.Run(b, GameClock.TicksPerHour + 5);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(a, "0.1.0", "goods", "t"), a.Blueprints, out loaded, out header, out error), error);
            TestTower.Run(b, GameClock.TicksPerDay);
            TestTower.Run(loaded, GameClock.TicksPerDay);
            Assert.AreEqual(b.ComputeStateHash(), loaded.ComputeStateHash());
        }
    }
}
