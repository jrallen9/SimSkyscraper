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
            Assert.AreEqual(RejectReason.OutOfBounds, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 0, 0, 131)));
            Assert.AreEqual(RejectReason.OutOfBounds, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 0, 0, 0, 1)), "Turned on its side a room would be four deep.");
        }

        [Test]
        public void RejectsOverlap()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            Assert.AreEqual(RejectReason.CellsOccupied, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, TestTower.LobbyColumn - 2, 0, 0)));
            Assert.AreEqual(RejectReason.CellsOccupied, sim.Validate(Command.PlaceRoom(TestBlueprints.Lobby, TestTower.LobbyColumn + 4, 0, 0)));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, 10, 0, 0, 0));
            Assert.AreEqual(RejectReason.CellsOccupied, sim.Validate(Command.PlaceTransport(TestBlueprints.Elevator, 10, 0, 0, 0)), "One shaft per cell.");
            Assert.AreEqual(RejectReason.CellsOccupied, sim.Validate(Command.PlaceTransport(TestBlueprints.Stairs, 10, 0, 0, 1)));
            Assert.AreEqual(RejectReason.CellsOccupied, sim.Validate(Command.PlaceFloor(0, 0, 0, 4, 1)), "Nothing new to lay.");
        }

        [Test]
        public void ARoomCannotBePlacedWithoutFloorUnderIt()
        {
            TowerSim sim = TestTower.NewSim();
            Assert.AreEqual(RejectReason.NoFloor, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 10, 0, 0)), "Bare ground is not a floor.");
            TestTower.Do(sim, Command.PlaceFloor(10, 0, 0, 5, 1));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 10, 0, 0)));
            Assert.AreEqual(RejectReason.NoFloor, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 12, 0, 0)), "Half on the floor, half off it.");
        }

        [Test]
        public void ARoomLaysItsOwnFloorOutToAnElevatorOnTheLevel()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            long floorCost = sim.Balance.FloorBuildCost;
            long officeCost;
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 0, 0, 0), out officeCost), "On floor that is there, a room costs only itself.");
            Assert.AreEqual(RejectReason.NoFloor, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 12, 0, 1)), "No elevator on level 1 yet.");

            // An elevator from the ground to level 2 at column 10; it lays only the tiles under itself.
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, 10, 0, 0, 2));
            TransportState elevator = sim.State.Transports[sim.State.Transports.Count - 1];
            int shaftEnd = elevator.Column + elevator.Def.Width; // first column right of the shaft
            int before = sim.State.FloorCells.Count;

            // Three columns right of the shaft: the room lays floor under itself and across the gap.
            int officeWidth = 0, depth;
            RoomDef office;
            sim.Blueprints.TryGetRoom(TestBlueprints.Office, out office);
            Footprint.Size(office, 0, out officeWidth, out depth);
            int at = shaftEnd + 3;
            long cost;
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, at, 0, 1), out cost));
            Assert.AreEqual(officeCost + (3 + officeWidth) * floorCost, cost, "The new floor is paid for, tile by tile.");
            int start, span, cells;
            Assert.IsTrue(sim.RoomFloorSpan(Command.PlaceRoom(TestBlueprints.Office, at, 0, 1), out start, out span, out cells));
            Assert.AreEqual(shaftEnd, start);
            Assert.AreEqual(3 + officeWidth, span);
            Assert.AreEqual(3 + officeWidth, cells);
            Assert.AreEqual(before, sim.State.FloorCells.Count, "Asking lays nothing.");

            long cash = sim.State.Economy.Balance;
            var laid = TestTower.Record<FloorChanged>(sim);
            sim.Enqueue(Command.PlaceRoom(TestBlueprints.Office, at, 0, 1)); // not TestTower.Do, which lays floor first
            sim.Tick();
            Assert.AreEqual(3 + officeWidth, laid.Count, "The view hears of each new tile.");
            Assert.AreEqual(1, TestTower.LastRoom(sim).Floor);
            Assert.AreEqual(before + 3 + officeWidth, sim.State.FloorCells.Count);
            Assert.AreEqual(cash - cost, sim.State.Economy.Balance);
            for (int col = elevator.Column; col < at + officeWidth; col++) Assert.IsTrue(sim.Grid.Plate[sim.Grid.Index(col, 0, 1)], "Unbroken floor from the shaft to the far side of the room.");
            Assert.IsFalse(sim.Grid.Plate[sim.Grid.Index(at + officeWidth, 0, 1)], "And no further.");
            Assert.IsFalse(sim.Grid.Plate[sim.Grid.Index(elevator.Column - 1, 0, 1)]);

            // Left of the shaft, on the same level: the gap is filled the other way.
            int left = elevator.Column - 2 - officeWidth;
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, left, 0, 1), out cost));
            Assert.AreEqual(officeCost + (2 + officeWidth) * floorCost, cost);

            // Next to floor that is already joined to the elevator, only the missing tiles are laid.
            int beside = at + officeWidth + 1;
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, beside, 0, 1), out cost));
            Assert.AreEqual(officeCost + (1 + officeWidth) * floorCost, cost, "Only as far as the nearest floor.");

            // A level the elevator does not reach is still refused.
            Assert.AreEqual(RejectReason.NoFloor, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, at, 0, 3)));
            // Too far out for the floors below to carry: refused whole, nothing half built.
            int far = TestTower.GroundWidth + TowerGrid.MaxOverhang + 1;
            Assert.AreEqual(RejectReason.Unsupported, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, far, 0, 1)));
        }

        [Test]
        public void AnElevatorStartsOnOneFloorAndLaysItsOwnFloorTileAsItIsExtendedUpAndDown()
        {
            TowerSim sim = TestTower.NewSim();
            TransportDef def;
            sim.Blueprints.TryGetTransport(TestBlueprints.Elevator, out def);
            long cost, tile = sim.Balance.FloorBuildCost;

            // On bare ground: one floor of shaft, one car, and the tile it stands on.
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceTransport(TestBlueprints.Elevator, 30, 0, 0, 0), out cost));
            Assert.AreEqual(def.BuildCostBase + def.BuildCostPerFloor + def.BuildCostPerCar + tile, cost);
            sim.Enqueue(Command.PlaceTransport(TestBlueprints.Elevator, 30, 0, 0, 0));
            sim.Tick();
            TransportState shaft = sim.State.Transports[0];
            Assert.AreEqual(0, shaft.BottomFloor);
            Assert.AreEqual(0, shaft.TopFloor);
            Assert.AreEqual(1, sim.State.FloorCells.Count);
            TestTower.Run(sim, 50); // a shaft with nowhere to go idles without trouble

            // Up three floors: each new level gets its tile.
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.ExtendTransport(shaft.Id, 3), out cost));
            Assert.AreEqual(3 * def.BuildCostPerFloor + 3 * tile, cost);
            sim.Enqueue(Command.ExtendTransport(shaft.Id, 3));
            sim.Tick();
            Assert.AreEqual(3, shaft.TopFloor);
            Assert.IsTrue(sim.Grid.Plate[sim.Grid.Index(30, 0, 3)]);

            // Down into the basement.
            var changed = TestTower.Record<TransportChanged>(sim);
            sim.Enqueue(Command.ExtendTransport(shaft.Id, -2));
            sim.Tick();
            Assert.AreEqual(-2, shaft.BottomFloor);
            Assert.AreEqual(-2, changed[0].BottomFloor);
            Assert.AreEqual(6, sim.State.FloorCells.Count);
            Assert.AreEqual(12, shaft.Queues.Count, "Two queues for each of six floors.");
            for (int f = -2; f <= 3; f++)
            {
                Assert.AreEqual(f, shaft.QueueAt(f, 1).Floor);
                Assert.AreEqual(-1, shaft.QueueAt(f, -1).Direction);
            }
            Assert.AreEqual(RejectReason.InvalidSpan, sim.Validate(Command.ExtendTransport(shaft.Id, 1)), "Already served.");
            Assert.AreEqual(RejectReason.OutOfBounds, sim.Validate(Command.ExtendTransport(shaft.Id, -11)));
            Assert.AreEqual(RejectReason.InvalidSpan, sim.Validate(Command.ExtendTransport(shaft.Id, 29)), "More than the type can span.");

            // A room at each end is in reach once a lobby stands on the ground floor.
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Lobby, 27, 0, 0));
            TestTower.Do(sim, Command.PlaceFloor(26, 0, -1, 4, 1));
            TestTower.Do(sim, Command.PlaceFloor(26, 0, -2, 4, 1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 26, 0, -2));
            Assert.IsTrue(TestTower.LastRoom(sim).Reachable, "The basement office is served by the shaft.");
            TestTower.Run(sim, 300);
            TowerSim loaded; Game.Simulation.Save.SaveHeader header; string error;
            Assert.IsTrue(Game.Simulation.Save.SaveCodec.TryLoad(Game.Simulation.Save.SaveCodec.Save(sim, "0.1.0", "t", "t"), sim.Blueprints, out loaded, out header, out error), error);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
        }

        [Test]
        public void AFloorMayStepOutPastTheFloorsBelowItInAPyramid()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.Do(sim, Command.PlaceFloor(20, 0, 0, 10, 1)); // ground: columns 20 to 29
            // One level up: four tiles wider on each side.
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceFloor(16, 0, 1, 18, 1)));
            Assert.AreEqual(RejectReason.Unsupported, sim.Validate(Command.PlaceFloor(15, 0, 1, 19, 1)), "Five past the edge.");
            TestTower.Do(sim, Command.PlaceFloor(16, 0, 1, 18, 1));
            // Two levels up: three wider than the ground floor, although floor 1 reaches further.
            Assert.AreEqual(RejectReason.Unsupported, sim.Validate(Command.PlaceFloor(16, 0, 2, 1, 1)));
            TestTower.Do(sim, Command.PlaceFloor(17, 0, 2, 16, 1));
            TestTower.Do(sim, Command.PlaceFloor(18, 0, 3, 14, 1)); // two wider
            Assert.AreEqual(RejectReason.Unsupported, sim.Validate(Command.PlaceFloor(17, 0, 3, 1, 1)));
            TestTower.Do(sim, Command.PlaceFloor(19, 0, 4, 12, 1)); // one wider
            Assert.AreEqual(RejectReason.Unsupported, sim.Validate(Command.PlaceFloor(18, 0, 4, 1, 1)));
            // Five levels up there is no overhang left: the base has to be extended first.
            Assert.AreEqual(RejectReason.Unsupported, sim.Validate(Command.PlaceFloor(19, 0, 5, 1, 1)));
            TestTower.Do(sim, Command.PlaceFloor(20, 0, 5, 10, 1));
            TestTower.Do(sim, Command.PlaceFloor(19, 0, 0, 1, 1));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceFloor(19, 0, 5, 1, 1)));

            // Taking away floor that an overhang leans on is refused; taking the overhang itself is not.
            Assert.AreEqual(RejectReason.WouldRemoveSupport, sim.Validate(Command.Demolish(19, 0, 0, 2, 1)));
            Assert.AreEqual(RejectReason.WouldRemoveSupport, sim.Validate(Command.Demolish(17, 0, 2, 16, 1)), "Floor 3 stands on it.");
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.Demolish(16, 0, 1, 1, 1)), "Nothing above reaches this far out.");
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.Demolish(19, 0, 4, 1, 1)));
        }

        [Test]
        public void BasementsRunTheWidthOfThePlotAndAreDugDownward()
        {
            TowerSim sim = TestTower.NewSim();
            Assert.AreEqual(-10, sim.Grid.MinFloor);
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceFloor(0, 0, -1, sim.Grid.Columns, 1)), "Level -1 needs nothing above it.");
            Assert.AreEqual(RejectReason.Unsupported, sim.Validate(Command.PlaceFloor(0, 0, -2, 4, 1)), "Deeper levels are dug under the one above.");
            TestTower.Do(sim, Command.PlaceFloor(0, 0, -1, sim.Grid.Columns, 1));
            for (int f = -2; f >= -10; f--) TestTower.Do(sim, Command.PlaceFloor(0, 0, f, sim.Grid.Columns, 1));
            Assert.AreEqual(RejectReason.OutOfBounds, sim.Validate(Command.PlaceFloor(0, 0, -11, 4, 1)));
            Assert.AreEqual(RejectReason.WouldRemoveSupport, sim.Validate(Command.Demolish(0, 0, -3, 4, 1)));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.Demolish(0, 0, -10, 4, 1)));
            Assert.AreEqual(RejectReason.WrongFloor, sim.Validate(Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, -1)));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 0, 0, -4));
            Assert.AreEqual(0, sim.Grid.TopBuiltFloor);
        }

        [Test]
        public void ARoomFlipsItsDoorToClearAShaftAndRefusesWhenBothDoorCellsAreCovered()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, TestTower.UpperFloor(1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, 13, 0, 0, 1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 12, 0, 1));
            RoomState office = sim.State.Rooms[sim.State.Rooms.Count - 1];
            Assert.IsTrue(office.Mirrored);
            Assert.AreEqual(14, office.AccessColumn, "The flipped door is the cell from the far end.");
            // A shaft cannot now be put over the flipped door, but can go over the cell the door left.
            Assert.AreEqual(RejectReason.BlocksDoor, sim.Validate(Command.PlaceTransport(TestBlueprints.Stairs, 14, 0, 1, 2)));

            // Doors at 13 and 14 both covered: no way to fit it.
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, 14, 0, 0, 0));
            Assert.AreEqual(RejectReason.BlocksDoor, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 12, 0, 0)));
        }

        [Test]
        public void AThreeCellRoomStepsItsMiddleDoorAsideToFitBehindAShaft()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, TestTower.UpperFloor(1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, 13, 0, 0, 1));

            // Apartment at 12 to 14: its door is the middle cell, 13, under the shaft. Flipped, the door steps to 14.
            Command behind = Command.PlaceRoom(TestBlueprints.Apartment, 12, 0, 1);
            Assert.IsTrue(sim.WouldMirrorRoom(behind));
            TestTower.Do(sim, behind);
            RoomState home = sim.State.Rooms[sim.State.Rooms.Count - 1];
            Assert.IsTrue(home.Mirrored);
            Assert.AreEqual(14, home.AccessColumn);
            // The stepped door is protected like any other; the cell the door left is not.
            Assert.AreEqual(RejectReason.BlocksDoor, sim.Validate(Command.PlaceTransport(TestBlueprints.Stairs, 14, 0, 1, 2)));

            // A shaft over an end cell leaves the middle door alone.
            Command beside = Command.PlaceRoom(TestBlueprints.Apartment, 15, 0, 1);
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, 15, 0, 0, 1));
            Assert.IsFalse(sim.WouldMirrorRoom(beside));
            TestTower.Do(sim, beside);
            Assert.AreEqual(16, sim.State.Rooms[sim.State.Rooms.Count - 1].AccessColumn);

            // Shafts over the middle and the cell after it: nowhere for the door.
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, 21, 0, 0, 1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, 22, 0, 0, 1));
            Assert.AreEqual(RejectReason.BlocksDoor, sim.Validate(Command.PlaceRoom(TestBlueprints.Apartment, 20, 0, 1)));
        }

        [Test]
        public void StairsAndElevatorsStandInFrontOfRoomsButNotInFrontOfADoor()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, TestTower.UpperFloor(1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 4, 0, 0)); // cells 4 to 7, door at 5
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 4, 0, 1));
            Assert.AreEqual(RejectReason.BlocksDoor, sim.Validate(Command.PlaceTransport(TestBlueprints.Elevator, 5, 0, 0, 1)));
            Assert.AreEqual(RejectReason.BlocksDoor, sim.Validate(Command.PlaceTransport(TestBlueprints.Stairs, 5, 0, 0, 1)));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, 7, 0, 0, 1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, 4, 0, 0, 1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.LobbyColumn + 2, 0, 0, 0)); // a lobby has no door to block
            Assert.AreEqual(CellKind.Room, sim.Grid.Kind[sim.Grid.Index(7, 0, 0)], "The room is still there behind the shaft.");
            Assert.IsTrue(sim.State.Rooms[2].Reachable);

            // A room can go in behind a shaft that is already built, unless its door would be behind it.
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, 13, 0, 0, 1));
            // Office at 12 to 15 has its door at 13, under the shaft; flipped, the door is at 14 and clear.
            Assert.IsTrue(sim.WouldMirrorRoom(Command.PlaceRoom(TestBlueprints.Office, 12, 0, 0)));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 12, 0, 0)));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 10, 0, 0)));
            Assert.IsFalse(sim.WouldMirrorRoom(Command.PlaceRoom(TestBlueprints.Office, 10, 0, 0)));

            // One cell takes what is in front first, the room second. A wider drag takes both.
            int rooms = sim.State.Rooms.Count;
            TestTower.Do(sim, Command.Demolish(7, 0, 0));
            Assert.AreEqual(3, sim.State.Transports.Count, "The elevator in front went.");
            Assert.AreEqual(rooms, sim.State.Rooms.Count);
            TestTower.Do(sim, Command.Demolish(7, 0, 0));
            Assert.AreEqual(rooms - 1, sim.State.Rooms.Count, "Then the office behind it.");
            TestTower.Do(sim, Command.Demolish(4, 0, 1, 4, 1));
            Assert.AreEqual(2, sim.State.Transports.Count);
            Assert.AreEqual(rooms - 2, sim.State.Rooms.Count);
        }

        [Test]
        public void StairsAreTwoFloorsTallAndChainIntoAStairwell()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            Assert.AreEqual(RejectReason.InvalidSpan, sim.Validate(Command.PlaceTransport(TestBlueprints.Stairs, 10, 0, 0, 2)));
            Assert.AreEqual(RejectReason.InvalidSpan, sim.Validate(Command.PlaceTransport(TestBlueprints.Stairs, 10, 0, 0, 0)));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, 10, 0, 0, 1));
            Assert.IsTrue(sim.Grid.Plate[sim.Grid.Index(10, 0, 1)], "The stairs laid their own landing.");
            Assert.AreEqual(RejectReason.CellsOccupied, sim.Validate(Command.PlaceTransport(TestBlueprints.Stairs, 10, 0, 0, 1)));
            Assert.AreEqual(RejectReason.InvalidSpan, sim.Validate(Command.ExtendTransport(sim.State.Transports[0].Id, 2)), "Stairs are chained, not stretched.");
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, 10, 0, 1, 2));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, 10, 0, 2, 3));
            Assert.AreEqual(3, sim.State.Transports.Count);
            TestTower.Do(sim, Command.PlaceFloor(7, 0, 3, 3, 1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 7, 0, 3));
            Assert.IsTrue(TestTower.LastRoom(sim).Reachable, "Three flights reach the third floor.");
            Assert.Greater(sim.RouteCost(TestTower.LastRoom(sim).Id, sim.State.Rooms[0].Id), 0f);
        }

        [Test]
        public void StairsAndEscalatorsStackInAnyMixAndOnAnyCellOfTheLanding()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Escalator, 10, 0, 0, 1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, 11, 0, 1, 2));      // stairs on the right-hand landing cell
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Escalator, 10, 0, 2, 3));   // escalator back on top of the stairs
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Escalator, 11, 0, 3, 4));   // offset by one: still one shared cell
            Assert.AreEqual(RejectReason.CellsOccupied, sim.Validate(Command.PlaceTransport(TestBlueprints.Stairs, 11, 0, 1, 2)), "The same flight twice.");
            Assert.AreEqual(4, sim.State.Transports.Count);
        }

        [Test]
        public void ALobbyCanBeBuiltToAnyWidth()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 0, 40, 1));
            long cost;
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, 0, 0, 20), out cost));
            Assert.AreEqual(500000L * 20 / 8, cost, "Cost goes with the width.");
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, 0, 0, 1)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 0, 0, 0, 0, 6)), "Only a lobby stretches.");
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, 0, 0, 20));
            RoomState lobby = TestTower.LastRoom(sim);
            Assert.AreEqual(20, lobby.Width);
            Assert.AreEqual(20, lobby.Rect.Width);
            Assert.AreEqual(CellKind.Room, sim.Grid.Kind[sim.Grid.Index(19, 0, 0)]);
            Assert.AreEqual(RejectReason.CellsOccupied, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 19, 0, 0)));
            Assert.AreEqual(5000L * 20 / 8, lobby.Scaled(lobby.Def.BaseUpkeep));
            TowerSim loaded; Game.Simulation.Save.SaveHeader header; string error;
            Assert.IsTrue(Game.Simulation.Save.SaveCodec.TryLoad(Game.Simulation.Save.SaveCodec.Save(sim, "0.1.0", "t", "t"), sim.Blueprints, out loaded, out header, out error), error);
            Assert.AreEqual(20, loaded.State.Rooms[0].Width);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
        }

        [Test]
        public void AQuickFillRunsToTheNearestFloorOrAsFarAsTheFloorsBelowCarry()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.Do(sim, Command.PlaceFloor(20, 0, 0, 4, 1));
            TestTower.Do(sim, Command.PlaceFloor(40, 0, 0, 4, 1));
            int start, width;
            Assert.IsTrue(sim.FloorFillSpan(30, 0, 0, out start, out width));
            Assert.AreEqual(24, start);
            Assert.AreEqual(16, width, "The gap between the two runs of floor.");
            Assert.IsFalse(sim.FloorFillSpan(21, 0, 0, out start, out width), "There is floor here already.");
            Assert.IsTrue(sim.FloorFillSpan(10, 0, 0, out start, out width));
            Assert.AreEqual(0, start);
            Assert.AreEqual(20, width, "From the edge of the plot to the first floor tile.");
            // One level up the fill stops where the overhang ends.
            Assert.IsTrue(sim.FloorFillSpan(21, 0, 1, out start, out width));
            Assert.AreEqual(16, start);
            Assert.AreEqual(12, width);
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceFloor(start, 0, 1, width, 1)));
            Assert.IsFalse(sim.FloorFillSpan(30, 0, 1, out start, out width), "Nothing below to carry it.");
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
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.PlaceFloor(0, 0, 1, 12, 1)), "Four columns may hang over the edge.");
            Assert.AreEqual(RejectReason.Unsupported, sim.Validate(Command.PlaceFloor(0, 0, 1, 13, 1)), "Five may not.");
            for (int f = 1; f <= 5; f++) TestTower.Do(sim, Command.PlaceFloor(0, 0, f, 8, 1));
            Assert.AreEqual(6 * 8, sim.State.FloorCells.Count);
            Assert.AreEqual(6 * 8, sim.Grid.BuiltCells, "Bare floor counts as structure.");
            Assert.AreEqual(5, sim.Grid.TopBuiltFloor);
            Assert.AreEqual(6, changed.Count);
            Assert.IsTrue(changed[5].Added);
            Assert.AreEqual(5, changed[5].Rect.Floor);

            // Fill in afterwards, on any floor, in any order.
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 0, 0, 5));
            TestTower.Stairwell(sim, 7, 0, 4);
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
            Assert.AreEqual(RejectReason.NoFloor, sim.Validate(Command.PlaceRoom(TestBlueprints.Office, 4, 0, 0)));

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
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, 50, 0, 0, 3));
            int cells = sim.Grid.BuiltCells;
            TestTower.Do(sim, Command.Demolish(50, 0, 2)); // any cell of the shaft
            Assert.AreEqual(1, removed.Count);
            Assert.AreEqual(cells, sim.Grid.BuiltCells, "The shaft goes, the floors it passed through stay.");
            Assert.AreEqual(0, sim.State.Transports.Count);
        }
    }
}
