using System;
using System.Diagnostics;
using System.Text;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Tower;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// The benchmark tower and the per-system timer (Sprint2 S2-12, OpenDecisions OD-08).
    /// The measurement itself is marked Explicit: it takes about a minute and its numbers depend on the machine,
    /// so it runs only when asked for (<c>dotnet test Tools/Headless/Game.Tests -c Release --filter MeasureTheBenchmarkTower</c>,
    /// or by name in the Unity Test Runner).
    /// </summary>
    public class BenchmarkTests
    {
        [Test]
        public void TheBenchmarkTowerBuildsFullAndConnectedWithTheShippedNumbers()
        {
            TowerSim sim = SampleTowers.Build(SampleTower.Benchmark, TestBlueprints.Build(), 7);
            int rented = 0, people = 0;
            foreach (RoomState r in sim.State.Rooms)
            {
                Assert.IsTrue(r.Reachable, "Room " + r.Id + " on floor " + r.Floor + " is cut off.");
                if (r.Def.BaseRent <= 0) continue;
                rented++;
                people += r.OccupantCount;
                Assert.AreEqual(OccupancyState.Occupied, r.Occupancy);
            }
            Assert.AreEqual(SampleTowers.BenchmarkTopFloor, sim.Grid.TopBuiltFloor);
            Assert.Greater(rented, 1500);
            Assert.Greater(people, 9000);
            TestTower.Run(sim, 2 * GameClock.TicksPerHour);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void TheSchedulerTimesEachSystemOnlyWhenAsked()
        {
            TowerSim sim = SampleTowers.Build(SampleTower.Small, TestBlueprints.Build(), 7);
            TestTower.Run(sim, 10);
            for (int i = 0; i < sim.Scheduler.Count; i++) Assert.AreEqual(0, sim.Scheduler.Runs(i), "Off by default.");

            sim.Scheduler.Profiling = true;
            TestTower.Run(sim, GameClock.TicksPerHour);
            int everyTick = 0;
            double total = 0;
            for (int i = 0; i < sim.Scheduler.Count; i++)
            {
                Assert.IsNotEmpty(sim.Scheduler.SystemName(i));
                Assert.GreaterOrEqual(sim.Scheduler.WorstMilliseconds(i), 0.0);
                Assert.LessOrEqual(sim.Scheduler.WorstMilliseconds(i), sim.Scheduler.TotalMilliseconds(i) + 1e-9);
                if (sim.Scheduler.Runs(i) == GameClock.TicksPerHour) everyTick++;
                total += sim.Scheduler.TotalMilliseconds(i);
            }
            Assert.Greater(everyTick, 3, "The per-tick systems ran once a tick.");
            Assert.Greater(total, 0.0);

            sim.Scheduler.ResetProfile();
            for (int i = 0; i < sim.Scheduler.Count; i++) Assert.AreEqual(0, sim.Scheduler.Runs(i));
        }

        [Test]
        public void TimingDoesNotChangeTheSimulation()
        {
            TowerSim plain = SampleTowers.Build(SampleTower.Small, TestBlueprints.Build(), 7);
            TowerSim timed = SampleTowers.Build(SampleTower.Small, TestBlueprints.Build(), 7);
            timed.Scheduler.Profiling = true;
            TestTower.Run(plain, GameClock.TicksPerDay);
            TestTower.Run(timed, GameClock.TicksPerDay);
            Assert.AreEqual(plain.ComputeStateHash(), timed.ComputeStateHash());
        }

        [Test]
        public void ChoosingWhereToEatSkipsSearchesButPicksWhatAFullSearchWould()
        {
            TowerSim sim = SampleTowers.Build(SampleTower.Large, TestBlueprints.Build(), 3);
            // Into the lunch hour, so the counters hold different numbers of visitors.
            while (GameClock.Hour(sim.State.Clock.Tick) != 13) sim.Tick();
            TestTower.Run(sim, 20);
            int busy = 0;
            foreach (RoomState r in sim.State.Rooms) if (r.Visitors > 0) busy++;
            Assert.Greater(busy, 3, "Some counters are in use.");

            float scale = sim.Balance.ShopTripScale;
            int compared = 0;
            foreach (RoomState from in sim.State.Rooms)
            {
                if (from.Def.BaseRent <= 0 || from.Def.VisitorCapacity > 0) continue;
                // The plain rule: every candidate searched, in room order, the first of the best wins.
                RoomState expected = null;
                float expectedAttract = 0f;
                foreach (RoomState r in sim.State.Rooms)
                {
                    if (!r.TakesVisitors || r.Def.VisitPurpose != TripPurpose.ToFood || !r.Reachable) continue;
                    Game.Simulation.Transport.RouteEntry route = sim.Routes.Get(from, r);
                    if (!route.Found) continue;
                    float free = SimMath.Clamp01(1f - (float)r.Visitors / r.Def.VisitorCapacity);
                    float attract = free / (1f + route.Cost / scale);
                    if (attract > expectedAttract) { expectedAttract = attract; expected = r; }
                }
                Game.Simulation.Transport.RouteEntry chosenRoute;
                float chosenAttract;
                RoomState chosen = Game.Simulation.Population.TripGenerationSystem.ChooseVisitRoom(sim, from, TripPurpose.ToFood, false, out chosenRoute, out chosenAttract);
                Assert.AreSame(expected, chosen, "From room " + from.Id + " on floor " + from.Floor);
                Assert.AreEqual(expectedAttract, chosenAttract);
                compared++;
            }
            Assert.Greater(compared, 300);

            // And it does skip: fresh routes for one room, counted.
            sim.Routes.WaitVersion++;
            RoomState top = null;
            int counters = 0;
            foreach (RoomState r in sim.State.Rooms)
            {
                if (r.Floor == SampleTowers.LargeTopFloor && r.Def.BaseRent > 0 && top == null) top = r;
                if (r.TakesVisitors && r.Def.VisitPurpose == TripPurpose.ToFood) counters++;
            }
            int before = sim.RouteComputations;
            Game.Simulation.Transport.RouteEntry unused; float unusedAttract;
            Game.Simulation.Population.TripGenerationSystem.ChooseVisitRoom(sim, top, TripPurpose.ToFood, false, out unused, out unusedAttract);
            Assert.Less(sim.RouteComputations - before, counters, "Fewer searches than there are counters.");
        }

        [Test, Explicit("A measurement, not a check: about a minute, and the numbers depend on the machine.")]
        public void MeasureTheBenchmarkTower()
        {
            var report = new StringBuilder();
            foreach (SampleTower kind in new[] { SampleTower.Large, SampleTower.Benchmark })
            {
                TowerSim sim = SampleTowers.Build(kind, TestBlueprints.Build(), 7);
                int rented = 0, people = 0;
                foreach (RoomState r in sim.State.Rooms) { if (r.Def.BaseRent > 0) rented++; people += r.OccupantCount; }
                report.Append(SampleTowers.DisplayName(kind)).Append(": ").Append(rented).Append(" rented rooms, ").Append(people).Append(" occupants, ")
                      .Append(sim.State.Transports.Count).Append(" transports\n");
                sim.Scheduler.Profiling = true;
                var watch = new Stopwatch();
                for (int day = 1; day <= 2; day++)
                {
                    double total = 0, worst = 0;
                    int over4 = 0, over16 = 0;
                    for (int i = 0; i < GameClock.TicksPerDay; i++)
                    {
                        watch.Restart();
                        sim.Tick();
                        double ms = watch.Elapsed.TotalMilliseconds;
                        total += ms;
                        if (ms > worst) worst = ms;
                        if (ms > 4) over4++;
                        if (ms > 16) over16++;
                    }
                    report.Append("  day ").Append(day).Append(": mean ").Append((total / GameClock.TicksPerDay).ToString("0.00")).Append(" ms a tick, worst ")
                          .Append(worst.ToString("0.0")).Append(" ms, ").Append(over4).Append(" ticks over 4 ms, ").Append(over16).Append(" over 16 ms, of ")
                          .Append(GameClock.TicksPerDay).Append('\n');
                }
                for (int i = 0; i < sim.Scheduler.Count; i++)
                    report.Append("    ").Append(sim.Scheduler.SystemName(i)).Append(": ").Append(sim.Scheduler.TotalMilliseconds(i).ToString("0")).Append(" ms in ")
                          .Append(sim.Scheduler.Runs(i)).Append(" runs, worst ").Append(sim.Scheduler.WorstMilliseconds(i).ToString("0.0")).Append(" ms\n");
            }
            Console.WriteLine(report.ToString());
            TestContext.Out.WriteLine(report.ToString());
        }
    }
}
