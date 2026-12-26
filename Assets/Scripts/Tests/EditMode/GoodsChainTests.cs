using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Economy;
using Game.Simulation.Save;
using Game.Simulation.Tower;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// More goods (Formulas.md 84; Sprint3.md S3-07): parts made in the tower by a fabricator bay, a maker with two inputs
    /// (the vehicle office), and vehicles used in the tower by the air taxi deck. Two steps at most: bay, maker, user.
    /// </summary>
    public sealed class GoodsChainTests
    {
        private static long Line(TowerSim sim, LedgerCategory c)
        {
            long sum = 0;
            foreach (LedgerDay d in sim.State.Economy.LedgerDays) sum += d.Amounts[(int)c];
            return sum;
        }

        private static TowerSim Ground(BlueprintDatabase db = null)
        {
            TowerSim sim = TestTower.NewSim(1, db ?? TestBlueprints.Build());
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

        private static void SetInput(TowerSim sim, RoomState room, int slot, float units)
        {
            sim.State.Economy.Goods.Bought += units - room.InputStockOf(slot);
            room.AddInputStock(slot, units - room.InputStockOf(slot));
        }

        private static void Hours(TowerSim sim, int hours) { TestTower.Run(sim, hours * GameClock.TicksPerHour + 1); }

        [Test]
        public void TheFabricatorBayMakesPartsAndMakersTakeThemBeforeAnyFromOutsideAndPayTheTower()
        {
            TowerSim sim = Ground();
            BalanceDef b = sim.Balance;
            RoomState maker = Place(sim, TestBlueprints.MedicalDevices, 2, true);
            RoomState bay = Place(sim, TestBlueprints.Fabricator, 8);
            Assert.IsTrue(bay.Def.IsProducer);
            Assert.AreEqual(GoodsKind.Parts, bay.Def.StockKind);
            Assert.IsFalse(bay.Def.NeedsInput, "Two steps at most: what makes parts needs nothing made.");
            Assert.Less(b.InsidePrice(GoodsKind.Parts), b.OutsidePrice(GoodsKind.Parts));

            Hours(sim, 4);
            Assert.Greater(bay.Stock, 3f * bay.Def.ProducePerHour, "It makes parts every hour.");
            double boughtBefore = sim.State.Economy.Goods.Bought;
            SetInput(sim, maker, 0, 0f);
            boughtBefore = sim.State.Economy.Goods.Bought;
            long salesBefore = Line(sim, LedgerCategory.GoodsSales);
            float bayBefore = bay.Stock;
            bool fromBay = false;
            for (int t = 0; t < 6 * GameClock.TicksPerHour && maker.InputStock <= 0f; t++)
            {
                sim.Tick();
                foreach (BatchState batch in sim.State.Batches) if (batch.ForInput && batch.Count > 0 && batch.OriginRoomId == bay.Id) fromBay = true;
            }
            Assert.IsTrue(fromBay, "Porters carried parts from the bay.");
            Assert.Greater(maker.InputStock, 0f);
            Assert.AreEqual(boughtBefore, sim.State.Economy.Goods.Bought, 1e-3, "Nothing was bought outside while the bay had parts.");
            long paid = Line(sim, LedgerCategory.GoodsSales) - salesBefore;
            Assert.Greater(paid, 0, "The maker's payment comes to the tower.");
            Assert.AreEqual(0, paid % (long)(b.CartLoad * b.InsidePrice(GoodsKind.Parts)), "Whole carts at the tower's price.");
            Assert.AreEqual(paid, maker.GoodsCostToday, "And it is the maker's cost.");
            StressTests.AssertSane(sim);

            // The bay empty and switched off: the maker orders from outside again, as before the bay existed.
            TestTower.SetStock(sim, bay, 0f);
            bay.Def.ProducePerHour = 0f;
            SetInput(sim, maker, 0, 0f);
            double before = sim.State.Economy.Goods.Bought;
            Hours(sim, 5);
            Assert.Greater(sim.State.Economy.Goods.Bought, before, "With no parts in the tower they come from outside.");
            Assert.Greater(maker.InputStock, 0f);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void TheVehicleOfficeNeedsBothItsInputsAndUsesThemInStep()
        {
            TowerSim sim = Ground();
            RoomState maker = Place(sim, TestBlueprints.Automotive, 2, true);
            RoomDef def = maker.Def;
            Assert.AreEqual(2, def.InputCount);
            Assert.AreEqual(GoodsKind.Parts, def.InputKindOf(0));
            Assert.AreEqual(GoodsKind.General, def.InputKindOf(1));
            Assert.AreEqual(def.InputCapacity, maker.InputStock, "A new tenant arrives with both shelves full.");
            Assert.AreEqual(def.Input2Capacity, maker.InputStock2);

            Hours(sim, 2);
            Assert.Greater(maker.MadeToday, 0f);
            Assert.AreEqual(def.InputCapacity - maker.MadeToday * def.InputPerUnit, maker.InputStock, 1e-2f);
            Assert.AreEqual(def.Input2Capacity - maker.MadeToday * def.Input2PerUnit, maker.InputStock2, 1e-2f);

            // Plenty of parts and none of the other: nothing is made, and no parts are used up waiting.
            RoomState lobby = null;
            foreach (RoomState r in sim.State.Rooms) if (r.Def.Category == RoomCategory.Entrance) lobby = r;
            int carts = lobby.Def.FreightPerHour;
            lobby.Def.FreightPerHour = 0;
            SetInput(sim, maker, 0, def.InputCapacity);
            SetInput(sim, maker, 1, 0f);
            float stock = maker.Stock;
            Hours(sim, 3);
            Assert.AreEqual(stock, maker.Stock, 1e-3f, "Short of one input, nothing is made.");
            Assert.AreEqual(def.InputCapacity, maker.InputStock, 1e-3f);

            // Freight back: the second shelf is ordered for by itself and paid for at the price of its own kind.
            lobby.Def.FreightPerHour = carts;
            long cost = maker.GoodsCostToday;
            bool second = false;
            for (int t = 0; t < 6 * GameClock.TicksPerHour && maker.InputStock2 <= 0f; t++)
            {
                sim.Tick();
                foreach (BatchState batch in sim.State.Batches) if (batch.ForInput && batch.InputSlot == 1 && batch.Count > 0) second = true;
            }
            Assert.IsTrue(second);
            Assert.Greater(maker.InputStock2, 0f);
            Assert.Greater(maker.GoodsCostToday, cost);
            Hours(sim, 2);
            Assert.Greater(maker.Stock, stock, "With both again it makes vehicles.");
            StressTests.AssertSane(sim);
        }

        private static BlueprintDatabase WithGroundDeck()
        {
            BlueprintDatabase db = TestBlueprints.Build();
            RoomDef deck;
            Assert.IsTrue(db.TryGetRoom(TestBlueprints.AirTaxiDeck, out deck));
            deck.PlacementRules = PlacementRules.None;
            deck.MinFloor = 0;
            return db;
        }

        [Test]
        public void TheAirTaxiDeckUsesVehiclesFromTheTowersMakerAndFliesFewerWithout()
        {
            TowerSim sim = Ground(WithGroundDeck());
            BalanceDef b = sim.Balance;
            RoomState maker = Place(sim, TestBlueprints.Automotive, 2, true);
            RoomState deck = Place(sim, TestBlueprints.AirTaxiDeck, 8);
            RoomDef def = deck.Def;
            Assert.AreEqual(GoodsKind.Vehicles, def.StockKind);
            Assert.IsTrue(def.UsesGoods);

            // A new deck comes with its taxis. With none left it flies the short share, never nothing.
            Assert.AreEqual(def.StockCapacity, deck.Stock);
            TestTower.SetStock(sim, deck, 0f);
            int every = def.ArrivalEveryTicks;
            int low = 0;
            for (int t = 0; t < every; t++) { sim.Tick(); if (deck.ThroughputLeft > low) low = deck.ThroughputLeft; }
            Assert.AreEqual(System.Math.Max(1, (int)System.Math.Round(def.ArrivalBatch * b.FleetShortShare)), low);

            // The maker has vehicles on its shelf: the deck takes them before any from outside, and the tower pays for its fleet.
            TestTower.SetStock(sim, maker, 3f * b.CartLoad);
            maker.StockInside = maker.Stock;
            double bought = sim.State.Economy.Goods.Bought;
            Hours(sim, 4);
            Assert.Greater(deck.Stock, 0f, "Vehicles arrived.");
            Assert.AreEqual(bought, sim.State.Economy.Goods.Bought, 1e-3, "From the tower's own maker, not from outside.");
            long supplies = -Line(sim, LedgerCategory.FacilitySupplies);
            Assert.Greater(supplies, 0);
            Assert.AreEqual(0, supplies % (long)(b.CartLoad * b.VehiclesInsidePrice));

            TestTower.SetStock(sim, deck, def.StockCapacity);
            int full = 0;
            for (int t = 0; t < every; t++) { sim.Tick(); if (deck.ThroughputLeft > full) full = deck.ThroughputLeft; }
            Assert.AreEqual(def.ArrivalBatch, full, "With its fleet it flies in full.");

            // It uses them up by the hour.
            float before = deck.Stock;
            Hours(sim, 5);
            Assert.AreEqual(before - 5f * def.GoodsPerHour, deck.Stock, 0.25f, "A fifth of a vehicle an hour.");
            StressTests.AssertSane(sim);
        }

        [Test]
        public void WithNoMakerTheDecksVehiclesComeFromOutsideAtTheOutsidePrice()
        {
            TowerSim sim = Ground(WithGroundDeck());
            BalanceDef b = sim.Balance;
            RoomState deck = Place(sim, TestBlueprints.AirTaxiDeck, 8);
            TestTower.SetStock(sim, deck, 0f);
            double bought = sim.State.Economy.Goods.Bought;
            Hours(sim, 4);
            Assert.Greater(deck.Stock, 0f);
            Assert.Greater(sim.State.Economy.Goods.Bought, bought);
            Assert.Greater(b.VehiclesOutsidePrice, b.VehiclesInsidePrice);
            Assert.Greater(-Line(sim, LedgerCategory.FacilitySupplies), 0);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void TheChainAddsUpAndComesThroughASave()
        {
            TowerSim sim = Ground(WithGroundDeck());
            Place(sim, TestBlueprints.Automotive, 2, true);
            Place(sim, TestBlueprints.MedicalDevices, 6, true);
            Place(sim, TestBlueprints.Fabricator, 10);
            RoomState deck = Place(sim, TestBlueprints.AirTaxiDeck, 14);
            TestTower.Run(sim, 3 * GameClock.TicksPerDay + 7 * GameClock.TicksPerHour);
            string problem;
            Assert.IsTrue(sim.CheckGoodsConservation(out problem), problem);
            Assert.Greater(deck.Stock, 0f);

            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "test", "", ""), WithGroundDeck(), out loaded, out header, out error), error);
            foreach (RoomState r in sim.State.Rooms)
            {
                RoomState again = loaded.FindRoom(r.Id);
                Assert.AreEqual(r.InputStock2, again.InputStock2);
                Assert.AreEqual(r.InputOnOrder2, again.InputOnOrder2);
            }
            TestTower.Run(sim, 2 * GameClock.TicksPerDay); TestTower.Run(loaded, 2 * GameClock.TicksPerDay);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            Assert.IsTrue(loaded.CheckGoodsConservation(out problem), problem);
            StressTests.AssertSane(sim);
        }

        /// <summary>
        /// Writes the reference save of format 38: the format 37 tower two hours later, written when 38 was the newest format. Run on purpose, once:
        /// dotnet test Tools/Headless/Game.Tests --filter WriteTheFormat38ReferenceSave
        /// </summary>
        [Test, Explicit("Writes a file into the repository.")]
        public void WriteTheFormat38ReferenceSave()
        {
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format37SmallTower.sav")), TestBlueprints.Build(), out sim, out header, out error), error);
            TestTower.Run(sim, 2 * GameClock.TicksPerHour);
            SaveCodec.WriteFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format38SmallTower.sav"), SaveCodec.Save(sim, "0.5.0", "Format 38 small tower", "2026-12-26T00:00:00Z"));
        }

        [Test]
        public void AVehicleOfficeAndADeckFromAnEarlierSaveStartWithAFullSecondShelfAndFleet()
        {
            TowerSim sim = Ground(WithGroundDeck());
            RoomState maker = Place(sim, TestBlueprints.Automotive, 2, true);
            RoomState deck = Place(sim, TestBlueprints.AirTaxiDeck, 8);
            SetInput(sim, maker, 1, 0f);
            TestTower.SetStock(sim, deck, 0f);
            // As a save from before the second shelf and the fleet existed: it carries no mark, whatever its format number.
            sim.State.GoodsRules = 0;
            string json = SaveCodec.Save(sim, "test", "", "");
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(json, WithGroundDeck(), out loaded, out header, out error), error);
            Assert.AreEqual(1, loaded.State.GoodsRules);
            Assert.AreEqual(maker.Def.Input2Capacity, loaded.FindRoom(maker.Id).InputStock2);
            Assert.AreEqual(deck.Def.StockCapacity, loaded.FindRoom(deck.Id).Stock);
            string problem;
            Assert.IsTrue(loaded.CheckGoodsConservation(out problem), problem);

            // Saved again and loaded again, nothing is filled a second time.
            SetInput(loaded, loaded.FindRoom(maker.Id), 1, 0f);
            TowerSim twice;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(loaded, "test", "", ""), WithGroundDeck(), out twice, out header, out error), error);
            Assert.AreEqual(0f, twice.FindRoom(maker.Id).InputStock2);
        }
    }
}
