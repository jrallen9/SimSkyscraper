using System.IO;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using Game.Simulation.Tower;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// The milestone 2 exit checks that look at a whole tower over weeks (Formulas.md section 14, invariants
    /// 6 to 8; Roadmap M2): no spiral when an elevator bank goes, recovery when it comes back, no snowball
    /// when the tower is left alone, the bad neighbour chain, and the milestone's reference save.
    /// All run on the shipped numbers.
    /// </summary>
    public class InvariantTests
    {
        private const string ReferenceSave = "M2LivingTower.sav";
        /// <summary>The share of let rooms that may empty within the grace period after a bank is lost (invariant 6).</summary>
        private const float MaxCascadeVacancyShare = 0.1f;

        private static void RunDays(TowerSim sim, int days)
        {
            for (int i = 0; i < days * GameClock.TicksPerDay; i++)
            {
                sim.Tick();
                if (i % 240 == 0) StressTests.AssertSane(sim);
            }
        }

        private static int Let(TowerSim sim)
        {
            int n = 0;
            foreach (RoomState r in sim.State.Rooms) if (r.Occupancy != OccupancyState.Vacant) n++;
            return n;
        }

        /// <summary>Over the let rooms above a floor: the ones a bank that starts there serves.</summary>
        private static float MeanSatisfaction(TowerSim sim, int aboveFloor)
        {
            float sum = 0f; int n = 0;
            foreach (RoomState r in sim.State.Rooms)
                if (r.Occupancy != OccupancyState.Vacant && r.Floor > aboveFloor) { sum += r.Satisfaction; n++; }
            return n > 0 ? sum / n : 0f;
        }

        [Test]
        public void LosingAnElevatorBankEmptiesFewRoomsWithinTheGracePeriodAndPuttingItBackRecovers()
        {
            TowerSim sim = SampleTowers.Build(SampleTower.Large, TestBlueprints.Build(), 7);
            RunDays(sim, 12);
            int letBefore = Let(sim);
            Assert.Greater(letBefore, 300);

            // The upper bank goes: the top fifteen floors are left with the stairs.
            TransportState upper = null;
            foreach (TransportState t in sim.State.Transports)
                if (t.Def.Kind == TransportKind.Elevator && t.BottomFloor > 0) upper = t;
            Assert.IsNotNull(upper);
            int column = upper.Column, bottom = upper.BottomFloor, top = upper.TopFloor, cars = upper.Cars.Count;
            string blueprint = upper.Def.Id;
            // The floors only this bank reaches: those above the top of the lower one.
            int lowerTop = 0;
            foreach (TransportState t in sim.State.Transports)
                if (t.Def.Kind == TransportKind.Elevator && t.BottomFloor == 0) lowerTop = t.TopFloor;
            Assert.Less(lowerTop, top);
            float satisfactionBefore = MeanSatisfaction(sim, lowerTop);
            int transports = sim.State.Transports.Count;
            TestTower.Do(sim, Command.Demolish(column, 0, top));
            int grace = (int)System.Math.Ceiling(sim.Balance.MoveOutGraceDays);
            RunDays(sim, grace);
            Assert.AreEqual(transports - 1, sim.State.Transports.Count, "The bank is gone.");
            Assert.Less(MeanSatisfaction(sim, lowerTop), satisfactionBefore - 0.01f, "Losing it is felt on the floors it served.");
            int emptied = letBefore - Let(sim);
            Assert.LessOrEqual(emptied, (int)(letBefore * MaxCascadeVacancyShare), "No instant spiral: " + emptied + " of " + letBefore + " rooms emptied in " + grace + " days.");

            // Back it goes, and the tower returns to where it was.
            TestTower.Do(sim, Command.PlaceTransport(blueprint, column, 0, bottom, top, cars));
            RunDays(sim, 24);
            Assert.AreEqual(satisfactionBefore, MeanSatisfaction(sim, lowerTop), 0.02f, "Recoverable: satisfaction on those floors returns to about where it started.");
            Assert.GreaterOrEqual(Let(sim), letBefore - (int)(letBefore * MaxCascadeVacancyShare));
        }

        [Test]
        public void ATowerLeftAloneEarnsNoFasterAsTimeGoesOnAndStaysSolvent()
        {
            TowerSim sim = SampleTowers.Build(SampleTower.Small, TestBlueprints.Build(), 7);
            long start = sim.State.Economy.Balance;
            // The first month holds the tier rises, which lift rent once; after that nothing is built and nothing should compound.
            RunDays(sim, 30);
            long at30 = sim.State.Economy.Balance;
            RunDays(sim, 30);
            long at60 = sim.State.Economy.Balance;
            RunDays(sim, 30);
            long at90 = sim.State.Economy.Balance;
            Assert.Greater(at30, start, "It started profitable.");
            Assert.Greater(at90, at60, "And it does not go insolvent.");
            Assert.LessOrEqual(at90 - at60, at60 - at30, "No snowball: the third month earns no more than the second (wear takes a little each day).");
        }

        [Test]
        public void ABadNeighbourCostsDesirabilityThenATierAndTheFixBringsBothBack()
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Apartment, 14, 0, 0));
            RoomState home = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, home);
            RunDays(sim, 30);
            Assert.AreEqual(1, home.TierIndex, "A quiet home by the lobby reaches the second tier in its first month.");
            float quietDesirability = home.Desirability;
            long quietRent = RentOn(sim, sim.CurrentDay - 1);

            // A food counter goes in on each side.
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.FoodCounter, 17, 0, 0));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.FoodCounter, 11, 0, 0));
            RunDays(sim, 3);
            Assert.Less(home.Desirability, quietDesirability - 0.05f, "First the desirability falls, within days.");
            Assert.AreEqual(1, home.TierIndex, "The tier holds while it does.");

            int dwell = sim.Balance.TierDwellDays, droppedAfter = -1;
            for (int day = 4; day <= 3 * dwell && droppedAfter < 0; day++)
            {
                RunDays(sim, 1);
                if (home.TierIndex == 0) droppedAfter = day;
            }
            Assert.Greater(droppedAfter, dwell, "Then the tier falls, and no sooner than the dwell after desirability crossed the line.");
            Assert.Less(home.Desirability, sim.Balance.TierDown_2);
            Assert.AreEqual(OccupancyState.Occupied, home.Occupancy, "Noise alone does not empty the room: it costs the better tenant, not the tenancy.");
            Assert.Greater(home.Satisfaction, sim.Balance.MoveOutThreshold);

            // The counters go, and the home climbs back.
            TestTower.Do(sim, Command.Demolish(17, 0, 0, 3, 1));
            TestTower.Do(sim, Command.Demolish(11, 0, 0, 3, 1));
            RunDays(sim, 3 * dwell);
            Assert.Greater(home.Desirability, sim.Balance.TierUp_1);
            Assert.AreEqual(1, home.TierIndex, "Recovered: the second tier is back once the neighbours are gone.");
            Assert.AreEqual(quietDesirability, home.Desirability, 0.03f);
            Assert.Greater(quietRent, 0);
        }

        [Test]
        public void RentPaysARoomBackInTenToThirtyDays()
        {
            // Slower than this and a new tower stalls once the starting money is spent; faster and money stops mattering.
            foreach (RoomDef def in TestBlueprints.Build().Rooms)
            {
                if (def.BaseRent <= 0) continue;
                float days = (float)def.BuildCost / (def.BaseRent - def.BaseUpkeep);
                Assert.That(days, Is.InRange(10f, 30f), def.Id + " pays back its build cost in " + days.ToString("F0") + " days at tier 1.");
            }
        }

        /// <summary>
        /// A player who spends everything: on the first morning a thirty-cell lobby floor with an elevator and stairs, then
        /// every hour the next room of the plan (a home, or an office when offices are wanted about as much) as soon as the
        /// balance covers it, a new floor whenever one fills.
        /// </summary>
        private static int RoomsOfASpendEverythingPlayer(TowerSim sim, int days)
        {
            const int width = 30, perFloor = 7;
            int floor = 0, slot = 3; // the ground floor starts after the lobby: columns 8 to 29 hold five more slots of four cells
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 0, width, 1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, 0, 0, 8));
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 1, width, 1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, 0, 0, 0, 1, 1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, 1, 0, 0, 1));
            int elevator = sim.State.Transports[0].Id;
            for (int tick = 0; tick < days * GameClock.TicksPerDay; tick++)
            {
                for (int tries = 0; tick % GameClock.TicksPerHour == 0 && tries < 40; tries++)
                {
                    if (slot >= perFloor)
                    {
                        // The next floor: its tile, the shaft and the stairs up to it, and another car every fourth floor.
                        if (floor + 1 >= 14) break;
                        int up = floor + 1;
                        if (up > 1)
                        {
                            Command[] steps = { Command.PlaceFloor(0, 0, up, width, 1), Command.ExtendTransport(elevator, up), Command.PlaceTransport(TestBlueprints.Stairs, 1, 0, up - 1, up) };
                            long cost = 3000000;
                            if (sim.State.Economy.Balance < cost) break;
                            foreach (Command step in steps) { sim.Enqueue(step); sim.ApplyPendingCommands(); }
                            if (up % 4 == 0) { sim.Enqueue(Command.AddTransportCars(elevator, 1)); sim.ApplyPendingCommands(); }
                        }
                        floor = up; slot = 0;
                    }
                    DemandState demand = sim.State.Demand;
                    string blueprint = demand.Workplace > demand.Residential - 0.25f ? TestBlueprints.Office : TestBlueprints.Apartment;
                    Command place = Command.PlaceRoom(blueprint, 2 + slot * 4, 0, floor);
                    RejectReason reason = sim.Validate(place);
                    if (reason == RejectReason.InsufficientFunds) break;
                    Assert.AreEqual(RejectReason.None, reason, "Room " + slot + " on floor " + floor);
                    sim.Enqueue(place);
                    sim.ApplyPendingCommands();
                    slot++;
                }
                sim.Tick();
            }
            StressTests.AssertSane(sim);
            int rooms = 0;
            foreach (RoomState r in sim.State.Rooms) if (r.Def.BaseRent > 0) rooms++;
            return rooms;
        }

        [Test]
        public void ANewTowerKeepsGrowingFromDayThreeToDayTen()
        {
            // The owner's playtest note of 24 December 2026: the game stalled here for want of money to build with.
            var early = new TowerSim(TestBlueprints.Build(), SimSettings.Default(7));
            var later = new TowerSim(TestBlueprints.Build(), SimSettings.Default(7));
            int atThree = RoomsOfASpendEverythingPlayer(early, 3), atTen = RoomsOfASpendEverythingPlayer(later, 10);
            Assert.Greater(atThree, 30, "The starting money builds a tower worth the name.");
            Assert.GreaterOrEqual(atTen - atThree, 21, "Rent alone adds three rooms a day or more through the first week (Formulas.md 38): " + atThree + " rooms on day 3, " + atTen + " on day 10.");
        }

        private static long RentOn(TowerSim sim, int day)
        {
            foreach (LedgerDay d in sim.State.Economy.LedgerDays) if (d.Day == day) return d.Amounts[(int)LedgerCategory.Rent];
            return 0;
        }

        /// <summary>
        /// Writes the milestone 2 reference save: the large test tower on the shipped numbers, seed 7, with a wing of
        /// service rooms, a garden and an escalator added, at midday on day 13.
        /// Run by hand, once, never as part of the suite:
        /// dotnet test Tools/Headless/Game.Tests --filter WriteTheMilestoneTwoReferenceSave
        /// </summary>
        [Test, Explicit]
        public void WriteTheMilestoneTwoReferenceSave()
        {
            TowerSim sim = SampleTowers.Build(SampleTower.Large, TestBlueprints.Build(), 7);
            // A ground-floor wing beside the tower with what the sample tower lacks: a garden, the three service rooms and an escalator.
            int edge = 0;
            foreach (RoomState r in sim.State.Rooms) if (r.Floor == 0 && r.Column + r.Width > edge) edge = r.Column + r.Width;
            TestTower.Do(sim, Command.PlaceFloor(edge, 0, 0, 20, 1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.SecurityPost, edge, 0, 0));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Clinic, edge + 3, 0, 0));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.MaintenanceBay, edge + 7, 0, 0));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Garden, edge + 10, 0, 0));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Escalator, edge + 17, 0, 0, 1));
            TestTower.Run(sim, 12 * GameClock.TicksPerDay + 12 * GameClock.TicksPerHour - 6);
            string folder = StressTests.ReferenceFolder();
            Assert.IsNotNull(folder);
            SaveCodec.WriteFile(Path.Combine(folder, ReferenceSave), SaveCodec.Save(sim, "0.2.0", "Milestone 2 living tower", "2026-12-24T00:00:00Z"));
        }

        [Test]
        public void TheMilestoneTwoReferenceSaveStillLoadsAndRuns()
        {
            string folder = StressTests.ReferenceFolder();
            Assert.IsNotNull(folder, "Assets/Scripts/Tests/ReferenceSaves was not found.");
            string path = Path.Combine(folder, ReferenceSave);
            Assert.IsTrue(File.Exists(path), path + " is missing.");
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(path), TestBlueprints.Build(), out sim, out header, out error), error);
            Assert.AreEqual(11, header.SaveFormatVersion, "The reference save is the format 11 fixture.");
            Assert.AreEqual(12, sim.CurrentDay);
            Assert.Greater(sim.State.Rooms.Count, 300);
            int tiered = 0, services = 0;
            foreach (RoomState r in sim.State.Rooms)
            {
                if (r.TierIndex > 0) tiered++;
                if (r.Def.ProvidesService) services++;
            }
            Assert.Greater(tiered, 0, "Tenant tiers came through.");
            Assert.AreEqual(3, services, "So did the three service rooms.");
            bool escalator = false, garden = false;
            foreach (TransportState t in sim.State.Transports) if (t.Def.Id == TestBlueprints.Escalator) escalator = true;
            foreach (RoomState r in sim.State.Rooms) if (r.BlueprintId == TestBlueprints.Garden && r.Reachable) garden = true;
            Assert.IsTrue(escalator, "And the escalator.");
            Assert.IsTrue(garden, "And the garden, in reach.");
            Assert.Greater(sim.State.Batches.Count, 0, "The save caught people mid-trip.");
            StressTests.AssertSane(sim);
            long balance = sim.State.Economy.Balance;
            RunDays(sim, 2);
            Assert.AreNotEqual(balance, sim.State.Economy.Balance);
        }
    }
}
