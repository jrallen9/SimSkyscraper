using System;
using System.Collections.Generic;
using System.Diagnostics;
using Game.Simulation.Core;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>S1-03: tick core.</summary>
    public class CoreTests
    {
        private sealed class RecordingSystem : ISimSystem
        {
            public readonly List<long> Ticks = new List<long>();
            public string Name { get { return "Recording"; } }
            public void Run(TowerSim sim) { Ticks.Add(sim.State.Clock.Tick); }
        }

        private sealed class FlagSystem : ISimSystem
        {
            public bool RanThisTick;
            public Action<TowerSim> Before;
            public string Name { get { return "Flag"; } }
            public void Run(TowerSim sim)
            {
                if (Before != null) Before(sim);
                RanThisTick = true;
            }
        }

        private static ulong RunScripted(ulong seed, int ticks)
        {
            TowerSim sim = TestTower.NewSim(seed);
            TestTower.BuildScripted(sim, 6);
            TestTower.OccupyAll(sim);
            for (int i = 0; i < ticks; i++)
            {
                // The same commands at the same ticks, including ones that are rejected.
                if (i == 500) sim.Enqueue(Command.SetRentSlider(Game.Simulation.Blueprints.RoomCategory.Workplace, 1.3f));
                if (i == 900) TestTower.Queue(sim, Command.PlaceRoom(TestBlueprints.Office, 0, 0, 3));
                if (i == 2000) sim.Enqueue(Command.Demolish(0, 0, 6));
                sim.Tick();
            }
            return sim.ComputeStateHash();
        }

        [Test]
        public void SameSeedAndCommandsGiveEqualHashesAfterTenThousandTicks()
        {
            ulong a = RunScripted(42, 10000);
            ulong b = RunScripted(42, 10000);
            Assert.AreEqual(a, b);
        }

        [Test]
        public void ApplyingCommandsWhilePausedMatchesApplyingThemAtTheNextTick()
        {
            TowerSim paused = TestTower.NewSim(7), ticking = TestTower.NewSim(7);
            foreach (TowerSim sim in new[] { paused, ticking })
            {
                TestTower.Queue(sim, Command.PlaceRoom(TestBlueprints.Lobby, 8, 0, 0));
                TestTower.Queue(sim, Command.PlaceFloor(0, 0, 0, 8, 1));
            }
            long before = paused.State.Clock.Tick;
            paused.ApplyPendingCommands();
            Assert.AreEqual(before, paused.State.Clock.Tick, "Applying commands must not advance the clock.");
            Assert.AreEqual(1, paused.State.Rooms.Count);
            Assert.AreEqual(16, paused.State.FloorCells.Count);
            TestTower.Run(paused, 50);
            TestTower.Run(ticking, 50);
            Assert.AreEqual(ticking.ComputeStateHash(), paused.ComputeStateHash());
        }

        [Test]
        public void HashReflectsState()
        {
            TowerSim a = TestTower.NewSim(1), b = TestTower.NewSim(2);
            Assert.AreNotEqual(a.ComputeStateHash(), b.ComputeStateHash(), "The seed is part of the state.");
            TowerSim c = TestTower.NewSim(1);
            Assert.AreEqual(a.ComputeStateHash(), c.ComputeStateHash());
            c.Tick();
            Assert.AreNotEqual(a.ComputeStateHash(), c.ComputeStateHash());
        }

        [Test]
        public void SystemWithCadenceTenOffsetThreeRunsOnExactlyTheExpectedTicks()
        {
            TowerSim sim = TestTower.NewSim();
            var recorder = new RecordingSystem();
            sim.Scheduler.Add(recorder, 10, 3);
            long start = sim.State.Clock.Tick;
            TestTower.Run(sim, 100);
            var expected = new List<long>();
            for (long t = start + 1; t <= start + 100; t++)
                if ((t + 3) % 10 == 0) expected.Add(t);
            Assert.AreEqual(10, expected.Count);
            CollectionAssert.AreEqual(expected, recorder.Ticks);
        }

        [Test]
        public void EventsReachSubscribersOnlyAfterTheLastSystemOfTheTick()
        {
            TowerSim sim = TestTower.NewSim();
            var last = new FlagSystem();
            int delivered = 0;
            bool lastHadRun = false;
            last.Before = s => Assert.AreEqual(0, delivered, "Delivered before the tick's last system ran.");
            sim.Scheduler.Add(last);
            sim.Events.Subscribe<CommandRejected>(e => { delivered++; lastHadRun = last.RanThisTick; });
            TestTower.Queue(sim, Command.PlaceRoom("room.missing", 0, 0, 0)); // the command system raises a rejection early in the tick
            sim.Tick();
            Assert.AreEqual(1, delivered);
            Assert.IsTrue(lastHadRun);
        }

        [Test]
        public void EventsAreDeliveredInRaiseOrderAcrossTypes()
        {
            var bus = new EventBus();
            var seen = new List<string>();
            bus.Subscribe<CommandAccepted>(e => seen.Add("A" + e.CommandId));
            bus.Subscribe<CommandRejected>(e => seen.Add("R" + e.CommandId));
            bus.Raise(new CommandAccepted { CommandId = 1 });
            bus.Raise(new CommandRejected { CommandId = 2 });
            bus.Raise(new CommandAccepted { CommandId = 3 });
            Assert.AreEqual(0, seen.Count);
            bus.Flush();
            CollectionAssert.AreEqual(new[] { "A1", "R2", "A3" }, seen);
            bus.Flush();
            Assert.AreEqual(3, seen.Count);
        }

        [Test]
        public void CommandsApplyAtTheStartOfTheNextTickInOrder()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.EnqueueFloorUnder(sim, Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, 0));
            sim.ApplyPendingCommands();
            var accepted = TestTower.Record<CommandAccepted>(sim);
            var rejected = TestTower.Record<CommandRejected>(sim);
            int first = sim.Enqueue(Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, 0));
            int second = sim.Enqueue(Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, 0));
            Assert.AreEqual(0, sim.State.Rooms.Count, "Nothing changes before the tick.");
            sim.Tick();
            Assert.AreEqual(1, sim.State.Rooms.Count);
            Assert.AreEqual(first, accepted[0].CommandId);
            Assert.AreEqual(second, rejected[0].CommandId);
            Assert.AreEqual(RejectReason.CellsOccupied, rejected[0].Reason);
        }

        [Test]
        public void ClockAdvancesOneMinutePerTickAndRaisesBoundaries()
        {
            TowerSim sim = TestTower.NewSim();
            Assert.AreEqual(6, GameClock.Hour(sim.State.Clock.Tick), "A new game starts at StartHour.");
            var hours = TestTower.Record<HourChanged>(sim);
            var days = TestTower.Record<DayChanged>(sim);
            TestTower.Run(sim, GameClock.TicksPerDay);
            Assert.AreEqual(24, hours.Count);
            Assert.AreEqual(1, days.Count);
            Assert.AreEqual(1, days[0].Day);
            Assert.AreEqual(DayType.WorkDay, GameClock.DayTypeOf(4, 7, 5));
            Assert.AreEqual(DayType.RestDay, GameClock.DayTypeOf(5, 7, 5));
        }

        [Test]
        public void TenThousandEmptyTicksAreFastAndDoNotAllocate()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.Run(sim, 3000); // warm-up: buffers grow, a ledger day or two is created
            // Ledger days are created once a day and events are raised hourly; measure between those.
            long before = GC.GetAllocatedBytesForCurrentThread();
            var watch = Stopwatch.StartNew();
            TestTower.Run(sim, 10000);
            watch.Stop();
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Less(watch.ElapsedMilliseconds, 500, "10,000 empty ticks took " + watch.ElapsedMilliseconds + " ms.");
            // Seven daily ledger records are the only allocations an empty tower makes. Each holds one amount per ledger line (21 now), so the budget grows with the lines.
            Assert.Less(allocated, 2368, "Empty ticks allocated " + allocated + " bytes over 10,000 ticks.");
        }

        [Test]
        public void SeededRandomIsRepeatable()
        {
            ulong a = 7, b = 7;
            for (int i = 0; i < 100; i++) Assert.AreEqual(SimRandom.NextULong(ref a), SimRandom.NextULong(ref b));
            ulong s = 7;
            for (int i = 0; i < 1000; i++)
            {
                float f = SimRandom.NextFloat(ref s);
                Assert.IsTrue(f >= 0f && f < 1f);
                int n = SimRandom.NextInt(ref s, 10);
                Assert.IsTrue(n >= 0 && n < 10);
            }
        }
    }
}
