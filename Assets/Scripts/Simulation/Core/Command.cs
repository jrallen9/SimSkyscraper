using Game.Simulation.Blueprints;

namespace Game.Simulation.Core
{
    public enum CommandKind
    {
        PlaceRoom = 0,
        PlaceCorridor = 1,
        PlaceTransport = 2,
        Demolish = 3,
        SetRentSlider = 4,
        PlaceFloor = 5,
        ExtendTransport = 6,
        AddTransportCars = 7,
    }

    /// <summary>
    /// The only way presentation changes the simulation (ADR007). Plain data, one flat class so
    /// pending commands serialize without type tags. Build with the static factories.
    /// </summary>
    public sealed class Command
    {
        public int Id;
        public CommandKind Kind;
        public string BlueprintId;
        public int Column;
        public int Row;
        public int Floor;
        public int Width;
        public int Depth;
        public int Rotation;
        public int TopFloor;
        public int Cars;
        public RoomCategory Category;
        public float Value;
        /// <summary>Room or transport the command acts on, for commands that change something already built.</summary>
        public int TargetId;

        public static Command PlaceRoom(string blueprintId, int column, int row, int floor, int rotation = 0)
        {
            return new Command { Kind = CommandKind.PlaceRoom, BlueprintId = blueprintId, Column = column, Row = row, Floor = floor, Rotation = rotation };
        }

        /// <summary>Places corridor cells over a rectangle on one floor. Cells that are already corridor are skipped.</summary>
        public static Command PlaceCorridor(int column, int row, int floor, int width, int depth)
        {
            return new Command { Kind = CommandKind.PlaceCorridor, Column = column, Row = row, Floor = floor, Width = width, Depth = depth };
        }

        /// <summary>Lays bare floor plate over a rectangle on one floor. Cells that already have plate are skipped.</summary>
        public static Command PlaceFloor(int column, int row, int floor, int width, int depth)
        {
            return new Command { Kind = CommandKind.PlaceFloor, Column = column, Row = row, Floor = floor, Width = width, Depth = depth };
        }

        public static Command PlaceTransport(string blueprintId, int column, int row, int bottomFloor, int topFloor, int cars = 1)
        {
            return new Command { Kind = CommandKind.PlaceTransport, BlueprintId = blueprintId, Column = column, Row = row, Floor = bottomFloor, TopFloor = topFloor, Cars = cars };
        }

        /// <summary>Raises the top of a transport that is already built to a higher floor. The new floors need floor plate.</summary>
        public static Command ExtendTransport(int transportId, int newTopFloor)
        {
            return new Command { Kind = CommandKind.ExtendTransport, TargetId = transportId, TopFloor = newTopFloor };
        }

        /// <summary>Adds cars to an elevator that is already built.</summary>
        public static Command AddTransportCars(int transportId, int cars = 1)
        {
            return new Command { Kind = CommandKind.AddTransportCars, TargetId = transportId, Cars = cars };
        }

        /// <summary>
        /// Removes corridor cells in the rectangle and every room or transport that has a cell in it.
        /// Floor plate under them stays; a rectangle that holds nothing but bare plate removes the plate.
        /// </summary>
        public static Command Demolish(int column, int row, int floor, int width = 1, int depth = 1)
        {
            return new Command { Kind = CommandKind.Demolish, Column = column, Row = row, Floor = floor, Width = width, Depth = depth };
        }

        public static Command SetRentSlider(RoomCategory category, float value)
        {
            return new Command { Kind = CommandKind.SetRentSlider, Category = category, Value = value };
        }
    }
}
