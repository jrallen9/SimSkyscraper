using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Outside economy spec step 5, sector side: four more sectors and the goods and subscriptions levies (Formulas.md 33).</summary>
    public sealed class MoreSectorTests
    {
        private static RoomState Place(TowerSim sim, string id, int column)
        {
            TestTower.Do(sim, Command.PlaceRoom(id, column, 0, 0));
            RoomState room = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, room);
            return room;
        }

        private static TowerSim Ground()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            return sim;
        }

        private static void Days(TowerSim sim, int days) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        [Test]
        public void MedicalDevicesBuyFromALabAndTheLabFromSoftware()
        {
            TowerSim sim = Ground();
            RoomState medical = Place(sim, TestBlueprints.MedicalDevices, 6);
            Days(sim, 1);
            long alone = medical.Business.InputCost;
            Assert.AreEqual(-1, medical.Business.Supplier);
            RoomState lab = Place(sim, TestBlueprints.Laboratory, 10);
            Days(sim, 1);
            Assert.AreEqual(lab.Id, medical.Business.Supplier);
            Assert.Less(medical.Business.InputCost, alone);
            long labAlone = lab.Business.InputCost;
            RoomState software = Place(sim, TestBlueprints.SoftwareSystems, 14);
            Days(sim, 1);
            Assert.AreEqual(software.Id, lab.Business.Supplier);
            Assert.Less(lab.Business.InputCost, labAlone);
        }

        [Test]
        public void VehicleMakersBuyFromMarketing()
        {
            TowerSim sim = Ground();
            RoomState maker = Place(sim, TestBlueprints.Automotive, 6);
            RoomState marketing = Place(sim, TestBlueprints.Marketing, 10);
            Days(sim, 1);
            Assert.AreEqual(marketing.Id, maker.Business.Supplier);
            Assert.Greater(maker.Business.InsideShare, 0.5f);
            Assert.Greater(maker.Business.Cluster, 0f);
        }

        [Test]
        public void OneSoftwareOfficeCannotCarryThreeBuyingSectors()
        {
            TowerSim sim = Ground();
            RoomState software = Place(sim, TestBlueprints.SoftwareSystems, 10);
            RoomState engineering = Place(sim, TestBlueprints.CivilEngineering, 6);
            RoomState marketing = Place(sim, TestBlueprints.Marketing, 14);
            RoomState lab = Place(sim, TestBlueprints.Laboratory, 18);
            Days(sim, 1);
            // 12 software staff carry 18 buyer jobs; 36 are asking.
            Assert.Less(engineering.Business.InsideShare, 0.6f);
            Assert.Less(marketing.Business.InsideShare, 0.6f);
            Assert.Less(lab.Business.InsideShare, 0.6f);
            Assert.Greater(lab.Business.InsideShare, 0.2f);
            Assert.IsTrue(software.Business.Valid);
        }

        [Test]
        public void EachLevyRateReachesOnlyItsOwnKindOfBusiness()
        {
            TowerSim sim = Ground();
            RoomState medical = Place(sim, TestBlueprints.MedicalDevices, 2);
            RoomState software = Place(sim, TestBlueprints.SoftwareSystems, 6);
            RoomState office = Place(sim, TestBlueprints.Office, 10);
            Assert.AreEqual(LevyKind.Goods, medical.Def.LevyKind);
            Assert.AreEqual(LevyKind.Subscriptions, software.Def.LevyKind);
            TestTower.Do(sim, Command.SetLevyRate(LevyKind.Goods, 0.2f));
            TestTower.Do(sim, Command.SetLevyRate(LevyKind.Subscriptions, 0.1f));
            Days(sim, 1);
            Assert.AreEqual(medical.Business.Revenue * 0.2, medical.Business.Levy, 1.0);
            Assert.AreEqual(software.Business.Revenue * 0.1, software.Business.Levy, 1.0);
            Assert.AreEqual(office.Business.Revenue * 0.05, office.Business.Levy, 1.0, "Services stay at the default rate.");
        }

        [Test]
        public void AHighLevyOnGoodsCostsTheMakerItsMarginAndThenItsStaff()
        {
            TowerSim sim = Ground();
            RoomState maker = Place(sim, TestBlueprints.Automotive, 6);
            Days(sim, 1);
            float before = maker.Business.FullMargin;
            TestTower.Do(sim, Command.SetLevyRate(LevyKind.Goods, 0.3f));
            Days(sim, 5);
            Assert.Less(maker.Business.FullMargin, before - 0.2f);
            Assert.Less(maker.Headcount, 12f, "Below the letting-go margin it sheds staff.");
            Assert.GreaterOrEqual(maker.Headcount, 12f * sim.Balance.MinHeadcountShare - 1e-3f);
        }

        [Test]
        public void EveryNewSectorKeepsHiringWhenItBuysEverythingOutsideInAQuietEconomy()
        {
            foreach (string id in new[] { TestBlueprints.Marketing, TestBlueprints.Laboratory, TestBlueprints.MedicalDevices, TestBlueprints.Automotive })
            {
                TowerSim sim = Ground();
                RoomState room = Place(sim, id, 6);
                Days(sim, 5);
                Assert.AreEqual(0f, room.Business.InsideShare, 1e-4f, id);
                Assert.Greater(room.Business.FullMargin, sim.Balance.MarginHireLow, id + " stays above the hire line.");
                Assert.AreEqual(12f, room.Headcount, 1e-3f, id);
            }
        }
    }
}
