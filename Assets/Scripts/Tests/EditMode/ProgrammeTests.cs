using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Standing programmes (Formulas.md 68): research that can be bought again and again once the tree is done, each level
    /// dearer than the last, so research points always have a use.
    /// </summary>
    public sealed class ProgrammeTests
    {
        private static TowerSim Tower()
        {
            // Two laboratories, two construction offices and two plain offices on one floor over a lobby, every room let. No maintenance bay, so rooms wear.
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            sim.State.Economy.Balance = 500000000;
            TestTower.BuildGround(sim);
            TestTower.Do(sim, TestTower.UpperFloor(1));
            string[] kinds = { TestBlueprints.Laboratory, TestBlueprints.Laboratory, TestBlueprints.Construction, TestBlueprints.Construction, TestBlueprints.Office };
            for (int k = 0; k < kinds.Length; k++) TestTower.Do(sim, Command.PlaceRoom(kinds[k], k * 4, 0, 1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, 1, 2));
            TestTower.OccupyAll(sim);
            TestTower.Run(sim, GameClock.TicksPerDay + 1);
            return sim;
        }

        private static TechNodeDef Node(TowerSim sim, string id)
        {
            TechNodeDef node;
            Assert.IsTrue(sim.Blueprints.TryGetTech(id, out node), id);
            return node;
        }

        [Test]
        public void AProgrammeIsResearchedLevelByLevelEachDearerUntilItsLast()
        {
            TowerSim sim = Tower();
            TechNodeDef node = Node(sim, TestBlueprints.ProgrammeMaterials);
            Assert.AreEqual(0, sim.ProgrammeLevelOf(node));
            Assert.AreEqual(RejectReason.NotEnoughResearch, sim.Validate(Command.Research(node.Id)));
            int last = 0;
            for (int level = 0; level < node.MaxLevel; level++)
            {
                int cost = node.CostAt(level);
                Assert.Greater(cost, last, "Level " + (level + 1) + " costs more than the one before.");
                last = cost;
                sim.State.Research.Points = cost;
                TestTower.Do(sim, Command.Research(node.Id));
                Assert.AreEqual(level + 1, sim.ProgrammeLevelOf(node));
                Assert.AreEqual(0f, sim.State.Research.Points, 0.01f, "It took exactly its cost.");
                Assert.AreEqual((level + 1) * node.ProgrammeStep, sim.ProgrammeGain(ProgrammeKind.Materials), 1e-5f);
            }
            sim.State.Research.Points = 1000000;
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.Research(node.Id)), "Its last level is the end of it.");
            Assert.AreEqual(node.ResearchCost, node.CostAt(0));
            Assert.AreEqual(0f, sim.ProgrammeGain(ProgrammeKind.Markets));
        }

        [Test]
        public void AnOrdinaryNodeIsStillResearchedOnce()
        {
            var settings = SimSettings.Default(3);
            settings.ResearchStart = true;
            var sim = new TowerSim(TestBlueprints.Build(), settings);
            sim.State.Research.Points = 1000;
            TestTower.Do(sim, Command.Research("tech.leisure"));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.Research("tech.leisure")));
            Assert.AreEqual(RejectReason.Locked, sim.Validate(Command.Research(TestBlueprints.ProgrammeMethods)), "A programme waits for the node it follows.");
        }

        [Test]
        public void EachProgrammeChangesWhatItSaysAndNothingElse()
        {
            TowerSim plain = Tower(), materials = Tower(), methods = Tower(), markets = Tower();
            foreach (var pair in new[] { new { Sim = materials, Id = TestBlueprints.ProgrammeMaterials }, new { Sim = methods, Id = TestBlueprints.ProgrammeMethods }, new { Sim = markets, Id = TestBlueprints.ProgrammeMarkets } })
            {
                TechNodeDef node = Node(pair.Sim, pair.Id);
                for (int level = 0; level < 4; level++) { pair.Sim.State.Research.Points += node.CostAt(level); TestTower.Do(pair.Sim, Command.Research(node.Id)); }
            }
            foreach (TowerSim sim in new[] { plain, materials, methods, markets }) TestTower.Run(sim, 5 * GameClock.TicksPerDay);

            float wearPlain = 0f, wearSlow = 0f; long revenuePlain = 0, revenueMore = 0;
            for (int i = 0; i < plain.State.Rooms.Count; i++)
            {
                wearPlain += plain.State.Rooms[i].Wear; wearSlow += materials.State.Rooms[i].Wear;
                if (plain.State.Rooms[i].Business.Valid) { revenuePlain += plain.State.Rooms[i].Business.Revenue; revenueMore += markets.State.Rooms[i].Business.Revenue; }
            }
            Assert.Greater(wearPlain, 0f);
            Assert.Less(wearSlow, wearPlain, "Rooms wear more slowly under the materials programme.");
            Assert.AreEqual(plain.State.Research.Earned, materials.State.Research.Earned, 1e-3f);

            float step = Node(plain, TestBlueprints.ProgrammeMethods).ProgrammeStep;
            Assert.Greater(plain.State.Research.PerDay, 0f, "The tower has laboratories.");
            Assert.AreEqual(plain.State.Research.PerDay * (1f + 4 * step), methods.State.Research.PerDay, plain.State.Research.PerDay * 0.01f);

            Assert.Greater(revenuePlain, 0);
            float market = Node(plain, TestBlueprints.ProgrammeMarkets).ProgrammeStep;
            Assert.AreEqual(revenuePlain * (1.0 + 4 * market), revenueMore, revenuePlain * 0.005);
            StressTests.AssertSane(materials); StressTests.AssertSane(methods); StressTests.AssertSane(markets);
        }

        [Test]
        public void LevelsAreKeptThroughASaveAndAnOlderSaveHasNone()
        {
            TowerSim sim = Tower();
            TechNodeDef node = Node(sim, TestBlueprints.ProgrammeMarkets);
            for (int level = 0; level < 3; level++) { sim.State.Research.Points += node.CostAt(level); TestTower.Do(sim, Command.Research(node.Id)); }
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.4.0", "t", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            Assert.AreEqual(3, loaded.ProgrammeLevelOf(node));
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            TestTower.Run(sim, GameClock.TicksPerDay); TestTower.Run(loaded, GameClock.TicksPerDay);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());

            string path = System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format32SmallTower.sav");
            TowerSim older;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(path), TestBlueprints.Build(), out older, out header, out error), error);
            Assert.AreEqual(0, older.State.Research.Programmes.Count);
            Assert.AreEqual(0f, older.ProgrammeGain(ProgrammeKind.Materials));
        }
    }
}
