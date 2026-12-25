using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using Game.Simulation.Tower;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// The city behind the tower moves into the future with research (the owner's request of 25 December 2026). Its era is
    /// read from the research the tower holds, so a save needs nothing new.
    /// </summary>
    public sealed class SkylineTests
    {
        private static TowerSim ResearchGame()
        {
            SimSettings settings = SimSettings.Default(1);
            settings.ResearchStart = true;
            return new TowerSim(TestBlueprints.Build(), settings);
        }

        [Test]
        public void ANewTowerSeesThePresentDayCity()
        {
            TowerSim sim = ResearchGame();
            SkylineLevel level = SkylineProgress.Of(sim.Blueprints, sim.State.Unlocked);
            Assert.AreEqual(0, level.Era);
            Assert.IsFalse(level.Maglev);
            Assert.IsFalse(level.Shuttles);
        }

        [Test]
        public void TheEraOnlyRisesAsNodesAreResearchedAndTheWholeTreeReachesTheLast()
        {
            TowerSim sim = ResearchGame();
            var held = new List<string>(sim.State.Unlocked);
            int era = 0;
            var seen = new HashSet<int> { 0 };
            foreach (TechNodeDef node in sim.Blueprints.Tech)
            {
                held.Add(node.Id);
                int now = SkylineProgress.Of(sim.Blueprints, held).Era;
                Assert.GreaterOrEqual(now, era, "Researching " + node.Id + " must not move the city back.");
                era = now;
                seen.Add(now);
            }
            Assert.AreEqual(SkylineProgress.MaxEra, era);
            Assert.AreEqual(SkylineProgress.MaxEra + 1, seen.Count, "Every era is passed through on the way.");
        }

        [Test]
        public void TheShippedTreeHasTheNodesTheFeaturesAreNamedFor()
        {
            BlueprintDatabase db = TestBlueprints.Build();
            TechNodeDef node;
            Assert.IsTrue(db.TryGetTech(SkylineProgress.MaglevNode, out node));
            Assert.IsTrue(db.TryGetTech(SkylineProgress.ShuttleNode, out node));
            var held = new List<string> { SkylineProgress.MaglevNode };
            Assert.IsTrue(SkylineProgress.Of(db, held).Maglev);
            Assert.IsFalse(SkylineProgress.Of(db, held).Shuttles);
            held.Add(SkylineProgress.ShuttleNode);
            Assert.IsTrue(SkylineProgress.Of(db, held).Shuttles);
        }

        [Test]
        public void EraSharesAreInOrder()
        {
            Assert.AreEqual(0, SkylineProgress.EraOf(0f));
            int last = 0;
            for (int i = 0; i <= 100; i++)
            {
                int era = SkylineProgress.EraOf(i / 100f);
                Assert.GreaterOrEqual(era, last);
                last = era;
            }
            Assert.AreEqual(SkylineProgress.MaxEra, SkylineProgress.EraOf(1f));
        }

        [Test]
        public void ASaveKeepsTheSkylineWithNothingNewWritten()
        {
            TowerSim sim = ResearchGame();
            sim.State.Unlocked.Add(SkylineProgress.MaglevNode);
            foreach (TechNodeDef node in sim.Blueprints.Tech)
                if (!sim.State.Unlocked.Contains(node.Id)) sim.State.Unlocked.Add(node.Id);
            SkylineLevel before = SkylineProgress.Of(sim.Blueprints, sim.State.Unlocked);
            string json = SaveCodec.Save(sim, "0.0.0", "Tower", "now");
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(json, sim.Blueprints, out loaded, out header, out error), error);
            SkylineLevel after = SkylineProgress.Of(loaded.Blueprints, loaded.State.Unlocked);
            Assert.AreEqual(before.Era, after.Era);
            Assert.AreEqual(before.Maglev, after.Maglev);
            Assert.AreEqual(before.Shuttles, after.Shuttles);
        }

        [Test]
        public void ASampleTowerHoldsItsRoomsSoItsCityIsWellOn()
        {
            TowerSim sim = SampleTowers.Build(SampleTower.Small, TestBlueprints.Build(), 1);
            SkylineLevel level = SkylineProgress.Of(sim.Blueprints, sim.State.Unlocked);
            Assert.GreaterOrEqual(level.Era, 3);
            Assert.IsTrue(level.Maglev);
        }
    }
}
