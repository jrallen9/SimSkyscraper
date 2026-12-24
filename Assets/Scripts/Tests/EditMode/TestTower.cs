using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Population;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Scripted towers and small helpers shared by the tests.</summary>
    public static class TestTower
    {
        // Side-on model: one row, so everything is laid out along the columns.
        // Rooms 0 to 21, stairs 22, the lobby 23 to 30 with the elevator standing in it at 24.
        public const int ElevatorColumn = 24;
        public const int StairsColumn = 22;
        public const int LobbyColumn = 23;
        /// <summary>Cells of floor on the ground level in the scripted layouts: up to the far end of the lobby.</summary>
        public const int GroundWidth = 34;

        public static TowerSim NewSim(ulong seed = 1, BlueprintDatabase blueprints = null)
        {
            return new TowerSim(blueprints ?? TestBlueprints.BuildRich(), SimSettings.Default(seed));
        }

        /// <summary>Enqueues a command, ticks once and asserts it was accepted.</summary>
        public static void Do(TowerSim sim, Command command)
        {
            if (EnqueueFloorUnder(sim, command)) sim.ApplyPendingCommands();
            RejectReason reason = sim.Validate(command);
            Assert.AreEqual(RejectReason.None, reason, "Command " + command.Kind + " " + command.BlueprintId + " at (" + command.Column + "," + command.Row + "," + command.Floor + ")");
            sim.Enqueue(command);
            sim.Tick();
        }

        /// <summary>Enqueues the floor plate a build command needs, then the command itself.</summary>
        public static int Queue(TowerSim sim, Command command)
        {
            EnqueueFloorUnder(sim, command);
            return sim.Enqueue(command);
        }

        /// <summary>
        /// Rooms, corridors and shafts need floor plate. Most tests are not about plate, so this
        /// lays exactly the plate a command stands on. Returns true if it enqueued anything.
        /// </summary>
        public static bool EnqueueFloorUnder(TowerSim sim, Command command)
        {
            int width, depth, top = command.Floor;
            switch (command.Kind)
            {
                case CommandKind.PlaceRoom:
                    RoomDef room;
                    if (!sim.Blueprints.TryGetRoom(command.BlueprintId, out room) || command.Rotation < 0 || command.Rotation > 3) return false;
                    Game.Simulation.Tower.Footprint.Size(room, command.Rotation, out width, out depth);
                    break;
                case CommandKind.PlaceTransport:
                    TransportDef transport;
                    if (!sim.Blueprints.TryGetTransport(command.BlueprintId, out transport)) return false;
                    width = transport.Width; depth = 1; top = command.TopFloor;
                    break;
                default: return false;
            }
            bool any = false;
            for (int f = command.Floor; f <= top; f++)
            {
                Command floor = Command.PlaceFloor(command.Column, command.Row, f, width, depth);
                RejectReason reason = sim.Validate(floor);
                // Plate on a higher floor of a shaft only becomes valid once the one below is laid.
                if (reason != RejectReason.None && !(any && reason == RejectReason.Unsupported)) continue;
                sim.Enqueue(floor);
                any = true;
            }
            return any;
        }

        public static RoomState LastRoom(TowerSim sim)
        {
            return sim.State.Rooms[sim.State.Rooms.Count - 1];
        }

        /// <summary>Ground floor: floor from column 0 to the far end of the lobby, and the lobby at <see cref="LobbyColumn"/>.</summary>
        public static void BuildGround(TowerSim sim)
        {
            Do(sim, Command.PlaceFloor(0, 0, 0, GroundWidth, 1));
            Do(sim, Command.PlaceRoom(TestBlueprints.Lobby, LobbyColumn, 0, 0));
        }

        /// <summary>Lays floor on an upper level from column 0 up to and including the elevator column.</summary>
        public static Command UpperFloor(int floor)
        {
            return Command.PlaceFloor(0, 0, floor, ElevatorColumn + 1, 1);
        }

        /// <summary>
        /// The scripted tower of S1-08: a lobby, an elevator bank over the full height, stairs on
        /// the lowest floors, and on each floor four offices and two apartments, with two food
        /// counters at ground level in place of the apartments.
        /// </summary>
        public static void BuildScripted(TowerSim sim, int topFloor = 19, int cars = 2)
        {
            BuildGround(sim);
            sim.Enqueue(Command.PlaceRoom(TestBlueprints.FoodCounter, 16, 0, 0));
            sim.Enqueue(Command.PlaceRoom(TestBlueprints.FoodCounter, 19, 0, 0));
            for (int c = 0; c < 16; c += 4) sim.Enqueue(Command.PlaceRoom(TestBlueprints.Office, c, 0, 0));
            sim.Tick();
            for (int f = 1; f <= topFloor; f++)
            {
                sim.Enqueue(UpperFloor(f));
                for (int c = 0; c < 16; c += 4) sim.Enqueue(Command.PlaceRoom(TestBlueprints.Office, c, 0, f));
                sim.Enqueue(Command.PlaceRoom(TestBlueprints.Apartment, 16, 0, f));
                sim.Enqueue(Command.PlaceRoom(TestBlueprints.Apartment, 19, 0, f));
                sim.Tick();
            }
            Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, ElevatorColumn, 0, 0, topFloor, cars));
            Stairwell(sim, StairsColumn, 0, System.Math.Min(4, topFloor));
        }

        /// <summary>A chain of two-floor stairs in one column, from the bottom floor to the top floor.</summary>
        public static void Stairwell(TowerSim sim, int column, int bottomFloor, int topFloor)
        {
            for (int f = bottomFloor; f < topFloor; f++) Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, column, 0, f, f + 1));
        }

        /// <summary>One office per floor at the given column from the ground up. Returns the top one. Its door is at column + 1.</summary>
        public static RoomState StackOffices(TowerSim sim, int column, int topFloor)
        {
            for (int f = 0; f <= topFloor; f++) Do(sim, Command.PlaceRoom(TestBlueprints.Office, column, 0, f));
            return LastRoom(sim);
        }

        /// <summary>Fills a vacant room with tenants at once, the way a completed move-in does.</summary>
        public static void Occupy(TowerSim sim, RoomState room)
        {
            OccupancySystem.MoveIn(sim, room);
        }

        public static void OccupyAll(TowerSim sim)
        {
            foreach (RoomState room in sim.State.Rooms)
                if (room.Occupancy == OccupancyState.Vacant && room.Def.BaseRent > 0) Occupy(sim, room);
        }

        /// <summary>Sets what is on a room's shelves and keeps the goods ledger straight, as if the difference was bought or sent back.</summary>
        public static void SetStock(TowerSim sim, RoomState room, float units)
        {
            sim.State.Economy.Goods.Bought += units - room.Stock;
            room.Stock = units;
            if (room.StockInside > units) room.StockInside = units;
        }

        public static void Run(TowerSim sim, int ticks)
        {
            for (int i = 0; i < ticks; i++) sim.Tick();
        }

        public static List<T> Record<T>(TowerSim sim) where T : struct
        {
            var list = new List<T>();
            sim.Events.Subscribe<T>(list.Add);
            return list;
        }
    }
}
