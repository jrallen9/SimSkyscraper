using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Milestone 3 step S3-06, third part: storage rooms (Formulas.md 36).</summary>
    public sealed class StorageTests
    {
        private const int Top = 8;

        private sealed class Stage
        {
            public TowerSim Sim;
            public RoomState Shop, Store;
        }

        /// <summary>A food counter on the eighth floor, reached by one elevator car, with or without a storage room beside it.</summary>
        private static Stage Build(bool storage)
        {
            var s = new Stage { Sim = TestTower.NewSim() };
            TowerSim sim = s.Sim;
            TestTower.BuildGround(sim);
            for (int f = 1; f <= Top; f++) TestTower.Do(sim, TestTower.UpperFloor(f));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, Top, 1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.FoodCounter, 2, 0, Top));
            s.Shop = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, s.Shop);
            if (storage)
            {
                TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Storage, 6, 0, Top));
                s.Store = TestTower.LastRoom(sim);
            }
            return s;
        }

        private static float Total(Stage s, bool withPorters)
        {
            float t = s.Shop.Stock + (s.Store != null ? s.Store.Stock : 0f);
            if (withPorters)
                foreach (BatchState b in s.Sim.State.Batches)
                    if (b.CohortRoomId == VisitorState.FreightCohort && !b.Returning) t += b.Count * s.Sim.Balance.CartLoad;
            return t;
        }

        [Test]
        public void AStorageRoomStartsEmptyAndFillsFromTheLobby()
        {
            Stage s = Build(true);
            Assert.AreEqual(0f, s.Store.Stock, 1e-3f);
            TestTower.Run(s.Sim, 2 * GameClock.TicksPerDay);
            Assert.Greater(s.Store.Stock, 100f);
            Assert.LessOrEqual(s.Store.Stock, s.Store.Def.StockCapacity);
            StressTests.AssertSane(s.Sim);
        }

        [Test]
        public void AShopOrdersFromTheStorageRoomBesideItAndTheGoodsLeaveItsShelves()
        {
            Stage s = Build(true);
            s.Store.Stock = 400f;
            s.Shop.Stock = 20f;
            TestTower.Run(s.Sim, GameClock.TicksPerHour);
            bool fromStore = false;
            foreach (BatchState b in s.Sim.State.Batches)
                if (b.CohortRoomId == VisitorState.FreightCohort && b.DestinationRoomId == s.Shop.Id) fromStore |= b.OriginRoomId == s.Store.Id;
            Assert.IsTrue(fromStore || s.Shop.Stock > 20f, "The order went to the storage room.");
            Assert.AreEqual(300f, s.Store.Stock, 1e-3f, "Five carts of 20 left the storage room.");
            TestTower.Run(s.Sim, 30);
            Assert.Greater(s.Shop.Stock, 100f, "They arrived within half an hour, with no elevator ride.");
        }

        [Test]
        public void AnEmptyStorageRoomSendsNothingAndTheShopStillGetsGoodsFromTheLobby()
        {
            Stage s = Build(true);
            s.Shop.Stock = 20f;
            TestTower.Run(s.Sim, GameClock.TicksPerHour);
            foreach (BatchState b in s.Sim.State.Batches)
                if (b.CohortRoomId == VisitorState.FreightCohort && b.DestinationRoomId == s.Shop.Id) Assert.AreNotEqual(s.Store.Id, b.OriginRoomId);
            TestTower.Run(s.Sim, 3 * GameClock.TicksPerHour);
            Assert.Greater(s.Shop.Stock, 20f);
        }

        [Test]
        public void NoGoodsAppearOrVanishBetweenAStorageRoomAndAShop()
        {
            Stage s = Build(true);
            // The storage room stays at or above its reorder share, so nothing comes in from outside; only customers take goods out.
            s.Store.Stock = 400f;
            s.Shop.Stock = 20f;
            float before = Total(s, true);
            int visits = s.Shop.VisitsToday;
            TestTower.Run(s.Sim, GameClock.TicksPerHour + 20);
            float used = (s.Shop.VisitsToday - visits) * s.Shop.Def.GoodsPerVisit;
            Assert.AreEqual(before - used, Total(s, true), 1e-2f);
        }

        [Test]
        public void StorageSurvivesASaveAndContinuesExactly()
        {
            Stage a = Build(true), b = Build(true);
            a.Store.Stock = 400f; b.Store.Stock = 400f;
            a.Shop.Stock = 20f; b.Shop.Stock = 20f;
            TestTower.Run(a.Sim, GameClock.TicksPerHour + 5);
            TestTower.Run(b.Sim, GameClock.TicksPerHour + 5);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(a.Sim, "0.1.0", "storage", "t"), a.Sim.Blueprints, out loaded, out header, out error), error);
            TestTower.Run(b.Sim, GameClock.TicksPerDay);
            TestTower.Run(loaded, GameClock.TicksPerDay);
            Assert.AreEqual(b.Sim.ComputeStateHash(), loaded.ComputeStateHash());
        }
    }
}
