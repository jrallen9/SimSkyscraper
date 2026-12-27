using System;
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
    /// Floor first (owner ruling 2026-12-16): rooms and shafts stand on floor plate. A room placed
    /// where floor is missing lays its own if an elevator stops on the level (PlanRoomFloor). Plate is
    /// what carries the support rule, so everything else needs no support check of its own, and
    /// demolishing what stands on plate never removes support. Stairs and elevators stand in
    /// front of rooms and may share cells with them, but not with a room's door; a shaft lays
    /// the plate it needs under itself.
    /// </summary>
    internal static class BuildRules
    {
        public static RejectReason Validate(TowerSim sim, Command c, out long cost)
        {
            cost = 0;
            switch (c.Kind)
            {
                case CommandKind.PlaceRoom: return ValidateRoom(sim, c, out cost);
                case CommandKind.PlaceFloor: return ValidateFloor(sim, c, out cost);
                case CommandKind.PlaceTransport: return ValidateTransport(sim, c, out cost);
                case CommandKind.ExtendTransport: return ValidateExtend(sim, c, out cost);
                case CommandKind.AddTransportCars: return ValidateAddCars(sim, c, out cost);
                case CommandKind.SetCarSchedule: return ValidateCarSchedule(sim, c);
                case CommandKind.SetCarPlan: return ValidateCarPlan(sim, c);
                case CommandKind.SetCarDispatch: return ValidateCarDispatch(sim, c);
                case CommandKind.SetServedFloor: return ValidateServedFloor(sim, c);
                case CommandKind.Unlock: return string.IsNullOrEmpty(c.BlueprintId) ? RejectReason.InvalidValue : RejectReason.None;
                case CommandKind.Research: return ValidateResearch(sim, c);
                case CommandKind.BuyLot: return ValidateBuyLot(sim, c, out cost);
                case CommandKind.Borrow: return Game.Simulation.Economy.FinanceModel.ValidateBorrow(sim, c);
                case CommandKind.SetFundTarget: return Game.Simulation.Economy.FundModel.ValidateTarget(sim, c);
                case CommandKind.BuyRacks: return Game.Simulation.Economy.ComputeModel.ValidateBuy(sim, c, out cost);
                case CommandKind.SellRacks: return Game.Simulation.Economy.ComputeModel.ValidateSell(sim, c);
                case CommandKind.TrainingRun: return Game.Simulation.Economy.ComputeModel.ValidateTraining(sim);
                case CommandKind.Commission: return Game.Simulation.Economy.CommissionModel.Validate(sim, c, out cost);
                case CommandKind.CancelCommission: return Game.Simulation.Economy.CommissionModel.IndexOf(sim, c.BlueprintId) >= 0 ? RejectReason.None : RejectReason.UnknownTarget;
                case CommandKind.BuyBonds: return Game.Simulation.Economy.BrokerModel.ValidateBuy(sim, c, out cost);
                case CommandKind.SellBonds: return Game.Simulation.Economy.BrokerModel.ValidateSell(sim, c);
                case CommandKind.Repay: return Game.Simulation.Economy.FinanceModel.ValidateRepay(sim, c);
                case CommandKind.BuyPrecious: return Game.Simulation.Economy.VaultModel.ValidateBuy(sim, c, out cost);
                case CommandKind.SellPrecious: return Game.Simulation.Economy.VaultModel.ValidateSell(sim, c);
                case CommandKind.SellHolding: return Game.Simulation.Economy.EstateModel.IndexOfHeld(sim, c.BlueprintId) >= 0 ? RejectReason.None : RejectReason.UnknownTarget;
                case CommandKind.DebugAddCash: return c.Amount != 0 && c.Amount >= -Command.DebugCashLimit && c.Amount <= Command.DebugCashLimit ? RejectReason.None : RejectReason.InvalidValue;
                case CommandKind.CopyCarSchedule: return ValidateCopySchedule(sim, c);
                case CommandKind.Demolish: return ValidateDemolish(sim, c, null);
                case CommandKind.SetLevyRate:
                    return (int)c.Levy >= 0 && (int)c.Levy < sim.State.Economy.LevyRates.Length && c.Value >= 0f && c.Value <= sim.Balance.LevyRateMax ? RejectReason.None : RejectReason.InvalidValue;
                case CommandKind.SetFee:
                    return (int)c.Fee >= 0 && (int)c.Fee < FeeKinds.Count ? RejectReason.None : RejectReason.InvalidValue;
                case CommandKind.PlayOn: return sim.State.Scenario.Status == ScenarioStatus.Lost ? RejectReason.None : RejectReason.NothingToPlayOn;
                case CommandKind.SetFocus:
                    return System.Enum.IsDefined(typeof(SectorKind), c.Sector) ? RejectReason.None : RejectReason.InvalidValue;
                case CommandKind.SetPolicy:
                    return (int)c.Policy >= 0 && (int)c.Policy < PolicyKinds.Count ? RejectReason.None : RejectReason.InvalidValue;
                case CommandKind.SetRentSlider:
                    bool rentable = c.Category == RoomCategory.Residential || c.Category == RoomCategory.Commercial || c.Category == RoomCategory.Workplace;
                    bool inRange = c.Value >= sim.Balance.RentSliderMin && c.Value <= sim.Balance.RentSliderMax;
                    return rentable && inRange ? RejectReason.None : RejectReason.InvalidValue;
                default: return RejectReason.InvalidValue;
            }
        }

        /// <summary>A lot (Formulas.md 69): a known piece, not held already, among today's lots, and the money for it. Nothing is bought in receivership.</summary>
        private static RejectReason ValidateBuyLot(TowerSim sim, Command c, out long cost)
        {
            cost = 0;
            HoldingDef def;
            if (!sim.Blueprints.TryGetHolding(c.BlueprintId, out def)) return RejectReason.UnknownTarget;
            if (Game.Simulation.Economy.EstateModel.IndexOfHeld(sim, def.Id) >= 0) return RejectReason.InvalidValue;
            if (!Game.Simulation.Economy.EstateModel.Offered(sim, def.Id)) return RejectReason.NotOffered;
            cost = Game.Simulation.Economy.EstateModel.BuyPrice(sim, def, sim.CurrentDay);
            if (sim.State.Economy.Solvency.Status == SolvencyStatus.Receivership) return RejectReason.Receivership;
            return sim.CanSpend(cost);
        }

        private static void ApplySellHolding(TowerSim sim, Command c)
        {
            int at = Game.Simulation.Economy.EstateModel.IndexOfHeld(sim, c.BlueprintId);
            HoldingDef def;
            if (at < 0 || !sim.Blueprints.TryGetHolding(c.BlueprintId, out def)) return;
            long price = Game.Simulation.Economy.EstateModel.SellPrice(sim, def, sim.CurrentDay);
            long paid = sim.State.Estate.Pieces[at].Paid;
            sim.State.Estate.Pieces.RemoveAt(at);
            sim.Post(LedgerCategory.Holdings, price);
            sim.Events.Raise(new HoldingSold { HoldingId = def.Id, Price = price, Paid = paid });
        }

        /// <summary>A tech node (Formulas.md 53): known, not held already, every prerequisite held, and the points to pay for it.</summary>
        private static RejectReason ValidateResearch(TowerSim sim, Command c)
        {
            TechNodeDef node;
            if (!sim.Blueprints.TryGetTech(c.BlueprintId, out node)) return RejectReason.UnknownTarget;
            // A standing programme can be researched again until its last level (Formulas.md 68); any other node once.
            int held = sim.ProgrammeLevelOf(node);
            if (node.Programme != ProgrammeKind.None ? held >= node.MaxLevel : sim.State.Unlocked.Contains(node.Id)) return RejectReason.InvalidValue;
            for (int i = 0; i < node.Prerequisites.Count; i++)
                if (!sim.State.Unlocked.Contains(node.Prerequisites[i])) return RejectReason.Locked;
            for (int i = 0; i < node.Conditions.Count; i++)
                if (sim.TechMetricValue(node.Conditions[i]) < node.Conditions[i].Value) return RejectReason.ConditionNotMet;
            return sim.State.Research.Points + 1e-3f < node.CostAt(held) ? RejectReason.NotEnoughResearch : RejectReason.None;
        }

        private static void ApplyResearch(TowerSim sim, Command c)
        {
            TechNodeDef node;
            if (!sim.Blueprints.TryGetTech(c.BlueprintId, out node)) return;
            ResearchState research = sim.State.Research;
            int cost = node.CostAt(sim.ProgrammeLevelOf(node));
            research.Points = Math.Max(0f, research.Points - cost);
            if (node.Programme != ProgrammeKind.None) sim.RaiseProgramme(node);
            if (!sim.State.Unlocked.Contains(node.Id)) sim.State.Unlocked.Add(node.Id);
            for (int i = 0; i < node.Unlocks.Count; i++)
                if (!sim.State.Unlocked.Contains(node.Unlocks[i])) sim.State.Unlocked.Add(node.Unlocks[i]);
            sim.Events.Raise(new TechResearched { TechId = node.Id, Cost = cost });
        }

        public static void Apply(TowerSim sim, Command c, long cost)
        {
            switch (c.Kind)
            {
                case CommandKind.PlaceRoom: ApplyRoom(sim, c, cost); break;
                case CommandKind.PlaceFloor: ApplyFloor(sim, c, cost); break;
                case CommandKind.PlaceTransport: ApplyTransport(sim, c, cost); break;
                case CommandKind.ExtendTransport: ApplyExtend(sim, c, cost); break;
                case CommandKind.AddTransportCars: ApplyAddCars(sim, c, cost); break;
                case CommandKind.SetCarSchedule: ApplyCarSchedule(sim, c); break;
                case CommandKind.SetCarPlan: ApplyCarPlan(sim, c); break;
                case CommandKind.SetCarDispatch: ApplyCarDispatch(sim, c); break;
                case CommandKind.SetServedFloor: ApplyServedFloor(sim, c); break;
                case CommandKind.Unlock: if (!sim.State.Unlocked.Contains(c.BlueprintId)) sim.State.Unlocked.Add(c.BlueprintId); break;
                case CommandKind.Research: ApplyResearch(sim, c); break;
                case CommandKind.BuyLot:
                    sim.State.Estate.Pieces.Add(new HeldPiece { Id = c.BlueprintId, BoughtDay = sim.CurrentDay, Paid = cost });
                    sim.Post(LedgerCategory.Holdings, -cost);
                    sim.Events.Raise(new HoldingBought { HoldingId = c.BlueprintId, Price = cost });
                    break;
                case CommandKind.SellHolding: ApplySellHolding(sim, c); break;
                case CommandKind.Borrow: Game.Simulation.Economy.FinanceModel.Change(sim, c.Amount); break;
                case CommandKind.SetFundTarget: sim.State.Economy.Finance.Target[(int)c.Sector] = c.Value; break;
                case CommandKind.BuyRacks: Game.Simulation.Economy.ComputeModel.Buy(sim, (int)c.Amount, cost); break;
                case CommandKind.SellRacks: Game.Simulation.Economy.ComputeModel.Sell(sim, (int)c.Amount); break;
                case CommandKind.TrainingRun: Game.Simulation.Economy.ComputeModel.Train(sim); break;
                case CommandKind.Commission: Game.Simulation.Economy.CommissionModel.Place(sim, c.BlueprintId, cost); break;
                case CommandKind.CancelCommission: Game.Simulation.Economy.CommissionModel.Cancel(sim, c.BlueprintId); break;
                case CommandKind.BuyBonds: Game.Simulation.Economy.BrokerModel.ChangeBonds(sim, c.Amount); break;
                case CommandKind.SellBonds: Game.Simulation.Economy.BrokerModel.ChangeBonds(sim, -c.Amount); break;
                case CommandKind.Repay: Game.Simulation.Economy.FinanceModel.Change(sim, -c.Amount); break;
                case CommandKind.BuyPrecious: Game.Simulation.Economy.VaultModel.Buy(sim, c.BlueprintId, (int)c.Amount, cost); break;
                case CommandKind.SellPrecious: Game.Simulation.Economy.VaultModel.Sell(sim, c.BlueprintId, (int)c.Amount); break;
                case CommandKind.DebugAddCash: sim.Post(LedgerCategory.Debug, c.Amount); break;
                case CommandKind.CopyCarSchedule: ApplyCopySchedule(sim, c); break;
                case CommandKind.Demolish:
                    var targets = new DemolishTargets();
                    ValidateDemolish(sim, c, targets);
                    ApplyDemolish(sim, targets);
                    break;
                case CommandKind.SetLevyRate:
                    sim.State.Economy.LevyRates[(int)c.Levy] = c.Value;
                    sim.Events.Raise(new LevyRateChanged { Kind = c.Levy, Value = c.Value });
                    break;
                case CommandKind.SetFee:
                    sim.State.Economy.FeesOn[(int)c.Fee] = c.Scheduled;
                    break;
                case CommandKind.SetPolicy:
                    sim.State.Economy.PoliciesOn[(int)c.Policy] = c.Scheduled;
                    break;
                case CommandKind.SetFocus:
                    // Choosing the focus the tower already has changes nothing; anything else gives up what was built up.
                    if (sim.State.Economy.Focus.Sector != c.Sector) { sim.State.Economy.Focus.Sector = c.Sector; sim.State.Economy.Focus.Days = 0; }
                    break;
                case CommandKind.PlayOn: Scenarios.PlayOn(sim); break;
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
            if (!sim.IsUnlocked(def.UnlockId)) return RejectReason.Locked;
            if (c.Rotation < 0 || c.Rotation > 3) return RejectReason.InvalidRotation;
            int w, d;
            Footprint.Size(def, c.Rotation, out w, out d);
            if (c.Width > 0 && c.Width != w)
            {
                // Only a stretchable room (a lobby) takes a width of its own.
                if (def.MaxWidth <= 0 || c.Width < System.Math.Max(1, def.MinWidth) || c.Width > def.MaxWidth) return RejectReason.InvalidValue;
                w = c.Width;
            }
            TowerGrid grid = sim.Grid;
            if (!grid.InBounds(c.Column, c.Row, c.Floor) || !grid.InBounds(c.Column + w - 1, c.Row + d - 1, c.Floor)) return RejectReason.OutOfBounds;
            if ((def.PlacementRules & PlacementRules.GroundOnly) != 0 && c.Floor != 0) return RejectReason.WrongFloor;
            if ((def.PlacementRules & PlacementRules.BelowGroundOnly) != 0 && c.Floor >= 0) return RejectReason.WrongFloor;
            if (def.IsSkyLobby && (sim.Balance.SkyLobbyEveryFloors <= 0 || c.Floor <= 0 || c.Floor % sim.Balance.SkyLobbyEveryFloors != 0)) return RejectReason.WrongFloor;
            if ((def.PlacementRules & PlacementRules.MinFloor) != 0 && c.Floor < def.MinFloor) return RejectReason.WrongFloor;
            if ((def.PlacementRules & PlacementRules.MaxFloor) != 0 && c.Floor > def.MaxFloor) return RejectReason.WrongFloor;
            if (def.MaxCount > 0 && CountOf(sim, def) >= def.MaxCount) return RejectReason.TooMany;
            for (int r = 0; r < d; r++)
                for (int col = 0; col < w; col++)
                    if (grid.Kind[grid.Index(c.Column + col, c.Row + r, c.Floor)] != CellKind.Empty) return RejectReason.CellsOccupied;
            // Where floor is missing, the room lays its own, out to an elevator on this level.
            List<int> plate = sim.PlatePlan;
            RejectReason floor = PlanRoomFloor(sim, c.Column, c.Row, c.Floor, w, d, plate);
            if (floor != RejectReason.None) return floor;
            if ((def.PlacementRules & PlacementRules.OutsideEdge) != 0 && !FacesOut(grid, c.Column, c.Row, c.Floor, w, d, plate)) return RejectReason.NeedsOutsideEdge;
            if (ClosesOutsideEdge(sim, plate)) return RejectReason.ClosesOutsideEdge;
            // Stairs and elevators already here stay in front of the room, but not in front of its door.
            // If the usual door cell is covered, the room is built flipped when that clears the door.
            if (DoorBlocked(sim, def, c, false) && DoorBlocked(sim, def, c, true)) return RejectReason.BlocksDoor;
            cost = w != def.Width && def.Width > 0 ? def.BuildCost * w / def.Width : def.BuildCost;
            cost += plate.Count * sim.Balance.FloorBuildCost;
            return sim.CanSpend(cost);
        }

        /// <summary>
        /// The floor a room lays for itself (owner request, 26 December 2026). A room may be placed where
        /// floor is missing if an elevator stops on that level. It then lays floor under itself and along
        /// the gap to the nearest floor an elevator on the level stands on, so the room is joined to the
        /// rest of the level. Floor that is already there is kept. The new floor is carried like any other
        /// (support rule, sky lobby gate) and costs the same a cell. With no elevator on the level a room
        /// still needs floor under every cell. Fills <paramref name="plate"/> with the cells to lay.
        /// </summary>
        internal static RejectReason PlanRoomFloor(TowerSim sim, int column, int row, int floor, int w, int d, List<int> plate)
        {
            TowerGrid grid = sim.Grid;
            plate.Clear();
            List<TransportState> transports = sim.State.Transports;
            for (int r = row; r < row + d; r++)
            {
                bool missing = false;
                for (int col = column; col < column + w && !missing; col++) missing = !grid.Plate[grid.Index(col, r, floor)];
                if (!missing) continue;
                // The nearest run of floor that an elevator on this level stands on: -1 none yet, otherwise the gap in cells.
                int best = -1, from = 0, to = -1;
                for (int i = 0; i < transports.Count; i++)
                {
                    TransportState t = transports[i];
                    if (t.Def.Kind != TransportKind.Elevator || t.Closing || t.Row != r) continue;
                    if (floor < t.BottomFloor || floor > t.TopFloor || !t.Serves(floor)) continue;
                    int lo = t.Column, hi = t.Column + t.Def.Width - 1;
                    while (lo > 0 && grid.Plate[grid.Index(lo - 1, r, floor)]) lo--;
                    while (hi < grid.Columns - 1 && grid.Plate[grid.Index(hi + 1, r, floor)]) hi++;
                    int gap = 0, gapFrom = 0, gapTo = -1;
                    if (hi < column) { gap = column - hi - 1; gapFrom = hi + 1; gapTo = column - 1; }
                    else if (lo > column + w - 1) { gap = lo - column - w; gapFrom = column + w; gapTo = lo - 1; }
                    if (best < 0 || gap < best) { best = gap; from = gapFrom; to = gapTo; }
                }
                if (best < 0) return RejectReason.NoFloor;
                int first = System.Math.Min(column, to < from ? column : from), last = System.Math.Max(column + w - 1, to);
                for (int col = first; col <= last; col++)
                {
                    int index = grid.Index(col, r, floor);
                    if (grid.Plate[index]) continue;
                    if (!grid.IsSupported(col, r, floor)) return RejectReason.Unsupported;
                    plate.Add(index);
                }
            }
            if (plate.Count > 0 && BlockNeedingSkyLobby(sim, floor) > 0) return RejectReason.NeedsSkyLobby;
            return RejectReason.None;
        }

        private static int CountOf(TowerSim sim, RoomDef def)
        {
            int n = 0;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++) if (ReferenceEquals(rooms[i].Def, def)) n++;
            return n;
        }

        /// <summary>
        /// True if the footprint stands at an end of its floor (Formulas.md 80): on its west side or on its east side there
        /// is no floor between it and the edge of the plot, counting the floor in <paramref name="planned"/> as laid.
        /// </summary>
        internal static bool FacesOut(TowerGrid grid, int column, int row, int floor, int w, int d, List<int> planned)
        {
            bool west = true, east = true;
            for (int r = row; r < row + d && (west || east); r++)
            {
                for (int col = 0; col < column && west; col++) west = !HasFloor(grid, grid.Index(col, r, floor), planned);
                for (int col = column + w; col < grid.Columns && east; col++) east = !HasFloor(grid, grid.Index(col, r, floor), planned);
            }
            return west || east;
        }

        private static bool HasFloor(TowerGrid grid, int index, List<int> planned)
        {
            return grid.Plate[index] || (planned != null && planned.Contains(index));
        }

        /// <summary>
        /// True if laying this floor would wall in a room that has to stay at the end of its floor (Formulas.md 80). A room
        /// that is already walled in, from a save made before the rule, is left alone: it cannot be closed twice.
        /// </summary>
        internal static bool ClosesOutsideEdge(TowerSim sim, List<int> planned)
        {
            if (planned.Count == 0) return false;
            List<RoomState> doors = sim.Entrances;
            for (int i = 0; i < doors.Count; i++)
            {
                RoomState room = doors[i];
                if ((room.Def.PlacementRules & PlacementRules.OutsideEdge) == 0) continue;
                int w, d;
                Footprint.Size(room.Def, room.Rotation, out w, out d);
                if (room.StretchWidth > 0) w = room.StretchWidth;
                if (FacesOut(sim.Grid, room.Column, room.Row, room.Floor, w, d, null) && !FacesOut(sim.Grid, room.Column, room.Row, room.Floor, w, d, planned)) return true;
            }
            return false;
        }

        private static bool DoorBlocked(TowerSim sim, RoomDef def, Command c, bool mirrored)
        {
            for (int i = 0; i < def.Doors.Count; i++)
            {
                int dc, dr, sc, sr;
                Footprint.Door(def, c.Rotation, def.Doors[i], out dc, out dr, out sc, out sr, mirrored);
                // A stretched room (a lobby) has no doors, so def.Width is the footprint here.
                if (sim.TransportAt(c.Column + dc, c.Row + dr, c.Floor) != null) return true;
            }
            return false;
        }

        /// <summary>True if the room this command would build has to be flipped so a shaft does not cover its door.</summary>
        internal static bool WouldMirror(TowerSim sim, Command c)
        {
            RoomDef def;
            if (c.Kind != CommandKind.PlaceRoom || !sim.Blueprints.TryGetRoom(c.BlueprintId, out def)) return false;
            if (c.Rotation < 0 || c.Rotation > 3) return false;
            return DoorBlocked(sim, def, c, false) && !DoorBlocked(sim, def, c, true);
        }

        private static void ApplyRoom(TowerSim sim, Command c, long cost)
        {
            RoomDef def;
            sim.Blueprints.TryGetRoom(c.BlueprintId, out def);
            int w, d;
            Footprint.Size(def, c.Rotation, out w, out d);
            if (c.Width > 0 && c.Width != w && def.MaxWidth > 0) w = c.Width;
            List<int> plate = sim.PlatePlan;
            PlanRoomFloor(sim, c.Column, c.Row, c.Floor, w, d, plate);
            LayPlate(sim, plate);
            var room = new RoomState
            {
                Id = sim.State.NextRoomId++,
                BlueprintId = def.Id,
                Column = c.Column,
                Row = c.Row,
                Floor = c.Floor,
                Rotation = c.Rotation,
                Mirrored = WouldMirror(sim, c),
                StretchWidth = c.Width > 0 && c.Width != def.Width && def.MaxWidth > 0 ? c.Width : 0,
                BuiltOnDay = sim.CurrentDay,
                Satisfaction = sim.Balance.NewTenantSatisfaction,
                Desirability = sim.Balance.DefaultDesirability,
            };
            sim.BindRoom(room, def);
            // A facility that uses goods is built stocked (Formulas.md 43): its first shelf is in the build cost.
            if (def.GoodsPerHour > 0f && def.StockCapacity > 0f) { room.Stock = def.StockCapacity; sim.State.Economy.Goods.Bought += def.StockCapacity; }
            sim.State.Rooms.Add(room);
            sim.RoomSetVersion++;
            sim.RoomsById.Add(room.Id, room);
            if (def.Category == RoomCategory.Entrance) sim.Entrances.Add(room);
            CellKind kind = CellKind.Room;
            for (int r = 0; r < room.Depth; r++)
                for (int col = 0; col < room.Width; col++)
                    sim.Grid.Set(sim.Grid.Index(room.Column + col, room.Row + r, room.Floor), kind, room.Id);
            sim.MarkFloorDirty(room.Floor);
            if (def.Category == RoomCategory.Entrance) MarkEntranceChanged(sim, room.Floor);
            sim.Post(LedgerCategory.Construction, -cost);
            sim.Events.Raise(new RoomPlaced { RoomId = room.Id, BlueprintId = def.Id, Rect = room.Rect, Rotation = room.Rotation });
        }

        /// <summary>True if the cell is the door cell of a room.</summary>
        private static bool IsDoorCell(TowerSim sim, int column, int row, int floor)
        {
            TowerGrid grid = sim.Grid;
            int index = grid.Index(column, row, floor);
            if (grid.Kind[index] != CellKind.Room) return false;
            RoomState room = sim.RoomsById[grid.Owner[index]];
            for (int i = 0; i < room.Def.Doors.Count; i++)
            {
                int dc, dr, sc, sr;
                Footprint.Door(room.Def, room.Rotation, room.Def.Doors[i], out dc, out dr, out sc, out sr, room.Mirrored);
                if (room.Column + dc == column && room.Row + dr == row) return true;
            }
            return false;
        }

        /// <summary>An elevator opens on the ground floor only inside a lobby, so a lobby coming or going changes which stops exist there.</summary>
        private static void MarkEntranceChanged(TowerSim sim, int floor)
        {
            sim.FloorTransportDirty[floor - sim.Grid.MinFloor] = true;
            sim.TransportsDirty = true;
        }

        internal static void RemoveRoom(TowerSim sim, RoomState room)
        {
            for (int r = 0; r < room.Depth; r++)
                for (int col = 0; col < room.Width; col++)
                    sim.Grid.Set(sim.Grid.Index(room.Column + col, room.Row + r, room.Floor), CellKind.Empty, 0);
            Game.Simulation.Economy.FreightSystem.RoomRemoved(sim, room);
            sim.State.Rooms.Remove(room);
            sim.RoomSetVersion++;
            sim.RoomsById.Remove(room.Id);
            sim.Entrances.Remove(room);
            sim.Routes.PurgeRoom(room.Id);
            sim.FreeFlowRoutes.PurgeRoom(room.Id);
            sim.FreightRoutes.PurgeRoom(room.Id);
            sim.MarkFloorDirty(room.Floor);
            if (room.Def.Category == RoomCategory.Entrance) MarkEntranceChanged(sim, room.Floor);
            sim.Events.Raise(new RoomRemoved { RoomId = room.Id, BlueprintId = room.BlueprintId, Rect = room.Rect });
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
            List<int> plate = sim.PlatePlan;
            plate.Clear();
            for (int r = 0; r < c.Depth; r++)
                for (int col = 0; col < c.Width; col++)
                {
                    int index = grid.Index(c.Column + col, c.Row + r, c.Floor);
                    if (grid.Plate[index]) continue;
                    if (!grid.IsSupported(c.Column + col, c.Row + r, c.Floor)) unsupported = true;
                    plate.Add(index);
                    added++;
                }
            if (added == 0) return RejectReason.CellsOccupied;
            if (unsupported) return RejectReason.Unsupported;
            if (ClosesOutsideEdge(sim, plate)) return RejectReason.ClosesOutsideEdge;
            if (BlockNeedingSkyLobby(sim, c.Floor) > 0) return RejectReason.NeedsSkyLobby;
            cost = added * sim.Balance.FloorBuildCost;
            return sim.CanSpend(cost);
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
            sim.MarkFloorDirty(c.Floor); // floor is the walkway: new plate joins or extends a region
            sim.Post(LedgerCategory.Construction, -cost);
            sim.Events.Raise(new FloorChanged { Rect = new CellRect(c.Column, c.Row, c.Floor, c.Width, c.Depth), Added = true });
        }

        // ---- Transports ----

        /// <summary>
        /// Checks the cells of a shaft, or of the part being added to one, against what is already
        /// there, and plans the floor plate it has to lay under itself. <paramref name="self"/> is
        /// the transport being extended, or null.
        /// </summary>
        private static RejectReason CheckShaft(TowerSim sim, TransportDef def, TransportState self, int column, int row, int lo, int hi, List<int> plate)
        {
            TowerGrid grid = sim.Grid;
            plate.Clear();
            // Another shaft: flights of stairs and escalators may meet end to end, sharing one landing, to form a stairwell
            // (a flight of one kind can carry on from a flight of the other, and one cell of overlap is enough to share a landing). Nothing else overlaps.
            List<TransportState> transports = sim.State.Transports;
            for (int i = 0; i < transports.Count; i++)
            {
                TransportState t = transports[i];
                if (t == self || t.Row != row || t.Column + t.Def.Width <= column || column + def.Width <= t.Column) continue;
                if (t.TopFloor < lo || t.BottomFloor > hi) continue;
                bool chain = def.Kind == TransportKind.Stairs && t.Def.Kind == TransportKind.Stairs && self == null &&
                             (t.TopFloor == lo || t.BottomFloor == hi) && hi > lo && t.TopFloor > t.BottomFloor;
                if (!chain) return RejectReason.CellsOccupied;
            }
            for (int f = lo; f <= hi; f++)
                for (int col = 0; col < def.Width; col++)
                    if (IsDoorCell(sim, column + col, row, f)) return RejectReason.BlocksDoor;

            // The shaft lays floor under itself where there is none. Each new cell has to be carried
            // like any other floor: work outward from the ground so a cell can rest on the one just planned.
            bool supported = true;
            for (int f = System.Math.Max(lo, 0); f <= hi && supported; f++) supported = PlanPlate(grid, column, row, f, def.Width, plate);
            for (int f = System.Math.Min(hi, -1); f >= lo && supported; f--) supported = PlanPlate(grid, column, row, f, def.Width, plate);
            for (int i = 0; i < plate.Count; i++) grid.Plate[plate[i]] = false; // the plan only; nothing is built here
            return supported ? RejectReason.None : RejectReason.Unsupported;
        }

        private static bool PlanPlate(TowerGrid grid, int column, int row, int floor, int width, List<int> plate)
        {
            for (int col = 0; col < width; col++)
            {
                int index = grid.Index(column + col, row, floor);
                if (grid.Plate[index]) continue;
                if (!grid.IsSupported(column + col, row, floor)) return false;
                grid.Plate[index] = true;
                plate.Add(index);
            }
            return true;
        }

        /// <summary>Lays planned plate cells, floor by floor, and raises the events for them.</summary>
        private static void LayPlate(TowerSim sim, List<int> plate)
        {
            TowerGrid grid = sim.Grid;
            List<int> cells = sim.State.FloorCells;
            for (int i = 0; i < plate.Count; i++)
            {
                int index = plate[i];
                if (grid.Plate[index]) continue;
                grid.SetPlate(index, true);
                cells.Insert(~cells.BinarySearch(index), index);
                int column, row, floor;
                grid.Decompose(index, out column, out row, out floor);
                sim.MarkFloorDirty(floor);
                sim.Events.Raise(new FloorChanged { Rect = new CellRect(column, row, floor, 1, 1), Added = true });
            }
        }

        /// <summary>
        /// The height gate: floor plate above <see cref="BalanceDef.SkyLobbyEveryFloors"/> floors needs a
        /// sky lobby on the top floor of the block below (one on floor 15 opens 16 to 30, one on 30 opens
        /// 31 to 45). Returns the floor that needs one and has none, or 0. Basements are not gated.
        /// </summary>
        public static int BlockNeedingSkyLobby(TowerSim sim, int floor)
        {
            int every = sim.Balance.SkyLobbyEveryFloors;
            if (every <= 0 || floor <= every) return 0;
            int needed = every * ((floor - 1) / every);
            return HasSkyLobby(sim, needed) ? 0 : needed;
        }

        public static bool HasSkyLobby(TowerSim sim, int floor)
        {
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++) if (rooms[i].Floor == floor && rooms[i].Def.IsSkyLobby) return true;
            return false;
        }

        /// <summary>The first floor plate in a planned list that sits above an unopened block, or 0.</summary>
        private static int GatedPlate(TowerSim sim, List<int> plate)
        {
            for (int i = 0; i < plate.Count; i++)
            {
                int column, row, floor;
                sim.Grid.Decompose(plate[i], out column, out row, out floor);
                int needed = BlockNeedingSkyLobby(sim, floor);
                if (needed > 0) return needed;
            }
            return 0;
        }

        private static RejectReason ValidateTransport(TowerSim sim, Command c, out long cost)
        {
            cost = 0;
            TransportDef def;
            if (!sim.Blueprints.TryGetTransport(c.BlueprintId, out def)) return RejectReason.UnknownBlueprint;
            if (!sim.IsUnlocked(def.UnlockId)) return RejectReason.Locked;
            int bottom = c.Floor, top = c.TopFloor;
            TowerGrid grid = sim.Grid;
            if (!grid.InBounds(c.Column, c.Row, bottom) || !grid.InBounds(c.Column + def.Width - 1, c.Row, bottom)) return RejectReason.OutOfBounds;
            if (top - bottom < def.MinFloorsSpanned || top < bottom || top - bottom > def.MaxFloorsSpanned) return RejectReason.InvalidSpan;
            if (top > grid.MaxFloor) return RejectReason.OutOfBounds;
            int cars = def.Kind == TransportKind.Elevator ? c.Cars : 0;
            if (def.Kind == TransportKind.Elevator && (cars < 1 || cars > def.MaxCars)) return RejectReason.InvalidCarCount;
            List<int> plate = sim.PlatePlan;
            RejectReason shaft = CheckShaft(sim, def, null, c.Column, c.Row, bottom, top, plate);
            if (shaft != RejectReason.None) return shaft;
            if (GatedPlate(sim, plate) > 0) return RejectReason.NeedsSkyLobby;
            if (ClosesOutsideEdge(sim, plate)) return RejectReason.ClosesOutsideEdge;
            cost = def.BuildCostBase + def.BuildCostPerFloor * (top - bottom + 1) + def.BuildCostPerCar * cars + plate.Count * sim.Balance.FloorBuildCost;
            return sim.CanSpend(cost);
        }

        private static void ApplyTransport(TowerSim sim, Command c, long cost)
        {
            TransportDef def;
            sim.Blueprints.TryGetTransport(c.BlueprintId, out def);
            List<int> plate = sim.PlatePlan;
            CheckShaft(sim, def, null, c.Column, c.Row, c.Floor, c.TopFloor, plate);
            LayPlate(sim, plate);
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
            sim.MarkTransportDirty(t);
            sim.Post(LedgerCategory.Construction, -cost);
            sim.Events.Raise(new TransportPlaced { TransportId = t.Id, BlueprintId = def.Id, Column = t.Column, Row = t.Row, BottomFloor = t.BottomFloor, TopFloor = t.TopFloor });
        }

        // ---- Changing a built transport ----

        /// <summary>The floors an extension to <paramref name="to"/> adds: above the top or below the bottom. False if it adds none.</summary>
        private static bool ExtensionRange(TransportState t, int to, out int lo, out int hi)
        {
            lo = hi = 0;
            if (to > t.TopFloor) { lo = t.TopFloor + 1; hi = to; return true; }
            if (to < t.BottomFloor) { lo = to; hi = t.BottomFloor - 1; return true; }
            return false;
        }

        private static RejectReason ValidateExtend(TowerSim sim, Command c, out long cost)
        {
            cost = 0;
            TransportState t;
            if (!sim.TransportsById.TryGetValue(c.TargetId, out t) || t.Closing) return RejectReason.UnknownTarget;
            TransportDef def = t.Def;
            TowerGrid grid = sim.Grid;
            int lo, hi;
            if (!ExtensionRange(t, c.TopFloor, out lo, out hi)) return RejectReason.InvalidSpan;
            if (System.Math.Max(hi, t.TopFloor) - System.Math.Min(lo, t.BottomFloor) > def.MaxFloorsSpanned) return RejectReason.InvalidSpan;
            if (hi > grid.MaxFloor || lo < grid.MinFloor) return RejectReason.OutOfBounds;
            List<int> plate = sim.PlatePlan;
            RejectReason shaft = CheckShaft(sim, def, t, t.Column, t.Row, lo, hi, plate);
            if (shaft != RejectReason.None) return shaft;
            if (GatedPlate(sim, plate) > 0) return RejectReason.NeedsSkyLobby;
            if (ClosesOutsideEdge(sim, plate)) return RejectReason.ClosesOutsideEdge;
            cost = def.BuildCostPerFloor * (hi - lo + 1) + plate.Count * sim.Balance.FloorBuildCost;
            return sim.CanSpend(cost);
        }

        private static void ApplyExtend(TowerSim sim, Command c, long cost)
        {
            TransportState t = sim.TransportsById[c.TargetId];
            TransportDef def = t.Def;
            int lo, hi;
            ExtensionRange(t, c.TopFloor, out lo, out hi);
            List<int> plate = sim.PlatePlan;
            CheckShaft(sim, def, t, t.Column, t.Row, lo, hi, plate);
            LayPlate(sim, plate);
            bool down = hi < t.BottomFloor;
            if (down) t.BottomFloor = lo; else t.TopFloor = hi;
            if (def.Kind == TransportKind.Elevator)
            {
                // Queues are indexed by floor from the bottom: floors added above append, floors added below go in front.
                long tick = sim.State.Clock.Tick;
                float expectWait = ElevatorPlanning.Estimate(def, t.CarCount, t.TopFloor - t.BottomFloor, sim.Balance).ExpectWait;
                var added = new List<QueueState>();
                for (int f = lo; f <= hi; f++)
                    for (int dir = -1; dir <= 1; dir += 2)
                        added.Add(new QueueState { Floor = f, Direction = dir, WaitEma = expectWait, RoutingWait = (int)(expectWait + 0.5f), LastEmaTick = tick, LastBoardTick = tick });
                if (down) t.Queues.InsertRange(0, added); else t.Queues.AddRange(added);
            }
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
            return sim.CanSpend(cost);
        }

        private static void ApplyAddCars(TowerSim sim, Command c, long cost)
        {
            TransportState t = sim.TransportsById[c.TargetId];
            for (int i = 0; i < c.Cars; i++) t.Cars.Add(new CarState { Position = t.BottomFloor });
            t.CarCount += c.Cars;
            sim.Post(LedgerCategory.Construction, -cost);
            sim.Events.Raise(new TransportChanged { TransportId = t.Id, BottomFloor = t.BottomFloor, TopFloor = t.TopFloor, CarCount = t.CarCount });
        }

        private static RejectReason ValidateCarSchedule(TowerSim sim, Command c)
        {
            TransportState t;
            if (!sim.TransportsById.TryGetValue(c.TargetId, out t) || t.Closing || t.Def.Kind != TransportKind.Elevator) return RejectReason.UnknownTarget;
            if (c.CarIndex < 0 || c.CarIndex >= t.Cars.Count) return RejectReason.InvalidValue;
            if (!c.Scheduled) return c.HasWaitingFloor ? RejectReason.InvalidValue : RejectReason.None;
            if (c.HasWaitingFloor && (c.Floor < t.BottomFloor || c.Floor > t.TopFloor)) return RejectReason.InvalidValue;
            return RejectReason.None;
        }

        private static void ApplyCarSchedule(TowerSim sim, Command c)
        {
            TransportState t = sim.TransportsById[c.TargetId];
            CarState car = t.Cars[c.CarIndex];
            car.Scheduled = c.Scheduled;
            car.HasWaitingFloor = c.Scheduled && c.HasWaitingFloor;
            car.WaitingFloor = car.HasWaitingFloor ? c.Floor : 0;
            sim.Events.Raise(new TransportScheduleChanged { TransportId = t.Id, CarIndex = c.CarIndex, Scheduled = car.Scheduled, HasWaitingFloor = car.HasWaitingFloor, WaitingFloor = car.WaitingFloor });
        }

        private static RejectReason ValidateCarPlan(TowerSim sim, Command c)
        {
            TransportState t;
            if (!sim.TransportsById.TryGetValue(c.TargetId, out t) || t.Closing || t.Def.Kind != TransportKind.Elevator) return RejectReason.UnknownTarget;
            if (c.CarIndex < 0 || c.CarIndex >= t.Cars.Count) return RejectReason.InvalidValue;
            if (c.FromHour < 0 || c.ToHour > 23 || c.FromHour > c.ToHour) return RejectReason.InvalidValue;
            if (c.Mode < TrafficMode.TwoWay || c.Mode > TrafficMode.Random) return RejectReason.InvalidValue;
            return RejectReason.None;
        }

        private static void ApplyCarPlan(TowerSim sim, Command c)
        {
            TransportState t = sim.TransportsById[c.TargetId];
            CarState car = t.Cars[c.CarIndex];
            car.Scheduled = true;
            int[] plan = c.RestDay ? car.RestDayPlan : car.WorkDayPlan;
            for (int h = c.FromHour; h <= c.ToHour; h++) plan[h] = (int)c.Mode;
            sim.Events.Raise(new TransportScheduleChanged { TransportId = t.Id, CarIndex = c.CarIndex, Scheduled = true, HasWaitingFloor = car.HasWaitingFloor, WaitingFloor = car.WaitingFloor });
        }

        private static bool SkyBlockHasPlate(TowerSim sim, int lobbyFloor)
        {
            int every = sim.Balance.SkyLobbyEveryFloors;
            TowerGrid grid = sim.Grid;
            for (int f = lobbyFloor + 1; f <= lobbyFloor + every && f <= grid.MaxFloor; f++)
            {
                int start = grid.Index(0, 0, f);
                for (int i = 0; i < grid.CellsPerFloor; i++) if (grid.Plate[start + i]) return true;
            }
            return false;
        }

        private static RejectReason ValidateServedFloor(TowerSim sim, Command c)
        {
            TransportState t;
            if (!sim.TransportsById.TryGetValue(c.TargetId, out t) || t.Closing || t.Def.Kind != TransportKind.Elevator) return RejectReason.UnknownTarget;
            // An express shaft has fixed stops.
            if (t.Def.StopEvery > 0) return RejectReason.InvalidValue;
            // The ends and the entry floor always stop.
            if (c.Floor <= t.BottomFloor || c.Floor >= t.TopFloor || c.Floor == t.EntryFloor) return RejectReason.InvalidValue;
            return RejectReason.None;
        }

        private static void ApplyServedFloor(TowerSim sim, Command c)
        {
            TransportState t = sim.TransportsById[c.TargetId];
            bool served = c.Scheduled;
            if (t.Serves(c.Floor) == served) return;
            if (served) t.SkippedFloors.Remove(c.Floor);
            else
            {
                t.SkippedFloors.Add(c.Floor);
                t.SkippedFloors.Sort();
                // People waiting for this stop re-plan, as when a transport closes; riders bound for it land on it as planned.
                for (int dir = -1; dir <= 1; dir += 2)
                {
                    QueueState q = t.QueueAt(c.Floor, dir);
                    for (int e = 0; e < q.Entries.Count; e++)
                    {
                        BatchState b = sim.BatchesById[q.Entries[e].BatchId];
                        b.Phase = BatchPhase.Walking;
                        b.NeedsReplan = true;
                    }
                    q.Entries.Clear();
                    q.People = 0;
                    q.ClaimCar = -1;
                    q.Overflowing = false;
                }
                for (int i = 0; i < t.Cars.Count; i++)
                    if (t.Cars[i].HasTarget && t.Cars[i].TargetFloor == c.Floor) t.Cars[i].HasTarget = false;
                // A car waiting at a skipped floor falls back to staying where it stopped.
                for (int i = 0; i < t.Cars.Count; i++)
                    if (t.Cars[i].HasWaitingFloor && t.Cars[i].WaitingFloor == c.Floor) t.Cars[i].HasWaitingFloor = false;
            }
            sim.MarkTransportDirty(t);
            sim.Events.Raise(new TransportServedFloorsChanged { TransportId = t.Id, Floor = c.Floor, Served = served });
        }

        private static RejectReason ValidateCarDispatch(TowerSim sim, Command c)
        {
            TransportState t;
            if (!sim.TransportsById.TryGetValue(c.TargetId, out t) || t.Closing || t.Def.Kind != TransportKind.Elevator) return RejectReason.UnknownTarget;
            if (c.CarIndex < 0 || c.CarIndex >= t.Cars.Count) return RejectReason.InvalidValue;
            if (c.FromHour < 0 || c.ToHour > 23 || c.FromHour > c.ToHour) return RejectReason.InvalidValue;
            if (c.Dispatch < DispatchType.SelectiveCollective || c.Dispatch > DispatchType.Destination) return RejectReason.InvalidValue;
            if (c.Dispatch == DispatchType.Destination && !sim.IsUnlocked(Unlocks.DestinationControl)) return RejectReason.Locked;
            return RejectReason.None;
        }

        private static void ApplyCarDispatch(TowerSim sim, Command c)
        {
            TransportState t = sim.TransportsById[c.TargetId];
            CarState car = t.Cars[c.CarIndex];
            car.Scheduled = true;
            int[] plan = c.RestDay ? car.RestDayDispatch : car.WorkDayDispatch;
            for (int h = c.FromHour; h <= c.ToHour; h++) plan[h] = (int)c.Dispatch;
            sim.Events.Raise(new TransportScheduleChanged { TransportId = t.Id, CarIndex = c.CarIndex, Scheduled = true, HasWaitingFloor = car.HasWaitingFloor, WaitingFloor = car.WaitingFloor });
        }

        private static RejectReason ValidateCopySchedule(TowerSim sim, Command c)
        {
            TransportState t;
            if (!sim.TransportsById.TryGetValue(c.TargetId, out t) || t.Closing || t.Def.Kind != TransportKind.Elevator) return RejectReason.UnknownTarget;
            if (c.CarIndex < 0 || c.CarIndex >= t.Cars.Count || c.SourceCarIndex < 0 || c.SourceCarIndex >= t.Cars.Count || c.CarIndex == c.SourceCarIndex) return RejectReason.InvalidValue;
            return RejectReason.None;
        }

        private static void ApplyCopySchedule(TowerSim sim, Command c)
        {
            TransportState t = sim.TransportsById[c.TargetId];
            CarState from = t.Cars[c.SourceCarIndex], to = t.Cars[c.CarIndex];
            to.Scheduled = from.Scheduled;
            to.HasWaitingFloor = from.HasWaitingFloor;
            to.WaitingFloor = from.WaitingFloor;
            Array.Copy(from.WorkDayPlan, to.WorkDayPlan, 24);
            Array.Copy(from.RestDayPlan, to.RestDayPlan, 24);
            Array.Copy(from.WorkDayDispatch, to.WorkDayDispatch, 24);
            Array.Copy(from.RestDayDispatch, to.RestDayDispatch, 24);
            sim.Events.Raise(new TransportScheduleChanged { TransportId = t.Id, CarIndex = c.CarIndex, Scheduled = to.Scheduled, HasWaitingFloor = to.HasWaitingFloor, WaitingFloor = to.WaitingFloor });
        }

        internal static void RemoveTransport(TowerSim sim, TransportState t)
        {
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
            bool single = c.Width == 1 && c.Depth == 1;
            List<TransportState> transports = sim.State.Transports;
            if (single)
            {
                // One cell takes what is in front: the shaft if there is one, otherwise the room behind it.
                TransportState front = sim.TransportAt(c.Column, c.Row, c.Floor);
                if (front != null) targets.Transports.Add(front);
            }
            else
            {
                for (int i = 0; i < transports.Count; i++)
                {
                    TransportState t = transports[i];
                    if (c.Floor < t.BottomFloor || c.Floor > t.TopFloor || t.Row < c.Row || t.Row >= c.Row + c.Depth) continue;
                    if (t.Column + t.Def.Width <= c.Column || t.Column >= c.Column + c.Width) continue;
                    targets.Transports.Add(t);
                }
            }
            bool shaftInRect = targets.Transports.Count > 0;
            for (int r = 0; r < c.Depth; r++)
                for (int col = 0; col < c.Width; col++)
                {
                    int index = grid.Index(c.Column + col, c.Row + r, c.Floor);
                    if (grid.Kind[index] == CellKind.Room)
                    {
                        if (single && shaftInRect) continue;
                        RoomState room = sim.RoomsById[grid.Owner[index]];
                        if (!targets.Rooms.Contains(room)) targets.Rooms.Add(room);
                    }
                    else if (grid.Plate[index]) targets.FloorCells.Add(index);
                }
            if (targets.Rooms.Count > 0 || targets.Transports.Count > 0) targets.FloorCells.Clear();
            else if (targets.FloorCells.Count == 0) return RejectReason.NothingToDemolish;

            // Support: no floor that stays may be left hanging past what the rule allows.
            if (targets.FloorCells.Count > 0 && RemovingPlateBreaksSupport(grid, targets)) return RejectReason.WouldRemoveSupport;
            // A sky lobby that built floors above depend on stays, like any support.
            foreach (RoomState room in targets.Rooms)
                if (room.Def.IsSkyLobby && SkyBlockHasPlate(sim, room.Floor)) return RejectReason.WouldRemoveSupport;

            // Nobody may be standing on floor that disappears at once.
            foreach (BatchState b in sim.State.Batches)
            {
                if (b.Floor != c.Floor || b.Phase == BatchPhase.Riding) continue;
                // People stand on the floor, not in the rooms they pass: only taking the floor away strands them.
                if (targets.FloorCells.Count > 0 && targets.Rect.Contains(b.Column, b.Row, b.Floor) && grid.Plate[grid.Index(b.Column, b.Row, b.Floor)]) return RejectReason.CellsInUse;
            }
            return RejectReason.None;
        }

        /// <summary>Takes the plate away on paper and looks at every floor cell that leaned on it.</summary>
        private static bool RemovingPlateBreaksSupport(TowerGrid grid, DemolishTargets targets)
        {
            CellRect rect = targets.Rect;
            foreach (int cell in targets.FloorCells) grid.Plate[cell] = false;
            bool broken = false;
            if (rect.Floor >= 0)
            {
                for (int g = rect.Floor + 1; g <= rect.Floor + TowerGrid.MaxOverhang + 1 && g <= grid.MaxFloor && !broken; g++)
                {
                    int reach = TowerGrid.MaxOverhang + 1 - (g - rect.Floor);
                    int from = System.Math.Max(0, rect.Column - reach), to = System.Math.Min(grid.Columns - 1, rect.Column + rect.Width - 1 + reach);
                    for (int r = rect.Row; r < rect.Row + rect.Depth && !broken; r++)
                        for (int col = from; col <= to; col++)
                            if (grid.Plate[grid.Index(col, r, g)] && !grid.IsSupported(col, r, g)) { broken = true; break; }
                }
            }
            else if (rect.Floor > grid.MinFloor)
            {
                for (int r = rect.Row; r < rect.Row + rect.Depth && !broken; r++)
                    for (int col = rect.Column; col < rect.Column + rect.Width; col++)
                        if (grid.Plate[grid.Index(col, r, rect.Floor - 1)] && !grid.IsSupported(col, r, rect.Floor - 1)) { broken = true; break; }
            }
            foreach (int cell in targets.FloorCells) grid.Plate[cell] = true;
            return broken;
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
                sim.MarkFloorDirty(targets.Rect.Floor);
                sim.Events.Raise(new FloorChanged { Rect = targets.Rect, Added = false });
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
