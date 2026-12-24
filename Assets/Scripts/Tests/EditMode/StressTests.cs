using System;
using System.IO;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Milestone 1 stress test: a 15-floor tower of more than 60 rooms, built with the current
    /// building rules, left to run for a month. Also the reference save kept from this milestone,
    /// which every later build must still load (CLAUDE.md, test lifecycle).
    /// </summary>
    public class StressTests
    {
        public const int TopFloor = 15;
        private const string ReferenceSave = "M1StressTower.sav";

        /// <summary>
        /// Lobby with two elevator banks standing in it, a stairwell beside it, one basement of
        /// offices, food counters at ground level, and two offices and two apartments on each of
        /// the fifteen upper floors.
        /// </summary>
        public static TowerSim BuildStressTower(ulong seed)
        {
            TowerSim sim = TestTower.NewSim(seed);
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 0, 40, 1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Lobby, 24, 0, 0, 0, 12));
            foreach (int c in new[] { 12, 15, 18 }) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.FoodCounter, c, 0, 0));
            foreach (int c in new[] { 0, 4 }) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, c, 0, 0));
            TestTower.Do(sim, Command.PlaceFloor(0, 0, -1, 40, 1));
            foreach (int c in new[] { 0, 4, 8 }) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, c, 0, -1));
            for (int f = 1; f <= TopFloor; f++)
            {
                sim.Enqueue(Command.PlaceFloor(0, 0, f, 40, 1));
                foreach (int c in new[] { 0, 4 }) sim.Enqueue(Command.PlaceRoom(TestBlueprints.Office, c, 0, f));
                foreach (int c in new[] { 12, 15 }) sim.Enqueue(Command.PlaceRoom(TestBlueprints.Apartment, c, 0, f));
                sim.Tick();
            }
            // Elevators the way a player builds them: one floor in the lobby, then dragged up and down.
            foreach (int c in new[] { 26, 30 })
            {
                TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, c, 0, 0, 0, 3));
                TransportState shaft = sim.State.Transports[sim.State.Transports.Count - 1];
                TestTower.Do(sim, Command.ExtendTransport(shaft.Id, TopFloor));
                TestTower.Do(sim, Command.ExtendTransport(shaft.Id, -1));
            }
            TestTower.Stairwell(sim, 22, -1, TopFloor);
            return sim;
        }

        private static bool IsFinite(float v) { return !float.IsNaN(v) && !float.IsInfinity(v); }

        internal static void AssertSane(TowerSim sim)
        {
            string problem;
            Assert.IsTrue(sim.CheckPeopleConservation(out problem), problem);
            Assert.IsTrue(sim.CheckGoodsConservation(out problem), problem);
            foreach (RoomState r in sim.State.Rooms)
            {
                Assert.IsTrue(r.OccupantCount >= 0 && r.OccupantCount <= Math.Max(r.Def.OccupantCapacity, 0), "Occupants of room " + r.Id);
                Assert.IsTrue(IsFinite(r.Satisfaction) && r.Satisfaction >= 0f && r.Satisfaction <= 1f, "Satisfaction of room " + r.Id);
                Assert.IsTrue(IsFinite(r.Grievance) && r.Grievance >= 0f, "Grievance of room " + r.Id);
                Assert.IsTrue(IsFinite(r.AvgTripTicks) && r.AvgTripTicks >= 0f, "Trip time of room " + r.Id);
                Assert.IsTrue(r.Visitors >= 0 && r.Visitors <= Math.Max(r.Def.VisitorCapacity, 0), "Visitors in room " + r.Id);
            }
            foreach (TransportState t in sim.State.Transports)
            {
                foreach (QueueState q in t.Queues) Assert.IsTrue(IsFinite(q.WaitEma) && q.WaitEma >= 0f && q.People >= 0, "Queue of transport " + t.Id);
                foreach (CarState c in t.Cars) Assert.IsTrue(c.Position >= t.BottomFloor && c.Position <= t.TopFloor, "Car position " + c.Position);
            }
            VisitorState v = sim.State.Visitors;
            Assert.IsTrue(v.Inside >= 0 && IsFinite(v.PoolToday) && v.PoolToday >= 0f && IsFinite(v.Accumulator), "Visitors");
            DemandState d = sim.State.Demand;
            Assert.IsTrue(IsFinite(d.Residential) && IsFinite(d.Commercial) && IsFinite(d.Workplace), "Demand");
        }

        [Test]
        public void TheStressTowerIsFifteenFloorsAndAtLeastSixtyRoomsAllInReach()
        {
            TowerSim sim = BuildStressTower(7);
            int rentable = 0;
            foreach (RoomState r in sim.State.Rooms)
            {
                Assert.IsTrue(r.Reachable, "Room " + r.Id + " on floor " + r.Floor + " is cut off.");
                if (r.Def.BaseRent > 0) rentable++;
            }
            Assert.GreaterOrEqual(rentable, 60);
            Assert.AreEqual(TopFloor, sim.State.Transports[0].TopFloor);
            Assert.AreEqual(-1, sim.State.Transports[0].BottomFloor);
        }

        [Test]
        public void TheStressTowerRunsAMonthWithoutLosingAnyoneOrAnyNumberLeavingItsRange()
        {
            TowerSim sim = BuildStressTower(7);
            int ticks = 30 * GameClock.TicksPerDay;
            int peakLet = 0, peakVisitors = 0;
            for (int i = 0; i < ticks; i++)
            {
                sim.Tick();
                if (sim.State.Visitors.Inside > peakVisitors) peakVisitors = sim.State.Visitors.Inside;
                if (i % 60 != 0) continue;
                AssertSane(sim);
                int let = 0;
                foreach (RoomState r in sim.State.Rooms) if (r.Occupancy == OccupancyState.Occupied) let++;
                if (let > peakLet) peakLet = let;
            }
            Assert.GreaterOrEqual(peakLet, 30, "The tower fills on its own.");
            Assert.Greater(peakVisitors, 0, "Outside visitors came.");
            foreach (BatchState b in sim.State.Batches)
                Assert.Less(sim.State.Clock.Tick - b.StartedTick, 5 * GameClock.TicksPerDay, "A batch has been travelling for days.");
            Assert.AreEqual(31, sim.State.Economy.LedgerDays.Count > 0 ? sim.CurrentDay + 1 : 0, "Thirty days passed.");
        }

        [Test]
        public void TwoRunsOfTheStressTowerAgreeAndASaveInTheMiddleChangesNothing()
        {
            TowerSim a = BuildStressTower(7), b = BuildStressTower(7);
            int half = 3 * GameClock.TicksPerDay + 12 * GameClock.TicksPerHour + 20; // mid lunch, people everywhere
            TestTower.Run(a, half);
            TestTower.Run(b, half);
            Assert.AreEqual(a.ComputeStateHash(), b.ComputeStateHash());
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(a, "0.1.0", "stress", "t"), a.Blueprints, out loaded, out header, out error), error);
            TestTower.Run(b, 2 * GameClock.TicksPerDay);
            TestTower.Run(loaded, 2 * GameClock.TicksPerDay);
            Assert.AreEqual(b.ComputeStateHash(), loaded.ComputeStateHash());
        }

        // ---- Reference save ----

        /// <summary>Finds Assets/Scripts/Tests/ReferenceSaves from Unity (project root) or from the headless test run.</summary>
        internal static string ReferenceFolder()
        {
            foreach (string start in new[] { Directory.GetCurrentDirectory(), TestContext.CurrentContext.TestDirectory })
            {
                DirectoryInfo dir = new DirectoryInfo(start);
                while (dir != null)
                {
                    string candidate = Path.Combine(dir.FullName, "Assets", "Scripts", "Tests", "ReferenceSaves");
                    if (Directory.Exists(candidate)) return candidate;
                    dir = dir.Parent;
                }
            }
            return null;
        }

        /// <summary>
        /// Writes the reference save. Run by hand, once per milestone, never as part of the suite:
        /// dotnet test Tools/Headless/Game.Tests --filter WriteTheMilestoneOneReferenceSave
        /// </summary>
        [Test, Explicit]
        public void WriteTheMilestoneOneReferenceSave()
        {
            TowerSim sim = BuildStressTower(7);
            TestTower.Run(sim, 9 * GameClock.TicksPerDay + 12 * GameClock.TicksPerHour + 20);
            string folder = ReferenceFolder();
            Assert.IsNotNull(folder);
            SaveCodec.WriteFile(Path.Combine(folder, ReferenceSave), SaveCodec.Save(sim, "0.1.0", "Milestone 1 stress tower", "2026-12-16T00:00:00Z"));
        }

        [Test]
        public void TheMilestoneOneReferenceSaveStillLoadsAndRuns()
        {
            string folder = ReferenceFolder();
            Assert.IsNotNull(folder, "Assets/Scripts/Tests/ReferenceSaves was not found.");
            string path = Path.Combine(folder, ReferenceSave);
            Assert.IsTrue(File.Exists(path), path + " is missing.");
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(path), TestBlueprints.BuildRich(), out sim, out header, out error), error);
            Assert.AreEqual(2, header.SaveFormatVersion, "The reference save is the format 2 fixture.");
            foreach (TransportState t in sim.State.Transports) foreach (CarState c in t.Cars) Assert.IsFalse(c.Scheduled || c.HasWaitingFloor, "Cars of an older save are on Automatic.");
            Assert.AreEqual(9, sim.CurrentDay);
            Assert.GreaterOrEqual(sim.State.Rooms.Count, 60);
            AssertSane(sim);
            for (int i = 0; i < 2 * GameClock.TicksPerDay; i++)
            {
                sim.Tick();
                if (i % 60 == 0) AssertSane(sim);
            }
        }
    }
}
