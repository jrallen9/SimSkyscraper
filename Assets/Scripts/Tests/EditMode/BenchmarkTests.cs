using System;
using System.Diagnostics;
using System.Text;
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
