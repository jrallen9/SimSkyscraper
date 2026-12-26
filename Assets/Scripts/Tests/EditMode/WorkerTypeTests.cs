using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Worker types (Formulas.md 50): a room's jobs need a kind of worker, homes supply them by tier and the outside in fixed
    /// shares, and jobs done by people without the skill earn less.
    /// </summary>
    public sealed class WorkerTypeTests
    {
        /// <summary>A tower of the given rooms, four to a floor from floor 1 up, with apartments beside them where asked, all let, run for a day.</summary>
        private static TowerSim Tower(string blueprint, int rooms, int apartments = 0, int homeTier = 1)
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            TestTower.BuildGround(sim);
            int floors = System.Math.Max((rooms + 3) / 4, (apartments + 1) / 2);
            for (int f = 1; f <= floors; f++)
            {
                TestTower.Do(sim, TestTower.UpperFloor(f));
                for (int c = 0; c < 16 && rooms > 0; c += 4, rooms--) TestTower.Do(sim, Command.PlaceRoom(blueprint, c, 0, f));
                for (int c = 16; c <= 19 && apartments > 0; c += 3, apartments--) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Apartment, c, 0, f));
            }
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, floors, 2));
            TestTower.OccupyAll(sim);
            foreach (RoomState r in sim.State.Rooms) if (r.Def.Category == RoomCategory.Residential) r.TierIndex = homeTier - 1;
            TestTower.Run(sim, GameClock.TicksPerDay + 1);
            return sim;
        }

        private static RoomState First(TowerSim sim, string blueprint)
        {
            foreach (RoomState r in sim.State.Rooms) if (r.BlueprintId == blueprint) return r;
            return null;
        }

        [Test]
        public void EverySectorNeedsAKindOfWorkerAndPlainOfficesAndShopsTakeAnyone()
        {
            BlueprintDatabase blueprints = TestBlueprints.Build();
            var expect = new Dictionary<string, WorkerType>
            {
                { TestBlueprints.Office, WorkerType.General }, { TestBlueprints.FoodCounter, WorkerType.General },
                { TestBlueprints.Construction, WorkerType.Trades }, { TestBlueprints.MedicalDevices, WorkerType.Technical },
                { TestBlueprints.Automotive, WorkerType.Technical }, { TestBlueprints.CivilEngineering, WorkerType.Professional },
                { TestBlueprints.SoftwareSystems, WorkerType.Professional }, { TestBlueprints.Marketing, WorkerType.Professional }, { TestBlueprints.BankBranch, WorkerType.Professional }, { TestBlueprints.Brokerage, WorkerType.Professional }, { TestBlueprints.InvestmentHouse, WorkerType.Professional },
                { TestBlueprints.Laboratory, WorkerType.Research },
            };
            foreach (KeyValuePair<string, WorkerType> pair in expect)
            {
                RoomDef def;
                Assert.IsTrue(blueprints.TryGetRoom(pair.Key, out def), pair.Key);
                Assert.AreEqual(pair.Value, def.WorkerType, pair.Key);
            }
            BalanceDef b = blueprints.Balance;
            for (int tier = 1; tier <= 3; tier++)
            {
                float sum = 0f;
                for (int k = 1; k < WorkerTypes.Count; k++) sum += b.HomeSkillShare((WorkerType)k, tier);
                Assert.LessOrEqual(sum, 1f, "The skilled shares of a home's workers are at most everyone.");
            }
            Assert.Greater(b.HomeSkillShare(WorkerType.Research, 3), b.HomeSkillShare(WorkerType.Research, 1), "Better homes house more researchers.");
            Assert.Greater(b.HomeSkillShare(WorkerType.Trades, 1), b.HomeSkillShare(WorkerType.Trades, 3));
        }

        [Test]
        public void AFewLabsFindTheirResearchersOutsideAndEarnInFull()
        {
            TowerSim sim = Tower(TestBlueprints.Laboratory, 4);
            SkillMarket research = sim.State.Demand.Skills[(int)WorkerType.Research];
            Assert.AreEqual(48f, research.Jobs, 0.01f);
            Assert.Greater(research.Outside, research.Jobs);
            Assert.AreEqual(1f, research.Output, 1e-4f);
            Assert.AreEqual(1f, First(sim, TestBlueprints.Laboratory).Business.SkillOutput, 1e-4f);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void MoreLabsThanResearchersEarnLessInProportionAndNeverBelowTheFloor()
        {
            float last = 1f;
            foreach (int labs in new[] { 8, 12, 16, 24 })
            {
                TowerSim sim = Tower(TestBlueprints.Laboratory, labs);
                SkillMarket research = sim.State.Demand.Skills[(int)WorkerType.Research];
                BalanceDef b = sim.Balance;
                float worked = sim.State.Demand.Labour.Jobs > 0f ? research.Jobs * (sim.State.Demand.Labour.FilledByResidents + sim.State.Demand.Labour.FilledByOutside) / sim.State.Demand.Labour.Jobs : 0f;
                Assert.AreEqual(SimMath.Lerp(b.UnskilledOutput, 1f, research.Matched / worked), research.Output, 1e-4f);
                Assert.Less(research.Output, last, labs + " labs: each step short earns a little less, with no cliff.");
                Assert.Greater(research.Output, b.UnskilledOutput, "A job done by someone without the skill still earns.");
                Assert.Less(last - research.Output, 0.25f);
                last = research.Output;
                RoomState lab = First(sim, TestBlueprints.Laboratory);
                Assert.AreEqual(research.Output, lab.Business.SkillOutput, 1e-4f);
                Assert.Greater(lab.Business.Staffed, 0f);
                Assert.AreEqual(1f, sim.State.Demand.Skills[(int)WorkerType.General].Output, 1e-4f, "Jobs anyone can do are not touched.");
            }
        }

        [Test]
        public void BetterHomesHouseTheResearchersTheLabsAreShortOf()
        {
            TowerSim plain = Tower(TestBlueprints.Laboratory, 12, 6, 1);
            TowerSim fine = Tower(TestBlueprints.Laboratory, 12, 6, 3);
            SkillMarket a = plain.State.Demand.Skills[(int)WorkerType.Research], b = fine.State.Demand.Skills[(int)WorkerType.Research];
            Assert.Greater(b.Residents, a.Residents + 1f, "Tier 3 homes house researchers; tier 1 homes hardly any.");
            Assert.Greater(b.Output, a.Output + 0.005f, "So the labs earn more beside better homes.");
            Assert.Greater(First(fine, TestBlueprints.Laboratory).Business.Revenue, First(plain, TestBlueprints.Laboratory).Business.Revenue);
        }

        [Test]
        public void ASectorShortOfItsWorkersShedsStaffUntilTheOnesItHasAreEnoughAndDoesNotShut()
        {
            TowerSim sim = Tower(TestBlueprints.Laboratory, 24);
            float before = sim.State.Demand.Skills[(int)WorkerType.Research].Output, jobsBefore = sim.State.Demand.Skills[(int)WorkerType.Research].Jobs;
            TestTower.Run(sim, 30 * GameClock.TicksPerDay);
            SkillMarket research = sim.State.Demand.Skills[(int)WorkerType.Research];
            int let = 0;
            foreach (RoomState r in sim.State.Rooms) if (r.BlueprintId == TestBlueprints.Laboratory && r.Occupancy == OccupancyState.Occupied) let++;
            Assert.Less(research.Jobs, jobsBefore - 12f, "The labs let staff go.");
            Assert.Greater(research.Output, before, "So more of the jobs left are done by researchers.");
            Assert.GreaterOrEqual(research.Jobs, 24 * 12 * sim.Balance.MinHeadcountShare - 0.5f, "Down to their core staff at most.");
            Assert.Greater(let, 12, "And most labs are still there.");
            StressTests.AssertSane(sim);
        }

        [Test]
        public void TheSkillMarketIsWorkedOutAgainAfterALoadAndTheSaveIsUnchanged()
        {
            TowerSim sim = Tower(TestBlueprints.Laboratory, 12, 4, 2);
            TowerSim loaded; Game.Simulation.Save.SaveHeader header; string error;
            Assert.IsTrue(Game.Simulation.Save.SaveCodec.TryLoad(Game.Simulation.Save.SaveCodec.Save(sim, "0.1.0", "t", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            TestTower.Run(sim, GameClock.TicksPerDay);
            TestTower.Run(loaded, GameClock.TicksPerDay);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            Assert.AreEqual(sim.State.Demand.Skills[(int)WorkerType.Research].Output, loaded.State.Demand.Skills[(int)WorkerType.Research].Output, 1e-6f);
        }
    }
}
