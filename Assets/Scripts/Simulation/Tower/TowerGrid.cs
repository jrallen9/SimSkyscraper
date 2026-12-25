using System;
using Game.Simulation.Blueprints;

namespace Game.Simulation.Tower
{
    public enum CellKind : byte
    {
        Empty = 0,
        Room = 1,
        // 2 and 3 were the walkable room and the corridor of the deep-floor model (retired 16 December 2026).
        // 4 was Transport: stairs and elevators now stand in front of rooms and are not in the cell layer.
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
        /// <summary>ID of the room occupying the cell; 0 for none. Stairs and elevators stand in front of rooms and are found through TowerSim.TransportAt.</summary>
        public readonly int[] Owner;
        /// <summary>Region ID for walkable cells (the lowest cell index in the region), -1 otherwise.</summary>
        public readonly int[] Region;
        /// <summary>
        /// True where a floor plate was built (TowerState.FloorCells). Plate is structure that
        /// lies under whatever occupies the cell: it gives support and stays when the room,
        /// corridor or shaft on it is demolished.
        /// </summary>
        public readonly bool[] Plate;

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
            Plate = new bool[total];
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

        /// <summary>
        /// People walk along the floor itself, in front of the rooms and shafts on it (side-on
        /// model, owner ruling 16 December 2026). So a cell is walkable exactly when it has plate.
        /// </summary>
        public bool IsWalkable(int index)
        {
            return Plate[index];
        }

        public bool IsWalkableAt(int column, int row, int floor)
        {
            return InBounds(column, row, floor) && Plate[Index(column, row, floor)];
        }

        public void Set(int index, CellKind kind, int owner)
        {
            bool before = HasStructure(index);
            Kind[index] = kind;
            Owner[index] = owner;
            Count(index, before);
        }

        public void SetPlate(int index, bool plate)
        {
            bool before = HasStructure(index);
            Plate[index] = plate;
            Count(index, before);
        }

        /// <summary>True if the cell holds anything: a room, corridor, shaft or bare floor plate.</summary>
        public bool HasStructure(int index)
        {
            return Kind[index] != CellKind.Empty || Plate[index];
        }

        private void Count(int index, bool before)
        {
            bool after = HasStructure(index);
            if (before == after) return;
            int delta = after ? 1 : -1;
            BuiltCells += delta;
            _builtPerFloor[index / CellsPerFloor] += delta;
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

        /// <summary>Most cells a floor may reach out past the floor directly below it.</summary>
        public const int MaxOverhang = 4;

        /// <summary>
        /// Support rule for floor plate (ADR003, owner ruling 16 December 2026).
        /// Ground floor: anywhere on the plot. Basements: level -1 anywhere, deeper levels under plate
        /// on the level above. Above ground a floor may step out past the floors below it: a cell must
        /// be within 4 cells of plate one level down, within 3 of plate two levels down, 2 of three
        /// down, 1 of four down, and must have plate directly under it five levels down.
        /// </summary>
        public bool IsSupported(int column, int row, int floor)
        {
            if (floor == 0 || floor == -1) return true;
            if (floor < 0) return Plate[Index(column, row, floor + 1)];
            for (int k = 1; k <= MaxOverhang + 1 && floor - k >= 0; k++)
                if (!HasPlateWithin(column, row, floor - k, MaxOverhang + 1 - k)) return false;
            return true;
        }

        /// <summary>True if any cell of the row within <paramref name="reach"/> columns has plate.</summary>
        public bool HasPlateWithin(int column, int row, int floor, int reach)
        {
            int from = Math.Max(0, column - reach), to = Math.Min(Columns - 1, column + reach);
            int start = Index(0, row, floor);
            for (int c = from; c <= to; c++)
                if (Plate[start + c]) return true;
            return false;
        }

        /// <summary>Flood fill over the plate cells of one floor: each unbroken run of floor is one region.</summary>
        public void RebuildRegions(int floor)
        {
            RegionRebuilds++;
            int start = (floor - MinFloor) * CellsPerFloor;
            int end = start + CellsPerFloor;
            for (int i = start; i < end; i++) Region[i] = -1;
            for (int i = start; i < end; i++)
            {
                if (Region[i] >= 0 || !Plate[i]) continue;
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
            if (Region[cell] >= 0 || !Plate[cell]) return;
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
        public static void Door(RoomDef def, int rotation, DoorDef door, out int column, out int row, out int stepColumn, out int stepRow, bool mirrored = false)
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
            // A mirrored room is flipped left to right, so its door sits the same distance from the other end.
            // A door in the very middle (a three-cell apartment) would not move at all, so it steps one cell on instead.
            if (mirrored)
            {
                int flipped = w - 1 - x;
                x = flipped == x && x + 1 < w ? x + 1 : flipped;
                if (facing == (int)Facing.East) facing = (int)Facing.West; else if (facing == (int)Facing.West) facing = (int)Facing.East;
            }
            column = x; row = z;
            stepColumn = facing == (int)Facing.East ? 1 : (facing == (int)Facing.West ? -1 : 0);
            stepRow = facing == (int)Facing.North ? 1 : (facing == (int)Facing.South ? -1 : 0);
        }
    }
}
