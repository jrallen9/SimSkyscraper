using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Ways into the middle of the tower (Formulas.md 64): the elevated rail station on floors 5 to 30 and the air taxi deck
    /// from floor 20 up, and the skybridge on floors 15 to 60 (Formulas.md 65). Each is a second lobby for the floors around it. The floor ranges, costs and who rides an air taxi
    /// are first guesses of 25 December 2026, kept as numbers in the room rows.
    /// </summary>
    public sealed class MidTowerTests
    {
        private const int RailFloor = 12, DeckFloor = 22, BridgeFloor = 16;

        /// <summary>A lobby, an elevator to the floor, two offices on floor 1, two rooms on the floor (offices, or laboratories), and optionally an entrance beside those.</summary>
        private static TowerSim Tower(int floor, string entrance, out RoomState door, out RoomState high, string highRoom = null)
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.BuildRich());
            TestTower.BuildGround(sim);
            for (int f = 1; f <= floor; f++) TestTower.Do(sim, TestTower.UpperFloor(f));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, floor, 2));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 0, 0, 1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 4, 0, 1));
            TestTower.Do(sim, Command.PlaceRoom(highRoom ?? TestBlueprints.Office, 0, 0, floor));
            high = TestTower.LastRoom(sim);
            TestTower.Do(sim, Command.PlaceRoom(highRoom ?? TestBlueprints.Office, 4, 0, floor));
            door = null;
            if (entrance != null) { TestTower.Do(sim, Command.PlaceRoom(entrance, EntranceColumn(entrance), 0, floor)); door = TestTower.LastRoom(sim); }
            TestTower.OccupyAll(sim);
            return sim;
        }

        /// <summary>The first column of a four-cell bridge on the last cells of the floor, behind the elevator (Formulas.md 80).</summary>
        private const int BridgeColumn = TestTower.ElevatorColumn - 3;

        /// <summary>A skybridge stands at the east end of the floor; the other entrances stand beside the rooms.</summary>
        private static int EntranceColumn(string entrance) { return entrance == TestBlueprints.Skybridge ? BridgeColumn : 8; }

        /// <summary>Four more cells of floor past the east end on every level below this one, so floor there can be carried.</summary>
        private static void WingBelow(TowerSim sim, int floor)
        {
            for (int f = 0; f < floor; f++)
            {
                // Levels that already reach that far are left as they are.
                Command wing = Command.PlaceFloor(TestTower.ElevatorColumn + 1, 0, f, 4, 1);
                if (sim.Validate(wing) != RejectReason.CellsOccupied) TestTower.Do(sim, wing);
            }
        }

        private static void Days(TowerSim sim, int days) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        private static long Line(TowerSim sim, LedgerCategory c)
        {
            long sum = 0;
            foreach (LedgerDay d in sim.State.Economy.LedgerDays) sum += d.Amounts[(int)c];
            return sum;
        }

        [Test]
        public void EachConnectionIsAnEntranceForItsOwnBandOfFloorsAndIsEarnedThroughResearch()
        {
            RoomState rail, deck, high;
            TowerSim sim = Tower(RailFloor, TestBlueprints.ElevatedRail, out rail, out high);
            Assert.IsTrue(sim.Entrances.Contains(rail));
            Assert.AreEqual(RejectReason.WrongFloor, sim.Validate(Command.PlaceRoom(TestBlueprints.ElevatedRail, 8, 0, 0)), "The ground has the transit station.");
            Assert.AreEqual(RejectReason.WrongFloor, sim.Validate(Command.PlaceRoom(TestBlueprints.ElevatedRail, 8, 0, rail.Def.MinFloor - 1)));
            Assert.AreEqual(RejectReason.WrongFloor, sim.Validate(Command.PlaceRoom(TestBlueprints.ElevatedRail, 8, 0, rail.Def.MaxFloor + 1)), "The line does not run that high.");
            Assert.AreEqual(TestBlueprints.UnlockElevatedRail, rail.Def.UnlockId);
            Assert.IsTrue(rail.Def.UpkeepIsFixed);

            TowerSim tall = Tower(DeckFloor, TestBlueprints.AirTaxiDeck, out deck, out high);
            Assert.IsTrue(tall.Entrances.Contains(deck));
            Assert.AreEqual(RejectReason.WrongFloor, tall.Validate(Command.PlaceRoom(TestBlueprints.AirTaxiDeck, 16, 0, deck.Def.MinFloor - 1)));
            Assert.AreEqual(TestBlueprints.UnlockAirTaxi, deck.Def.UnlockId);
            Assert.IsTrue(deck.Def.UpkeepIsFixed);
            Days(sim, 2); Days(tall, 2);
            StressTests.AssertSane(sim);
            StressTests.AssertSane(tall);
        }

        [Test]
        public void TheMiddleFloorsFillByTrainAndTheirTripsGetShorter()
        {
            RoomState rail, high, none, far;
            TowerSim with = Tower(RailFloor, TestBlueprints.ElevatedRail, out rail, out high), without = Tower(RailFloor, null, out none, out far);
            int every = rail.Def.ArrivalEveryTicks, last = 0, came = 0;
            for (int t = 0; t < 5 * GameClock.TicksPerDay; t++)
            {
                long tick = with.State.Clock.Tick;
                with.Tick();
                int now = rail.PassedToday;
                if (now > last)
                {
                    Assert.AreEqual(0, (tick + 1) % every, "Nobody arrives between trains.");
                    Assert.LessOrEqual(now - last, rail.Def.ThroughputPerTick * every);
                    came += now - last;
                }
                last = now;
            }
            Days(without, 5);
            Assert.Greater(came, 0, "The offices beside the station are staffed through it.");
            Assert.AreEqual((long)came * rail.Def.FarePerUse, Line(with, LedgerCategory.TransitFares), "Everyone who rides in pays the fare.");
            Assert.IsTrue(high.HasTripStats && far.HasTripStats);
            Assert.Less(high.AvgTripTicks, far.AvgTripTicks, "The station is a lobby on their own floor.");
            StressTests.AssertSane(with);
        }

        [Test]
        public void AnAirTaxiDeckBringsProfessionalsAndResearchersAndLabsBesideItWorkBetter()
        {
            RoomState deck, lab, none, other;
            TowerSim with = Tower(DeckFloor, TestBlueprints.AirTaxiDeck, out deck, out lab, TestBlueprints.Laboratory);
            TowerSim without = Tower(DeckFloor, null, out none, out other, TestBlueprints.Laboratory);
            // Eight laboratories want more researchers than the lobby's reach holds, so both towers start short of them.
            foreach (TowerSim sim in new[] { with, without })
            {
                for (int f = DeckFloor - 3; f < DeckFloor; f++)
                    for (int c = 0; c <= 4; c += 4) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Laboratory, c, 0, f));
                TestTower.OccupyAll(sim);
            }
            Days(with, 4); Days(without, 4);
            SkillMarket[] a = with.State.Demand.Skills, b = without.State.Demand.Skills;
            BalanceDef balance = with.Balance;
            foreach (WorkerType type in new[] { WorkerType.Professional, WorkerType.Research })
            {
                int k = (int)type;
                float above = deck.Def.ArrivalSkillShare[k] - balance.OutsideSkillShare(type);
                Assert.Greater(above, 0f);
                Assert.Greater(a[k].Outside, b[k].Outside, type + ": more of them can come in.");
                // Never more than the deck's own pool holds, on top of the usual share of everyone who rides in.
                float usual = System.Math.Min(with.State.Demand.Labour.OutsideSupply, with.State.Demand.Labour.CommuteCapacity) * balance.OutsideSkillShare(type);
                Assert.LessOrEqual(a[k].Outside, usual + deck.Def.OutsideWorkerPool * above * (1f + balance.FreeTransitPoolGain) + 0.01f);
            }
            Assert.AreEqual(balance.OutsideSkillShare(WorkerType.Trades),
                            a[(int)WorkerType.Trades].Outside / System.Math.Max(1f, System.Math.Min(with.State.Demand.Labour.OutsideSupply, with.State.Demand.Labour.CommuteCapacity)), 0.001f, "A skill the deck does not carry keeps the usual share.");
            Assert.Greater(a[(int)WorkerType.Research].Output, b[(int)WorkerType.Research].Output, "Laboratories with nobody living in the tower are short of researchers; the deck brings them.");
            Assert.Greater(with.State.Research.Earned, without.State.Research.Earned);
            Assert.Greater(Line(with, LedgerCategory.TransitFares), 0L, "People land and pay.");
            Assert.AreEqual(0, Line(with, LedgerCategory.TransitFares) % deck.Def.FarePerUse, "Each landing pays the whole fare.");
            // A taxi seats four and lands every eighth tick, however many are waiting.
            int last = deck.PassedToday;
            for (int t = 0; t < GameClock.TicksPerDay; t++)
            {
                long tick = with.State.Clock.Tick;
                with.Tick();
                int now = deck.PassedToday;
                if (now > last)
                {
                    Assert.AreEqual(0, (tick + 1) % deck.Def.ArrivalEveryTicks, "Nobody lands between taxis.");
                    Assert.LessOrEqual(now - last, deck.Def.ArrivalSize);
                }
                last = now;
            }
            Assert.AreEqual(4, deck.Def.ArrivalBatch);
            Assert.AreEqual(0.5f, deck.Def.FlowPerTick, 0.0001f);
            StressTests.AssertSane(with);
        }

        [Test]
        public void ASkybridgeIsAFreeDoorOnTheUpperFloorsThatCountsAsSeveralForVisitors()
        {
            RoomState bridge, shop, none, other;
            TowerSim with = Tower(BridgeFloor, TestBlueprints.Skybridge, out bridge, out shop, TestBlueprints.FoodCounter);
            TowerSim without = Tower(BridgeFloor, null, out none, out other, TestBlueprints.FoodCounter);
            Assert.IsTrue(with.Entrances.Contains(bridge));
            Assert.AreEqual(RejectReason.WrongFloor, with.Validate(Command.PlaceRoom(TestBlueprints.Skybridge, 14, 0, bridge.Def.MinFloor - 1)));
            Assert.AreEqual(RejectReason.WrongFloor, with.Validate(Command.PlaceRoom(TestBlueprints.Skybridge, 14, 0, 0)));
            Assert.AreEqual(TestBlueprints.UnlockSkybridge, bridge.Def.UnlockId);
            Assert.IsTrue(bridge.Def.UpkeepIsFixed);
            Assert.AreEqual(0, bridge.Def.FarePerUse, "A walkway has no fare.");

            bool betweenTens = false;
            int last = 0;
            for (int t = 0; t < 4 * GameClock.TicksPerDay; t++)
            {
                long tick = with.State.Clock.Tick;
                with.Tick();
                if (bridge.PassedToday > last && (tick + 1) % 10 != 0) betweenTens = true;
                last = bridge.PassedToday;
            }
            Days(without, 4);
            Assert.IsTrue(betweenTens, "People walk across at any moment, not a train at a time.");
            Assert.AreEqual(0L, Line(with, LedgerCategory.TransitFares));

            // The lobby is one door; the bridge counts as VisitorDraw more (Formulas.md 16 and 65).
            float bonus = with.Balance.VisitorConnectionBonus;
            Assert.Greater(without.State.Visitors.PoolToday, 0f);
            Assert.AreEqual(with.State.Visitors.PoolToday / without.State.Visitors.PoolToday,
                            (1f + bonus * bridge.Def.VisitorDraw) * VisitorPeople(with) / VisitorPeople(without), 0.02f);
            Assert.Greater(with.State.Visitors.EnteredYesterday, without.State.Visitors.EnteredYesterday, "More shoppers come.");
            Assert.Greater(shop.VisitsYesterday, other.VisitsYesterday, "And the shops beside the bridge are busier for it.");
            StressTests.AssertSane(with);
        }

        /// <summary>Formulas.md 80: a bridge stands at an end of its floor and stays there, and a tower holds only so many.</summary>
        [Test]
        public void ASkybridgeNeedsAnEndOfItsFloorAndATowerHoldsOnlySoMany()
        {
            RoomState none, high;
            TowerSim sim = Tower(BridgeFloor + 4, null, out none, out high);
            int past = TestTower.ElevatorColumn + 1;
            RoomDef def; Assert.IsTrue(sim.Blueprints.TryGetRoom(TestBlueprints.Skybridge, out def));
            Assert.AreEqual(4, def.MaxPerTower);
            WingBelow(sim, BridgeFloor);

            // In the middle of a floor there is floor on both sides of it.
            Assert.AreEqual(RejectReason.NeedsOutsideEdge, sim.Validate(Command.PlaceRoom(TestBlueprints.Skybridge, 10, 0, BridgeFloor)));
            // On the last cells of the floor it faces out.
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Skybridge, BridgeColumn, 0, BridgeFloor));
            RoomState bridge = TestTower.LastRoom(sim);
            Assert.IsTrue(sim.Entrances.Contains(bridge));
            // Floor may not be laid past it, by a floor command or by a room that lays its own.
            Assert.AreEqual(RejectReason.ClosesOutsideEdge, sim.Validate(Command.PlaceFloor(past, 0, BridgeFloor, 2, 1)));
            Assert.AreEqual(RejectReason.ClosesOutsideEdge, sim.Validate(Command.PlaceFloor(past + 2, 0, BridgeFloor, 1, 1)), "Not even with a gap: the bridge has to reach the neighbour.");
            Assert.AreEqual(RejectReason.ClosesOutsideEdge, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, past, 0, BridgeFloor)));
            // Demolished, the end of the floor is free again.
            TestTower.Do(sim, Command.Demolish(bridge.Column, 0, BridgeFloor, def.Width, 1));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceFloor(past, 0, BridgeFloor, 2, 1)));

            // Four in a tower, each at the end of a floor of its own; the fifth is refused.
            for (int k = 0; k < def.MaxPerTower; k++) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Skybridge, BridgeColumn, 0, BridgeFloor + k));
            Assert.AreEqual(RejectReason.NoMoreAllowed, sim.Validate(Command.PlaceRoom(TestBlueprints.Skybridge, BridgeColumn, 0, BridgeFloor + 4)));
            TestTower.Do(sim, Command.Demolish(BridgeColumn, 0, BridgeFloor + 1, def.Width, 1));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceRoom(TestBlueprints.Skybridge, BridgeColumn, 0, BridgeFloor + 4)), "Taking one down frees a place.");
            StressTests.AssertSane(sim);
        }

        /// <summary>A save made before the rule may hold a bridge with floor on both sides. It stays, and floor can still be laid on its level.</summary>
        [Test]
        public void ABridgeWalledInBeforeTheRuleIsLeftAlone()
        {
            RoomState none, high;
            TowerSim sim = Tower(BridgeFloor, null, out none, out high);
            int past = TestTower.ElevatorColumn + 1;
            RoomDef def; Assert.IsTrue(sim.Blueprints.TryGetRoom(TestBlueprints.Skybridge, out def));
            WingBelow(sim, BridgeFloor);
            // Build it as an old save would hold it: placed at the end, then walled in with the rule switched off.
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Skybridge, BridgeColumn, 0, BridgeFloor));
            RoomState bridge = TestTower.LastRoom(sim);
            def.PlacementRules &= ~PlacementRules.OutsideEdge;
            TestTower.Do(sim, Command.PlaceFloor(past, 0, BridgeFloor, 2, 1));
            def.PlacementRules |= PlacementRules.OutsideEdge;
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceFloor(past + 2, 0, BridgeFloor, 2, 1)), "It cannot be closed twice.");
            Assert.IsTrue(sim.Entrances.Contains(bridge), "And it still works as a door.");
        }

        /// <summary>The part of the visitor pool that comes from the people in the tower, which a bridge changes only by filling rooms.</summary>
        private static float VisitorPeople(TowerSim sim)
        {
            BalanceDef b = sim.Balance;
            VisitorState v = sim.State.Visitors;
            bool workDay = sim.CurrentDayType == DayType.WorkDay;
            return b.VisitorBasePerDay + v.Residents * (workDay ? b.VisitorsPerResidentWorkDay : b.VisitorsPerResidentRestDay) + v.Workers * (workDay ? b.VisitorsPerWorkerWorkDay : b.VisitorsPerWorkerRestDay);
        }

        [Test]
        public void ASkybridgeBuiltTooEarlyIsACashProblemTheTowerRecoversFrom()
        {
            RoomState bridge, high, none, far;
            TowerSim with = Tower(BridgeFloor, TestBlueprints.Skybridge, out bridge, out high), without = Tower(BridgeFloor, null, out none, out far);
            Days(with, 1); Days(without, 1);
            long a0 = with.State.Economy.Balance, b0 = without.State.Economy.Balance;
            Days(with, 5); Days(without, 5);
            long withNet = (with.State.Economy.Balance - a0) / 5, withoutNet = (without.State.Economy.Balance - b0) / 5;
            Assert.Less(withNet, withoutNet - bridge.Def.BaseUpkeep / 2, "Four offices cannot carry a bridge: most of its upkeep is a plain loss.");
            foreach (RoomState room in with.State.Rooms) if (room.Def.Id == TestBlueprints.Office) Assert.AreEqual(OccupancyState.Occupied, room.Occupancy, "Nobody leaves over it.");
            TestTower.Do(with, Command.Demolish(bridge.Column, 0, BridgeFloor, bridge.Def.Width, 1));
            long c0 = with.State.Economy.Balance;
            Days(with, 3);
            Assert.Greater((with.State.Economy.Balance - c0) / 3, withNet + bridge.Def.BaseUpkeep / 2, "Without it the tower earns as before.");
        }

        [Test]
        public void AStationBuiltTooEarlyIsACashProblemTheTowerRecoversFrom()
        {
            RoomState rail, high, none, far;
            TowerSim with = Tower(RailFloor, TestBlueprints.ElevatedRail, out rail, out high), without = Tower(RailFloor, null, out none, out far);
            Days(with, 1); Days(without, 1);
            long a0 = with.State.Economy.Balance, b0 = without.State.Economy.Balance;
            Days(with, 5); Days(without, 5);
            long withNet = (with.State.Economy.Balance - a0) / 5, withoutNet = (without.State.Economy.Balance - b0) / 5;
            Assert.Less(withNet, withoutNet - rail.Def.BaseUpkeep / 2, "Four offices cannot carry a station: most of its upkeep is a plain loss.");
            foreach (RoomState room in with.State.Rooms) if (room.Def.Id == TestBlueprints.Office) Assert.AreEqual(OccupancyState.Occupied, room.Occupancy, "Nobody leaves over it.");
            TestTower.Do(with, Command.Demolish(8, 0, RailFloor, rail.Def.Width, 1));
            long c0 = with.State.Economy.Balance;
            Days(with, 3);
            Assert.Greater((with.State.Economy.Balance - c0) / 3, withNet + rail.Def.BaseUpkeep / 2, "Without it the tower earns as before.");
        }
    }
}
