using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Medical devices as a kind of goods (Formulas.md 43; the owner's ruling of 25 December 2026): the medical devices office
    /// makes them, clinics use them in care, a pharmacy sells them to residents, and what the tower does not take is exported.
    /// </summary>
    public sealed class DeviceTests
    {
        private static long Line(TowerSim sim, LedgerCategory c)
        {
            long sum = 0;
            foreach (LedgerDay d in sim.State.Economy.LedgerDays) sum += d.Amounts[(int)c];
            return sum;
        }

        private static TowerSim Ground()
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            TestTower.BuildGround(sim);
            return sim;
        }

        private static RoomState Place(TowerSim sim, string id, int column, bool occupy = false)
        {
            TestTower.Do(sim, Command.PlaceRoom(id, column, 0, 0));
            RoomState room = TestTower.LastRoom(sim);
            if (occupy) TestTower.Occupy(sim, room);
            return room;
        }

        [Test]
        public void AStaffedMedicalOfficeMakesDevicesAndAnEmptyOneMakesNone()
        {
            TowerSim sim = Ground();
            RoomState staffed = Place(sim, TestBlueprints.MedicalDevices, 2, true);
            RoomState empty = Place(sim, TestBlueprints.MedicalDevices, 8);
            Assert.AreEqual(GoodsKind.Devices, staffed.Def.StockKind);
            TestTower.Run(sim, 3 * GameClock.TicksPerHour + 1);
            Assert.Greater(staffed.Stock, 0f);
            Assert.LessOrEqual(staffed.Stock, 3f * staffed.Def.ProducePerHour + 1e-3f, "No faster than its rate at full staff.");
            Assert.AreEqual(staffed.Stock, staffed.StockInside, 1e-3f, "All of it made in the tower.");
            Assert.AreEqual(0f, empty.Stock, "No tenant, no devices.");
            StressTests.AssertSane(sim);
        }

        [Test]
        public void AClinicIsBuiltStockedUsesDevicesByTheHourAndCaresForFewerPeopleWithoutThem()
        {
            TowerSim sim = Ground();
            RoomState clinic = Place(sim, TestBlueprints.Clinic, 2);
            Assert.AreEqual(clinic.Def.StockCapacity, clinic.Stock, "Built stocked.");
            RoomState home = Place(sim, TestBlueprints.Apartment, 8, true);
            TestTower.Run(sim, 2 * GameClock.TicksPerHour + 1);
            Assert.AreEqual(clinic.Def.StockCapacity - 2f * clinic.Def.GoodsPerHour, clinic.Stock, 1e-3f);
            Assert.Greater(clinic.Waste, 0f, "What it uses leaves waste.");
            TestTower.Run(sim, GameClock.TicksPerDay);
            float covered = home.Coverage[(int)ServiceKind.Medical];
            Assert.Greater(covered, 0f);

            // Lots of homes, so the clinic is at its limit; then take its devices away.
            sim.Balance.ClinicNoDevicesShare = 0.5f;
            clinic.Def.ServiceCapacity = home.Def.ServiceNeed[(int)ServiceKind.Medical] * 0.8f;
            TestTower.Run(sim, GameClock.TicksPerDay);
            float atLimit = home.Coverage[(int)ServiceKind.Medical];
            TestTower.SetStock(sim, clinic, 0f);
            // The lobby keeps bringing more, so empty the shelf again whenever a delivery lands.
            for (int t = 0; t < GameClock.TicksPerDay; t++) { sim.Tick(); if (clinic.Stock > 0f) TestTower.SetStock(sim, clinic, 0f); }
            Assert.AreEqual(atLimit * 0.5f, home.Coverage[(int)ServiceKind.Medical], 0.02f, "No devices: it serves the no-devices share of what it could.");
        }

        [Test]
        public void ClinicsAndPharmaciesTakeDevicesFromTheTowersMakerAtTheInsidePriceAndFromOutsideWithoutOne()
        {
            foreach (bool maker in new[] { false, true })
            {
                TowerSim sim = Ground();
                RoomState clinic = Place(sim, TestBlueprints.Clinic, 2);
                RoomState pharmacy = Place(sim, TestBlueprints.Pharmacy, 8, true);
                RoomState office = null;
                if (maker)
                {
                    office = Place(sim, TestBlueprints.MedicalDevices, 12, true);
                    office.Stock = office.StockInside = 100f; sim.State.Economy.Goods.Made += 100f;
                }
                TestTower.SetStock(sim, clinic, 0f);
                TestTower.SetStock(sim, pharmacy, 0f);
                TestTower.Run(sim, 3 * GameClock.TicksPerHour);
                Assert.Greater(clinic.Stock, 0f, "The clinic was restocked.");
                Assert.Greater(pharmacy.Stock, 0f, "The pharmacy was restocked.");
                long paid = -Line(sim, LedgerCategory.FacilitySupplies);
                Assert.Greater(paid, 0, "The tower pays for the clinic's devices.");
                Assert.AreEqual(0, Line(sim, LedgerCategory.GoodsSales), "Devices are a tenant's goods: the tower is not paid for them.");
                if (maker)
                {
                    Assert.AreEqual(clinic.Stock, clinic.StockInside, 1e-3f, "From the maker in the tower.");
                    Assert.Less(office.Stock, 100f + 3f * office.Def.ProducePerHour);
                    Assert.AreEqual(0, paid % sim.Balance.DevicesInsidePrice, "At the inside price.");
                    Assert.AreEqual(0, pharmacy.GoodsCostToday % sim.Balance.DevicesInsidePrice);
                }
                else
                {
                    Assert.AreEqual(0f, clinic.StockInside);
                    Assert.GreaterOrEqual(paid, (long)(sim.Balance.CartLoad * sim.Balance.DevicesOutsidePrice), "At the outside price.");
                }
                Assert.Greater(pharmacy.GoodsCostToday, 0, "The pharmacy pays for its own.");
                StressTests.AssertSane(sim);
            }
        }

        [Test]
        public void GeneralGoodsAndDevicesNeverCrossShelves()
        {
            TowerSim sim = Ground();
            RoomState office = Place(sim, TestBlueprints.MedicalDevices, 2, true);
            office.Stock = office.StockInside = 100f; sim.State.Economy.Goods.Made += 100f;
            RoomState counter = Place(sim, TestBlueprints.FoodCounter, 8, true);
            TestTower.SetStock(sim, counter, 0f);
            TestTower.Run(sim, 3 * GameClock.TicksPerHour);
            Assert.Greater(counter.Stock, 0f, "The food counter was restocked.");
            Assert.AreEqual(0f, counter.StockInside, "From outside: it does not sell devices.");
            StressTests.AssertSane(sim);
        }

        [Test]
        public void SurplusIsExportedThroughTheLobbyForAHandlingFeeAndNotWithoutARoute()
        {
            TowerSim sim = Ground();
            RoomState office = Place(sim, TestBlueprints.MedicalDevices, 2, true);
            office.Stock = office.StockInside = 110f; sim.State.Economy.Goods.Made += 110f;
            bool exporting = false;
            for (int i = 0; i < 2 * GameClock.TicksPerHour; i++)
            {
                sim.Tick();
                foreach (BatchState b in sim.State.Batches) exporting |= b.Exporting && b.Count > 0;
            }
            Assert.IsTrue(exporting, "Porters were seen carrying it out.");
            double exported = sim.State.Economy.Goods.Exported;
            Assert.GreaterOrEqual(exported, sim.Balance.CartLoad);
            Assert.GreaterOrEqual(office.Stock, sim.Balance.ExportAboveShare * office.Def.StockCapacity - 1e-3f, "It keeps half a shelf for the tower.");
            Assert.AreEqual((long)System.Math.Round(exported * sim.Balance.ExportFeePerUnit), Line(sim, LedgerCategory.ExportFees), 2, "The outside is steady in the first week, so the fee is the plain rate.");
            Assert.Greater(office.ExportedToday + office.ExportedYesterday, 0f);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void UnsoldDevicesBuildUpProductionSlowsThenHaltsAndTheMakerLetsStaffGoUntilTheyCanLeave()
        {
            // Nobody in the tower buys devices and, to begin with, nothing is exported.
            TowerSim sim = Ground();
            RoomState maker = Place(sim, TestBlueprints.MedicalDevices, 2, true);
            BalanceDef b = sim.Balance;
            float exportAbove = b.ExportAboveShare;
            b.ExportAboveShare = 2f;
            float full = maker.Def.StockCapacity, last = 0f, lastGain = float.MaxValue;
            bool slowed = false;
            for (int hour = 0; hour < 5 * GameClock.HoursPerDay; hour++)
            {
                TestTower.Run(sim, GameClock.TicksPerHour);
                float gain = maker.Stock - last;
                Assert.GreaterOrEqual(gain, -1e-3f, "Stock only builds: nothing is sold.");
                if (maker.Stock > b.FullShelfStartShare * full && gain < lastGain - 1e-4f) slowed = true;
                last = maker.Stock; lastGain = gain;
            }
            Assert.IsTrue(slowed, "It slowed as the shelf filled, with no step.");
            Assert.Greater(maker.Stock, 0.97f * full, "And all but halted with the shelf full.");
            Assert.AreEqual(0.0, sim.State.Economy.Goods.Exported);
            Assert.Less(maker.MadeYesterday, 0.1f * maker.CouldMakeYesterday);
            Assert.Less(maker.OutputFactor(b), b.HaltedRevenueShare + 0.1f, "A day with next to nothing made leaves it the halted share of its revenue.");

            float staffBefore = maker.Headcount;
            TestTower.Run(sim, 6 * GameClock.TicksPerDay);
            Assert.Less(maker.Headcount, staffBefore - 1f, "With production halted it lets staff go, a few a day.");
            Assert.GreaterOrEqual(maker.Headcount, b.MinHeadcountShare * maker.Def.JobSlots - 1e-3f, "Never below the core staff.");
            Assert.AreEqual(OccupancyState.Occupied, maker.Occupancy, "It does not shut.");

            // Exports open: the surplus leaves, production starts again and it hires back.
            b.ExportAboveShare = exportAbove;
            float low = maker.Headcount;
            TestTower.Run(sim, 8 * GameClock.TicksPerDay);
            Assert.Greater(sim.State.Economy.Goods.Exported, 0.0);
            Assert.Greater(maker.MadeYesterday, 0.9f * maker.CouldMakeYesterday);
            Assert.AreEqual(1f, maker.OutputFactor(b), 0.05f);
            Assert.Greater(maker.Headcount, low + 1f, "And it hires again.");
            StressTests.AssertSane(sim);
        }

        [Test]
        public void ASaveFromBeforeDevicesGivesItsClinicsAFullShelfAndASaveWithExportsOutCarriesOnTheSame()
        {
            string path = System.IO.Path.Combine(StressTests.ReferenceFolder(), "M3GoodsTower.sav");
            TowerSim old; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(path), TestBlueprints.Build(), out old, out header, out error), error);
            foreach (RoomState r in old.State.Rooms) if (r.Def.GoodsPerHour > 0f) Assert.AreEqual(r.Def.StockCapacity, r.Stock);
            StressTests.AssertSane(old);

            TowerSim sim = Ground();
            RoomState office = Place(sim, TestBlueprints.MedicalDevices, 2, true);
            office.Stock = office.StockInside = 110f; sim.State.Economy.Goods.Made += 110f;
            bool out_ = false;
            for (int i = 0; i < 2 * GameClock.TicksPerHour && !out_; i++)
            {
                sim.Tick();
                foreach (BatchState b in sim.State.Batches) out_ |= b.Exporting && b.Count > 0;
            }
            Assert.IsTrue(out_);
            TowerSim loaded;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            TestTower.Run(sim, 3 * GameClock.TicksPerHour);
            TestTower.Run(loaded, 3 * GameClock.TicksPerHour);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
        }

        [Test]
        public void HealthIsAKindOfShoppingAndATowerWithoutAPharmacyLosesThatSpending()
        {
            TowerSim sim = Ground();
            Place(sim, TestBlueprints.FoodCounter, 2, true);
            for (int i = 0; i < 3; i++) Place(sim, TestBlueprints.Apartment, 6 + 3 * i, true);
            TestTower.Run(sim, GameClock.TicksPerDay + 1);
            ShopKindDay health = sim.State.Demand.Shops[(int)ShopKind.Health];
            Assert.Greater(health.Wanted, 0f);
            Assert.AreEqual(0, health.Shops);
            Place(sim, TestBlueprints.Pharmacy, 16, true);
            TestTower.Run(sim, GameClock.TicksPerDay);
            Assert.AreEqual(1, sim.State.Demand.Shops[(int)ShopKind.Health].Shops);
            BalanceDef b = sim.Balance;
            Assert.AreEqual(1f, b.SpendShare_Meals + b.SpendShare_Provisions + b.SpendShare_Leisure + b.SpendShare_Health, 1e-5f, "The four kinds are the whole of everyday spending.");
        }
    }
}
