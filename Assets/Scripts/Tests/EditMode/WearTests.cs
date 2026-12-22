using System.Collections.Generic;
using NUnit.Framework;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;

namespace Game.Tests
{
    /// <summary>Milestone 2, S2-08: wear (Formulas.md 10 and 24).</summary>
    public sealed class WearTests
    {
        private static TowerSim Ground()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            return sim;
        }

        private static RoomState Place(TowerSim sim, string id, int column)
        {
            TestTower.Do(sim, Command.PlaceRoom(id, column, 0, 0));
            return TestTower.LastRoom(sim);
        }

        private static void Days(TowerSim sim, int n) { TestTower.Run(sim, n * GameClock.TicksPerDay); }

        [Test]
        public void AnEmptyRoomWearsSlowlyAndAnOccupiedOneTwiceAsFast()
        {
            TowerSim sim = Ground();
            RoomState empty = Place(sim, TestBlueprints.Garden, 0); // never has a tenant
            RoomState lived = Place(sim, TestBlueprints.Apartment, 8);
            TestTower.Occupy(sim, lived);
            Days(sim, 10);
            float perDay = sim.Balance.WearPerDay;
            Assert.AreEqual(10 * perDay, empty.Wear, 2 * perDay);
            Assert.AreEqual(20 * perDay, lived.Wear, 2 * perDay);
        }

        [Test]
        public void WearRaisesUpkeepInProportion()
        {
            TowerSim sim = Ground();
            RoomState home = Place(sim, TestBlueprints.Office, 0);
            TestTower.Occupy(sim, home);
            var settled = TestTower.Record<DaySettled>(sim);
            Days(sim, 2);
            long fresh = settled[settled.Count - 1].Expense;
            home.Wear = 1f;
            Days(sim, 1);
            long worn = settled[settled.Count - 1].Expense;
            // Other costs are unchanged, so the difference is the room's own upkeep times the wear factor.
            double extra = home.Def.BaseUpkeep * (double)sim.Balance.WearUpkeepFactor;
            Assert.AreEqual(extra, worn - fresh, extra * 0.1);
        }

        [Test]
        public void MaintenanceCoverageRepairsWearAndAFarRoomKeepsWearing()
        {
            List<RoomDef> rooms = TestBlueprints.Rooms();
            foreach (RoomDef r in rooms) if (r.Id == TestBlueprints.MaintenanceBay) r.ReachTicks = 8f;
            BalanceDef balance = TestBlueprints.Balance();
            balance.StartingBalance = 100000000000L;
            TowerSim sim = TestTower.NewSim(1, new BlueprintDatabase(rooms, TestBlueprints.Transports(), TestBlueprints.Cohorts(), balance));
            TestTower.BuildGround(sim);
            RoomState near = Place(sim, TestBlueprints.Office, 4);
            RoomState far = Place(sim, TestBlueprints.Office, 16);
            Place(sim, TestBlueprints.MaintenanceBay, 0);
            near.Wear = 0.5f; far.Wear = 0.5f;
            Days(sim, 20);
            Assert.Less(near.Wear, 0.5f, "Beside a maintenance bay wear goes down.");
            Assert.Greater(far.Wear, 0.5f, "Out of its reach it keeps rising.");
            Assert.That(near.Wear, Is.InRange(0f, 1f));
        }

        [Test]
        public void HeavyWearLowersTheQuietScoreAndLightWearDoesNot()
        {
            TowerSim sim = Ground();
            RoomState home = Place(sim, TestBlueprints.Apartment, 2);
            home.Wear = 0.4f;
            TestTower.Run(sim, GameClock.TicksPerHour);
            Assert.AreEqual(1f, home.QuietScore, 1e-5f, "Under the threshold of 0.6.");
            home.Wear = 1f;
            TestTower.Run(sim, GameClock.TicksPerHour);
            Assert.AreEqual(1f - sim.Balance.WearQuietPenalty, home.QuietScore, 0.01f);
        }

        [Test]
        public void WearSurvivesASaveAndAnOlderSaveReadsAsUnworn()
        {
            TowerSim sim = Ground();
            RoomState home = Place(sim, TestBlueprints.Apartment, 2);
            home.Wear = 0.37f;
            string json = SaveCodec.Save(sim, "0.1.0", "t", "t");
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(json, sim.Blueprints, out loaded, out header, out error), error);
            Assert.AreEqual(0.37f, loaded.State.Rooms[loaded.State.Rooms.Count - 1].Wear, 1e-6f);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            string old = json.Replace("\"SaveFormatVersion\": " + SaveCodec.CurrentFormatVersion, "\"SaveFormatVersion\": 7").Replace("\"Wear\": 0.37", "\"Gone\": 0");
            Assert.IsTrue(SaveCodec.TryLoad(old, sim.Blueprints, out loaded, out header, out error), error);
            Assert.AreEqual(0f, loaded.State.Rooms[loaded.State.Rooms.Count - 1].Wear);
        }

        [Test]
        public void ALoadedTowerWearsExactlyAsOneThatNeverStopped()
        {
            TowerSim sim = Ground();
            TestTower.Occupy(sim, Place(sim, TestBlueprints.Apartment, 2));
            Place(sim, TestBlueprints.MaintenanceBay, 8);
            TestTower.Run(sim, 3 * GameClock.TicksPerDay + 17);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", "t"), sim.Blueprints, out loaded, out header, out error), error);
            Days(sim, 5);
            Days(loaded, 5);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
        }
    }
}
