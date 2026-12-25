using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// The docking port (Formulas.md 62): an entrance and a goods dock high in the tower, with shuttles, a landing fee,
    /// dearer exports and a very high fixed upkeep. Its depth (an entrance and trade point, no more) is the coordinator's
    /// pick of 25 December 2026, standing in for the owner's ruling on choice 8.
    /// </summary>
    public sealed class DockTests
    {
        private const int Top = 11;

        /// <summary>A lobby, an elevator to floor 11, two offices on floor 1 and two rooms on floor 11 (offices, or one devices maker), and optionally a port beside those.</summary>
        private static TowerSim Tower(bool port, out RoomState dock, out RoomState high, string highRoom = null)
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.BuildRich());
            TestTower.BuildGround(sim);
            for (int f = 1; f <= Top; f++) TestTower.Do(sim, TestTower.UpperFloor(f));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, Top, 2));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 0, 0, 1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 4, 0, 1));
            TestTower.Do(sim, Command.PlaceRoom(highRoom ?? TestBlueprints.Office, 0, 0, Top));
            high = TestTower.LastRoom(sim);
            if (highRoom == null) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 4, 0, Top));
            dock = null;
            if (port) { TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.DockingPort, 8, 0, Top)); dock = TestTower.LastRoom(sim); }
            TestTower.OccupyAll(sim);
            return sim;
        }

        private static void Days(TowerSim sim, int days) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        private static long Line(TowerSim sim, LedgerCategory c)
        {
            long sum = 0;
            foreach (LedgerDay d in sim.State.Economy.LedgerDays) sum += d.Amounts[(int)c];
            return sum;
        }

        [Test]
        public void APortIsAnEntranceThatOnlyFitsHighInTheTowerAndIsEarnedThroughResearch()
        {
            RoomState dock, high;
            TowerSim sim = Tower(true, out dock, out high);
            Assert.IsTrue(sim.Entrances.Contains(dock));
            Assert.AreEqual(RejectReason.WrongFloor, sim.Validate(Command.PlaceRoom(TestBlueprints.DockingPort, 8, 0, dock.Def.MinFloor - 1)));
            Assert.AreEqual(RejectReason.WrongFloor, sim.Validate(Command.PlaceRoom(TestBlueprints.DockingPort, 8, 0, 0)));
            Assert.AreEqual(TestBlueprints.UnlockDockingPort, dock.Def.UnlockId);
            Assert.IsTrue(dock.Def.UpkeepIsFixed);
            Days(sim, 2);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void PeopleForTheTopFloorsArriveByShuttleAndTheirTripsGetShorter()
        {
            RoomState dock, high, none, far;
            TowerSim with = Tower(true, out dock, out high), without = Tower(false, out none, out far);
            int every = dock.Def.ArrivalEveryTicks, last = 0, came = 0;
            for (int t = 0; t < 5 * GameClock.TicksPerDay; t++)
            {
                long tick = with.State.Clock.Tick;
                with.Tick();
                int now = dock.PassedToday;
                if (now > last)
                {
                    Assert.AreEqual(0, (tick + 1) % every, "Nobody lands between shuttles.");
                    Assert.LessOrEqual(now - last, dock.Def.ThroughputPerTick * every);
                    came += now - last;
                }
                last = now;
            }
            Days(without, 5);
            Assert.Greater(came, 0, "The offices beside the port are staffed through it.");
            Assert.AreEqual((long)came * dock.Def.FarePerUse, Line(with, LedgerCategory.TransitFares), "Everyone who lands pays the landing fee.");
            Assert.IsTrue(high.HasTripStats && far.HasTripStats);
            Assert.Less(high.AvgTripTicks, far.AvgTripTicks, "The top of the tower is no longer the far end of it.");
            StressTests.AssertSane(with);
        }

        [Test]
        public void GoodsExportedThroughThePortEarnMoreThanThroughTheLobby()
        {
            RoomState dock, maker, none, other;
            TowerSim with = Tower(true, out dock, out maker, TestBlueprints.MedicalDevices), without = Tower(false, out none, out other, TestBlueprints.MedicalDevices);
            // Parts on the shelf and a full shelf of devices, so both towers have a surplus to send out from the first hour.
            foreach (RoomState m in new[] { maker, other }) { m.InputStock = m.Def.InputCapacity; }
            TestTower.SetStock(with, maker, maker.Def.StockCapacity); maker.StockInside = maker.Stock;
            TestTower.SetStock(without, other, other.Def.StockCapacity); other.StockInside = other.Stock;
            Days(with, 2); Days(without, 2);
            double a = with.State.Economy.Goods.Exported, b = without.State.Economy.Goods.Exported;
            Assert.Greater(a, 0.0); Assert.Greater(b, 0.0);
            double perUnitWith = Line(with, LedgerCategory.ExportFees) / a, perUnitWithout = Line(without, LedgerCategory.ExportFees) / b;
            Assert.AreEqual(perUnitWithout * (1.0 + dock.Def.ExportFeeBonus), perUnitWith, 0.02 * perUnitWith, "The port sells further afield.");
            StressTests.AssertSane(with);
        }

        [Test]
        public void APortBuiltTooEarlyIsACashProblemTheTowerRecoversFrom()
        {
            RoomState dock, high, none, far;
            TowerSim with = Tower(true, out dock, out high), without = Tower(false, out none, out far);
            Days(with, 1); Days(without, 1);
            long a0 = with.State.Economy.Balance, b0 = without.State.Economy.Balance;
            Days(with, 5); Days(without, 5);
            long withNet = (with.State.Economy.Balance - a0) / 5, withoutNet = (without.State.Economy.Balance - b0) / 5;
            Assert.Less(withNet, withoutNet - dock.Def.BaseUpkeep / 2, "Four offices cannot carry a port: most of its upkeep is a plain loss.");
            foreach (RoomState room in with.State.Rooms) if (room.Def.Id == TestBlueprints.Office) Assert.AreEqual(OccupancyState.Occupied, room.Occupancy, "Nobody leaves over it.");
            TestTower.Do(with, Command.Demolish(8, 0, Top, dock.Def.Width, 1));
            long c0 = with.State.Economy.Balance;
            Days(with, 3);
            Assert.Greater((with.State.Economy.Balance - c0) / 3, withNet + dock.Def.BaseUpkeep / 2, "Without it the tower earns as before.");
        }
    }
}
