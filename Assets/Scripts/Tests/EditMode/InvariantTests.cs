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
