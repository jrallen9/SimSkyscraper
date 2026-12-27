using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// The owner's holdings (Formulas.md 69): pieces bought from the dealer's lots with the tower's money, paid for by the day
    /// while they are held, and sold again at the day's price less the spread.
    /// </summary>
    public sealed class EstateTests
    {
        private static TowerSim Tower(ulong seed = 1)
        {
            TowerSim sim = TestTower.NewSim(seed, TestBlueprints.Build());
            sim.State.Economy.Balance = 2000000000;
            return sim;
        }

        private static List<HoldingDef> Lots(TowerSim sim)
        {
            var lots = new List<HoldingDef>();
            sim.LotsToday(lots);
            return lots;
        }

        private static long LedgerToday(TowerSim sim, LedgerCategory line)
        {
            List<LedgerDay> days = sim.State.Economy.LedgerDays;
            return days.Count == 0 ? 0 : days[days.Count - 1].Amounts[(int)line];
        }

        [Test]
        public void TheDealerOffersACheapAMiddlingAndADearLotAndTheyChangeWithTheDay()
        {
            TowerSim sim = Tower();
            List<HoldingDef> lots = Lots(sim);
            Assert.AreEqual(sim.Balance.DealerLotsPerDay, lots.Count);
            for (int i = 1; i < lots.Count; i++) Assert.Greater(lots[i].BasePrice, lots[i - 1].BasePrice, "Each lot is from a dearer band than the one before.");
            Assert.LessOrEqual(lots[0].BasePrice, 11000000, "The first lot is from the cheapest third of the catalogue.");
            CollectionAssert.AreEqual(lots, Lots(sim), "The same day offers the same lots.");

            var seen = new HashSet<string>();
            for (int day = 0; day < 30; day++)
            {
                foreach (HoldingDef lot in Lots(sim)) seen.Add(lot.Id);
                TestTower.Run(sim, GameClock.TicksPerDay);
            }
            Assert.Greater(seen.Count, 15, "Over a month most of the catalogue comes up.");
            CollectionAssert.AreNotEqual(Lots(Tower(1)), Lots(Tower(2)), "Another tower's dealer has other lots.");
        }

        [Test]
        public void BuyingALotTakesItsPriceWithTheSpreadAndTheOwnerHoldsIt()
        {
            TowerSim sim = Tower();
            HoldingDef lot = Lots(sim)[0];
            long before = sim.State.Economy.Balance, worthBefore = sim.NetWorth;
            long price = sim.HoldingPrice(lot), buy = sim.HoldingBuyPrice(lot), sell = sim.HoldingSellPrice(lot);
            Assert.AreEqual(price * (1.0 + sim.Balance.DealerSpread), buy, 1.0);
            Assert.AreEqual(price * (1.0 - sim.Balance.DealerSpread), sell, 1.0);
            List<HoldingBought> bought = TestTower.Record<HoldingBought>(sim);

            TestTower.Do(sim, Command.BuyLot(lot.Id));

            Assert.IsTrue(sim.Holds(lot.Id));
            Assert.AreEqual(before - buy, sim.State.Economy.Balance);
            Assert.AreEqual(-buy, LedgerToday(sim, LedgerCategory.Holdings), "It is on the holdings line, apart from what the tower earns and spends.");
            Assert.AreEqual(1, bought.Count);
            Assert.AreEqual(buy, sim.State.Estate.Pieces[0].Paid);
            Assert.AreEqual(sell, sim.HoldingsSaleValue);
            Assert.AreEqual(worthBefore - (buy - sell), sim.NetWorth, "Net worth falls by the two spreads and no more.");
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.BuyLot(lot.Id)), "It cannot be bought twice.");
            Assert.AreEqual(sim.Balance.DealerLotsPerDay - 1, Lots(sim).Count, "Its place among today's lots stays empty.");
        }

        [Test]
        public void OnlyTodaysLotsCanBeBoughtAndOnlyWithTheMoney()
        {
            TowerSim sim = Tower();
            List<HoldingDef> lots = Lots(sim);
            HoldingDef notOffered = null;
            foreach (HoldingDef def in sim.Blueprints.Holdings) if (!lots.Contains(def)) { notOffered = def; break; }
            Assert.AreEqual(RejectReason.NotOffered, sim.Validate(Command.BuyLot(notOffered.Id)));
            Assert.AreEqual(RejectReason.UnknownTarget, sim.Validate(Command.BuyLot("holding.no_such_piece")));
            Assert.AreEqual(RejectReason.UnknownTarget, sim.Validate(Command.SellHolding(lots[0].Id)), "What is not held cannot be sold.");
            sim.State.Economy.Balance = sim.HoldingBuyPrice(lots[0]) - 1;
            Assert.AreEqual(RejectReason.InsufficientFunds, sim.Validate(Command.BuyLot(lots[0].Id)));
            sim.State.Economy.Balance = 2000000000;
            sim.State.Economy.Solvency.Status = SolvencyStatus.Receivership;
            Assert.AreEqual(RejectReason.Receivership, sim.Validate(Command.BuyLot(lots[0].Id)), "Nothing is bought while the lender is in.");
        }

        [Test]
        public void AHeldPieceCostsItsCarryingRateEveryDayAndNothingIsChargedForAnEmptyEstate()
        {
            TowerSim sim = Tower();
            TestTower.Run(sim, GameClock.TicksPerDay);
            Assert.AreEqual(0, LedgerToday(sim, LedgerCategory.Carrying));
            HoldingDef lot = Lots(sim)[2];
            TestTower.Do(sim, Command.BuyLot(lot.Id));
            List<DaySettled> settled = TestTower.Record<DaySettled>(sim);
            while (settled.Count == 0) sim.Tick();
            // The books close on the day's own price.
            long carry = sim.HoldingsCarryPerDay;
            double rate = lot.Class == HoldingClass.Art ? sim.Balance.ArtCarryPerDay : sim.Balance.LuxuryCarryPerDay;
            Assert.AreEqual(sim.HoldingPrice(lot) * rate, carry, 1.0);
            Assert.Greater(carry, 0);
            Assert.AreEqual(-carry, LedgerToday(sim, LedgerCategory.Carrying));
            StressTests.AssertSane(sim);
        }

        [Test]
        public void SellingReturnsTheDaysPriceLessTheSpreadAndARoundTripOnOneDayLosesBothSpreads()
        {
            TowerSim sim = Tower();
            HoldingDef lot = Lots(sim)[1];
            long start = sim.State.Economy.Balance;
            TestTower.Do(sim, Command.BuyLot(lot.Id));
            List<HoldingSold> sold = TestTower.Record<HoldingSold>(sim);
            TestTower.Do(sim, Command.SellHolding(lot.Id));
            Assert.IsFalse(sim.Holds(lot.Id));
            Assert.AreEqual(0, sim.HoldingsSaleValue);
            long lost = start - sim.State.Economy.Balance;
            Assert.AreEqual(sim.HoldingPrice(lot) * 2.0 * sim.Balance.DealerSpread, lost, 2.0);
            Assert.AreEqual(1, sold.Count);
            Assert.AreEqual(sold[0].Paid - lost, sold[0].Price);
            Assert.AreEqual(-lost, LedgerToday(sim, LedgerCategory.Holdings));
        }

        [Test]
        public void PricesStayWithinTheirWanderArtDriftsUpAndLuxuryGoodsDown()
        {
            TowerSim sim = Tower();
            BalanceDef b = sim.Balance;
            HoldingDef art = null, luxury = null;
            foreach (HoldingDef def in sim.Blueprints.Holdings) { if (def.Class == HoldingClass.Art) art = def; else luxury = def; }
            double artSum = 0, luxurySum = 0;
            const int Days = 400;
            for (int day = 0; day < Days; day++)
            {
                double a = sim.HoldingPrice(art) / (double)art.BasePrice, l = sim.HoldingPrice(luxury) / (double)luxury.BasePrice;
                double artDrift = System.Math.Pow(1.0 + b.ArtDriftPerDay, day), luxuryDrift = System.Math.Pow(1.0 - b.LuxuryFadePerDay, day);
                Assert.LessOrEqual(System.Math.Abs(a / artDrift - 1.0), b.ArtWander + b.ArtCycleBeta + 1e-3, "Day " + day);
                Assert.LessOrEqual(System.Math.Abs(l / luxuryDrift - 1.0), b.LuxuryWander + b.LuxuryCycleBeta + 1e-3, "Day " + day);
                if (day >= Days - 100) { artSum += a; luxurySum += l; }
                TestTower.Run(sim, GameClock.TicksPerDay);
            }
            Assert.Greater(artSum / 100, 1.02, "Art is worth more after a year.");
            Assert.Less(luxurySum / 100, 0.95, "Luxury goods are worth less.");
        }

        /// <summary>
        /// The guard on trading (specification section 5.5): even an owner who knows every future price, buying each lot on the
        /// day it comes up and selling at the best later day, does not make money once the spread and the carrying cost are paid.
        /// </summary>
        [Test]
        public void ATraderWhoKnowsTheFutureDoesNotComeOutAheadThroughTheOutsideDealer()
        {
            foreach (ulong seed in new ulong[] { 1, 7, 11 })
            {
                TowerSim sim = Tower(seed);
                const int Days = 240;
                var buyAt = new Dictionary<string, long[]>();
                var priceAt = new Dictionary<string, long[]>();
                foreach (HoldingDef def in sim.Blueprints.Holdings) { buyAt[def.Id] = new long[Days]; priceAt[def.Id] = new long[Days]; }
                var offered = new List<HoldingDef>[Days];
                for (int day = 0; day < Days; day++)
                {
                    offered[day] = Lots(sim);
                    foreach (HoldingDef def in sim.Blueprints.Holdings) { buyAt[def.Id][day] = sim.HoldingBuyPrice(def); priceAt[def.Id][day] = sim.HoldingPrice(def); }
                    TestTower.Run(sim, GameClock.TicksPerDay);
                }
                double best = double.MinValue;
                string bestTrade = "";
                for (int day = 0; day < Days; day++)
                    foreach (HoldingDef def in offered[day])
                    {
                        double rate = def.Class == HoldingClass.Art ? sim.Balance.ArtCarryPerDay : sim.Balance.LuxuryCarryPerDay;
                        double carried = 0;
                        for (int sell = day + 1; sell < Days; sell++)
                        {
                            carried += priceAt[def.Id][sell - 1] * rate;
                            double gain = (priceAt[def.Id][sell] * (1.0 - sim.Balance.DealerSpread) - buyAt[def.Id][day] - carried) / buyAt[def.Id][day];
                            if (gain > best) { best = gain; bestTrade = def.Id + " bought day " + day + " sold day " + sell; }
                        }
                    }
                Assert.Less(best, 0.0, "Seed " + seed + ": the best trade there was (" + bestTrade + ") still lost money.");
            }
        }

        [Test]
        public void HoldingsSurviveASaveAndAnOlderSaveHoldsNothing()
        {
            TowerSim sim = Tower();
            TestTower.Do(sim, Command.BuyLot(Lots(sim)[0].Id));
            TestTower.Run(sim, GameClock.TicksPerDay);
            TestTower.Do(sim, Command.BuyLot(Lots(sim)[1].Id));
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.5.0", "t", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            Assert.AreEqual(StateHasher.Hash(sim.State), StateHasher.Hash(loaded.State));
            Assert.AreEqual(2, loaded.State.Estate.Pieces.Count);
            Assert.AreEqual(sim.NetWorth, loaded.NetWorth);
            CollectionAssert.AreEqual(Lots(sim), Lots(loaded).ConvertAll(d => { HoldingDef same; sim.Blueprints.TryGetHolding(d.Id, out same); return same; }), "The loaded tower's dealer offers the same lots.");
            TestTower.Run(sim, 3 * GameClock.TicksPerDay);
            TestTower.Run(loaded, 3 * GameClock.TicksPerDay);
            Assert.AreEqual(StateHasher.Hash(sim.State), StateHasher.Hash(loaded.State), "And it runs on the same.");

            string path = System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format33SmallTower.sav");
            TowerSim older;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(path), TestBlueprints.Build(), out older, out header, out error), error);
            Assert.AreEqual(0, older.State.Estate.Pieces.Count);
            Assert.AreEqual(older.State.Economy.Balance - older.State.Economy.Solvency.Loan, older.NetWorth);
            foreach (LedgerDay day in older.State.Economy.LedgerDays) Assert.AreEqual((int)LedgerCategory.Count, day.Amounts.Length);
            TestTower.Run(older, GameClock.TicksPerDay);
            StressTests.AssertSane(older);
        }

        /// <summary>A tower with money, a floor ten storeys up, and the owner's rooms open to build.</summary>
        private static TowerSim TowerWithAHighFloor()
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.BuildRich());
            TestTower.BuildGround(sim);
            for (int floor = 1; floor <= 11; floor++) TestTower.Do(sim, TestTower.UpperFloor(floor));
            return sim;
        }

        /// <summary>Buys a named piece whatever the day's lots are, as a test may: it is added to the estate at today's buy price.</summary>
        private static HoldingDef Give(TowerSim sim, string id)
        {
            HoldingDef def;
            Assert.IsTrue(sim.Blueprints.TryGetHolding(id, out def), id);
            sim.State.Estate.Pieces.Add(new HeldPiece { Id = id, BoughtDay = sim.CurrentDay - 1, Paid = sim.HoldingBuyPrice(def) });
            return def;
        }

        [Test]
        public void TheResidenceIsOneToATowerAndWantsAHighFloor()
        {
            TowerSim sim = TowerWithAHighFloor();
            Assert.AreEqual(RejectReason.WrongFloor, sim.Validate(Command.PlaceRoom(TestBlueprints.OwnersResidence, 0, 0, 3)));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.OwnersResidence, 0, 0, 10));
            Assert.AreEqual(RejectReason.TooMany, sim.Validate(Command.PlaceRoom(TestBlueprints.OwnersResidence, 10, 0, 10)));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Gallery, 10, 0, 10));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Gallery, 16, 0, 10));
            RoomDef residence; sim.Blueprints.TryGetRoom(TestBlueprints.OwnersResidence, out residence);
            RoomDef gallery; sim.Blueprints.TryGetRoom(TestBlueprints.Gallery, out gallery);
            Assert.AreEqual(residence.ArtSlots + 2 * gallery.ArtSlots, sim.PlacesFor(HoldingClass.Art));
            Assert.AreEqual(residence.LuxurySlots, sim.PlacesFor(HoldingClass.Luxury));
            Assert.AreEqual(BuildGroup.Services, BuildMenu.GroupOf(residence));
        }

        [Test]
        public void StandingCountsOnlyWhatIsOnShowAndTheFinestPiecesTakeThePlaces()
        {
            TowerSim sim = TowerWithAHighFloor();
            HoldingDef cheap = Give(sim, "holding.tideline_study"), dear = Give(sim, "holding.old_shoreline");
            HoldingDef clock = Give(sim, "holding.tide_clock");
            Assert.AreEqual(0, sim.Standing, "With no room nothing is on show.");
            Assert.IsNull(sim.RoomShowing(dear));
            StringAssert.Contains("no room shows art", EstateText.Where(sim, dear));

            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.OwnersResidence, 0, 0, 10));
            RoomState residence = TestTower.LastRoom(sim);
            Assert.AreEqual(cheap.Prestige + dear.Prestige + clock.Prestige, sim.Standing);
            Assert.AreSame(residence, sim.RoomShowing(clock));
            var shown = new List<HoldingDef>();
            sim.ShownIn(residence, HoldingClass.Art, shown);
            CollectionAssert.AreEqual(new[] { dear, cheap }, shown, "The finer piece hangs first.");

            // A third and finer piece of art: the residence has two places, so the cheapest goes into storage.
            HoldingDef finest = Give(sim, "holding.commission_in_session");
            Assert.AreEqual(finest.Prestige + dear.Prestige + clock.Prestige, sim.Standing);
            Assert.IsNull(sim.RoomShowing(cheap));
            StringAssert.Contains("every place is taken", EstateText.Where(sim, cheap));
            long carryWithStorage = sim.HoldingsCarryPerDay;
            Assert.Greater(carryWithStorage, sim.HoldingCarry(finest) + sim.HoldingCarry(dear), "What is in storage is still paid for.");

            // A gallery gives it a wall again.
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Gallery, 10, 0, 10));
            RoomState gallery = TestTower.LastRoom(sim);
            Assert.AreSame(gallery, sim.RoomShowing(cheap));
            Assert.AreEqual(finest.Prestige + dear.Prestige + cheap.Prestige + clock.Prestige, sim.Standing);
            StringAssert.Contains("On show, floor 10", EstateText.Where(sim, cheap));

            // Demolishing the gallery destroys nothing: the piece goes back into storage and is still the owner's.
            TestTower.Do(sim, Command.Demolish(gallery.Column, 0, gallery.Floor, gallery.Width, 1));
            Assert.IsTrue(sim.Holds(cheap.Id));
            Assert.IsNull(sim.RoomShowing(cheap));
            Assert.AreEqual(carryWithStorage, sim.HoldingsCarryPerDay);
        }

        [Test]
        public void TheWindowsSayWhatIsHeldWhatItFetchesAndWhereItHangs()
        {
            TowerSim sim = TowerWithAHighFloor();
            StringAssert.Contains("No room shows anything yet", EstateText.Summary(sim));
            var lots = new List<HoldingDef>();
            sim.LotsToday(lots);
            Assert.IsNotEmpty(lots);
            string lot = EstateText.LotLine(sim, lots[0]);
            StringAssert.Contains(lots[0].Title, lot);
            StringAssert.Contains("Asked " + EstateText.Money(sim.HoldingBuyPrice(lots[0])), lot);

            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.OwnersResidence, 0, 0, 10));
            RoomState residence = TestTower.LastRoom(sim);
            HoldingDef dear = Give(sim, "holding.old_shoreline");
            StringAssert.Contains("Places on show: 2 for art, 8 for luxury goods", EstateText.Summary(sim));
            StringAssert.Contains("Standing " + dear.Prestige, EstateText.Summary(sim));
            string held = EstateText.HeldLine(sim, sim.State.Estate.Pieces[0], dear);
            StringAssert.Contains("a day ago", held);
            StringAssert.Contains("a loss of", held, "Sold at once, a piece loses the two spreads.");
            StringAssert.Contains("On show, floor 10", held);
            string room = EstateText.RoomLines(sim, residence, new List<HoldingDef>());
            StringAssert.Contains("Art: 1 of 2 places filled (" + dear.Title + ")", room);
            StringAssert.Contains("Luxury goods: 0 of 8 places filled", room);
            StringAssert.Contains("It looks sparse", room);
            Assert.IsTrue(BuildIcons.HasOwnIcon(TestBlueprints.OwnersResidence) && BuildIcons.HasOwnIcon(TestBlueprints.Gallery));
        }

        [Test]
        public void ARoomLooksFullerAsItFillsAndRanksFollowStanding()
        {
            Assert.AreEqual(0, Game.Simulation.Economy.EstateModel.Look(0, 6));
            Assert.AreEqual(1, Game.Simulation.Economy.EstateModel.Look(1, 6));
            Assert.AreEqual(2, Game.Simulation.Economy.EstateModel.Look(2, 6));
            Assert.AreEqual(3, Game.Simulation.Economy.EstateModel.Look(4, 6));
            Assert.AreEqual(3, Game.Simulation.Economy.EstateModel.Look(5, 6));
            Assert.AreEqual(4, Game.Simulation.Economy.EstateModel.Look(6, 6));
            Assert.AreEqual(0, Game.Simulation.Economy.EstateModel.Look(3, 0));

            TowerSim sim = TowerWithAHighFloor();
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Gallery, 0, 0, 10));
            RoomState gallery = TestTower.LastRoom(sim);
            Assert.AreEqual(0, sim.LookOf(gallery));
            Assert.AreEqual(0, sim.StandingRank);
            Assert.AreEqual("Charter holder", EstateText.RankName(sim.StandingRank));
            Assert.AreEqual(sim.Balance.StandingRank1, sim.NextRankAt);
            int last = 0, lastRank = 0;
            string[] art = { "holding.commission_in_session", "holding.shuttle_rising", "holding.last_dry_street", "holding.orbit_morning_side", "holding.old_shoreline", "holding.charter_clerk" };
            foreach (string id in art)
            {
                Give(sim, id);
                Assert.GreaterOrEqual(sim.LookOf(gallery), last);
                Assert.GreaterOrEqual(sim.StandingRank, lastRank);
                last = sim.LookOf(gallery); lastRank = sim.StandingRank;
            }
            Assert.AreEqual(4, sim.LookOf(gallery), "A full gallery is lavish.");
            Assert.AreEqual(300 + 240 + 180 + 135 + 100 + 75, sim.Standing);
            Assert.AreEqual(4, sim.StandingRank);
            StringAssert.StartsWith("Standing 1030: Grandee (Luminary at 1600)", EstateText.StandingLine(sim));
        }

        [Test]
        public void TheOwnersRoomsCostTheirUpkeepAndEarnNothing()
        {
            TowerSim sim = TowerWithAHighFloor();
            TestTower.Run(sim, GameClock.TicksPerDay);
            long upkeepBefore = LedgerToday(sim, LedgerCategory.Upkeep), rentBefore = LedgerToday(sim, LedgerCategory.Rent);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.OwnersResidence, 0, 0, 10));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Gallery, 10, 0, 10));
            TestTower.Run(sim, GameClock.TicksPerDay);
            Assert.AreEqual(rentBefore, LedgerToday(sim, LedgerCategory.Rent));
            Assert.LessOrEqual(LedgerToday(sim, LedgerCategory.Upkeep), upkeepBefore - 100000, "Sixty and forty thousand a day, used or not.");
            StressTests.AssertSane(sim);
        }

        /// <summary>
        /// Writes the reference save of format 34: the format 33 tower a few ticks later, holding two pieces. Run on purpose, once:
        /// dotnet test Tools/Headless/Game.Tests --filter WriteTheFormat34ReferenceSave
        /// </summary>
        [Test, Explicit("Writes a file into the repository.")]
        public void WriteTheFormat34ReferenceSave()
        {
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format33SmallTower.sav")), TestBlueprints.Build(), out sim, out header, out error), error);
            TestTower.Do(sim, Command.DebugAddCash(400000000));
            TestTower.Do(sim, Command.BuyLot(Lots(sim)[0].Id));
            TestTower.Do(sim, Command.BuyLot(Lots(sim)[0].Id));
            Assert.AreEqual(2, sim.State.Estate.Pieces.Count);
            SaveCodec.WriteFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format34SmallTower.sav"), SaveCodec.Save(sim, "0.5.0", "Format 34 small tower", "2026-12-26T00:00:00Z"));
        }

        [Test]
        public void TheFormat34ReferenceSaveHoldsTwoPiecesAndPaysForThem()
        {
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format34SmallTower.sav")), TestBlueprints.Build(), out sim, out header, out error), error);
            Assert.AreEqual(2, sim.State.Estate.Pieces.Count);
            Assert.Greater(sim.HoldingsSaleValue, 0);
            List<DaySettled> settled = TestTower.Record<DaySettled>(sim);
            while (settled.Count == 0) sim.Tick();
            Assert.Less(LedgerToday(sim, LedgerCategory.Carrying), 0);
        }

        [Test]
        public void TheShippedHoldingsTableAgreesWithTheCodeAndIsValid()
        {
            List<HoldingDef> coded = TestBlueprints.Holdings(), tabled = TestBlueprints.Holdings();
            Assert.IsEmpty(BlueprintValidator.ValidateHoldings(coded));
            string path = System.IO.Path.Combine(StressTests.ReferenceFolder(), "..", "..", "..", "Data", "Csv", "Holdings.csv");
            Assert.IsEmpty(BlueprintCsv.Apply(System.IO.File.ReadAllText(path), tabled, "Holdings.csv"));
            Assert.AreEqual(BlueprintCsv.Export(coded), BlueprintCsv.Export(tabled), "Holdings.csv differs from the code. Change both, or run AssetGen after deleting the table.");
            List<HoldingDef> bad = TestBlueprints.Holdings();
            bad[0].BasePrice = 0;
            bad[1].DisplayNameKey = "";
            bad[2].Id = bad[3].Id;
            Assert.AreEqual(3, BlueprintValidator.ValidateHoldings(bad).Count);
        }
    }
}
