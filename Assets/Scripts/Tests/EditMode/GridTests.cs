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
            Assert.AreEqual(RejectReason.OutOfBounds, sim.Validate(Command.PlaceRoom(TestBlueprints.Lobby, 90, 0, 0)));
            Assert.AreEqual(RejectReason.OutOfBounds, sim.Validate(Command.PlaceRoom(TestBlueprints.Lobby, -1, 0, 0)));
            Assert.AreEqual(RejectReason.OutOfBounds, sim.Validate(Command.PlaceFloor(0, 1, 0, 4, 1)), "Floors are one room deep.");
            Assert.AreEqual(RejectReason.OutOfBounds, sim.Validate(Command.PlaceFloor(0, 0, 0, 4, 2)));
            Assert.AreEqual(RejectReason.OutOfBounds, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 0, 0, 99)));
            Assert.AreEqual(RejectReason.OutOfBounds, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 0, 0, 0, 1)), "Turned on its side a room would be four deep.");
        }

        [Test]
        public void RejectsOverlap()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            Assert.AreEqual(RejectReason.CellsOccupied, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, TestTower.LobbyColumn - 2, 0, 0)));
            Assert.AreEqual(RejectReason.CellsOccupied, sim.Validate(Command.PlaceTransport(TestBlueprints.Elevator, TestTower.LobbyColumn + 3, 0, 0, 0 + 1)));
            Assert.AreEqual(RejectReason.CellsOccupied, sim.Validate(Command.PlaceFloor(0, 0, 0, 4, 1)), "Nothing new to lay.");
        }

        [Test]
        public void NothingCanBePlacedWithoutFloorUnderIt()
        {
            TowerSim sim = TestTower.NewSim();
            Assert.AreEqual(RejectReason.NoFloor, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 10, 0, 0)), "Bare ground is not a floor.");
            Assert.AreEqual(RejectReason.NoFloor, sim.Validate(Command.PlaceTransport(TestBlueprints.Stairs, 10, 0, 0, 2)));

            TestTower.Do(sim, Command.PlaceFloor(10, 0, 0, 5, 1));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 10, 0, 0)));
            Assert.AreEqual(RejectReason.NoFloor, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 12, 0, 0)), "Half on the floor, half off it.");
            Assert.AreEqual(RejectReason.NoFloor, sim.Validate(Command.PlaceTransport(TestBlueprints.Stairs, 10, 0, 0, 2)), "The shaft needs floor on every level it serves.");
        }

        [Test]
        public void FloorsStackUpwardBeforeAnyRoomIsBuilt()
        {
            TowerSim sim = TestTower.NewSim();
            var changed = TestTower.Record<FloorChanged>(sim);
            Assert.AreEqual(RejectReason.Unsupported, sim.Validate(Command.PlaceFloor(0, 0, 1, 8, 1)), "A floating floor.");
            long before = sim.State.Economy.Balance;
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 0, 8, 1));
            Assert.AreEqual(before - 8 * sim.Balance.FloorBuildCost, sim.State.Economy.Balance);
            Assert.AreEqual(RejectReason.Unsupported, sim.Validate(Command.PlaceFloor(0, 0, 1, 9, 1)), "One column hangs over the edge.");
            for (int f = 1; f <= 5; f++) TestTower.Do(sim, Command.PlaceFloor(0, 0, f, 8, 1));
            Assert.AreEqual(6 * 8, sim.State.FloorCells.Count);
            Assert.AreEqual(6 * 8, sim.Grid.BuiltCells, "Bare floor counts as structure.");
            Assert.AreEqual(5, sim.Grid.TopBuiltFloor);
            Assert.AreEqual(6, changed.Count);
            Assert.IsTrue(changed[5].Added);
            Assert.AreEqual(5, changed[5].Rect.Floor);

            // Fill in afterwards, on any floor, in any order.
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 0, 0, 5));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, 7, 0, 0, 4));
            Assert.AreEqual(6 * 8, sim.Grid.BuiltCells, "Building on floor adds no new structure cells.");

            // Laying floor over floor only charges for the new cells.
            long cost;
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceFloor(6, 0, 0, 4, 1), out cost));
            Assert.AreEqual(2 * sim.Balance.FloorBuildCost, cost);
            Assert.AreEqual(RejectReason.CellsOccupied, sim.Validate(Command.PlaceFloor(0, 0, 0, 8, 1)), "Nothing new to lay.");
        }

        [Test]
        public void DemolishClearsWhatStandsOnAFloorFirstAndTheFloorSecond()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 0, 8, 1));
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 1, 4, 1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 0, 0, 0));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 0, 0, 1));

            // The room under the upper floor can go: its floor stays and still carries the floor above.
            TestTower.Do(sim, Command.Demolish(0, 0, 0, 8, 1));
            Assert.AreEqual(1, sim.State.Rooms.Count, "Only the ground room went.");
            Assert.AreEqual(8 + 4, sim.State.FloorCells.Count, "The first demolish leaves the floor.");

            Assert.AreEqual(RejectReason.WouldRemoveSupport, sim.Validate(Command.Demolish(0, 0, 0, 8, 1)), "Floor under the upper floor.");
            var changed = TestTower.Record<FloorChanged>(sim);
            TestTower.Do(sim, Command.Demolish(4, 0, 0, 4, 1));
            Assert.AreEqual(4 + 4, sim.State.FloorCells.Count);
            Assert.IsFalse(changed[0].Added);
            Assert.AreEqual(RejectReason.NoFloor, sim.Validate(Command.PlaceTransport(TestBlueprints.Stairs, 4, 0, 0, 1)));

            // Top down: the room, then the upper floor, then the floor beneath it.
            TestTower.Do(sim, Command.Demolish(0, 0, 1, 4, 1));
            TestTower.Do(sim, Command.Demolish(0, 0, 1, 4, 1));
            TestTower.Do(sim, Command.Demolish(0, 0, 0, 4, 1));
            Assert.AreEqual(0, sim.State.FloorCells.Count);
            Assert.AreEqual(0, sim.Grid.BuiltCells);
            Assert.AreEqual(RejectReason.NothingToDemolish, sim.Validate(Command.Demolish(0, 0, 0, 8, 1)));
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
            poor.FloorBuildCost = 0;
            var sim = new TowerSim(new BlueprintDatabase(TestBlueprints.Rooms(), TestBlueprints.Transports(), TestBlueprints.Cohorts(), poor), SimSettings.Default(1));
            TestTower.EnqueueFloorUnder(sim, Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, 0));
            sim.ApplyPendingCommands();
            Assert.AreEqual(RejectReason.InsufficientFunds, sim.Validate(Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, 0)));

            sim = TestTower.NewSim();
            Assert.AreEqual(RejectReason.UnknownBlueprint, sim.Validate(Command.PlaceRoom("room.nope", 0, 0, 0)));
            Assert.AreEqual(RejectReason.InvalidRotation, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 0, 0, 0, 4)));
            Assert.AreEqual(RejectReason.InvalidSpan, sim.Validate(Command.PlaceTransport(TestBlueprints.Stairs, 0, 0, 0, 9)));
            Assert.AreEqual(RejectReason.InvalidSpan, sim.Validate(Command.PlaceTransport(TestBlueprints.Stairs, 0, 0, 2, 2)));
            Assert.AreEqual(RejectReason.InvalidCarCount, sim.Validate(Command.PlaceTransport(TestBlueprints.Elevator, 0, 0, 0, 5, 9)));
            Assert.AreEqual(RejectReason.NothingToDemolish, sim.Validate(Command.Demolish(5, 0, 0)));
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
            TestTower.EnqueueFloorUnder(sim, good);
            sim.ApplyPendingCommands();
            Assert.AreEqual(RejectReason.None, sim.Validate(good, out cost));
            Assert.AreEqual(500000, cost);
            long before = sim.State.Economy.Balance;
            sim.Enqueue(good);
            sim.Tick();
            Assert.AreEqual(before - cost, sim.State.Economy.Balance);
        }

        [Test]
        public void EachBuildCommandRebuildsItsFloorOnce()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            var topology = TestTower.Record<TopologyChanged>(sim);
            int before = sim.Grid.RegionRebuilds;
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 0, 0, 0)); // width 4
            Assert.AreEqual(before + 1, sim.Grid.RegionRebuilds);
            Assert.AreEqual(1, topology.Count);
            Assert.AreEqual(0, topology[0].Floor);
            TestTower.Run(sim, 50);
            Assert.AreEqual(before + 1, sim.Grid.RegionRebuilds, "Nothing rebuilds while nothing changes.");

            // A twenty-cell floor drag is one command and one rebuild.
            TestTower.Do(sim, Command.PlaceFloor(TestTower.GroundWidth, 0, 0, 20, 1));
            Assert.AreEqual(before + 2, sim.Grid.RegionRebuilds);
        }

        [Test]
        public void TheFloorIsTheWalkwayAndAGapInItMakesTwoRegions()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 0, 9, 1));
            Assert.AreEqual(1, sim.Grid.CountRegions(0));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 2, 0, 0));
            Assert.AreEqual(1, sim.Grid.CountRegions(0), "People walk past a room, it does not block the floor.");
            Assert.IsTrue(sim.Grid.IsWalkableAt(3, 0, 0));
            TestTower.Do(sim, Command.Demolish(7, 0, 0));
            Assert.AreEqual(2, sim.Grid.CountRegions(0));
            Assert.AreNotEqual(sim.Grid.Region[sim.Grid.Index(0, 0, 0)], sim.Grid.Region[sim.Grid.Index(8, 0, 0)]);
            Assert.IsFalse(sim.Grid.IsWalkableAt(7, 0, 0));
        }

        [Test]
        public void RoomEventsCarryTheIdAndCellRectangle()
        {
            TowerSim sim = TestTower.NewSim();
            var placed = TestTower.Record<RoomPlaced>(sim);
            var removed = TestTower.Record<RoomRemoved>(sim);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 10, 0, 0));
            Assert.AreEqual(1, placed.Count);
            int id = placed[0].RoomId;
            Assert.AreEqual(TestBlueprints.Office, placed[0].BlueprintId);
            Assert.AreEqual(10, placed[0].Rect.Column);
            Assert.AreEqual(0, placed[0].Rect.Row);
            Assert.AreEqual(0, placed[0].Rect.Floor);
            Assert.AreEqual(4, placed[0].Rect.Width);
            Assert.AreEqual(1, placed[0].Rect.Depth);
            Assert.AreEqual(CellKind.Room, sim.Grid.Kind[sim.Grid.Index(13, 0, 0)]);
            Assert.AreEqual(id, sim.Grid.Owner[sim.Grid.Index(13, 0, 0)]);

            TestTower.Do(sim, Command.Demolish(12, 0, 0));
            Assert.AreEqual(1, removed.Count);
            Assert.AreEqual(id, removed[0].RoomId);
            Assert.AreEqual(4, removed[0].Rect.Width);
            Assert.AreEqual(CellKind.Empty, sim.Grid.Kind[sim.Grid.Index(13, 0, 0)]);
            Assert.AreEqual(4, sim.Grid.BuiltCells, "The floor the room stood on stays.");
        }

        [Test]
        public void ARoomIsEnteredAtItsDoorCell()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 4, 0, 0)); // door one cell in
            RoomState office = TestTower.LastRoom(sim);
            Assert.IsTrue(office.HasAccess);
            Assert.AreEqual(5, office.AccessColumn);
            Assert.AreEqual(0, office.AccessRow);
        }

        [Test]
        public void ARoomIsUnreachableUntilItsFloorConnectsToAnEntrance()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            var changes = TestTower.Record<RoomReachabilityChanged>(sim);
            // On the lobby's own run of floor: reachable, so no event.
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 0, 0, 0));
            Assert.IsTrue(TestTower.LastRoom(sim).Reachable);
            Assert.AreEqual(0, changes.Count);
            // On a separate run of floor past a gap.
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, TestTower.GroundWidth + 2, 0, 0));
            RoomState island = TestTower.LastRoom(sim);
            Assert.IsFalse(island.Reachable);
            Assert.AreEqual(1, changes.Count);
            Assert.AreEqual(island.Id, changes[0].RoomId);
            // Filling the gap joins the two runs.
            TestTower.Do(sim, Command.PlaceFloor(TestTower.GroundWidth, 0, 0, 2, 1));
            Assert.IsTrue(island.Reachable);
            Assert.AreEqual(2, changes.Count);
            // An upper floor is cut off until a shaft reaches it.
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 0, 0, 1));
            RoomState upstairs = TestTower.LastRoom(sim);
            Assert.IsFalse(upstairs.Reachable);
            TestTower.Do(sim, Command.PlaceFloor(4, 0, 1, 1, 1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, 4, 0, 0, 1));
            Assert.IsTrue(upstairs.Reachable);
        }

        [Test]
        public void DemolishingOnFloorKeepsSupportAndTransportsLeaveCleanly()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 0, 0, 0));
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 1, 4, 1));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.Demolish(2, 0, 0)), "The floor under the room stays and carries the floor above.");
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.Demolish(10, 0, 0)), "Bare floor with nothing above it.");

            var removed = TestTower.Record<TransportRemoved>(sim);
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, 50, 0, 0, 3));
            int cells = sim.Grid.BuiltCells;
            TestTower.Do(sim, Command.Demolish(50, 0, 2)); // any cell of the shaft
            Assert.AreEqual(1, removed.Count);
            Assert.AreEqual(cells, sim.Grid.BuiltCells, "The shaft goes, the floors it passed through stay.");
            Assert.AreEqual(0, sim.State.Transports.Count);
        }
    }
}
