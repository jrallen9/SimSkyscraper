using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Transport;

namespace Game.Simulation.Tower
{
    /// <summary>
    /// Validation and application of build commands (ADR003, ADR007). Validate is a pure query,
    /// used both by the command system and by build previews.
    ///
    /// Floor first (owner ruling 2026-12-16): rooms, corridors and shafts can only be placed on
    /// floor plate. Plate is what carries the support rule, so everything else needs no support
    /// check of its own, and demolishing what stands on plate never removes support.
    /// </summary>
    internal static class BuildRules
    {
        public static RejectReason Validate(TowerSim sim, Command c, out long cost)
        {
            cost = 0;
            switch (c.Kind)
            {
                case CommandKind.PlaceRoom: return ValidateRoom(sim, c, out cost);
                case CommandKind.PlaceCorridor: return ValidateCorridor(sim, c, out cost);
                case CommandKind.PlaceFloor: return ValidateFloor(sim, c, out cost);
                case CommandKind.PlaceTransport: return ValidateTransport(sim, c, out cost);
                case CommandKind.ExtendTransport: return ValidateExtend(sim, c, out cost);
                case CommandKind.AddTransportCars: return ValidateAddCars(sim, c, out cost);
                case CommandKind.Demolish: return ValidateDemolish(sim, c, null);
                case CommandKind.SetRentSlider:
                    bool rentable = c.Category == RoomCategory.Residential || c.Category == RoomCategory.Commercial || c.Category == RoomCategory.Workplace;
                    bool inRange = c.Value >= sim.Balance.RentSliderMin && c.Value <= sim.Balance.RentSliderMax;
                    return rentable && inRange ? RejectReason.None : RejectReason.InvalidValue;
                default: return RejectReason.InvalidValue;
            }
        }

        public static void Apply(TowerSim sim, Command c, long cost)
        {
            switch (c.Kind)
            {
                case CommandKind.PlaceRoom: ApplyRoom(sim, c, cost); break;
                case CommandKind.PlaceCorridor: ApplyCorridor(sim, c, cost); break;
                case CommandKind.PlaceFloor: ApplyFloor(sim, c, cost); break;
                case CommandKind.PlaceTransport: ApplyTransport(sim, c, cost); break;
                case CommandKind.ExtendTransport: ApplyExtend(sim, c, cost); break;
                case CommandKind.AddTransportCars: ApplyAddCars(sim, c, cost); break;
                case CommandKind.Demolish:
                    var targets = new DemolishTargets();
                    ValidateDemolish(sim, c, targets);
                    ApplyDemolish(sim, targets);
                    break;
                case CommandKind.SetRentSlider:
                    sim.State.Economy.RentSliders[(int)c.Category] = c.Value;
                    sim.Events.Raise(new RentSliderChanged { Category = c.Category, Value = c.Value });
                    break;
            }
        }

        // ---- Rooms ----

        private static RejectReason ValidateRoom(TowerSim sim, Command c, out long cost)
        {
            cost = 0;
            RoomDef def;
            if (!sim.Blueprints.TryGetRoom(c.BlueprintId, out def)) return RejectReason.UnknownBlueprint;
            if (c.Rotation < 0 || c.Rotation > 3) return RejectReason.InvalidRotation;
            int w, d;
            Footprint.Size(def, c.Rotation, out w, out d);
            TowerGrid grid = sim.Grid;
            if (!grid.InBounds(c.Column, c.Row, c.Floor) || !grid.InBounds(c.Column + w - 1, c.Row + d - 1, c.Floor)) return RejectReason.OutOfBounds;
            if ((def.PlacementRules & PlacementRules.GroundOnly) != 0 && c.Floor != 0) return RejectReason.WrongFloor;
            if ((def.PlacementRules & PlacementRules.BelowGroundOnly) != 0 && c.Floor >= 0) return RejectReason.WrongFloor;
            if ((def.PlacementRules & PlacementRules.MinFloor) != 0 && c.Floor < def.MinFloor) return RejectReason.WrongFloor;
            if ((def.PlacementRules & PlacementRules.MaxFloor) != 0 && c.Floor > def.MaxFloor) return RejectReason.WrongFloor;
            for (int r = 0; r < d; r++)
                for (int col = 0; col < w; col++)
                    if (grid.Kind[grid.Index(c.Column + col, c.Row + r, c.Floor)] != CellKind.Empty) return RejectReason.CellsOccupied;
            for (int r = 0; r < d; r++)
                for (int col = 0; col < w; col++)
                    if (!grid.Plate[grid.Index(c.Column + col, c.Row + r, c.Floor)]) return RejectReason.NoFloor;
            cost = def.BuildCost;
            return cost > sim.State.Economy.Balance ? RejectReason.InsufficientFunds : RejectReason.None;
        }

        private static void ApplyRoom(TowerSim sim, Command c, long cost)
        {
            RoomDef def;
            sim.Blueprints.TryGetRoom(c.BlueprintId, out def);
            var room = new RoomState
            {
                Id = sim.State.NextRoomId++,
                BlueprintId = def.Id,
                Column = c.Column,
                Row = c.Row,
                Floor = c.Floor,
                Rotation = c.Rotation,
                BuiltOnDay = sim.CurrentDay,
                Satisfaction = sim.Balance.NewTenantSatisfaction,
                Desirability = sim.Balance.DefaultDesirability,
            };
            sim.BindRoom(room, def);
            sim.State.Rooms.Add(room);
            sim.RoomsById.Add(room.Id, room);
            if (def.Category == RoomCategory.Entrance) sim.Entrances.Add(room);
            CellKind kind = def.Walkable ? CellKind.WalkableRoom : CellKind.Room;
            for (int r = 0; r < room.Depth; r++)
                for (int col = 0; col < room.Width; col++)
                    sim.Grid.Set(sim.Grid.Index(room.Column + col, room.Row + r, room.Floor), kind, room.Id);
            sim.MarkFloorDirty(room.Floor);
            sim.Post(LedgerCategory.Construction, -cost);
            sim.Events.Raise(new RoomPlaced { RoomId = room.Id, BlueprintId = def.Id, Rect = room.Rect, Rotation = room.Rotation });
        }

        internal static void RemoveRoom(TowerSim sim, RoomState room)
        {
            for (int r = 0; r < room.Depth; r++)
                for (int col = 0; col < room.Width; col++)
                    sim.Grid.Set(sim.Grid.Index(room.Column + col, room.Row + r, room.Floor), CellKind.Empty, 0);
            sim.State.Rooms.Remove(room);
            sim.RoomsById.Remove(room.Id);
            sim.Entrances.Remove(room);
            sim.Routes.PurgeRoom(room.Id);
            sim.MarkFloorDirty(room.Floor);
            sim.Events.Raise(new RoomRemoved { RoomId = room.Id, BlueprintId = room.BlueprintId, Rect = room.Rect });
        }

        // ---- Corridors ----

        private static RejectReason ValidateCorridor(TowerSim sim, Command c, out long cost)
        {
            cost = 0;
            if (c.Width < 1 || c.Depth < 1) return RejectReason.InvalidValue;
            TowerGrid grid = sim.Grid;
            if (!grid.InBounds(c.Column, c.Row, c.Floor) || !grid.InBounds(c.Column + c.Width - 1, c.Row + c.Depth - 1, c.Floor)) return RejectReason.OutOfBounds;
            int added = 0;
            bool noFloor = false;
            for (int r = 0; r < c.Depth; r++)
                for (int col = 0; col < c.Width; col++)
                {
                    int index = grid.Index(c.Column + col, c.Row + r, c.Floor);
                    CellKind kind = grid.Kind[index];
                    if (kind == CellKind.Corridor) continue;
                    if (kind != CellKind.Empty) return RejectReason.CellsOccupied;
                    if (!grid.Plate[index]) noFloor = true;
                    added++;
                }
            if (added == 0) return RejectReason.CellsOccupied;
            if (noFloor) return RejectReason.NoFloor;
            cost = added * sim.Balance.CorridorBuildCost;
            return cost > sim.State.Economy.Balance ? RejectReason.InsufficientFunds : RejectReason.None;
        }

        private static void ApplyCorridor(TowerSim sim, Command c, long cost)
        {
            TowerGrid grid = sim.Grid;
            List<int> cells = sim.State.CorridorCells;
            for (int r = 0; r < c.Depth; r++)
                for (int col = 0; col < c.Width; col++)
                {
                    int index = grid.Index(c.Column + col, c.Row + r, c.Floor);
                    if (grid.Kind[index] != CellKind.Empty) continue;
                    grid.Set(index, CellKind.Corridor, 0);
                    int at = cells.BinarySearch(index);
                    cells.Insert(~at, index);
                }
            sim.MarkFloorDirty(c.Floor);
            sim.Post(LedgerCategory.Construction, -cost);
            sim.Events.Raise(new CorridorChanged { Rect = new CellRect(c.Column, c.Row, c.Floor, c.Width, c.Depth), Added = true });
        }

        // ---- Floor plate ----

        private static RejectReason ValidateFloor(TowerSim sim, Command c, out long cost)
        {
            cost = 0;
            if (c.Width < 1 || c.Depth < 1) return RejectReason.InvalidValue;
            TowerGrid grid = sim.Grid;
            if (!grid.InBounds(c.Column, c.Row, c.Floor) || !grid.InBounds(c.Column + c.Width - 1, c.Row + c.Depth - 1, c.Floor)) return RejectReason.OutOfBounds;
            int added = 0;
            bool unsupported = false;
            for (int r = 0; r < c.Depth; r++)
                for (int col = 0; col < c.Width; col++)
                {
                    if (grid.Plate[grid.Index(c.Column + col, c.Row + r, c.Floor)]) continue;
                    if (!grid.IsSupported(c.Column + col, c.Row + r, c.Floor)) unsupported = true;
                    added++;
                }
            if (added == 0) return RejectReason.CellsOccupied;
            if (unsupported) return RejectReason.Unsupported;
            cost = added * sim.Balance.FloorBuildCost;
            return cost > sim.State.Economy.Balance ? RejectReason.InsufficientFunds : RejectReason.None;
        }

        private static void ApplyFloor(TowerSim sim, Command c, long cost)
        {
            TowerGrid grid = sim.Grid;
            List<int> cells = sim.State.FloorCells;
            for (int r = 0; r < c.Depth; r++)
                for (int col = 0; col < c.Width; col++)
                {
                    int index = grid.Index(c.Column + col, c.Row + r, c.Floor);
                    if (grid.Plate[index]) continue;
                    grid.SetPlate(index, true);
                    cells.Insert(~cells.BinarySearch(index), index);
                }
            // Plate is not walkable, so regions and routes are unchanged.
            sim.Post(LedgerCategory.Construction, -cost);
            sim.Events.Raise(new FloorChanged { Rect = new CellRect(c.Column, c.Row, c.Floor, c.Width, c.Depth), Added = true });
        }

        // ---- Transports ----

        private static RejectReason ValidateTransport(TowerSim sim, Command c, out long cost)
        {
            cost = 0;
            TransportDef def;
            if (!sim.Blueprints.TryGetTransport(c.BlueprintId, out def)) return RejectReason.UnknownBlueprint;
            int bottom = c.Floor, top = c.TopFloor;
            TowerGrid grid = sim.Grid;
            if (!grid.InBounds(c.Column, c.Row, bottom) || !grid.InBounds(c.Column + def.Width - 1, c.Row, bottom)) return RejectReason.OutOfBounds;
            if (top <= bottom || top - bottom > def.MaxFloorsSpanned) return RejectReason.InvalidSpan;
            if (top > grid.MaxFloor) return RejectReason.OutOfBounds;
            int cars = def.Kind == TransportKind.Elevator ? c.Cars : 0;
            if (def.Kind == TransportKind.Elevator && (cars < 1 || cars > def.MaxCars)) return RejectReason.InvalidCarCount;
            for (int f = bottom; f <= top; f++)
                for (int col = 0; col < def.Width; col++)
                    if (grid.Kind[grid.Index(c.Column + col, c.Row, f)] != CellKind.Empty) return RejectReason.CellsOccupied;
            // The shaft passes through the floor plate of every floor it serves.
            for (int f = bottom; f <= top; f++)
                for (int col = 0; col < def.Width; col++)
                    if (!grid.Plate[grid.Index(c.Column + col, c.Row, f)]) return RejectReason.NoFloor;
            cost = def.BuildCostBase + def.BuildCostPerFloor * (top - bottom + 1) + def.BuildCostPerCar * cars;
            return cost > sim.State.Economy.Balance ? RejectReason.InsufficientFunds : RejectReason.None;
        }

        private static void ApplyTransport(TowerSim sim, Command c, long cost)
        {
            TransportDef def;
            sim.Blueprints.TryGetTransport(c.BlueprintId, out def);
            var t = new TransportState
            {
                Id = sim.State.NextTransportId++,
                BlueprintId = def.Id,
                Column = c.Column,
                Row = c.Row,
                BottomFloor = c.Floor,
                TopFloor = c.TopFloor,
                CarCount = def.Kind == TransportKind.Elevator ? c.Cars : 0,
                Def = def,
            };
            long tick = sim.State.Clock.Tick;
            if (def.Kind == TransportKind.Elevator)
            {
                float expectWait = ElevatorPlanning.Estimate(def, t.CarCount, t.TopFloor - t.BottomFloor, sim.Balance).ExpectWait;
                for (int f = t.BottomFloor; f <= t.TopFloor; f++)
                    for (int dir = -1; dir <= 1; dir += 2)
                        t.Queues.Add(new QueueState { Floor = f, Direction = dir, WaitEma = expectWait, RoutingWait = (int)(expectWait + 0.5f), LastEmaTick = tick, LastBoardTick = tick });
                for (int i = 0; i < t.CarCount; i++) t.Cars.Add(new CarState { Position = t.BottomFloor });
            }
            else
            {
                t.Queues.Add(new QueueState { Floor = t.BottomFloor, Direction = -1, LastEmaTick = tick, LastBoardTick = tick });
                t.Queues.Add(new QueueState { Floor = t.BottomFloor, Direction = 1, LastEmaTick = tick, LastBoardTick = tick });
            }
            sim.State.Transports.Add(t);
            sim.TransportsById.Add(t.Id, t);
            for (int f = t.BottomFloor; f <= t.TopFloor; f++)
                for (int col = 0; col < def.Width; col++) sim.Grid.Set(sim.Grid.Index(t.Column + col, t.Row, f), CellKind.Transport, t.Id);
            sim.MarkTransportDirty(t);
            sim.Post(LedgerCategory.Construction, -cost);
            sim.Events.Raise(new TransportPlaced { TransportId = t.Id, BlueprintId = def.Id, Column = t.Column, Row = t.Row, BottomFloor = t.BottomFloor, TopFloor = t.TopFloor });
        }

        // ---- Changing a built transport ----

        private static RejectReason ValidateExtend(TowerSim sim, Command c, out long cost)
        {
            cost = 0;
            TransportState t;
            if (!sim.TransportsById.TryGetValue(c.TargetId, out t) || t.Closing) return RejectReason.UnknownTarget;
            TransportDef def = t.Def;
            TowerGrid grid = sim.Grid;
            int top = c.TopFloor;
            if (top <= t.TopFloor || top - t.BottomFloor > def.MaxFloorsSpanned) return RejectReason.InvalidSpan;
            if (top > grid.MaxFloor) return RejectReason.OutOfBounds;
            for (int f = t.TopFloor + 1; f <= top; f++)
                for (int col = 0; col < def.Width; col++)
                    if (grid.Kind[grid.Index(t.Column + col, t.Row, f)] != CellKind.Empty) return RejectReason.CellsOccupied;
            for (int f = t.TopFloor + 1; f <= top; f++)
                for (int col = 0; col < def.Width; col++)
                    if (!grid.Plate[grid.Index(t.Column + col, t.Row, f)]) return RejectReason.NoFloor;
            cost = def.BuildCostPerFloor * (top - t.TopFloor);
            return cost > sim.State.Economy.Balance ? RejectReason.InsufficientFunds : RejectReason.None;
        }

        private static void ApplyExtend(TowerSim sim, Command c, long cost)
        {
            TransportState t = sim.TransportsById[c.TargetId];
            TransportDef def = t.Def;
            int oldTop = t.TopFloor;
            t.TopFloor = c.TopFloor;
            if (def.Kind == TransportKind.Elevator)
            {
                // Queues are indexed by floor from the bottom, so new floors append in order.
                long tick = sim.State.Clock.Tick;
                float expectWait = ElevatorPlanning.Estimate(def, t.CarCount, t.TopFloor - t.BottomFloor, sim.Balance).ExpectWait;
                for (int f = oldTop + 1; f <= t.TopFloor; f++)
                    for (int dir = -1; dir <= 1; dir += 2)
                        t.Queues.Add(new QueueState { Floor = f, Direction = dir, WaitEma = expectWait, RoutingWait = (int)(expectWait + 0.5f), LastEmaTick = tick, LastBoardTick = tick });
            }
            for (int f = oldTop + 1; f <= t.TopFloor; f++)
                for (int col = 0; col < def.Width; col++) sim.Grid.Set(sim.Grid.Index(t.Column + col, t.Row, f), CellKind.Transport, t.Id);
            sim.MarkTransportDirty(t);
            sim.Post(LedgerCategory.Construction, -cost);
            sim.Events.Raise(new TransportChanged { TransportId = t.Id, BottomFloor = t.BottomFloor, TopFloor = t.TopFloor, CarCount = t.CarCount });
        }

        private static RejectReason ValidateAddCars(TowerSim sim, Command c, out long cost)
        {
            cost = 0;
            TransportState t;
            if (!sim.TransportsById.TryGetValue(c.TargetId, out t) || t.Closing) return RejectReason.UnknownTarget;
            if (t.Def.Kind != TransportKind.Elevator || c.Cars < 1 || t.CarCount + c.Cars > t.Def.MaxCars) return RejectReason.InvalidCarCount;
            cost = t.Def.BuildCostPerCar * c.Cars;
            return cost > sim.State.Economy.Balance ? RejectReason.InsufficientFunds : RejectReason.None;
        }

        private static void ApplyAddCars(TowerSim sim, Command c, long cost)
        {
            TransportState t = sim.TransportsById[c.TargetId];
            for (int i = 0; i < c.Cars; i++) t.Cars.Add(new CarState { Position = t.BottomFloor });
            t.CarCount += c.Cars;
            sim.Post(LedgerCategory.Construction, -cost);
            sim.Events.Raise(new TransportChanged { TransportId = t.Id, BottomFloor = t.BottomFloor, TopFloor = t.TopFloor, CarCount = t.CarCount });
        }

        /// <summary>True if taking the transport's cells away would leave something above or below it unsupported.</summary>
        internal static bool TransportSupportsOthers(TowerSim sim, TransportState t)
        {
            TowerGrid grid = sim.Grid;
            for (int col = 0; col < t.Def.Width; col++)
            {
                // An end that stands on floor plate leaves the plate behind, which still supports.
                if (t.TopFloor >= 0 && t.TopFloor < grid.MaxFloor && !grid.Plate[grid.Index(t.Column + col, t.Row, t.TopFloor)] && grid.HasStructure(grid.Index(t.Column + col, t.Row, t.TopFloor + 1))) return true;
                if (t.BottomFloor <= 0 && t.BottomFloor > grid.MinFloor && !grid.Plate[grid.Index(t.Column + col, t.Row, t.BottomFloor)] && grid.HasStructure(grid.Index(t.Column + col, t.Row, t.BottomFloor - 1))) return true;
            }
            return false;
        }

        internal static void RemoveTransport(TowerSim sim, TransportState t)
        {
            for (int f = t.BottomFloor; f <= t.TopFloor; f++)
                for (int col = 0; col < t.Def.Width; col++) sim.Grid.Set(sim.Grid.Index(t.Column + col, t.Row, f), CellKind.Empty, 0);
            sim.MarkTransportDirty(t);
            sim.State.Transports.Remove(t);
            sim.TransportsById.Remove(t.Id);
            sim.Events.Raise(new TransportRemoved { TransportId = t.Id, BlueprintId = t.BlueprintId, Column = t.Column, Row = t.Row, BottomFloor = t.BottomFloor, TopFloor = t.TopFloor });
        }

        // ---- Demolish ----

        internal sealed class DemolishTargets
        {
            public readonly List<RoomState> Rooms = new List<RoomState>();
            public readonly List<TransportState> Transports = new List<TransportState>();
            public readonly List<int> CorridorCells = new List<int>();
            /// <summary>Bare plate cells. Filled only when the rectangle holds nothing else, so the first demolish clears what stands on a floor and the second takes the floor.</summary>
            public readonly List<int> FloorCells = new List<int>();
            public CellRect Rect;
        }

        private static RejectReason ValidateDemolish(TowerSim sim, Command c, DemolishTargets targets)
        {
            if (c.Width < 1 || c.Depth < 1) return RejectReason.InvalidValue;
            TowerGrid grid = sim.Grid;
            if (!grid.InBounds(c.Column, c.Row, c.Floor) || !grid.InBounds(c.Column + c.Width - 1, c.Row + c.Depth - 1, c.Floor)) return RejectReason.OutOfBounds;
            if (targets == null) targets = new DemolishTargets();
            targets.Rect = new CellRect(c.Column, c.Row, c.Floor, c.Width, c.Depth);
            for (int r = 0; r < c.Depth; r++)
                for (int col = 0; col < c.Width; col++)
                {
                    int index = grid.Index(c.Column + col, c.Row + r, c.Floor);
                    switch (grid.Kind[index])
                    {
                        case CellKind.Empty: if (grid.Plate[index]) targets.FloorCells.Add(index); break;
                        case CellKind.Corridor: targets.CorridorCells.Add(index); break;
                        case CellKind.Room:
                        case CellKind.WalkableRoom:
                            RoomState room = sim.RoomsById[grid.Owner[index]];
                            if (!targets.Rooms.Contains(room)) targets.Rooms.Add(room);
                            break;
                        case CellKind.Transport:
                            TransportState t = sim.TransportsById[grid.Owner[index]];
                            if (!targets.Transports.Contains(t)) targets.Transports.Add(t);
                            break;
                    }
                }
            if (targets.Rooms.Count > 0 || targets.Transports.Count > 0 || targets.CorridorCells.Count > 0) targets.FloorCells.Clear();
            else if (targets.FloorCells.Count == 0) return RejectReason.NothingToDemolish;

            // Support: nothing that stays may rest on a cell that goes.
            foreach (int cell in targets.FloorCells)
                if (SupportsSomethingKept(sim, cell, targets, true)) return RejectReason.WouldRemoveSupport;
            foreach (int cell in targets.CorridorCells)
                if (SupportsSomethingKept(sim, cell, targets)) return RejectReason.WouldRemoveSupport;
            foreach (RoomState room in targets.Rooms)
                for (int r = 0; r < room.Depth; r++)
                    for (int col = 0; col < room.Width; col++)
                        if (SupportsSomethingKept(sim, grid.Index(room.Column + col, room.Row + r, room.Floor), targets)) return RejectReason.WouldRemoveSupport;
            foreach (TransportState t in targets.Transports)
                for (int f = t.BottomFloor; f <= t.TopFloor; f++)
                    for (int col = 0; col < t.Def.Width; col++)
                        if (SupportsSomethingKept(sim, grid.Index(t.Column + col, t.Row, f), targets)) return RejectReason.WouldRemoveSupport;

            // Nobody may be standing on a walkable cell that disappears at once.
            foreach (BatchState b in sim.State.Batches)
            {
                if (b.Floor != c.Floor || b.Phase == BatchPhase.Riding) continue;
                int index = grid.Index(b.Column, b.Row, b.Floor);
                if (grid.Kind[index] == CellKind.Corridor && targets.Rect.Contains(b.Column, b.Row, b.Floor)) return RejectReason.CellsInUse;
                if (grid.Kind[index] == CellKind.WalkableRoom && targets.Rooms.Contains(sim.RoomsById[grid.Owner[index]])) return RejectReason.CellsInUse;
            }
            return RejectReason.None;
        }

        private static bool SupportsSomethingKept(TowerSim sim, int cell, DemolishTargets targets, bool removingPlate = false)
        {
            TowerGrid grid = sim.Grid;
            if (grid.Plate[cell] && !removingPlate) return false; // the plate under it stays and still supports
            int column, row, floor;
            grid.Decompose(cell, out column, out row, out floor);
            if (floor >= 0 && floor < grid.MaxFloor && IsKept(sim, grid.Index(column, row, floor + 1), targets)) return true;
            if (floor <= 0 && floor > grid.MinFloor && IsKept(sim, grid.Index(column, row, floor - 1), targets)) return true;
            return false;
        }

        private static bool IsKept(TowerSim sim, int cell, DemolishTargets targets)
        {
            TowerGrid grid = sim.Grid;
            if (grid.Plate[cell]) return true; // the rectangle is on one floor, so plate on another floor always stays
            switch (grid.Kind[cell])
            {
                case CellKind.Empty: return false;
                case CellKind.Corridor: return true; // the rectangle is on one floor, so a corridor cell on another floor always stays
                case CellKind.Transport: return !targets.Transports.Contains(sim.TransportsById[grid.Owner[cell]]);
                default: return !targets.Rooms.Contains(sim.RoomsById[grid.Owner[cell]]);
            }
        }

        private static void ApplyDemolish(TowerSim sim, DemolishTargets targets)
        {
            if (targets.FloorCells.Count > 0)
            {
                foreach (int cell in targets.FloorCells)
                {
                    sim.Grid.SetPlate(cell, false);
                    sim.State.FloorCells.RemoveAt(sim.State.FloorCells.BinarySearch(cell));
                }
                sim.Events.Raise(new FloorChanged { Rect = targets.Rect, Added = false });
            }
            if (targets.CorridorCells.Count > 0)
            {
                foreach (int cell in targets.CorridorCells)
                {
                    sim.Grid.Set(cell, CellKind.Empty, 0);
                    sim.State.CorridorCells.RemoveAt(sim.State.CorridorCells.BinarySearch(cell));
                }
                sim.MarkFloorDirty(targets.Rect.Floor);
                sim.Events.Raise(new CorridorChanged { Rect = targets.Rect, Added = false });
            }
            foreach (RoomState room in targets.Rooms)
            {
                if (room.Occupancy == OccupancyState.Vacant) { RemoveRoom(sim, room); continue; }
                // Tenants are not deleted: they are evicted and walk out. The room goes when it is empty.
                room.DemolishWhenVacant = true;
                if (room.Occupancy == OccupancyState.Occupied) Population.OccupancySystem.BeginMoveOut(sim, room, FactorId.Evicted);
            }
            foreach (TransportState t in targets.Transports)
            {
                if (t.Closing) continue;
                TransportSystem.BeginClose(sim, t);
            }
        }
    }

    internal sealed class CommandSystem : ISimSystem
    {
        public string Name { get { return "Command"; } }

        public void Run(TowerSim sim)
        {
            List<Command> pending = sim.State.PendingCommands;
            if (pending.Count == 0) return;
            for (int i = 0; i < pending.Count; i++)
            {
                Command c = pending[i];
                long cost;
                RejectReason reason = BuildRules.Validate(sim, c, out cost);
                if (reason != RejectReason.None)
                {
                    sim.Events.Raise(new CommandRejected { CommandId = c.Id, Reason = reason });
                    continue;
                }
                BuildRules.Apply(sim, c, cost);
                sim.Events.Raise(new CommandAccepted { CommandId = c.Id });
            }
            pending.Clear();
        }
    }
}
