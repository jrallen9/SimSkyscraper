using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Outside economy spec step 3: linked sectors, inputs bought inside or outside, and clusters (Formulas.md 30).</summary>
    public sealed class SectorTests
    {
        private sealed class Chain
        {
            public TowerSim Sim;
            public RoomState Construction, Engineering, Software;
        }

        private static Chain Build(bool software = true, bool engineering = true)
        {
            var c = new Chain { Sim = TestTower.NewSim() };
            TestTower.BuildGround(c.Sim);
            c.Construction = Place(c.Sim, TestBlueprints.Construction, 10);
            if (engineering) c.Engineering = Place(c.Sim, TestBlueprints.CivilEngineering, 14);
            if (software) c.Software = Place(c.Sim, TestBlueprints.SoftwareSystems, 18);
            return c;
        }

        private static RoomState Place(TowerSim sim, string id, int column)
        {
            TestTower.Do(sim, Command.PlaceRoom(id, column, 0, 0));
            RoomState room = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, room);
            return room;
        }

        private static void Days(TowerSim sim, int days) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        [Test]
        public void WithNoSupplierInputIsBoughtOutsideAtTheHigherPrice()
        {
            var c = Build(software: false, engineering: false);
            Days(c.Sim, 1);
            BusinessDay b = c.Construction.Business;
            Assert.AreEqual(0f, b.InsideShare, 1e-4f);
            Assert.AreEqual(-1, b.Supplier);
            Assert.AreEqual(12 * 1900, b.InputCost, "Twelve jobs at the outside price.");
            Assert.Greater(b.Profit, 0, "Nothing stops: the business is dearer to run, not shut down.");
        }

        [Test]
        public void ASupplierWithinReachCutsTheInputCost()
        {
            var outside = Build(software: false, engineering: false);
            var linked = Build(software: false);
            Days(outside.Sim, 1);
            Days(linked.Sim, 1);
            Assert.Greater(linked.Construction.Business.InsideShare, 0.5f);
            Assert.AreEqual(linked.Engineering.Id, linked.Construction.Business.Supplier);
            Assert.Less(linked.Construction.Business.InputCost, outside.Construction.Business.InputCost);
        }

        [Test]
        public void ASupplierServesOnlyAsManyBuyersAsItsStaffCanCarry()
        {
            var c = Build(software: false);
            // Engineering carries 1.5 jobs of input per staffed job: 18 for 12 staff. Two construction offices need 24.
            RoomState second = Place(c.Sim, TestBlueprints.Construction, 6);
            Days(c.Sim, 1);
            float share = c.Construction.Business.InsideShare;
            Assert.Less(share, 0.9f, "Supply is short, so some input is bought outside.");
            Assert.Greater(share, 0.3f);
            Assert.AreEqual(share, second.Business.InsideShare, 0.1f);
        }

        [Test]
        public void LinkedStaffNearbyEarnsTheClusterBonusAndALoneBusinessDoesNot()
        {
            var alone = Build(software: false, engineering: false);
            var linked = Build();
            Days(alone.Sim, 1);
            Days(linked.Sim, 1);
            Assert.AreEqual(0f, alone.Construction.Business.Cluster, 1e-6f);
            Assert.Greater(linked.Engineering.Business.Cluster, 0f);
            Assert.LessOrEqual(linked.Engineering.Business.Cluster, linked.Sim.Balance.ClusterBonus + 1e-6f);
            Assert.Greater(linked.Engineering.Business.LinkedStaff, 0f);
        }

        [Test]
        public void RemovingSoftwareRaisesEngineeringsCostAndThenConstructionsWithNoStep()
        {
            var c = Build();
            Days(c.Sim, 3);
            long engineeringBefore = c.Engineering.Business.InputCost;
            long constructionBefore = c.Construction.Business.InputCost;
            Assert.Greater(c.Engineering.Business.InsideShare, 0.5f);

            TestTower.Do(c.Sim, Command.Demolish(c.Software.Column, 0, 0, 4));
            Days(c.Sim, 1);
            Assert.Greater(c.Engineering.Business.InputCost, engineeringBefore, "Engineering now buys its software outside.");
            Days(c.Sim, 30);
            Assert.GreaterOrEqual(c.Construction.Business.InputCost, constructionBefore, "Engineering shrank or got dearer, so construction's inside supply cannot have improved.");
            Assert.IsTrue(c.Construction.Business.Valid, "No sudden step: the business is still running and still paying.");
            Assert.Greater(c.Engineering.Headcount, 0f);
            Assert.GreaterOrEqual(c.Construction.Headcount, c.Construction.Def.JobSlots * c.Sim.Balance.MinHeadcountShare);
        }

        [Test]
        public void SectorBusinessesHireAndStayHealthyAtDefaultRates()
        {
            var c = Build();
            Days(c.Sim, 10);
            Assert.Greater(c.Construction.Headcount, 10f);
            Assert.Greater(c.Engineering.Headcount, 10f);
            Assert.Greater(c.Software.Headcount, 10f);
        }
    }
}
