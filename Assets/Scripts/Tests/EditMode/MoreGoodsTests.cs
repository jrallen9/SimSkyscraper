using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Parts, vehicles and food as kinds of goods (Formulas.md 44; the owner's rulings of 25 December 2026): makers need parts
    /// brought in by freight, the vehicle sector turns parts into vehicles for export, and the growing bay's food goes to food
    /// counters, provisions shops and storage rooms.
    /// </summary>
    public sealed class MoreGoodsTests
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

        private static RoomState Place(TowerSim sim, string id, int column, bool occupy = false, int floor = 0)
        {
            TestTower.Do(sim, Command.PlaceRoom(id, column, 0, floor));
            RoomState room = TestTower.LastRoom(sim);
            if (occupy) TestTower.Occupy(sim, room);
            return room;
        }

        private static void SetInput(TowerSim sim, RoomState room, float units)
        {
            sim.State.Economy.Goods.Bought += units - room.InputStock;
            room.InputStock = units;
        }

        [Test]
        public void AMakerMovesInWithPartsUsesThemUpAndOrdersMoreThroughTheLobbyAndPaysForThem()
        {
            TowerSim sim = Ground();
            RoomState maker = Place(sim, TestBlueprints.MedicalDevices, 2, true);
            RoomDef def = maker.Def;
            Assert.AreEqual(GoodsKind.Parts, def.InputKind);
            Assert.AreEqual(def.InputCapacity, maker.InputStock, "A new tenant arrives with its parts.");
            TestTower.Run(sim, 2 * GameClock.TicksPerHour + 1);
            Assert.Greater(maker.Stock, 0f);
            Assert.AreEqual(def.InputCapacity - maker.MadeToday * def.InputPerUnit, maker.InputStock, 1e-2f, "One unit of parts into each device.");

            SetInput(sim, maker, 5f);
            bool carrying = false;
            for (int i = 0; i < 3 * GameClock.TicksPerHour; i++)
            {
                sim.Tick();
                foreach (BatchState b in sim.State.Batches) carrying |= b.ForInput && b.Count > 0;
            }
            Assert.IsTrue(carrying, "Porters brought parts from the lobby.");
            Assert.Greater(maker.InputStock, sim.Balance.CartLoad);
            Assert.Greater(maker.GoodsCostToday, 0, "The maker pays for its parts.");
            Assert.AreEqual(0, maker.GoodsCostToday % sim.Balance.PartsOutsidePrice);
            long paid = maker.GoodsCostToday;
            TestTower.Run(sim, GameClock.TicksPerDay);
            Assert.GreaterOrEqual(maker.Business.Supplies, paid, "And they are in its books as supplies.");
            StressTests.AssertSane(sim);
        }

        [Test]
        public void WithoutPartsNothingIsMadeAndTheMakerLetsStaffGoUntilFreightReachesIt()
        {
            TowerSim sim = Ground();
            TestTower.Do(sim, TestTower.UpperFloor(1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, 1, 1));
            RoomState maker = Place(sim, TestBlueprints.MedicalDevices, 2, true, 1);
            // Freight is cut off: nothing may come in through the lobby.
            RoomState lobby = null;
            foreach (RoomState r in sim.State.Rooms) if (r.Def.Category == RoomCategory.Entrance) lobby = r;
            int lobbyCarts = lobby.Def.FreightPerHour;
            lobby.Def.FreightPerHour = 0;
            SetInput(sim, maker, 0f);
            float staff = maker.Headcount;
            TestTower.Run(sim, 7 * GameClock.TicksPerDay);
            Assert.AreEqual(0f, maker.MadeYesterday, "No parts, nothing made.");
            Assert.Greater(maker.CouldMakeYesterday, 0f);
            Assert.AreEqual(sim.Balance.HaltedRevenueShare, maker.OutputFactor(sim.Balance), 1e-4f);
            Assert.Less(maker.Headcount, staff - 1f, "Production halted, so it lets staff go.");
            Assert.AreEqual(OccupancyState.Occupied, maker.Occupancy);

            lobby.Def.FreightPerHour = lobbyCarts;
            float low = maker.Headcount;
            TestTower.Run(sim, 8 * GameClock.TicksPerDay);
            Assert.Greater(maker.MadeYesterday, 0.9f * maker.CouldMakeYesterday, "Parts arrive and it makes again.");
            Assert.Greater(maker.Headcount, low + 1f);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void TheVehicleOfficeTurnsThreePartsIntoAVehicleAndExportsThemAtFourTimesTheFee()
        {
            TowerSim sim = Ground();
            RoomState maker = Place(sim, TestBlueprints.Automotive, 2, true);
            RoomState clinic = Place(sim, TestBlueprints.Clinic, 8);
            RoomDef def = maker.Def;
            Assert.AreEqual(GoodsKind.Vehicles, def.StockKind);
            TestTower.SetStock(sim, clinic, 0f);
            float parts = maker.InputStock;
            TestTower.Run(sim, 2 * GameClock.TicksPerHour + 1);
            Assert.AreEqual(2f * def.ProducePerHour, maker.Stock, 1e-3f);
            Assert.AreEqual(parts - 3f * maker.Stock, maker.InputStock, 1e-2f);

            maker.Stock = maker.StockInside = def.StockCapacity; sim.State.Economy.Goods.Made += def.StockCapacity - 2f * def.ProducePerHour;
            TestTower.Run(sim, 3 * GameClock.TicksPerHour);
            double exported = sim.State.Economy.Goods.Exported;
            Assert.GreaterOrEqual(exported, sim.Balance.CartLoad);
            Assert.AreEqual((long)System.Math.Round(exported * sim.Balance.ExportFeePerUnit * def.ExportFeeMult), Line(sim, LedgerCategory.ExportFees), 2);
            Assert.AreEqual(0f, clinic.StockInside, "A clinic does not stock vehicles: its devices came from outside.");
            Assert.Greater(clinic.Stock, 0f);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void TheBaysFoodGoesToFoodCountersProvisionsShopsAndStorageAndNotToTheLounge()
        {
            TowerSim sim = Ground();
            RoomState bay = Place(sim, TestBlueprints.Hydroponics, 2);
            RoomState counter = Place(sim, TestBlueprints.FoodCounter, 8, true);
            RoomState lounge = Place(sim, TestBlueprints.Lounge, 12, true);
            Assert.AreEqual(GoodsKind.Food, bay.Def.StockKind);
            Assert.AreEqual(GoodsKind.Food, counter.Def.StockKind);
            Assert.AreEqual(GoodsKind.General, lounge.Def.StockKind);
            bay.Stock = bay.StockInside = 200f; sim.State.Economy.Goods.Made += 200f;
            TestTower.SetStock(sim, counter, 0f); TestTower.SetStock(sim, lounge, 0f);
            TestTower.Run(sim, 3 * GameClock.TicksPerHour);
            Assert.Greater(counter.StockInside, 0f, "The counter sells the bay's food.");
            Assert.Greater(lounge.Stock, 0f);
            Assert.AreEqual(0f, lounge.StockInside, "The lounge's goods are not food: they came from outside.");
            Assert.Greater(Line(sim, LedgerCategory.GoodsSales), 0, "The bay is the tower's own, so the tower is paid for its food.");
            BlueprintDatabase blueprints = TestBlueprints.Build();
            RoomDef storage; blueprints.TryGetRoom(TestBlueprints.Storage, out storage);
            Assert.AreEqual(GoodsKind.Food, storage.StockKind);
            RoomDef provisions; blueprints.TryGetRoom(TestBlueprints.Provisions, out provisions);
            Assert.AreEqual(GoodsKind.Food, provisions.StockKind, "The provisions shop stocks food too.");
            StressTests.AssertSane(sim);
        }

        [Test]
        public void AShopTakesTheTowersCheaperFoodBeforeGoodsFromOutsideEvenWhenTheLobbyIsNearer()
        {
            TowerSim sim = Ground();
            RoomState lobby = null;
            foreach (RoomState r in sim.State.Rooms) if (r.Def.Category == RoomCategory.Entrance) lobby = r;
            // The counter stands beside the lobby and the bay at the far end of the floor.
            RoomState counter = Place(sim, TestBlueprints.FoodCounter, 19, true);
            RoomState bay = Place(sim, TestBlueprints.Hydroponics, 2);
            Assert.Less(sim.FreightRoutes.Get(lobby, counter).Cost, sim.FreightRoutes.Get(bay, counter).Cost, "The lobby is the nearer source.");
            bay.Stock = bay.StockInside = 200f; sim.State.Economy.Goods.Made += 200f;
            TestTower.SetStock(sim, counter, 0f);
            TestTower.Run(sim, 2 * GameClock.TicksPerHour);
            Assert.Greater(counter.Stock, 0f);
            Assert.AreEqual(counter.Stock, counter.StockInside, 1e-3f, "All of it came from the bay.");

            // With the bay empty the counter is not left waiting: it buys outside.
            bay.Def.ProducePerHour = 0f;
            sim.State.Economy.Goods.Made -= bay.Stock; bay.Stock = bay.StockInside = 0f;
            TestTower.SetStock(sim, counter, 0f);
            TestTower.Run(sim, 2 * GameClock.TicksPerHour);
            Assert.Greater(counter.Stock, 0f);
            Assert.AreEqual(0f, counter.StockInside, 1e-3f);
            StressTests.AssertSane(sim);
        }

        /// <summary>
        /// The tables in Assets/Data/Csv win over the numbers in code when the game's data is written, and these tests run on the
        /// numbers in code. So a room the code makes a maker, a shelf or a freight point must be one in the table too: the table
        /// may tune the amount, but not leave it out. (The medical devices office once shipped making nothing this way.)
        /// </summary>
        [Test]
        public void TheShippedRoomTableAgreesWithTheCodeOnWhichRoomsHoldMakeAndMoveGoods()
        {
            string path = System.IO.Path.Combine(StressTests.ReferenceFolder(), "..", "..", "..", "Data", "Csv", "Rooms.csv");
            string[] lines = System.IO.File.ReadAllLines(path);
            string[] head = lines[0].Split(',');
            BlueprintDatabase blueprints = TestBlueprints.Build();
            int seen = 0;
            for (int i = 1; i < lines.Length; i++)
            {
                string[] cells = lines[i].Split(',');
                RoomDef def;
                if (cells.Length != head.Length || !blueprints.TryGetRoom(cells[0], out def)) continue;
                seen++;
                System.Func<string, string> cell = name => cells[System.Array.IndexOf(head, name)];
                System.Func<string, bool> positive = name => float.Parse(cell(name), System.Globalization.CultureInfo.InvariantCulture) > 0f;
                Assert.AreEqual(def.StockKind.ToString(), cell("StockKind"), cells[0] + " StockKind");
                Assert.AreEqual(def.InputKind.ToString(), cell("InputKind"), cells[0] + " InputKind");
                Assert.AreEqual(def.ExportsSurplus, cell("ExportsSurplus") == "true", cells[0] + " ExportsSurplus");
                Assert.AreEqual(def.StockCapacity > 0f, positive("StockCapacity"), cells[0] + " StockCapacity");
                Assert.AreEqual(def.ProducePerHour > 0f, positive("ProducePerHour"), cells[0] + " ProducePerHour");
                Assert.AreEqual(def.FreightPerHour > 0, positive("FreightPerHour"), cells[0] + " FreightPerHour");
                Assert.AreEqual(def.GoodsPerHour > 0f, positive("GoodsPerHour"), cells[0] + " GoodsPerHour");
                Assert.AreEqual(def.GoodsPerVisit > 0f, positive("GoodsPerVisit"), cells[0] + " GoodsPerVisit");
                Assert.AreEqual(def.InputCapacity > 0f, positive("InputCapacity"), cells[0] + " InputCapacity");
            }
            Assert.Greater(seen, 20);
        }

        [Test]
        public void OlderSavesGiveTheirMakersPartsAndASaveWithPartsOnTheWayCarriesOnTheSame()
        {
            foreach (string name in new[] { "M3GoodsTower.sav", "Format19SmallTower.sav", "Format13SmallTower.sav" })
            {
                TowerSim old; SaveHeader h; string e;
                Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), name)), TestBlueprints.Build(), out old, out h, out e), e);
                foreach (RoomState r in old.State.Rooms)
                    if (r.Def.NeedsInput && r.Occupancy == OccupancyState.Occupied) Assert.AreEqual(r.Def.InputCapacity, r.InputStock, name);
                StressTests.AssertSane(old);
                TestTower.Run(old, GameClock.TicksPerDay);
                StressTests.AssertSane(old);
            }

            TowerSim sim = Ground();
            RoomState maker = Place(sim, TestBlueprints.MedicalDevices, 2, true);
            SetInput(sim, maker, 0f);
            bool out_ = false;
            for (int i = 0; i < 2 * GameClock.TicksPerHour && !out_; i++)
            {
                sim.Tick();
                foreach (BatchState b in sim.State.Batches) out_ |= b.ForInput && b.Count > 0 && !b.Returning;
            }
            Assert.IsTrue(out_);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            TestTower.Run(sim, 3 * GameClock.TicksPerHour);
            TestTower.Run(loaded, 3 * GameClock.TicksPerHour);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
        }
    }
}
