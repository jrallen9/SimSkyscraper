using System;
using Game.Simulation.Blueprints;

namespace Game.Simulation.Tower
{
    public enum CellKind : byte
    {
        Empty = 0,
        Room = 1,
        /// <summary>A room people can walk through (a lobby).</summary>
        WalkableRoom = 2,
        Corridor = 3,
        Transport = 4,
    }

    /// <summary>
    /// Cell occupancy and floor regions (ADR003). Derived data: rebuilt from TowerState on load,
    /// never saved. Flat arrays indexed by cell so field layers can share the index.
    /// </summary>
    public sealed class TowerGrid
    {
        public readonly int Columns;
        public readonly int Rows;
        public readonly int MinFloor;
        public readonly int MaxFloor;
        public readonly int FloorCount;
        public readonly int CellsPerFloor;

        public readonly CellKind[] Kind;
        /// <summary>Room or transport ID occupying the cell; 0 for none and for corridor cells.</summary>
        public readonly int[] Owner;
        /// <summary>Region ID for walkable cells (the lowest cell index in the region), -1 otherwise.</summary>
        public readonly int[] Region;

        private readonly int[] _builtPerFloor;
        private readonly int[] _stack;

        public int BuiltCells { get; private set; }
        /// <summary>Number of per-floor region rebuilds since construction. Tests use it to check dirty handling.</summary>
        public int RegionRebuilds { get; private set; }

        public TowerGrid(int columns, int rows, int minFloor, int maxFloor)
        {
            if (columns < 1 || rows < 1 || maxFloor < minFloor || minFloor > 0 || maxFloor < 0)
                throw new ArgumentException("Invalid grid bounds.");
            Columns = columns; Rows = rows; MinFloor = minFloor; MaxFloor = maxFloor;
            FloorCount = maxFloor - minFloor + 1;
            CellsPerFloor = columns * rows;
            int total = FloorCount * CellsPerFloor;
            Kind = new CellKind[total];
            Owner = new int[total];
            Region = new int[total];
            for (int i = 0; i < total; i++) Region[i] = -1;
            _builtPerFloor = new int[FloorCount];
            _stack = new int[CellsPerFloor];
        }

        public int Index(int column, int row, int floor)
        {
            return ((floor - MinFloor) * Rows + row) * Columns + column;
        }

        public void Decompose(int index, out int column, out int row, out int floor)
        {
            column = index % Columns;
            int rest = index / Columns;
            row = rest % Rows;
            floor = rest / Rows + MinFloor;
        }

        public bool InBounds(int column, int row, int floor)
        {
            return column >= 0 && column < Columns && row >= 0 && row < Rows && floor >= MinFloor && floor <= MaxFloor;
        }

        public static bool IsWalkable(CellKind kind)
        {
            return kind >= CellKind.WalkableRoom;
        }

        public bool IsWalkableAt(int column, int row, int floor)
        {
            return InBounds(column, row, floor) && IsWalkable(Kind[Index(column, row, floor)]);
        }

        public void Set(int index, CellKind kind, int owner)
        {
            int floorIndex = index / CellsPerFloor;
            if (Kind[index] == CellKind.Empty && kind != CellKind.Empty) { BuiltCells++; _builtPerFloor[floorIndex]++; }
            else if (Kind[index] != CellKind.Empty && kind == CellKind.Empty) { BuiltCells--; _builtPerFloor[floorIndex]--; }
            Kind[index] = kind;
            Owner[index] = owner;
        }

        /// <summary>Highest floor with any built cell; 0 if nothing is built above ground.</summary>
        public int TopBuiltFloor
        {
            get
            {
                for (int i = FloorCount - 1; i >= 0; i--)
                    if (_builtPerFloor[i] > 0) return Math.Max(0, i + MinFloor);
                return 0;
            }
        }

        /// <summary>
        /// Support rule (ADR003): the ground floor is always buildable, a cell above ground needs
        /// the cell below it built, a cell below ground needs the cell above it built.
        /// </summary>
        public bool IsSupported(int column, int row, int floor)
        {
            if (floor == 0) return true;
            int other = floor > 0 ? floor - 1 : floor + 1;
            return Kind[Index(column, row, other)] != CellKind.Empty;
        }

        /// <summary>Flood fill over the walkable cells of one floor.</summary>
        public void RebuildRegions(int floor)
        {
            RegionRebuilds++;
            int start = (floor - MinFloor) * CellsPerFloor;
            int end = start + CellsPerFloor;
            for (int i = start; i < end; i++) Region[i] = -1;
            for (int i = start; i < end; i++)
            {
                if (Region[i] >= 0 || !IsWalkable(Kind[i])) continue;
                int top = 0;
                _stack[top++] = i;
                Region[i] = i;
                while (top > 0)
                {
                    int cell = _stack[--top];
                    int local = cell - start;
                    int column = local % Columns;
                    int row = local / Columns;
                    if (column > 0) Visit(cell - 1, i, ref top);
                    if (column < Columns - 1) Visit(cell + 1, i, ref top);
                    if (row > 0) Visit(cell - Columns, i, ref top);
                    if (row < Rows - 1) Visit(cell + Columns, i, ref top);
                }
            }
        }

        private void Visit(int cell, int region, ref int top)
        {
            if (Region[cell] >= 0 || !IsWalkable(Kind[cell])) return;
            Region[cell] = region;
            _stack[top++] = cell;
        }

        /// <summary>Number of distinct regions on a floor.</summary>
        public int CountRegions(int floor)
        {
            int start = (floor - MinFloor) * CellsPerFloor;
            int count = 0;
            for (int i = start; i < start + CellsPerFloor; i++)
                if (Region[i] == i) count++;
            return count;
        }
    }

    /// <summary>Footprint and door geometry under rotation. Rotation is in clockwise quarter turns seen from above.</summary>
    public static class Footprint
    {
        public static void Size(RoomDef def, int rotation, out int width, out int depth)
        {
            if ((rotation & 1) == 0) { width = def.Width; depth = def.Depth; }
            else { width = def.Depth; depth = def.Width; }
        }

        /// <summary>The door's cell relative to the rotated footprint origin, and the offset to the cell it opens onto.</summary>
        public static void Door(RoomDef def, int rotation, DoorDef door, out int column, out int row, out int stepColumn, out int stepRow)
        {
            int x = door.Column, z = door.Row, w = def.Width, d = def.Depth;
            int facing = (int)door.Facing;
            for (int i = 0; i < rotation; i++)
            {
                int nx = z, nz = w - 1 - x;
                x = nx; z = nz;
                int t = w; w = d; d = t;
                facing = (facing + 1) & 3;
            }
            column = x; row = z;
            stepColumn = facing == (int)Facing.East ? 1 : (facing == (int)Facing.West ? -1 : 0);
            stepRow = facing == (int)Facing.North ? 1 : (facing == (int)Facing.South ? -1 : 0);
        }
    }
}
