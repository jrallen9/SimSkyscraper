using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Tower;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>S1-05: tower grid and placement commands.</summary>
    public class GridTests
    {
        [Test]
        public void RejectsOutOfBounds()
        {
            TowerSim sim = TestTower.NewSim();
            Assert.AreEqual(RejectReason.OutOfBounds, sim.Validate(Command.PlaceRoom(TestBlueprints.Lobby, 60, 0, 0)));
            Assert.AreEqual(RejectReason.OutOfBounds, sim.Validate(Command.PlaceRoom(TestBlueprints.Lobby, -1, 0, 0)));
            Assert.AreEqual(RejectReason.OutOfBounds, sim.Validate(Command.PlaceCorridor(0, 30, 0, 1, 5)));
            Assert.AreEqual(RejectReason.OutOfBounds, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 0, 0, 99)));
        }

        [Test]
        public void RejectsOverlap()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            Assert.AreEqual(RejectReason.CellsOccupied, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 6, 2, 0)));
            Assert.AreEqual(RejectReason.CellsOccupied, sim.Validate(Command.PlaceTransport(TestBlueprints.Elevator, 3, TestTower.CorridorRow, 0, 5)));
            Assert.AreEqual(RejectReason.CellsOccupied, sim.Validate(Command.PlaceCorridor(0, TestTower.CorridorRow, 0, 4, 1)), "Nothing new to place.");
        }

        [Test]
        public void RejectsUnsupported()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            Assert.AreEqual(RejectReason.Unsupported, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 30, 10, 1)), "A floating room.");
            Assert.AreEqual(RejectReason.Unsupported, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 6, 1, 1)), "Half over the lobby, half over nothing.");
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 0, 0, 1)), "Fully over the lobby.");
            Assert.AreEqual(RejectReason.Unsupported, sim.Validate(Command.PlaceTransport(TestBlueprints.Stairs, 40, 10, 1, 3)));
        }

        [Test]
        public void RejectsWrongFloorForType()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            Assert.AreEqual(RejectReason.WrongFloor, sim.Validate(Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, 1)));
        }

        [Test]
        public void RejectsOtherInvalidCommands()
        {
            BalanceDef poor = TestBlueprints.Balance();
            poor.StartingBalance = 1000;
            var sim = new TowerSim(new BlueprintDatabase(TestBlueprints.Rooms(), TestBlueprints.Transports(), TestBlueprints.Cohorts(), poor), SimSettings.Default(1));
            Assert.AreEqual(RejectReason.InsufficientFunds, sim.Validate(Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, 0)));

            sim = TestTower.NewSim();
            Assert.AreEqual(RejectReason.UnknownBlueprint, sim.Validate(Command.PlaceRoom("room.nope", 0, 0, 0)));
            Assert.AreEqual(RejectReason.InvalidRotation, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 0, 0, 0, 4)));
            Assert.AreEqual(RejectReason.InvalidSpan, sim.Validate(Command.PlaceTransport(TestBlueprints.Stairs, 0, 0, 0, 9)));
            Assert.AreEqual(RejectReason.InvalidSpan, sim.Validate(Command.PlaceTransport(TestBlueprints.Stairs, 0, 0, 2, 2)));
            Assert.AreEqual(RejectReason.InvalidCarCount, sim.Validate(Command.PlaceTransport(TestBlueprints.Elevator, 0, 0, 0, 5, 9)));
            Assert.AreEqual(RejectReason.NothingToDemolish, sim.Validate(Command.Demolish(5, 5, 0)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SetRentSlider(RoomCategory.Workplace, 9f)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.SetRentSlider(RoomCategory.Entrance, 1f)));
        }

        [Test]
        public void ValidationQueryMatchesWhatTheCommandSystemDoes()
        {
            TowerSim sim = TestTower.NewSim();
            var rejected = TestTower.Record<CommandRejected>(sim);
            Command bad = Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, 1);
            long cost;
            RejectReason preview = sim.Validate(bad, out cost);
            sim.Enqueue(bad);
            sim.Tick();
            Assert.AreEqual(preview, rejected[0].Reason);
            Assert.AreEqual(0, sim.State.Rooms.Count);

            Command good = Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, 0);
            Assert.AreEqual(RejectReason.None, sim.Validate(good, out cost));
            Assert.AreEqual(500000, cost);
            long before = sim.State.Economy.Balance;
            sim.Enqueue(good);
            sim.Tick();
            Assert.AreEqual(before - cost, sim.State.Economy.Balance);
        }

        [Test]
        public void PlacingAWideRoomMarksItsFloorDirtyOnceAndRebuildsRegionsOnce()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            var topology = TestTower.Record<TopologyChanged>(sim);
            int before = sim.Grid.RegionRebuilds;
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 0, TestTower.RoomRow, 0)); // width 4
            Assert.AreEqual(before + 1, sim.Grid.RegionRebuilds);
            Assert.AreEqual(1, topology.Count);
            Assert.AreEqual(0, topology[0].Floor);
            TestTower.Run(sim, 50);
            Assert.AreEqual(before + 1, sim.Grid.RegionRebuilds, "Nothing rebuilds while nothing changes.");

            // A twenty-cell corridor drag is one command and one rebuild.
            TestTower.Do(sim, Command.PlaceCorridor(30, TestTower.CorridorRow, 0, 20, 1));
            Assert.AreEqual(before + 2, sim.Grid.RegionRebuilds);
        }

        [Test]
        public void DemolishingACorridorCellThatSplitsAFloorProducesTwoRegions()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.Do(sim, Command.PlaceCorridor(0, 10, 0, 9, 1));
            Assert.AreEqual(1, sim.Grid.CountRegions(0));
            TestTower.Do(sim, Command.Demolish(4, 10, 0));
            Assert.AreEqual(2, sim.Grid.CountRegions(0));
            Assert.AreNotEqual(sim.Grid.Region[sim.Grid.Index(0, 10, 0)], sim.Grid.Region[sim.Grid.Index(8, 10, 0)]);
        }

        [Test]
        public void RoomEventsCarryTheIdAndCellRectangle()
        {
            TowerSim sim = TestTower.NewSim();
            var placed = TestTower.Record<RoomPlaced>(sim);
            var removed = TestTower.Record<RoomRemoved>(sim);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 10, 12, 0, 1)); // rotated: 3 wide, 4 deep
            Assert.AreEqual(1, placed.Count);
            int id = placed[0].RoomId;
            Assert.AreEqual(TestBlueprints.Office, placed[0].BlueprintId);
            Assert.AreEqual(10, placed[0].Rect.Column);
            Assert.AreEqual(12, placed[0].Rect.Row);
            Assert.AreEqual(0, placed[0].Rect.Floor);
            Assert.AreEqual(3, placed[0].Rect.Width);
            Assert.AreEqual(4, placed[0].Rect.Depth);
            Assert.AreEqual(CellKind.Room, sim.Grid.Kind[sim.Grid.Index(12, 15, 0)]);
            Assert.AreEqual(id, sim.Grid.Owner[sim.Grid.Index(12, 15, 0)]);

            TestTower.Do(sim, Command.Demolish(11, 13, 0));
            Assert.AreEqual(1, removed.Count);
            Assert.AreEqual(id, removed[0].RoomId);
            Assert.AreEqual(3, removed[0].Rect.Width);
            Assert.AreEqual(CellKind.Empty, sim.Grid.Kind[sim.Grid.Index(12, 15, 0)]);
            Assert.AreEqual(0, sim.Grid.BuiltCells);
        }

        [Test]
        public void DoorsRotateWithTheRoom()
        {
            RoomDef office;
            TestBlueprints.Build().TryGetRoom(TestBlueprints.Office, out office); // 4 x 3, door at (1,0) facing south
            int c, r, sc, sr;
            Footprint.Door(office, 0, office.Doors[0], out c, out r, out sc, out sr);
            Assert.AreEqual(new[] { 1, 0, 0, -1 }, new[] { c, r, sc, sr });
            Footprint.Door(office, 1, office.Doors[0], out c, out r, out sc, out sr); // clockwise: south becomes west
            Assert.AreEqual(new[] { 0, 2, -1, 0 }, new[] { c, r, sc, sr });
            Footprint.Door(office, 2, office.Doors[0], out c, out r, out sc, out sr); // north
            Assert.AreEqual(new[] { 2, 2, 0, 1 }, new[] { c, r, sc, sr });
            Footprint.Door(office, 3, office.Doors[0], out c, out r, out sc, out sr); // east
            Assert.AreEqual(new[] { 2, 1, 1, 0 }, new[] { c, r, sc, sr });
        }

        [Test]
        public void ARoomIsUnreachableUnlessADoorTouchesAWalkableCell()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            var changes = TestTower.Record<RoomReachabilityChanged>(sim);
            // Door faces south onto the corridor: reachable, so no event.
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 0, TestTower.RoomRow, 0));
            Assert.IsTrue(TestTower.LastRoom(sim).Reachable);
            Assert.AreEqual(0, changes.Count);
            // Rotated half a turn the door faces north, away from the corridor.
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 8, TestTower.RoomRow, 0, 2));
            RoomState turned = TestTower.LastRoom(sim);
            Assert.IsFalse(turned.Reachable);
            Assert.AreEqual(1, changes.Count);
            Assert.AreEqual(turned.Id, changes[0].RoomId);
            // A corridor along its north side fixes it only once that corridor joins the rest.
            TestTower.Do(sim, Command.PlaceCorridor(8, 8, 0, 4, 1));
            Assert.IsFalse(turned.Reachable, "The new corridor is an island.");
            TestTower.Do(sim, Command.PlaceCorridor(12, TestTower.RoomRow, 0, 1, 4));
            Assert.IsTrue(turned.Reachable);
            Assert.AreEqual(2, changes.Count);
        }

        [Test]
        public void DemolishCannotRemoveSupportAndTransportsLeaveCleanly()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceCorridor(0, TestTower.CorridorRow, 1, 4, 1));
            Assert.AreEqual(RejectReason.WouldRemoveSupport, sim.Validate(Command.Demolish(2, TestTower.CorridorRow, 0)));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.Demolish(10, TestTower.CorridorRow, 0)));

            var removed = TestTower.Record<TransportRemoved>(sim);
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, 30, 10, 0, 3));
            int cells = sim.Grid.BuiltCells;
            TestTower.Do(sim, Command.Demolish(30, 10, 2)); // any cell of the shaft
            Assert.AreEqual(1, removed.Count);
            Assert.AreEqual(cells - 4, sim.Grid.BuiltCells);
            Assert.AreEqual(0, sim.State.Transports.Count);
        }
    }
}
