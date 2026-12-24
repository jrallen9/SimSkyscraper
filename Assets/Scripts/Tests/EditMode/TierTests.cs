using System.Collections.Generic;
using NUnit.Framework;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;

namespace Game.Tests
{
    /// <summary>Milestone 2, S2-04: tenant tiers (Formulas.md 7.5).</summary>
    public sealed class TierTests
    {
        /// <summary>The rich set with apartments whose desirability the test sets by hand (zero weights keep the value).</summary>
        private static TowerSim Stage(out RoomState home)
        {
            List<RoomDef> rooms = TestBlueprints.Rooms();
            foreach (RoomDef r in rooms)
                if (r.Id == TestBlueprints.Apartment) { r.HeightWeight = 0f; r.AccessWeight = 0f; r.QuietWeight = 0f; }
            BalanceDef balance = TestBlueprints.Balance();
            balance.StartingBalance = 100000000000L;
            var db = new BlueprintDatabase(rooms, TestBlueprints.Transports(), TestBlueprints.Cohorts(), balance);
            TowerSim sim = TestTower.NewSim(1, db);
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Apartment, 2, 0, 0));
            home = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, home);
            return sim;
        }

        private static void Days(TowerSim sim, int days) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        [Test]
        public void SustainedHighDesirabilityLiftsATenantOneTierAfterTheDwell()
        {
            RoomState home;
            TowerSim sim = Stage(out home);
            var changes = TestTower.Record<RoomTierChanged>(sim);
            BalanceDef balance = sim.Balance;
            home.Desirability = balance.TierUp_1 + 0.05f;
            Days(sim, balance.TierDwellDays - 2);
            Assert.AreEqual(1, home.Tier, "Not yet: the dwell is not over.");
            Days(sim, 4);
            Assert.AreEqual(2, home.Tier);
            Assert.AreEqual(1, changes.Count);
            Assert.AreEqual(1, changes[0].OldTier);
            Assert.AreEqual(2, changes[0].NewTier);
            Days(sim, 20);
            Assert.AreEqual(2, home.Tier, "Still under the threshold for tier 3.");
        }

        [Test]
        public void ADesirabilityBetweenTheThresholdsChangesNothingInEitherDirection()
        {
            RoomState home;
            TowerSim sim = Stage(out home);
            home.Desirability = (sim.Balance.TierUp_1 + sim.Balance.TierDown_2) * 0.5f;
            Assert.Greater(home.Desirability, sim.Balance.TierDown_2);
            Days(sim, 30);
            Assert.AreEqual(1, home.Tier, "Under the climb threshold.");
            home.TierIndex = 1;
            Days(sim, 30);
            Assert.AreEqual(2, home.Tier, "Over the tier 2 fall threshold and under the climb threshold.");
        }

        [Test]
        public void ALowDesirabilityDropsATierAfterTheDwellAndTheGapPreventsFlipping()
        {
            RoomState home;
            TowerSim sim = Stage(out home);
            home.TierIndex = 1;
            home.Desirability = sim.Balance.TierDown_2 - 0.1f;
            Days(sim, sim.Balance.TierDwellDays - 2);
            Assert.AreEqual(2, home.Tier);
            Days(sim, 4);
            Assert.AreEqual(1, home.Tier);
            // Just above the fall threshold it neither climbs back (that needs the higher climb threshold) nor falls further: no flipping.
            home.Desirability = sim.Balance.TierDown_2 + 0.05f;
            Assert.Less(home.Desirability, sim.Balance.TierUp_1);
            Days(sim, 30);
            Assert.AreEqual(1, home.Tier);
        }

        [Test]
        public void ABriefSpellDoesNotCountAndProgressDecaysBackToZero()
        {
            RoomState home;
            TowerSim sim = Stage(out home);
            home.Desirability = sim.Balance.TierUp_1 + 0.05f;
            Days(sim, 4);
            Assert.Greater(home.TierProgressDays, 0);
            home.Desirability = sim.Balance.TierUp_1 - 0.1f;
            Days(sim, 6);
            Assert.AreEqual(0, home.TierProgressDays);
            Assert.AreEqual(1, home.Tier);
        }

        [Test]
        public void ARoomWithoutTiersNeverChanges()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.FoodCounter, 8, 0, 0));
            RoomState shop = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, shop);
            shop.Desirability = 0.95f;
            Days(sim, 20);
            Assert.AreEqual(1, shop.Tier);
        }

        [Test]
        public void ATierPaysItsRentMultiplierAndAMoveInStartsAtTierOne()
        {
            RoomState home;
            TowerSim sim = Stage(out home);
            var settled = TestTower.Record<DaySettled>(sim);
            Days(sim, 2);
            long baseRent = settled[settled.Count - 1].Income;
            Assert.AreEqual(36000, baseRent, "One apartment at the shipped rent.");
            home.TierIndex = 1;
            Days(sim, 2);
            Assert.AreEqual(baseRent * (double)sim.Balance.TierRentMult_2, settled[settled.Count - 1].Income, 1.0);

            home.Occupancy = OccupancyState.Vacant;
            TestTower.Occupy(sim, home);
            Assert.AreEqual(1, home.Tier, "A new tenant starts at the bottom.");
            Assert.AreEqual(0, home.TierProgressDays);
        }

        [Test]
        public void TheTierSurvivesASaveAndAnOlderSaveReadsAsTierOne()
        {
            RoomState home;
            TowerSim sim = Stage(out home);
            home.TierIndex = 2;
            home.TierProgressDays = 3;
            string json = SaveCodec.Save(sim, "0.1.0", "t", "t");
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(json, sim.Blueprints, out loaded, out header, out error), error);
            RoomState back = loaded.State.Rooms[loaded.State.Rooms.Count - 1];
            Assert.AreEqual(3, back.Tier);
            Assert.AreEqual(3, back.TierProgressDays);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());

            string old = json.Replace("\"SaveFormatVersion\": " + SaveCodec.CurrentFormatVersion, "\"SaveFormatVersion\": 6")
                             .Replace("\"TierIndex\": 2", "\"Gone1\": 0").Replace("\"TierProgressDays\": 3", "\"Gone2\": 0");
            Assert.IsTrue(SaveCodec.TryLoad(old, sim.Blueprints, out loaded, out header, out error), error);
            Assert.AreEqual(1, loaded.State.Rooms[loaded.State.Rooms.Count - 1].Tier);
        }
    }
}
