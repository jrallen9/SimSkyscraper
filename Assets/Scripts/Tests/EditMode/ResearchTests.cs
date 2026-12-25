using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Research points and the tech tree (Formulas.md 53). By the owner's rulings of 25 December 2026 research comes from the
    /// laboratories and unlocks only add to a new tower: nothing a new tower could build before is held back.
    /// </summary>
    public sealed class ResearchTests
    {
        /// <summary>Rooms of one kind four to a floor, an elevator, all let, run for a day.</summary>
        private static TowerSim Tower(string blueprint, int rooms)
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            sim.State.Economy.Balance = 500000000;
            TestTower.BuildGround(sim);
            int floors = (rooms + 3) / 4;
            for (int f = 1; f <= floors; f++)
            {
                TestTower.Do(sim, TestTower.UpperFloor(f));
                for (int c = 0; c < 16 && rooms > 0; c += 4, rooms--) TestTower.Do(sim, Command.PlaceRoom(blueprint, c, 0, f));
            }
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, floors, 2));
            TestTower.OccupyAll(sim);
            TestTower.Run(sim, GameClock.TicksPerDay + 1);
            return sim;
        }

        private static void Days(TowerSim sim, int days) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        [Test]
        public void LaboratoriesEarnResearchPointsByTheirStaffAndOtherOfficesEarnNone()
        {
            TowerSim offices = Tower(TestBlueprints.Office, 4);
            Days(offices, 3);
            Assert.AreEqual(0f, offices.State.Research.Points);

            TowerSim labs = Tower(TestBlueprints.Laboratory, 2);
            ResearchState research = labs.State.Research;
            Assert.Greater(research.PerDay, 0f, "A staffed laboratory earns points from its first day.");
            float sum = 0f;
            foreach (RoomState room in labs.State.Rooms)
            {
                if (room.BlueprintId != TestBlueprints.Laboratory) continue;
                Assert.IsTrue(room.Business.Valid);
                Assert.AreEqual(room.Business.Staffed * room.Def.ResearchPerStaff * room.Business.SkillOutput, room.Business.Research, 1e-3f);
                sum += room.Business.Research;
            }
            Assert.AreEqual(sum, research.PerDay, 1e-3f);
            float before = research.Points;
            Days(labs, 1);
            Assert.AreEqual(before + research.PerDay, research.Points, 1e-2f);
            Assert.AreEqual(research.Points, research.Earned, 1e-2f);

            TowerSim more = Tower(TestBlueprints.Laboratory, 6);
            Assert.Greater(more.State.Research.PerDay, research.PerDay * 1.5f, "More laboratories, more research.");
            StressTests.AssertSane(labs);
        }

        [Test]
        public void ALaboratoryOutOfOrderEarnsNoResearch()
        {
            TowerSim sim = Tower(TestBlueprints.Laboratory, 1);
            RoomState lab = null;
            foreach (RoomState room in sim.State.Rooms) if (room.BlueprintId == TestBlueprints.Laboratory) lab = room;
            Assert.Greater(lab.Business.Research, 0f);
            lab.Fault = 50f; lab.FaultWork = 50f;
            Days(sim, 1);
            Assert.AreEqual(0f, lab.Business.Research);
            Assert.AreEqual(0f, sim.State.Research.PerDay);
        }

        [Test]
        public void ANodeIsBoughtWithPointsOnceItsPrerequisitesAreHeldAndGrantsWhatItUnlocks()
        {
            TowerSim sim = Tower(TestBlueprints.Laboratory, 1);
            List<TechResearched> done = TestTower.Record<TechResearched>(sim);
            TechNodeDef control, express;
            Assert.IsTrue(sim.Blueprints.TryGetTech(Unlocks.TechDestinationControl, out control));
            Assert.IsTrue(sim.Blueprints.TryGetTech(Unlocks.TechExpressElevator, out express));
            ResearchState research = sim.State.Research;

            research.Points = control.ResearchCost - 1;
            Assert.AreEqual(RejectReason.NotEnoughResearch, sim.Validate(Command.Research(control.Id)));
            Assert.AreEqual(RejectReason.UnknownTarget, sim.Validate(Command.Research("tech.nothing")));
            research.Points = 100000f;
            Assert.AreEqual(RejectReason.Locked, sim.Validate(Command.Research(express.Id)), "The express elevator needs destination control first.");
            Assert.AreEqual(RejectReason.Locked, sim.Validate(Command.PlaceTransport(TestBlueprints.ExpressElevator, 3, 0, 0, 30, 1)));

            research.Points = control.ResearchCost + 5;
            TestTower.Do(sim, Command.Research(control.Id));
            Assert.AreEqual(5f, research.Points, 1e-3f);
            Assert.IsTrue(sim.IsUnlocked(control.Id));
            Assert.IsTrue(sim.IsUnlocked(Unlocks.DestinationControl));
            Assert.IsFalse(sim.IsUnlocked(Unlocks.ExpressElevator));
            Assert.AreEqual(1, done.Count);
            Assert.AreEqual(control.Id, done[0].TechId);
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.Research(control.Id)), "A node is bought once.");

            research.Points = express.ResearchCost;
            TestTower.Do(sim, Command.Research(express.Id));
            Assert.IsTrue(sim.IsUnlocked(Unlocks.ExpressElevator));
            Assert.AreNotEqual(RejectReason.Locked, sim.Validate(Command.PlaceTransport(TestBlueprints.ExpressElevator, 3, 0, 0, 30, 1)));
        }

        private static TechNodeDef Find(List<TechNodeDef> tech, string id)
        {
            foreach (TechNodeDef n in tech) if (n.Id == id) return n;
            return null;
        }

        [Test]
        public void TheShippedTreeIsSoundAndABrokenOneIsCaught()
        {
            Assert.IsEmpty(BlueprintValidator.ValidateTech(TestBlueprints.Tech(), TestBlueprints.Rooms(), TestBlueprints.Transports()));

            List<TechNodeDef> loop = TestBlueprints.Tech();
            Find(loop, Unlocks.TechDestinationControl).Prerequisites.Add(Unlocks.TechExpressElevator);
            Assert.IsNotEmpty(BlueprintValidator.ValidateTech(loop, TestBlueprints.Rooms(), TestBlueprints.Transports()), "A loop of prerequisites.");

            List<TechNodeDef> missing = TestBlueprints.Tech();
            missing[0].Prerequisites.Add("tech.nothing");
            Assert.IsNotEmpty(BlueprintValidator.ValidateTech(missing, TestBlueprints.Rooms(), TestBlueprints.Transports()), "An unknown prerequisite.");

            List<TechNodeDef> ungranted = TestBlueprints.Tech();
            Find(ungranted, Unlocks.TechExpressElevator).Unlocks.Clear();
            Assert.IsNotEmpty(BlueprintValidator.ValidateTech(ungranted, TestBlueprints.Rooms(), TestBlueprints.Transports()), "The express elevator could never be unlocked.");

            List<TechNodeDef> noRoom = TestBlueprints.Tech();
            Find(noRoom, "tech.health").Unlocks.Clear();
            Assert.IsNotEmpty(BlueprintValidator.ValidateTech(noRoom, TestBlueprints.Rooms(), TestBlueprints.Transports()), "The clinic could never be unlocked.");

            List<RoomDef> lockedLab = TestBlueprints.Rooms();
            foreach (RoomDef r in lockedLab) if (r.Id == TestBlueprints.Laboratory) r.UnlockId = TestBlueprints.UnlockHealth;
            Assert.IsNotEmpty(BlueprintValidator.ValidateTech(TestBlueprints.Tech(), lockedLab, TestBlueprints.Transports()), "Research could never begin.");

            List<TechNodeDef> badCondition = TestBlueprints.Tech();
            badCondition[0].Conditions.Add(new TechConditionDef { Metric = TechMetric.SectorStaff, Value = 5 });
            Assert.IsNotEmpty(BlueprintValidator.ValidateTech(badCondition, TestBlueprints.Rooms(), TestBlueprints.Transports()), "A sector condition with no sector.");
        }

        [Test]
        public void ASaveKeepsPointsAndResearchedNodesAndOlderSavesHaveNone()
        {
            TowerSim sim = Tower(TestBlueprints.Laboratory, 2);
            sim.State.Research.Points += 200f;
            TestTower.Do(sim, Command.Research(Unlocks.TechDestinationControl));
            Days(sim, 2);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            Assert.AreEqual(sim.State.Research.Points, loaded.State.Research.Points);
            Assert.IsTrue(loaded.IsUnlocked(Unlocks.DestinationControl));
            Days(sim, 2); Days(loaded, 2);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());

            TowerSim old;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format26SmallTower.sav")), TestBlueprints.Build(), out old, out header, out error), error);
            Assert.AreEqual(0f, old.State.Research.Points);
            Days(old, 1);
            StressTests.AssertSane(old);
        }
    }
}
