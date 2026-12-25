using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Outside economy spec step 5, consumer side: shop kinds, leakage and variety (Formulas.md 32).</summary>
    public sealed class ShopKindTests
    {
        /// <summary>Five apartments on the ground floor, a food counter, and whichever other shops are asked for.</summary>
        private static TowerSim Tower(bool foodCounter, bool provisions, bool lounge)
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            for (int i = 0; i < 5; i++) Place(sim, TestBlueprints.Apartment, i * 3);
            if (foodCounter) Place(sim, TestBlueprints.FoodCounter, 15);
            if (provisions) Place(sim, TestBlueprints.Provisions, 18);
            if (lounge) Place(sim, TestBlueprints.Lounge, 18);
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

        private static RoomState Find(TowerSim sim, string id)
        {
            foreach (RoomState r in sim.State.Rooms) if (r.BlueprintId == id) return r;
            return null;
        }

        private static bool HasVariety(RoomState room, out float value)
        {
            value = 0f;
            foreach (FactorEntry e in room.LastBreakdown) if (e.Factor == FactorId.Variety) { value = e.Value; return true; }
            return false;
        }

        [Test]
        public void SpendingIsSplitAcrossKindsAndAKindWithNoShopLeaksAllOfIt()
        {
            TowerSim sim = Tower(true, false, false);
            Days(sim, 1);
            ShopKindDay meals = sim.State.Demand.Shops[(int)ShopKind.Meals];
            ShopKindDay goods = sim.State.Demand.Shops[(int)ShopKind.Provisions];
            ShopKindDay leisure = sim.State.Demand.Shops[(int)ShopKind.Leisure];
            Assert.Greater(meals.Wanted, 0f);
            Assert.AreEqual(meals.Wanted * 0.3f / 0.5f, goods.Wanted, 1f);
            Assert.AreEqual(meals.Wanted * 0.2f / 0.5f, leisure.Wanted, 1f);
            Assert.AreEqual(1, meals.Shops);
            Assert.AreEqual(0, goods.Shops);
            Assert.AreEqual(goods.Wanted, goods.Leakage, 1e-3f, "No provisions shop, so all of it is spent outside.");
            Assert.AreEqual(1f, goods.Balance, 1e-4f);
            Assert.AreEqual(40f * 1200f, meals.Capacity, 1e-3f);
        }

        [Test]
        public void BuildingTheMissingKindStopsItsLeakAndLowersThePullForMoreShops()
        {
            TowerSim without = Tower(true, false, false);
            TowerSim with = Tower(true, true, false);
            Days(without, 1);
            Days(with, 1);
            ShopKindDay goods = with.State.Demand.Shops[(int)ShopKind.Provisions];
            Assert.AreEqual(1, goods.Shops);
            Assert.Less(goods.Leakage, without.State.Demand.Shops[(int)ShopKind.Provisions].Leakage);
            Assert.Less(with.State.Demand.Terms[1].Balance, without.State.Demand.Terms[1].Balance);
        }

        [Test]
        public void ResidentsGoToTheProvisionsShopAndItsSalesAreLevied()
        {
            TowerSim sim = Tower(true, true, false);
            RoomState shop = Find(sim, TestBlueprints.Provisions);
            int visits = 0; long levy = 0;
            for (int day = 0; day < 7; day++)
            {
                Days(sim, 1);
                visits += shop.VisitsYesterday;
                levy += shop.Business.Levy;
            }
            Assert.Greater(visits, 0, "Residents shopped there during the week.");
            Assert.Greater(levy, 0);
        }

        [Test]
        public void ALoungeDrawsPeopleAtLeisure()
        {
            TowerSim sim = Tower(true, false, true);
            RoomState lounge = Find(sim, TestBlueprints.Lounge);
            Assert.IsNotNull(lounge);
            int visits = 0;
            for (int day = 0; day < 7; day++) { Days(sim, 1); visits += lounge.VisitsYesterday; }
            Assert.Greater(visits, 0);
        }

        [Test]
        public void VarietyCountsInAHomesSatisfactionOnceTheTowerHasAShop()
        {
            TowerSim none = Tower(false, false, false);
            TowerSim one = Tower(true, false, false);
            TowerSim two = Tower(true, true, false);
            Days(none, 1); Days(one, 1); Days(two, 1);
            float value;
            Assert.IsFalse(HasVariety(Find(none, TestBlueprints.Apartment), out value), "A tower with no shop is not marked down for variety.");
            Assert.IsTrue(HasVariety(Find(one, TestBlueprints.Apartment), out value));
            Assert.AreEqual(one.Balance.SpendShare_Meals, value, 1e-4f, "Meals are the largest part of everyday spending.");
            Assert.IsTrue(HasVariety(Find(two, TestBlueprints.Apartment), out value));
            Assert.AreEqual(two.Balance.SpendShare_Meals + two.Balance.SpendShare_Provisions, value, 1e-4f);
            Assert.IsFalse(HasVariety(Find(two, TestBlueprints.FoodCounter), out value), "Shops themselves are not scored on variety.");
        }
    }
}
