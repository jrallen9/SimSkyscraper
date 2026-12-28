using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Milestone 5 step S5-04, second group: the market hall, the outfitter and the bookshop (Formulas.md 88).</summary>
    public sealed class MoreShopsTests
    {
        private static readonly string[] Shops = { TestBlueprints.MarketHall, TestBlueprints.Outfitter, TestBlueprints.Bookshop };

        /// <summary>Homes on the ground floor left of the stairs, and one shop at the far end of them.</summary>
        private static TowerSim Tower(string shop, out RoomState room)
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            for (int i = 0; i < 4; i++) Place(sim, TestBlueprints.Apartment, i * 3);
            room = Place(sim, shop, 12);
            return sim;
        }

        private static RoomState Place(TowerSim sim, string id, int column)
        {
            TestTower.Do(sim, Command.PlaceRoom(id, column, 0, 0));
            RoomState room = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, room);
            return room;
        }

        private static void Days(TowerSim sim, int days) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        /// <summary>Runs to half past the given hour, so a tenant's own clock (an hour either way) cannot change the answer.</summary>
        private static void UntilHour(TowerSim sim, int hour)
        {
            while (GameClock.Hour(sim.State.Clock.Tick) != hour || GameClock.Minute(sim.State.Clock.Tick) != 30) sim.Tick();
        }

        private static RoomDef Def(string id)
        {
            foreach (RoomDef def in TestBlueprints.Rooms()) if (def.Id == id) return def;
            return null;
        }

        [Test]
        public void EachShopDrawsPeopleAndItsSalesAreLevied([ValueSource(nameof(Shops))] string shop)
        {
            RoomState room;
            TowerSim sim = Tower(shop, out room);
            int visits = 0; long levy = 0;
            for (int day = 0; day < 7; day++) { Days(sim, 1); visits += room.VisitsYesterday; levy += room.Business.Levy; }
            Assert.Greater(visits, 0, "People shopped there during the week.");
            Assert.Greater(levy, 0);
        }

        [Test]
        public void TheMarketHallAndTheOutfitterTakeEverydaySpendingAndTheBookshopLeisureSpending()
        {
            RoomState room;
            TowerSim sim = Tower(TestBlueprints.MarketHall, out room);
            Place(sim, TestBlueprints.Outfitter, 36);
            Place(sim, TestBlueprints.Bookshop, 40);
            Days(sim, 1);
            ShopKindDay goods = sim.State.Demand.Shops[(int)ShopKind.Provisions], leisure = sim.State.Demand.Shops[(int)ShopKind.Leisure];
            Assert.AreEqual(2, goods.Shops);
            Assert.AreEqual(110f * 1000f + 22f * 2400f, goods.Capacity, 1e-2f);
            Assert.AreEqual(1, leisure.Shops);
            Assert.AreEqual(30f * 1300f, leisure.Capacity, 1e-2f);
        }

        [Test]
        public void OnlyTheMarketHallSellsFoodSoTheOthersTakeNothingFromAGrowingBay()
        {
            Assert.AreEqual(GoodsKind.Food, Def(TestBlueprints.MarketHall).StockKind);
            Assert.Greater(Def(TestBlueprints.MarketHall).SpoilPerDay, 0f);
            foreach (string id in new[] { TestBlueprints.Outfitter, TestBlueprints.Bookshop })
            {
                Assert.AreEqual(GoodsKind.General, Def(id).StockKind, id);
                Assert.AreEqual(0f, Def(id).SpoilPerDay, id + ": its goods keep.");
            }
        }

        [Test]
        public void OutsideVisitorsComeToABookshopAndNotToALounge()
        {
            RoomState shop;
            TowerSim books = Tower(TestBlueprints.Bookshop, out shop);
            TowerSim bar = Tower(TestBlueprints.Lounge, out shop);
            UntilHour(books, 14); UntilHour(bar, 14);
            Game.Simulation.Transport.RouteEntry route; float pull;
            RoomState lobby = null;
            foreach (RoomState r in books.State.Rooms) if (r.BlueprintId == TestBlueprints.Lobby) lobby = r;
            Assert.IsNotNull(Game.Simulation.Population.TripGenerationSystem.ChooseVisitRoom(books, lobby, TripPurpose.ToFood, true, out route, out pull));
            foreach (RoomState r in bar.State.Rooms) if (r.BlueprintId == TestBlueprints.Lobby) lobby = r;
            Assert.IsNull(Game.Simulation.Population.TripGenerationSystem.ChooseVisitRoom(bar, lobby, TripPurpose.ToFood, true, out route, out pull));
        }

        [Test]
        public void AllThreeWaitForTheSameResearchAndSitUnderShops()
        {
            TechNodeDef node = null;
            foreach (TechNodeDef n in TestBlueprints.Tech()) if (n.Unlocks.Contains(TestBlueprints.UnlockRetail)) node = n;
            Assert.IsNotNull(node);
            foreach (string shop in Shops)
            {
                Assert.AreEqual(TestBlueprints.UnlockRetail, Def(shop).UnlockId, shop);
                Assert.AreEqual(BuildGroup.Shops, BuildMenu.GroupOf(Def(shop)), shop);
            }
        }

        [Test]
        public void ABookshopIsAQuietNeighbourAndAMarketHallIsNot()
        {
            Assert.AreEqual(0f, LoadBeside(TestBlueprints.Bookshop), 1e-4f);
            Assert.AreEqual(0f, LoadBeside(TestBlueprints.Outfitter), 1e-4f);
            Assert.Greater(LoadBeside(TestBlueprints.MarketHall), 0.05f);
        }

        private static float LoadBeside(string shop)
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            RoomState home = Place(sim, TestBlueprints.Apartment, 9);
            Place(sim, shop, 12);
            Days(sim, 2);
            return home.NuisanceLoad;
        }

        [Test]
        public void ATowerWithEveryNewShopKeepsItsBooksAndLoadsAgain()
        {
            RoomState room;
            TowerSim sim = Tower(TestBlueprints.MarketHall, out room);
            Place(sim, TestBlueprints.Outfitter, 36);
            Place(sim, TestBlueprints.Bookshop, 40);
            Days(sim, 10);
            Assert.IsFalse(float.IsNaN(sim.State.Demand.Terms[1].Balance));
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", "t"), sim.Blueprints, out loaded, out header, out error), error);
            Days(sim, 2); Days(loaded, 2);
            Assert.AreEqual(sim.State.Economy.Balance, loaded.State.Economy.Balance, "The loaded tower runs the same two days.");
        }
    }
}
