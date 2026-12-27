using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Milestone 5 step S5-04, first group: the restaurant, the club, the gym and the theatre (Formulas.md 87).</summary>
    public sealed class VenueTests
    {
        private static readonly string[] Venues = { TestBlueprints.Restaurant, TestBlueprints.Club, TestBlueprints.Gym, TestBlueprints.Theatre };

        /// <summary>Homes on the ground floor left of the stairs, and one venue at the far end of them.</summary>
        private static TowerSim Tower(string venue, out RoomState room)
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            for (int i = 0; i < 4; i++) Place(sim, TestBlueprints.Apartment, i * 3);
            room = Place(sim, venue, 12);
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

        /// <summary>Runs to half past the given hour, so a tenant's own clock (an hour either way) cannot change the answer by much.</summary>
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
        public void EachVenueDrawsPeopleAndItsSalesAreLevied([ValueSource(nameof(Venues))] string venue)
        {
            RoomState room;
            TowerSim sim = Tower(venue, out room);
            int visits = 0; long levy = 0;
            for (int day = 0; day < 7; day++) { Days(sim, 1); visits += room.VisitsYesterday; levy += room.Business.Levy; }
            Assert.Greater(visits, 0, "People went there during the week.");
            Assert.Greater(levy, 0);
        }

        [Test]
        public void AVenueCountsAsAShopOfItsKindAndStopsThatKindsLeak()
        {
            RoomState room;
            TowerSim sim = Tower(TestBlueprints.Theatre, out room);
            Days(sim, 1);
            ShopKindDay leisure = sim.State.Demand.Shops[(int)ShopKind.Leisure];
            Assert.AreEqual(1, leisure.Shops);
            Assert.AreEqual(75f * 2200f, leisure.Capacity, 1e-3f);
            Assert.AreEqual(0f, leisure.Leakage, 1e-3f, "Four homes spend far less at leisure than a theatre can take.");
            Assert.AreEqual(1f, sim.State.Demand.Shops[(int)ShopKind.Meals].Balance, 1e-4f, "It serves no meals.");
        }

        [Test]
        public void AllFourWaitForTheSameResearch()
        {
            foreach (string venue in Venues) Assert.AreEqual(TestBlueprints.UnlockVenues, Def(venue).UnlockId, venue);
            TechNodeDef node = null;
            foreach (TechNodeDef n in TestBlueprints.Tech()) if (n.Unlocks.Contains(TestBlueprints.UnlockVenues)) node = n;
            Assert.IsNotNull(node);
            CollectionAssert.Contains(node.Prerequisites, "tech.leisure");
            foreach (string venue in Venues) Assert.AreEqual(BuildGroup.Shops, BuildMenu.GroupOf(Def(venue)), venue);
        }

        [Test]
        public void TheClubIsOpenPastMidnightAndClosedInTheMorning()
        {
            RoomState room;
            TowerSim sim = Tower(TestBlueprints.Club, out room);
            RoomDef def = room.Def;
            Assert.Greater(def.OpenHour, def.CloseHour, "Its hours run through midnight.");
            var lit = new List<int>();
            for (int tick = 0; tick < GameClock.TicksPerDay; tick++)
            {
                sim.Tick();
                int hour = GameClock.Hour(sim.State.Clock.Tick);
                if (sim.IsLit(room) && !lit.Contains(hour)) lit.Add(hour);
            }
            CollectionAssert.Contains(lit, 1);
            CollectionAssert.Contains(lit, 23);
            CollectionAssert.DoesNotContain(lit, 9);
        }

        [Test]
        public void NobodySetsOutForAVenueThatIsClosedAndAGardenNeverCloses()
        {
            RoomState club;
            TowerSim sim = Tower(TestBlueprints.Club, out club);
            RoomState home = sim.State.Rooms[1];
            Game.Simulation.Transport.RouteEntry route;
            UntilHour(sim, 10);
            Assert.IsFalse(sim.IsOpen(club));
            Assert.IsNull(Game.Simulation.Population.TripGenerationSystem.ChooseVisitRoom(sim, home, TripPurpose.ToLeisure, out route), "Ten in the morning: the club is shut.");
            UntilHour(sim, 21);
            Assert.IsTrue(sim.IsOpen(club));
            Assert.AreSame(club, Game.Simulation.Population.TripGenerationSystem.ChooseVisitRoom(sim, home, TripPurpose.ToLeisure, out route), "Nine in the evening: it is open.");

            TowerSim park = TestTower.NewSim();
            TestTower.BuildGround(park);
            RoomState flat = Place(park, TestBlueprints.Apartment, 0);
            TestTower.Do(park, Command.PlaceRoom(TestBlueprints.Garden, 12, 0, 0));
            RoomState garden = TestTower.LastRoom(park);
            for (int hour = 0; hour < 24; hour++)
            {
                Assert.AreSame(garden, Game.Simulation.Population.TripGenerationSystem.ChooseVisitRoom(park, flat, TripPurpose.ToLeisure, out route), "hour " + hour);
                TestTower.Run(park, GameClock.TicksPerHour);
            }
        }

        [Test]
        public void AHomeBesideAClubMindsItMoreThanAHomeBesideALoungeAndAGymHardlyAtAll()
        {
            Assert.Greater(LoadBeside(TestBlueprints.Club), LoadBeside(TestBlueprints.Lounge));
            Assert.Less(LoadBeside(TestBlueprints.Gym), 0.5f * LoadBeside(TestBlueprints.Lounge));
        }

        private static float LoadBeside(string venue)
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            RoomState home = Place(sim, TestBlueprints.Apartment, 9);
            Place(sim, venue, 12);
            Days(sim, 2);
            return home.NuisanceLoad;
        }

        [Test]
        public void ATowerWithEveryVenueKeepsItsBooksAndLoadsAgain()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            for (int i = 0; i < 4; i++) Place(sim, TestBlueprints.Apartment, i * 3);
            Place(sim, TestBlueprints.Gym, 12);
            Place(sim, TestBlueprints.Restaurant, 36);
            Place(sim, TestBlueprints.Club, 44);
            Place(sim, TestBlueprints.Theatre, 54);
            Days(sim, 10);
            Assert.IsFalse(float.IsNaN(sim.State.Demand.Terms[1].Balance));
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", "t"), sim.Blueprints, out loaded, out header, out error), error);
            Days(sim, 2); Days(loaded, 2);
            Assert.AreEqual(sim.State.Economy.Balance, loaded.State.Economy.Balance, "The loaded tower runs the same two days.");
        }
    }
}
