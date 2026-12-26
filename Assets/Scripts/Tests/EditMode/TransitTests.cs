using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>The transit station (Formulas.md 57): an entrance with a wide reach, a fare, arrivals a train at a time and a high fixed upkeep.</summary>
    public sealed class TransitTests
    {
        /// <summary>A lobby at the left end of the ground floor, then optionally a station, then a row of offices, so the station is the nearer door.</summary>
        private static TowerSim Tower(bool station, out RoomState stop, int offices = 4)
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            sim.State.Economy.Balance = 500000000;
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 0, 24 + offices * 4, 1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, 0));
            stop = null;
            if (station) { TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.TransitStation, 8, 0, 0)); stop = TestTower.LastRoom(sim); }
            for (int c = 24; c < 24 + offices * 4; c += 4) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, c, 0, 0));
            TestTower.OccupyAll(sim);
            TestTower.Run(sim, GameClock.TicksPerDay + 1);
            return sim;
        }

        private static void Days(TowerSim sim, int days) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        private static long Yesterday(TowerSim sim, LedgerCategory c)
        {
            var days = sim.State.Economy.LedgerDays;
            for (int i = days.Count - 1; i >= 0; i--)
                if (days[i].Amounts[(int)LedgerCategory.Rent] != 0) return days[i].Amounts[(int)c];
            return 0;
        }

        [Test]
        public void AStationIsAnEntranceThatBringsFarMoreWorkersAndOutsideJobsInReach()
        {
            RoomState stop, none;
            TowerSim with = Tower(true, out stop), without = Tower(false, out none);
            Days(with, 1); Days(without, 1);
            Assert.IsTrue(with.Entrances.Contains(stop));
            RoomDef lobby = with.Entrances[0].Def, def = stop.Def;
            LabourMarket a = without.State.Demand.Labour, m = with.State.Demand.Labour;
            Assert.AreEqual(a.OutsideSupply * (lobby.OutsideWorkerPool + def.OutsideWorkerPool) / lobby.OutsideWorkerPool, m.OutsideSupply, 1f);
            Assert.AreEqual(a.OutsideJobs * (lobby.OutsideJobPool + def.OutsideJobPool) / lobby.OutsideJobPool, m.OutsideJobs, 1f);
            Assert.Greater(m.CommuteCapacity, a.CommuteCapacity);
            Assert.AreEqual(TestBlueprints.UnlockTransit, def.UnlockId, "A new tower earns the station through research.");
            StressTests.AssertSane(with);
        }

        [Test]
        public void AStationGoesOnTheGroundOrBelowItAsASubwayButNotAbove()
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            sim.State.Economy.Balance = 500000000;
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 0, 40, 1));
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 1, 40, 1));
            TestTower.Do(sim, Command.PlaceFloor(0, 0, -1, 40, 1));
            TestTower.Do(sim, Command.PlaceFloor(0, 0, -2, 40, 1));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceRoom(TestBlueprints.TransitStation, 8, 0, 0)));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceRoom(TestBlueprints.TransitStation, 8, 0, -1)), "A subway stop one level down.");
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceRoom(TestBlueprints.TransitStation, 8, 0, -2)), "And deeper, where there is floor.");
            Assert.AreEqual(RejectReason.WrongFloor, sim.Validate(Command.PlaceRoom(TestBlueprints.TransitStation, 8, 0, 1)), "Above ground is the elevated rail's.");
            Assert.AreEqual(RejectReason.NoFloor, sim.Validate(Command.PlaceRoom(TestBlueprints.TransitStation, 8, 0, -3)));
        }

        [Test]
        public void ASubwayStationUnderTheTowerIsADoorPeopleUseAndPayAFareAt()
        {
            // The ground floor has only a lobby with no way down, so the basement offices are reached through the subway alone.
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            sim.State.Economy.Balance = 500000000;
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 0, 40, 1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, 0));
            TestTower.Do(sim, Command.PlaceFloor(0, 0, -1, 40, 1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.TransitStation, 0, 0, -1));
            RoomState stop = TestTower.LastRoom(sim);
            for (int c = 16; c < 40; c += 4) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, c, 0, -1));
            RoomState office = TestTower.LastRoom(sim);
            TestTower.OccupyAll(sim);
            Days(sim, 2);
            Assert.AreEqual(-1, stop.Floor);
            Assert.IsTrue(sim.Entrances.Contains(stop));
            Assert.IsTrue(office.Reachable, "The subway makes its basement level reachable.");
            long fares = 0;
            var days = sim.State.Economy.LedgerDays;
            for (int i = 0; i < days.Count; i++) fares += days[i].Amounts[(int)LedgerCategory.TransitFares];
            Assert.Greater(fares, 0, "People rode in underground and paid the fare.");
            StressTests.AssertSane(sim);
        }

        [Test]
        public void PeopleComeThroughAStationATrainAtATimeAndPayAFare()
        {
            RoomState stop;
            TowerSim sim = Tower(true, out stop, 16);
            int every = stop.Def.ArrivalEveryTicks;
            Assert.Greater(every, 1);
            int last = stop.PassedToday, today = 0, largest = 0;
            long settled = -1;
            for (int t = 0; t < 2 * GameClock.TicksPerDay; t++)
            {
                long tick = sim.State.Clock.Tick;
                sim.Tick();
                int now = stop.PassedToday;
                if (now < last) { settled = today; today = 0; last = 0; }
                if (now > last)
                {
                    Assert.AreEqual(0, (tick + 1) % every, "Nobody comes in between trains.");
                    Assert.LessOrEqual(now - last, stop.Def.ThroughputPerTick * every, "A train holds only so many.");
                    largest = System.Math.Max(largest, now - last);
                    today += now - last;
                }
                last = now;
            }
            Assert.Greater(settled, 0, "The offices beside the station are staffed through it.");
            Assert.Greater(largest, 8, "Those who gathered between trains come in together.");
            Assert.AreEqual(settled * stop.Def.FarePerUse, Yesterday(sim, LedgerCategory.TransitFares));
            StressTests.AssertSane(sim);
        }

        [Test]
        public void FreeTransitGivesUpTheFaresAndWidensTheStationsReach()
        {
            RoomState stop, other;
            TowerSim off = Tower(true, out other), on = Tower(true, out stop);
            TestTower.Do(on, Command.SetPolicy(PolicyKind.FreeTransit, true));
            Days(off, 2); Days(on, 2);
            BalanceDef b = on.Balance;
            RoomDef lobby = on.Entrances[0].Def, def = stop.Def;
            LabourMarket a = off.State.Demand.Labour, m = on.State.Demand.Labour;
            float gain = (lobby.OutsideWorkerPool + def.OutsideWorkerPool * (1f + b.FreeTransitPoolGain)) / (lobby.OutsideWorkerPool + def.OutsideWorkerPool);
            Assert.AreEqual(a.OutsideSupply * gain, m.OutsideSupply, 1f, "Only the station's share of the pool grows.");
            Assert.Greater(Yesterday(off, LedgerCategory.TransitFares), 0);
            Assert.AreEqual(0, Yesterday(on, LedgerCategory.TransitFares));
            Assert.Greater(on.State.Economy.PolicyCost[(int)PolicyKind.FreeTransit], 0, "The fares given up are shown as the policy's cost.");
            Assert.AreEqual(0, Yesterday(on, LedgerCategory.Policies), "Nothing is paid out: the cost is the fares that are missing.");
            StressTests.AssertSane(on);
        }

        [Test]
        public void AStationBuiltTooEarlyCostsMoreThanItBringsAndTheTowerRecoversWhenItGoes()
        {
            RoomState stop, none;
            TowerSim with = Tower(true, out stop), without = Tower(false, out none);
            long a0 = with.State.Economy.Balance, b0 = without.State.Economy.Balance;
            Days(with, 5); Days(without, 5);
            long withNet = (with.State.Economy.Balance - a0) / 5, withoutNet = (without.State.Economy.Balance - b0) / 5;
            Assert.Less(withNet, withoutNet, "Four offices cannot carry a station.");
            long fares = 0;
            foreach (LedgerDay d in with.State.Economy.LedgerDays) fares += d.Amounts[(int)LedgerCategory.TransitFares];
            Assert.Greater(fares, 0);
            Assert.Less(fares / 5, stop.Def.BaseUpkeep, "The upkeep is owed whatever the use.");
            // A cash problem, not a spiral: every office is still let, and without the station the tower earns as before.
            foreach (RoomState room in with.State.Rooms) if (room.Def.Id == TestBlueprints.Office) Assert.AreEqual(OccupancyState.Occupied, room.Occupancy);
            TestTower.Do(with, Command.Demolish(8, 0, 0, stop.Def.Width, 1));
            long c0 = with.State.Economy.Balance;
            Days(with, 3);
            Assert.Greater((with.State.Economy.Balance - c0) / 3, withNet);
        }

        [Test]
        public void ASaveMadeBetweenTrainsRunsOnAsTheGameDoes()
        {
            RoomState stop;
            TowerSim sim = Tower(true, out stop);
            TestTower.Run(sim, 8 * GameClock.TicksPerHour + 7);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            Days(sim, 1); Days(loaded, 1);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
        }
    }
}
