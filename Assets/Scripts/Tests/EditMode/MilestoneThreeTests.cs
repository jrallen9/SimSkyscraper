using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Fields;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// The last pieces of milestone 3 (Formulas.md 42): the sanitation room and the waste disposal fee, the freight elevator,
    /// the stock overlay, the turn of the outside cycle, and the two balance runs the milestone closes on.
    /// </summary>
    public sealed class MilestoneThreeTests
    {
        private static long Line(TowerSim sim, LedgerCategory c)
        {
            long sum = 0;
            foreach (LedgerDay d in sim.State.Economy.LedgerDays) sum += d.Amounts[(int)c];
            return sum;
        }

        private static void AddWaste(TowerSim sim, RoomState room, float units)
        {
            room.Waste += units;
            sim.State.Economy.Goods.WasteMade += units;
        }

        /// <summary>A let food counter on the ground floor with full shelves (so nothing is ordered) and waste waiting.</summary>
        private static TowerSim DirtyShop(out RoomState shop, float waste)
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.FoodCounter, 2, 0, 0));
            shop = TestTower.LastRoom(sim);
            TestTower.SetStock(sim, shop, shop.Def.StockCapacity);
            AddWaste(sim, shop, waste);
            return sim;
        }

        [Test]
        public void WasteThatLeavesThroughTheLobbyCostsTheDisposalFee()
        {
            RoomState shop;
            TowerSim sim = DirtyShop(out shop, 40f);
            TestTower.Occupy(sim, shop);
            TestTower.SetStock(sim, shop, 0f); // empty shelves: carts come, and take the waste out with them
            double hauledBefore = sim.State.Economy.Goods.WasteHauled;
            TestTower.Run(sim, 4 * GameClock.TicksPerHour);
            double hauled = sim.State.Economy.Goods.WasteHauled - hauledBefore;
            Assert.Greater(hauled, 20.0, "The delivery carts took waste out.");
            Assert.AreEqual(-(long)System.Math.Round(hauled * sim.Balance.WasteDisposalFee), Line(sim, LedgerCategory.WasteDisposal), 2, "Each unit that left cost the fee.");
            StressTests.AssertSane(sim);
        }

        [Test]
        public void ASanitationRoomFetchesWasteWithItsOwnCartsAndNoFeeIsPaid()
        {
            RoomState shop;
            TowerSim sim = DirtyShop(out shop, 70f);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Sanitation, 12, 0, 0));
            bool collecting = false;
            for (int i = 0; i < 3 * GameClock.TicksPerHour; i++)
            {
                sim.Tick();
                foreach (BatchState b in sim.State.Batches)
                    if (b.Collecting && b.Count > 0)
                    {
                        collecting = true;
                        Assert.AreEqual(VisitorState.FreightCohort, b.CohortRoomId, "They are porters, walking the floor like any others.");
                    }
            }
            Assert.IsTrue(collecting, "Collection carts were seen on their way.");
            Assert.Less(shop.Waste, 0.5f * sim.Balance.CartLoad, "The shop is clean, without a delivery having come.");
            Assert.AreEqual(0f, shop.WasteOnCall, 1e-3f);
            Assert.LessOrEqual(shop.Stock, shop.Def.StockCapacity, "They brought no goods.");
            Assert.AreEqual(0f, shop.OnOrder);
            Assert.AreEqual(0, Line(sim, LedgerCategory.WasteDisposal), "Waste dealt with in the tower costs no fee.");
            Assert.GreaterOrEqual(sim.State.Economy.Goods.WasteHauled, 60.0);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void NothingIsFetchedWithoutARouteAndASmallSanitationRoomTakesHoursOverALot()
        {
            RoomState shop;
            TowerSim sim = DirtyShop(out shop, 70f);
            TestTower.Do(sim, TestTower.UpperFloor(1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Sanitation, 12, 0, 1)); // no stairs or elevator up to it
            TestTower.Run(sim, 3 * GameClock.TicksPerHour);
            Assert.GreaterOrEqual(shop.Waste, 70f, "No route, no collection.");
            Assert.AreEqual(0f, shop.WasteOnCall);

            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, 20, 0, 0, 1));
            AddWaste(sim, shop, 400f);
            float before = shop.Waste;
            TestTower.Run(sim, GameClock.TicksPerHour + 30);
            RoomDef sanitation; sim.Blueprints.TryGetRoom(TestBlueprints.Sanitation, out sanitation);
            float perHour = sanitation.WasteCartsPerHour * sim.Balance.CartLoad;
            Assert.Greater(shop.Waste, before - 2f * perHour - 1f, "It sends only so many carts an hour.");
            Assert.Less(shop.Waste, before - 1f, "With a route the carts come.");
            TestTower.Run(sim, 6 * GameClock.TicksPerHour);
            Assert.Less(shop.Waste, 0.5f * sim.Balance.CartLoad);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void ASaveTakenWhileCollectionCartsAreOutLoadsAndCarriesOnTheSame()
        {
            RoomState shop;
            TowerSim sim = DirtyShop(out shop, 70f);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Sanitation, 16, 0, 0));
            bool out_ = false;
            for (int i = 0; i < 2 * GameClock.TicksPerHour && !out_; i++)
            {
                sim.Tick();
                foreach (BatchState b in sim.State.Batches) out_ |= b.Collecting && b.Count > 0 && !b.Returning;
            }
            Assert.IsTrue(out_);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            TestTower.Run(sim, 3 * GameClock.TicksPerHour);
            TestTower.Run(loaded, 3 * GameClock.TicksPerHour);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            StressTests.AssertSane(loaded);
        }

        [Test]
        public void PortersWhoSplitAtACarKeepTheirLoadAndShareTheWasteBetweenThem()
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            TestTower.BuildGround(sim);
            var whole = new BatchState { Id = sim.State.NextBatchId++, Count = 8, CohortRoomId = VisitorState.FreightCohort, InsideShare = 0.75f, Collecting = true, Waste = 80f };
            sim.AddBatch(whole);
            BatchState part = Game.Simulation.Transport.Trips.Split(sim, whole, 2);
            Assert.AreEqual(0.75f, part.InsideShare);
            Assert.IsTrue(part.Collecting);
            Assert.AreEqual(20f, part.Waste, 1e-4f);
            Assert.AreEqual(60f, whole.Waste, 1e-4f);
        }

        [Test]
        public void TheFreightElevatorCarriesGoodsOnlyAndThreeTimesAServiceCar()
        {
            BlueprintDatabase blueprints = TestBlueprints.Build();
            TransportDef freight, service;
            blueprints.TryGetTransport(TestBlueprints.FreightElevator, out freight); blueprints.TryGetTransport(TestBlueprints.ServiceElevator, out service);
            Assert.IsTrue(freight.ServiceOnly);
            Assert.GreaterOrEqual(freight.CarCapacity, 3 * service.CarCapacity);
            Assert.Greater(freight.UpkeepBase, service.UpkeepBase);

            TowerSim sim = TestTower.NewSim(1, blueprints);
            TestTower.BuildGround(sim);
            for (int f = 1; f <= 5; f++) TestTower.Do(sim, TestTower.UpperFloor(f));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.FreightElevator, 21, 0, 0, 5, 1));
            int id = sim.State.Transports[sim.State.Transports.Count - 1].Id;
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.FoodCounter, 2, 0, 5));
            RoomState shop = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, shop);
            TestTower.SetStock(sim, shop, 0f);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Apartment, 8, 0, 5));
            RoomState home = TestTower.LastRoom(sim);
            bool porters = false, people = false;
            for (int i = 0; i < 6 * GameClock.TicksPerHour; i++)
            {
                sim.Tick();
                foreach (BatchState b in sim.State.Batches)
                {
                    if (b.Count <= 0 || b.LegIndex >= b.Legs.Count || b.Legs[b.LegIndex].Kind != LegKind.Ride || b.Legs[b.LegIndex].TransportId != id) continue;
                    if (b.CohortRoomId == VisitorState.FreightCohort) porters = true; else people = true;
                }
            }
            Assert.IsTrue(porters, "Porters rode it.");
            Assert.IsFalse(people, "People did not.");
            Assert.Greater(shop.Stock, 0f, "The goods arrived by the freight elevator.");
            Assert.AreEqual(OccupancyState.Vacant, home.Occupancy, "It does not make a floor reachable for people: nobody moved in.");
        }

        [Test]
        public void TheStockOverlayShowsHowFullEachShelfIsAndNothingElsewhere()
        {
            RoomState shop;
            TowerSim sim = DirtyShop(out shop, 0f);
            TestTower.SetStock(sim, shop, 0.25f * shop.Def.StockCapacity);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Apartment, 12, 0, 0));
            FieldLayer layer = sim.GetLayer(FieldLayerId.Stock);
            for (int c = 0; c < shop.Width; c++)
            {
                Assert.IsTrue(layer.Valid[layer.Index(shop.Column + c, 0)]);
                Assert.AreEqual(0.25f, layer.Values[layer.Index(shop.Column + c, 0)], 1e-4f);
            }
            Assert.IsFalse(layer.Valid[layer.Index(12, 0)], "A home holds no goods.");
            TestTower.SetStock(sim, shop, shop.Def.StockCapacity);
            Assert.AreEqual(1f, sim.GetLayer(FieldLayerId.Stock).Values[layer.Index(shop.Column, 0)], 1e-4f);
        }

        [Test]
        public void TheTurnOfTheOutsideCycleIsAnnouncedFromTheForecastDaysAhead()
        {
            TowerSim sim = TestTower.NewSim(3, TestBlueprints.Build());
            TestTower.BuildGround(sim);
            OutsideEconomy o = sim.State.Economy.Outside;
            int down = 0, up = 0, quiet = 0;
            for (int day = 0; day < 150; day++)
            {
                TestTower.Run(sim, GameClock.TicksPerDay);
                if (!o.Valid) continue;
                if (day + 1 + sim.Balance.ForecastDays < (int)sim.Balance.CycleQuietDays) { Assert.AreEqual(0, o.TurnInDays, "Nothing turns while the outside is quiet."); quiet++; }
                if (o.TurnInDays == 0) continue;
                Assert.LessOrEqual(o.TurnInDays, o.Forecast.Length);
                float then = o.Forecast[o.TurnInDays - 1];
                Assert.Greater(System.Math.Abs(then), sim.Balance.CycleTurnDeadband + o.ForecastBand[o.TurnInDays - 1]);
                float truth = Game.Simulation.Economy.OutsideCycleModel.Value(sim, o.Day + o.TurnInDays);
                Assert.AreEqual(o.TurnIsDown, truth < 0f, "Clear of the forecast's own error, so the turn is real.");
                if (o.TurnIsDown) { Assert.GreaterOrEqual(o.Cycle, 0f); Assert.Less(then, 0f); down++; }
                else { Assert.Less(o.Cycle, 0f); Assert.Greater(then, 0f); up++; }
            }
            Assert.GreaterOrEqual(quiet, 0);
            Assert.Greater(down, 0, "A slump was announced.");
            Assert.Greater(up, 0, "A recovery was announced.");
        }

        [Test]
        public void ATowerThatImportsEverythingAndOneThatMakesSomeGoodsAreBothViableWithDifferentCosts()
        {
            TuningMeasurement.Grown import = TuningMeasurement.Grow(7, 30, true, null, true);
            TuningMeasurement.Grown makes = TuningMeasurement.Grow(7, 30, true, null, false);
            foreach (TuningMeasurement.Grown g in new[] { import, makes })
            {
                TowerSim sim = g.Sim;
                Assert.Greater(sim.State.Economy.Balance, 0, "Solvent after a month.");
                long net = 0;
                for (int day = 25; day < 30; day++) net += TuningMeasurement.Net(sim, day, false);
                Assert.Greater(net, 0, "And earning more than it costs to run.");
                int leaving = 0;
                foreach (RoomState r in sim.State.Rooms) if (r.Occupancy == OccupancyState.MovingOut) leaving++;
                Assert.Less(leaving, sim.State.Rooms.Count / 10);
                Assert.Greater(g.Shops, 5);
            }
            Assert.IsFalse(import.Bay || import.Sanitation);
            Assert.IsTrue(makes.Bay && makes.Sanitation, "The second tower built a growing bay and a sanitation room.");
            GoodsLedger a = import.Sim.State.Economy.Goods, b = makes.Sim.State.Economy.Goods;
            // Both make devices in their medical offices (Formulas.md 43); only the second grows general goods.
            Assert.Greater(b.Made - a.Made, 3000.0, "It grew a real amount of its own food.");
            Assert.Less(b.Bought, a.Bought);
            // Different books: goods income and more upkeep on one side, a bigger disposal bill on the other.
            Assert.AreEqual(0, Line(import.Sim, LedgerCategory.GoodsSales));
            Assert.Greater(Line(makes.Sim, LedgerCategory.GoodsSales), 0);
            Assert.Less(Line(import.Sim, LedgerCategory.WasteDisposal), 2 * Line(makes.Sim, LedgerCategory.WasteDisposal), "The importer pays at least twice the disposal bill.");
            long upkeepImport = TuningMeasurement.Line(import.Sim, 29, LedgerCategory.Upkeep), upkeepMakes = TuningMeasurement.Line(makes.Sim, 29, LedgerCategory.Upkeep);
            Assert.AreNotEqual(upkeepImport, upkeepMakes);
        }

        /// <summary>
        /// The tuning of Formulas.md 47: the same importing tower, once left alone and once given a growing bay and a sanitation
        /// room on a new floor, so that no rent room is displaced. The two rooms must earn their cost back in about a month from
        /// food sold to the tower's shops and the disposal fees saved, and the importing tower must stay comfortably profitable.
        /// </summary>
        [Test]
        public void AGrowingBayAndASanitationRoomAddedToAnImportingTowerPayForThemselvesInAboutAMonth()
        {
            long[] gained = new long[2];
            long cost = 0, importerNet = 0;
            for (int variant = 0; variant < 2; variant++)
            {
                TuningMeasurement.Grown g = TuningMeasurement.Grow(7, 20, true, null, true);
                TowerSim sim = g.Sim;
                // The two towers are compared to the ripple, so the chance of a fire in one and not the other is taken out (Formulas.md 83).
                sim.Balance.IncidentStartDay = -1;
                int top = TuningMeasurement.AddTopFloor(g);
                long before = sim.State.Economy.Balance;
                if (variant == 1)
                {
                    TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Hydroponics, 2, 0, top));
                    TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Sanitation, 10, 0, top));
                    cost = before - sim.State.Economy.Balance;
                }
                TestTower.Run(sim, 20 * GameClock.TicksPerDay);
                gained[variant] = sim.State.Economy.Balance - before;
                if (variant == 0) for (int day = 35; day < 40; day++) importerNet += TuningMeasurement.Net(sim, day, false);
                StressTests.AssertSane(sim);
            }
            Assert.Greater(cost, 0);
            long earned = gained[1] + cost - gained[0];
            TestContext.WriteLine("Two goods rooms cost " + cost + " and earned " + earned + " more than importing over 20 days.");
            Assert.Greater(earned, cost * 20 / 35, "They pay back within 35 days.");
            Assert.Less(earned, cost * 20 / 8, "And not so fast that importing is a mistake.");
            Assert.Greater(importerNet, 0, "The importing tower still earns more than it costs to run.");
            Assert.Greater(gained[0], 15 * cost, "Importing everything stays a sound way to run a tower.");
        }

        private const string ReferenceSave = "M3GoodsTower.sav";

        /// <summary>
        /// Writes the milestone 3 reference save: a tower grown from nothing on the shipped numbers, seed 7, that makes some of its
        /// goods and deals with its own waste, at midday on day 31. Run by hand, once, never as part of the suite:
        /// dotnet test Tools/Headless/Game.Tests --filter WriteTheMilestoneThreeReferenceSave
        /// </summary>
        [Test, Explicit]
        public void WriteTheMilestoneThreeReferenceSave()
        {
            TuningMeasurement.Grown g = TuningMeasurement.Grow(7, 30, true, null, false);
            TestTower.Run(g.Sim, 12 * GameClock.TicksPerHour - 6);
            string folder = StressTests.ReferenceFolder();
            Assert.IsNotNull(folder);
            SaveCodec.WriteFile(System.IO.Path.Combine(folder, ReferenceSave), SaveCodec.Save(g.Sim, "0.3.0", "Milestone 3 goods tower", "2026-12-25T00:00:00Z"));
        }

        [Test]
        public void TheMilestoneThreeReferenceSaveStillLoadsAndRuns()
        {
            string folder = StressTests.ReferenceFolder();
            Assert.IsNotNull(folder, "Assets/Scripts/Tests/ReferenceSaves was not found.");
            string path = System.IO.Path.Combine(folder, ReferenceSave);
            Assert.IsTrue(System.IO.File.Exists(path), path + " is missing.");
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(path), TestBlueprints.Build(), out sim, out header, out error), error);
            Assert.AreEqual(18, header.SaveFormatVersion, "The reference save is the format 18 fixture.");
            Assert.AreEqual(30, sim.CurrentDay);
            var kinds = new HashSet<string>();
            foreach (RoomState r in sim.State.Rooms) kinds.Add(r.Def.Id);
            foreach (string id in new[] { TestBlueprints.Storage, TestBlueprints.Hydroponics, TestBlueprints.Sanitation, TestBlueprints.Provisions, TestBlueprints.Lounge })
                Assert.IsTrue(kinds.Contains(id), "The tower has a " + id);
            Assert.Greater(sim.State.Economy.Goods.Made, 0.0);
            long before = sim.State.Economy.Balance;
            TestTower.Run(sim, 3 * GameClock.TicksPerDay);
            StressTests.AssertSane(sim);
            Assert.Greater(sim.State.Economy.Balance, before, "It still earns.");
        }
    }
}