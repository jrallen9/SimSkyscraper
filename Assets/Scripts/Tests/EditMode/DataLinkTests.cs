using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Data links (Formulas.md 89): a relay carries the links of data-using businesses on the floors around it. The business pays
    /// less than it pays a carrier outside, the tower is paid for the links, and systems operations staff add to what a relay carries.
    /// </summary>
    public sealed class DataLinkTests
    {
        private const int RelayFloor = 10;

        private static long Line(TowerSim sim, LedgerCategory c)
        {
            long sum = 0;
            foreach (LedgerDay d in sim.State.Economy.LedgerDays) sum += d.Amounts[(int)c];
            return sum;
        }

        /// <summary>The shipped blueprints, with the relay's capacity changed where a test wants a small one.</summary>
        private static BlueprintDatabase Blueprints(int relayCapacity)
        {
            List<RoomDef> rooms = TestBlueprints.Rooms();
            if (relayCapacity > 0) foreach (RoomDef r in rooms) if (r.Id == TestBlueprints.DataRelay) r.LinkCapacity = relayCapacity;
            return new BlueprintDatabase(rooms, TestBlueprints.Transports(), TestBlueprints.Cohorts(), TestBlueprints.Balance(), TestBlueprints.Tech(), TestBlueprints.Scenarios(), TestBlueprints.Holdings());
        }

        /// <summary>
        /// An elevator to floor 12. On each floor named, four offices of the given kind, all let. A relay on floor 10 where asked,
        /// and beside it a systems operations office where asked.
        /// </summary>
        private static TowerSim Tower(string office, int[] floors, bool relay, bool ops, out RoomState relayRoom, int relayCapacity = 0)
        {
            TowerSim sim = TestTower.NewSim(1, Blueprints(relayCapacity));
            sim.State.Economy.Balance = 2000000000;
            TestTower.BuildGround(sim);
            for (int f = 1; f <= 12; f++) TestTower.Do(sim, TestTower.UpperFloor(f));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, 12, 2));
            foreach (int f in floors)
                for (int c = 0; c < 16; c += 4) TestTower.Do(sim, Command.PlaceRoom(office, c, 0, f));
            relayRoom = null;
            if (ops) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.SystemsOps, 16, 0, RelayFloor - 1));
            TestTower.OccupyAll(sim);
            if (relay) { TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.DataRelay, 16, 0, RelayFloor)); relayRoom = TestTower.LastRoom(sim); }
            return sim;
        }

        private static RoomState First(TowerSim sim, string id, int floor)
        {
            foreach (RoomState r in sim.State.Rooms) if (r.BlueprintId == id && r.Floor == floor) return r;
            return null;
        }

        private static void Day(TowerSim sim) { TestTower.Run(sim, GameClock.TicksPerDay + 1); }

        [Test]
        public void WithNoRelayNothingChangesForABusiness()
        {
            RoomState none;
            TowerSim sim = Tower(TestBlueprints.SoftwareSystems, new[] { 10 }, false, false, out none);
            Day(sim);
            BusinessDay day = First(sim, TestBlueprints.SoftwareSystems, 10).Business;
            Assert.IsTrue(day.Valid);
            Assert.AreEqual(0f, day.Linked);
            Assert.AreEqual(0, day.DataSaved);
            Assert.AreEqual(-1, day.Relay);
            Assert.AreEqual(0, Line(sim, LedgerCategory.GoodsSales));
        }

        [Test]
        public void ARelayOnTheFloorCarriesTheLinksTheBusinessSavesAndTheTowerIsPaid()
        {
            RoomState relay;
            TowerSim sim = Tower(TestBlueprints.SoftwareSystems, new[] { 10 }, true, false, out relay);
            Day(sim);
            BalanceDef b = sim.Balance;
            double links = 0;
            foreach (RoomState r in sim.State.Rooms)
            {
                if (r.BlueprintId != TestBlueprints.SoftwareSystems) continue;
                BusinessDay day = r.Business;
                Assert.Greater(day.Staffed, 0f);
                Assert.AreEqual(relay.Id, day.Relay);
                Assert.AreEqual(1f, day.Linked, 1e-5f, "On the relay's own floor, with capacity to spare.");
                Assert.AreEqual(SimMath.RoundMoney(day.Staffed * (double)(b.DataOutsidePerLink - b.DataInsidePerLink)), day.DataSaved);
                links += day.Staffed;
            }
            Assert.AreEqual((float)links, relay.LinksYesterday, 1e-2f);
            Assert.AreEqual(relay.Def.LinkCapacity, relay.LinkCapacityYesterday, 1e-3f);
            Assert.AreEqual(SimMath.RoundMoney(links * b.DataInsidePerLink), Line(sim, LedgerCategory.GoodsSales));
        }

        [Test]
        public void ABusinessThatUsesNoDataIsNotCarried()
        {
            RoomState relay;
            TowerSim sim = Tower(TestBlueprints.Office, new[] { 10 }, true, false, out relay);
            Day(sim);
            BusinessDay day = First(sim, TestBlueprints.Office, 10).Business;
            Assert.AreEqual(0f, day.Linked);
            Assert.AreEqual(-1, day.Relay);
            Assert.AreEqual(0f, relay.LinksYesterday);
            Assert.AreEqual(0, Line(sim, LedgerCategory.GoodsSales));
        }

        [Test]
        public void ReachFadesEvenlyByFloorsAndEndsOneFloorPastTheRelaysReach()
        {
            RoomState relay;
            TowerSim sim = Tower(TestBlueprints.SoftwareSystems, new[] { 4, 10 }, true, false, out relay);
            Day(sim);
            int reach = relay.Def.UtilityReachFloors;
            Assert.AreEqual(1f, First(sim, TestBlueprints.SoftwareSystems, 10).Business.Linked, 1e-5f);
            Assert.AreEqual(1f - 6f / (reach + 1f), First(sim, TestBlueprints.SoftwareSystems, 4).Business.Linked, 1e-5f);
            RoomState far = First(sim, TestBlueprints.SoftwareSystems, 4);
            int floor = far.Floor;
            far.Floor = RelayFloor - reach; Assert.Greater(Game.Simulation.Economy.BusinessSystem.FloorReach(relay, far), 0f);
            far.Floor = RelayFloor - reach - 1; Assert.AreEqual(0f, Game.Simulation.Economy.BusinessSystem.FloorReach(relay, far));
            far.Floor = floor;
        }

        [Test]
        public void ARelayAskedForMoreThanItCarriesSharesItsLinksInProportion()
        {
            RoomState relay;
            TowerSim sim = Tower(TestBlueprints.SoftwareSystems, new[] { 10 }, true, false, out relay, 20);
            Day(sim);
            double asked = 0, saved = 0;
            foreach (RoomState r in sim.State.Rooms)
            {
                if (r.BlueprintId != TestBlueprints.SoftwareSystems) continue;
                asked += r.Business.Staffed;
                saved += r.Business.DataSaved;
                Assert.Less(r.Business.Linked, 1f);
                Assert.Greater(r.Business.Linked, 0f, "Partly carried, not cut off.");
            }
            Assert.Greater(asked, 20.0);
            Assert.AreEqual(20f / (float)asked, First(sim, TestBlueprints.SoftwareSystems, 10).Business.Linked, 1e-4f);
            Assert.AreEqual(20f, relay.LinksYesterday, 1e-3f);
            Assert.AreEqual(20.0 * (sim.Balance.DataOutsidePerLink - sim.Balance.DataInsidePerLink), saved, 4.0);
        }

        [Test]
        public void SystemsOperationsStaffAddLinksToARelayUpToHalfAgain()
        {
            RoomState relay;
            TowerSim sim = Tower(TestBlueprints.SoftwareSystems, new[] { 10 }, true, true, out relay, 20);
            Day(sim);
            RoomState ops = First(sim, TestBlueprints.SystemsOps, RelayFloor - 1);
            Assert.Greater(ops.Business.Staffed * ops.Def.OpsLinksPerStaff, 10f, "Its staff could add more than half the relay's own capacity.");
            Assert.AreEqual(20f * sim.Balance.OpsLinkGainMax, relay.OpsLinksYesterday, 1e-4f);
            Assert.AreEqual(30f, relay.LinkCapacityYesterday, 1e-4f);
            Assert.AreEqual(30f, relay.LinksYesterday, 1e-3f);

            // A relay large enough that the office cannot fill the half: it gains what the staff add, by their reach.
            TowerSim big = Tower(TestBlueprints.SoftwareSystems, new[] { 10 }, true, true, out relay);
            Day(big);
            ops = First(big, TestBlueprints.SystemsOps, RelayFloor - 1);
            float reach = 1f - 1f / (relay.Def.UtilityReachFloors + 1f);
            Assert.AreEqual(ops.Business.Staffed * ops.Def.OpsLinksPerStaff * reach, relay.OpsLinksYesterday, 1e-2f);
            Assert.Less(relay.OpsLinksYesterday, relay.Def.LinkCapacity * big.Balance.OpsLinkGainMax);
        }

        [Test]
        public void SystemsOperationsIsASoftwareTenantStaffedByTechnicians()
        {
            RoomDef ops = null, software = null;
            foreach (RoomDef def in TestBlueprints.Rooms())
            {
                if (def.Id == TestBlueprints.SystemsOps) ops = def;
                if (def.Id == TestBlueprints.SoftwareSystems) software = def;
            }
            Assert.AreEqual(SectorKind.Software, ops.Sector);
            Assert.AreEqual(WorkerType.Technical, ops.WorkerType);
            Assert.AreEqual(2f * software.SupplyPerStaff, ops.SupplyPerStaff, 1e-5f);
            Assert.Less(ops.RevenuePerStaff, software.RevenuePerStaff);
            Assert.AreEqual(BuildGroup.Offices, BuildMenu.GroupOf(ops));
        }

        [Test]
        public void ARelayThatHasBrokenDownCarriesNothingAndTheBusinessesBuyOutsideAgain()
        {
            RoomState relay;
            TowerSim sim = Tower(TestBlueprints.SoftwareSystems, new[] { 10 }, true, false, out relay);
            Day(sim);
            Assert.Greater(relay.LinksYesterday, 0f);
            relay.Fault = 1f;
            long before = Line(sim, LedgerCategory.GoodsSales);
            TestTower.Run(sim, GameClock.TicksPerDay);
            Assert.AreEqual(0f, relay.LinksYesterday);
            Assert.AreEqual(0f, First(sim, TestBlueprints.SoftwareSystems, 10).Business.Linked);
            Assert.AreEqual(before, Line(sim, LedgerCategory.GoodsSales));
        }

        [Test]
        public void ARelayIsBuiltHighAndATowerWithOneLoadsAgainToTheSameDays()
        {
            RoomState relay;
            TowerSim sim = Tower(TestBlueprints.SoftwareSystems, new[] { 9, 10 }, true, true, out relay);
            Assert.AreNotEqual(RejectReason.None, sim.Validate(Command.PlaceRoom(TestBlueprints.DataRelay, 16, 0, 5)), "Not below floor 10.");
            TestTower.Run(sim, 3 * GameClock.TicksPerDay);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", "t"), sim.Blueprints, out loaded, out header, out error), error);
            TestTower.Run(sim, 2 * GameClock.TicksPerDay); TestTower.Run(loaded, 2 * GameClock.TicksPerDay);
            Assert.AreEqual(sim.State.Economy.Balance, loaded.State.Economy.Balance);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
        }
    }
}
