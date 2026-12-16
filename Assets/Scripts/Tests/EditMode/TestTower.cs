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
        public const int CorridorRow = 4;
        public const int RoomRow = 5;
        public const int ElevatorColumn = 24;
        /// <summary>Stairs sit south of the corridor so they do not depend on the elevator's landing to connect.</summary>
        public const int StairsColumn = 10;
        public const int StairsRow = 3;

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
                case CommandKind.PlaceCorridor: width = command.Width; depth = command.Depth; break;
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

        /// <summary>Ground floor with a lobby and a corridor: lobby at (0,0), corridor along row 4 for 24 cells.</summary>
        public static void BuildGround(TowerSim sim)
        {
            Do(sim, Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, 0));
            Do(sim, Command.PlaceCorridor(0, CorridorRow, 0, ElevatorColumn, 1));
        }

        /// <summary>
        /// The scripted tower of S1-08: a lobby, a corridor on every floor, an elevator bank over
        /// the full height, stairs on the lowest floors, and on each floor four offices and two
        /// apartments, with two food counters at ground level.
        /// </summary>
        public static void BuildScripted(TowerSim sim, int topFloor = 19, int cars = 2)
        {
            BuildGround(sim);
            Queue(sim, Command.PlaceCorridor(16, 7, 0, 6, 1)); // filler so the apartments above have support
            Queue(sim, Command.PlaceRoom(TestBlueprints.FoodCounter, 16, RoomRow, 0));
            Queue(sim, Command.PlaceRoom(TestBlueprints.FoodCounter, 19, RoomRow, 0));
            for (int c = 0; c < 16; c += 4) Queue(sim, Command.PlaceRoom(TestBlueprints.Office, c, RoomRow, 0));
            sim.Tick();
            for (int f = 1; f <= topFloor; f++)
            {
                Queue(sim, Command.PlaceCorridor(0, CorridorRow, f, ElevatorColumn, 1));
                for (int c = 0; c < 16; c += 4) Queue(sim, Command.PlaceRoom(TestBlueprints.Office, c, RoomRow, f));
                Queue(sim, Command.PlaceRoom(TestBlueprints.Apartment, 16, RoomRow, f));
                Queue(sim, Command.PlaceRoom(TestBlueprints.Apartment, 19, RoomRow, f));
                sim.Tick();
            }
            Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, ElevatorColumn, CorridorRow, 0, topFloor, cars));
            Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, StairsColumn, StairsRow, 0, System.Math.Min(4, topFloor)));
        }

        /// <summary>One office per floor at the given column from the ground up, so the top one has support. Returns the top one. Its door opens onto (column + 1, CorridorRow).</summary>
        public static RoomState StackOffices(TowerSim sim, int column, int topFloor)
        {
            for (int f = 0; f <= topFloor; f++) Do(sim, Command.PlaceRoom(TestBlueprints.Office, column, RoomRow, f));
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
