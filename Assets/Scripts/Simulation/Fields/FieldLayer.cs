using System;
using Game.Simulation.Blueprints;

namespace Game.Simulation.Fields
{
    /// <summary>The layers an overlay can show (S2-01). Values are 0 to 1, higher is more of the thing.</summary>
    public enum FieldLayerId
    {
        Noise = 0,
        Odour = 1,
        Vibration = 2,
        Crowd = 3,
        /// <summary>Desirability of the room standing on each cell. Cells with no room are not valid.</summary>
        Desirability = 4,
        /// <summary>Satisfaction of the tenants of the occupied room standing on each cell. Vacant rooms and empty cells are not valid.</summary>
        Satisfaction = 5,
        /// <summary>Share of the power, and of the water, a room on each built cell would get (Formulas.md 40). Cells with no floor are not valid.</summary>
        Power = 6,
        Water = 7,
        /// <summary>How full the shelves are in every room that holds goods, 0 to 1 (Formulas.md 42). Other cells are not valid.</summary>
        Stock = 8,
    }

    /// <summary>
    /// One float per cell column and floor of the plot, so a view can colour any simulation array as
    /// an overlay (CLAUDE.md "map modes first"). Derived data: never saved, rebuilt from the layout.
    /// </summary>
    public sealed class FieldLayer
    {
        public readonly FieldLayerId Id;
        public readonly int Columns;
        public readonly int FirstFloor;
        public readonly int FloorCount;
        public readonly float[] Values;
        /// <summary>False where the layer has no value, such as desirability on an empty cell. Always true for nuisance.</summary>
        public readonly bool[] Valid;

        public FieldLayer(FieldLayerId id, int columns, int firstFloor, int floorCount)
        {
            Id = id; Columns = columns; FirstFloor = firstFloor; FloorCount = floorCount;
            Values = new float[columns * floorCount];
            Valid = new bool[columns * floorCount];
        }

        public int Index(int column, int floor) { return (floor - FirstFloor) * Columns + column; }

        public bool InBounds(int column, int floor)
        {
            return column >= 0 && column < Columns && floor >= FirstFloor && floor < FirstFloor + FloorCount;
        }

        public float At(int column, int floor)
        {
            return InBounds(column, floor) ? Values[Index(column, floor)] : 0f;
        }

        public bool IsValid(int column, int floor)
        {
            return InBounds(column, floor) && Valid[Index(column, floor)];
        }
    }
}
