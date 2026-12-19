using System.Collections.Generic;
using NUnit.Framework;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;

namespace Game.Tests
{
    /// <summary>Milestone 2, S2-05: service coverage (Formulas.md 6).</summary>
    public sealed class ServiceTests
    {
        private static TowerSim Stage(float clinicReach = 0f, float clinicCapacity = 0f)
        {
            List<RoomDef> rooms = TestBlueprints.Rooms();
            foreach (RoomDef r in rooms)
                if (r.Id == TestBlueprints.Clinic)
                {
                    if (clinicReach > 0f) r.ReachTicks = clinicReach;
                    if (clinicCapacity > 0f) r.ServiceCapacity = clinicCapacity;
                }
            BalanceDef balance = TestBlueprints.Balance();
            balance.StartingBalance = 100000000000L;
            TowerSim sim = TestTower.NewSim(1, new BlueprintDatabase(rooms, TestBlueprints.Transports(), TestBlueprints.Cohorts(), balance));
            TestTower.BuildGround(sim);
            return sim;
        }

        private static RoomState Place(TowerSim sim, string id, int column)
        {
            TestTower.Do(sim, Command.PlaceRoom(id, column, 0, 0));
            return TestTower.LastRoom(sim);
        }

        private static void Hour(TowerSim sim) { TestTower.Run(sim, GameClock.TicksPerHour); }

        [Test]
        public void WithNoFacilityOfAKindThatServiceIsNotCountedAgainstAnyRoom()
        {
            TowerSim sim = Stage();
            RoomState home = Place(sim, TestBlueprints.Apartment, 2);
            Hour(sim);
            Assert.IsFalse(home.HasServiceScore);
            Assert.IsFalse(home.CoverageCounts[(int)ServiceKind.Medical]);
        }

        [Test]
        public void ANearbyFacilityCoversAFullyAndOnlyTheKindsItProvides()
        {
            TowerSim sim = Stage();
            RoomState home = Place(sim, TestBlueprints.Apartment, 2);
            Place(sim, TestBlueprints.Clinic, 6);
            Hour(sim);
            Assert.IsTrue(home.CoverageCounts[(int)ServiceKind.Medical]);
            Assert.AreEqual(1f, home.Coverage[(int)ServiceKind.Medical], 1e-5f);
            Assert.IsFalse(home.CoverageCounts[(int)ServiceKind.Security], "No security post yet, so security is not counted.");
            // Only medical counts, so the score is the medical coverage.
            Assert.AreEqual(1f, home.ServiceScore, 1e-5f);
        }

        [Test]
        public void ARoomBeyondTheReachGetsNoCoverageAndLosesDesirabilityToOneNearby()
        {
            TowerSim sim = Stage(clinicReach: 4f);
            RoomState near = Place(sim, TestBlueprints.Apartment, 8);
            RoomState far = Place(sim, TestBlueprints.Apartment, 18);
            Place(sim, TestBlueprints.Clinic, 4);
            Hour(sim);
            Assert.Greater(near.Coverage[(int)ServiceKind.Medical], 0.5f);
            Assert.AreEqual(0f, far.Coverage[(int)ServiceKind.Medical]);
            Assert.AreEqual(0f, far.ServiceScore);
            TestTower.Run(sim, 15 * GameClock.TicksPerDay);
            Assert.Less(far.DesirabilityTarget, near.DesirabilityTarget, "The room out of reach is less desirable.");
        }

        [Test]
        public void AnOverloadedFacilityServesEveryoneProportionallyWorse()
        {
            // Four apartments need one unit of medical each; the clinic can do two.
            TowerSim sim = Stage(clinicCapacity: 2f);
            var homes = new List<RoomState>();
            for (int i = 0; i < 4; i++) homes.Add(Place(sim, TestBlueprints.Apartment, 2 + i * 3));
            Place(sim, TestBlueprints.Clinic, 14);
            Hour(sim);
            foreach (RoomState h in homes)
            {
                float c = h.Coverage[(int)ServiceKind.Medical];
                Assert.Greater(c, 0f, "Nobody is cut off entirely.");
                Assert.LessOrEqual(c, 0.5f + 1e-5f, "Half of the need is met at most.");
            }
        }

        [Test]
        public void ARoomIsAssignedToTheFacilityThatReachesItBest()
        {
            // Two clinics with capacity for one apartment each; the two apartments sit beside different ones.
            TowerSim sim = Stage(clinicReach: 12f, clinicCapacity: 1f);
            RoomState left = Place(sim, TestBlueprints.Apartment, 0);
            RoomState right = Place(sim, TestBlueprints.Apartment, 20);
            Place(sim, TestBlueprints.Clinic, 3);
            Place(sim, TestBlueprints.Clinic, 16);
            Hour(sim);
            Assert.AreEqual(1f, left.Coverage[(int)ServiceKind.Medical], 0.05f, "Each is served in full by the clinic beside it.");
            Assert.AreEqual(1f, right.Coverage[(int)ServiceKind.Medical], 0.05f);
        }

        [Test]
        public void DesirabilityIncludesTheServiceScoreWithTheRoomsServiceWeight()
        {
            TowerSim sim = Stage();
            RoomState home = Place(sim, TestBlueprints.Apartment, 2);
            Place(sim, TestBlueprints.Clinic, 6);
            Hour(sim);
            RoomDef d = home.Def;
            float expected = (d.HeightWeight * home.HeightScore + d.AccessWeight * home.AccessScore + d.QuietWeight * home.QuietScore + d.ServiceWeight * home.ServiceScore)
                             / (d.HeightWeight + d.AccessWeight + d.QuietWeight + d.ServiceWeight);
            Assert.AreEqual(expected, home.DesirabilityTarget, 1e-5f);
        }

        [Test]
        public void AFacilityHasNoTenantAndCostsUpkeepWhetherOrNotItIsUsed()
        {
            TowerSim sim = Stage();
            RoomState clinic = Place(sim, TestBlueprints.Clinic, 6);
            var settled = TestTower.Record<DaySettled>(sim);
            TestTower.Run(sim, 3 * GameClock.TicksPerDay);
            Assert.AreEqual(OccupancyState.Vacant, clinic.Occupancy);
            Assert.AreEqual(0, settled[settled.Count - 1].Income);
            Assert.Greater(settled[settled.Count - 1].Expense, clinic.Def.BaseUpkeep);
        }
    }
}
