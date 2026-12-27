using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Economy;
using Game.Simulation.Population;
using Game.Simulation.Tower;
using Game.Simulation.Transport;

namespace Game.Simulation.Core
{
    public struct SimSettings
    {
        /// <summary>
        /// True for a game that starts with only the starting rooms and earns the rest through research (Formulas.md 54).
        /// False (the default) starts with every room that research gates already held: test towers, sample towers, and a
        /// sandbox with everything open.
        /// </summary>
        public bool ResearchStart;
        public ulong Seed;
        /// <summary>The balance a new tower starts with; zero means the balance table's StartingBalance. A sandbox start option (Formulas.md 66).</summary>
        public long StartingBalance;
        /// <summary>How hard the outside cycle swings; zero means 1, as tuned. A sandbox start option (Formulas.md 66).</summary>
        public float CycleScale;
        public int Columns;
        public int Rows;
        public int MinFloor;
        public int MaxFloor;

        /// <summary>The highest floor of a new tower: 130 (OD-18 spec step 4). Older saves are extended to it when loaded.</summary>
        public const int DefaultMaxFloor = 130;

        public static SimSettings Default(ulong seed)
        {
            return new SimSettings { Seed = seed, Columns = 96, Rows = 1, MinFloor = -10, MaxFloor = DefaultMaxFloor };
        }
    }

    /// <summary>
    /// The simulation root (SystemMap.md section 2). Owns the state, the blueprints, the scheduler,
    /// the command queue and the event bus. Has no Unity dependency and is ticked by tests directly.
    /// </summary>
    public sealed class TowerSim
    {
        public readonly BlueprintDatabase Blueprints;
        public readonly BalanceDef Balance;
        public readonly TowerState State;
        public readonly EventBus Events = new EventBus();
        public readonly TowerGrid Grid;
        public readonly SystemScheduler Scheduler = new SystemScheduler();

        internal readonly TransportGraph Graph;
        /// <summary>The graph and routes porters use: everything people can use, and service elevators too (Formulas.md 35).</summary>
        internal readonly TransportGraph FreightGraph;
        internal readonly RouteCache FreightRoutes;
        internal readonly RouteCache Routes;
        /// <summary>Routes priced without queue waits: how far apart two rooms are. Used by the access score.</summary>
        internal readonly RouteCache FreeFlowRoutes;
        internal readonly Game.Simulation.Population.VisitChoiceScratch VisitChoice = new Game.Simulation.Population.VisitChoiceScratch();
        internal readonly Game.Simulation.Fields.FieldSet Fields;
        internal readonly Dictionary<int, RoomState> RoomsById = new Dictionary<int, RoomState>();
        internal readonly Dictionary<int, TransportState> TransportsById = new Dictionary<int, TransportState>();
        internal readonly Dictionary<int, BatchState> BatchesById = new Dictionary<int, BatchState>();
        internal readonly List<RoomState> Entrances = new List<RoomState>();
        internal readonly bool[] FloorDirty;
        /// <summary>Floors where a transport was added, removed, closed or reopened since the last topology rebuild.</summary>
        internal readonly bool[] FloorTransportDirty;
        internal readonly List<int> DirtyFloors = new List<int>();
        internal bool TransportsDirty;
        /// <summary>Goes up whenever a room is added to or removed from the tower, so derived data can tell cheaply that nothing changed.</summary>
        internal int RoomSetVersion;
        internal int ClosingTransports;

        /// <summary>The rooms the nuisance reaching a room comes from, strongest first (Formulas.md 41), for the inspector.</summary>
        public void NuisanceSources(RoomState room, System.Collections.Generic.List<Game.Simulation.Fields.NuisanceSource> into)
        {
            Fields.Sources(room, into);
        }

        /// <summary>A per-cell value layer for overlays (S2-01). Brought up to date with the current layout before it is returned.</summary>
        public Game.Simulation.Fields.FieldLayer GetLayer(Game.Simulation.Fields.FieldLayerId id)
        {
            Fields.EnsureCurrent();
            // Room-based layers follow room values that change every hour, so repaint when asked.
            if (id == Game.Simulation.Fields.FieldLayerId.Desirability || id == Game.Simulation.Fields.FieldLayerId.Satisfaction) Fields.PaintRoomLayers();
            if (id == Game.Simulation.Fields.FieldLayerId.Power || id == Game.Simulation.Fields.FieldLayerId.Water) Fields.PaintUtilityLayers();
            if (id == Game.Simulation.Fields.FieldLayerId.Stock) Fields.PaintStockLayer();
            return Fields.Layer(id);
        }

        /// <summary>Creates a new, empty tower.</summary>
        public TowerSim(BlueprintDatabase blueprints, SimSettings settings)
            : this(blueprints, NewState(blueprints, settings))
        {
        }

        private TowerSim(BlueprintDatabase blueprints, TowerState state)
        {
            if (blueprints == null) throw new ArgumentNullException("blueprints");
            Blueprints = blueprints;
            Balance = blueprints.Balance;
            State = state;
            Grid = new TowerGrid(state.Grid.Columns, state.Grid.Rows, state.Grid.MinFloor, state.Grid.MaxFloor);
            FloorDirty = new bool[Grid.FloorCount];
            FloorTransportDirty = new bool[Grid.FloorCount];
            Graph = new TransportGraph(this);
            FreightGraph = new TransportGraph(this, true);
            Routes = new RouteCache(this, Graph);
            FreeFlowRoutes = new RouteCache(this, Graph, true);
            FreightRoutes = new RouteCache(this, FreightGraph);
            Fields = new Game.Simulation.Fields.FieldSet(this);

            int daily = GameClock.TicksPerDay - Balance.DailyTickOfDay;
            Scheduler.Add(_commandSystem);
            Scheduler.Add(new ClockSystem());
            Scheduler.Add(_topologySystem);
            Scheduler.Add(new TripGenerationSystem());
            Scheduler.Add(new VisitorSystem());
            Scheduler.Add(new TransportSystem());
            Scheduler.Add(new RoutingSystem(), Balance.RouteRefreshTicks);
            Scheduler.Add(new VisitSystem());
            Scheduler.Add(new Game.Simulation.Economy.UtilitySystem(), GameClock.TicksPerHour);
            Scheduler.Add(new Game.Simulation.Economy.FreightSystem(), GameClock.TicksPerHour);
            Scheduler.Add(new Game.Simulation.Fields.DesirabilitySystem());
            Scheduler.Add(new SatisfactionSystem(), Balance.SatisfactionCadenceTicks);
            Scheduler.Add(new OccupancySystem(), GameClock.TicksPerDay, daily);
            Scheduler.Add(new MoveInSystem(), GameClock.TicksPerHour);
            Scheduler.Add(new Game.Simulation.Economy.BreakdownSystem(), GameClock.TicksPerDay, daily);
            Scheduler.Add(new Game.Simulation.Economy.IncidentSystem(), GameClock.TicksPerDay, daily);
            Scheduler.Add(new BusinessSystem(), GameClock.TicksPerDay, daily);
            Scheduler.Add(new DemandSystem(), GameClock.TicksPerDay, daily);
            Scheduler.Add(new Game.Simulation.Economy.EstateSystem(), GameClock.TicksPerDay, daily);
            Scheduler.Add(new Game.Simulation.Economy.ComputeSystem(), GameClock.TicksPerDay, daily);
            Scheduler.Add(new Game.Simulation.Economy.FundSystem(), GameClock.TicksPerDay, daily);
            Scheduler.Add(new EconomySystem(), GameClock.TicksPerDay, daily);
            Scheduler.Add(new ScenarioSystem(), GameClock.TicksPerDay, daily);
        }

        private static TowerState NewState(BlueprintDatabase blueprints, SimSettings settings)
        {
            if (blueprints == null) throw new ArgumentNullException("blueprints");
            BalanceDef balance = blueprints.Balance;
            var state = new TowerState();
            state.GoodsRules = 1;
            state.Grid.Columns = settings.Columns;
            state.Grid.Rows = settings.Rows;
            state.Grid.MinFloor = settings.MinFloor;
            state.Grid.MaxFloor = settings.MaxFloor;
            state.Rng.State = settings.Seed;
            state.Clock.Tick = (long)balance.StartHour * GameClock.TicksPerHour;
            state.Economy.Balance = settings.StartingBalance > 0 ? settings.StartingBalance : balance.StartingBalance;
            state.Economy.CycleScale = settings.CycleScale > 0f ? settings.CycleScale : 1f;
            for (int i = 0; i < state.Economy.RentSliders.Length; i++) state.Economy.RentSliders[i] = 1f;
            if (!settings.ResearchStart) ResearchRoster.GrantRooms(blueprints, state.Unlocked);
            for (int i = 0; i < state.Economy.LevyRates.Length; i++) state.Economy.LevyRates[i] = balance.LevyDefaultRate;
            state.Economy.CyclePhaseLong = Game.Simulation.Economy.OutsideCycleModel.PhaseFromSeed(settings.Seed, 1);
            state.Economy.CyclePhaseShort = Game.Simulation.Economy.OutsideCycleModel.PhaseFromSeed(settings.Seed, 2);
            state.Estate.Seed = settings.Seed;
            state.Demand.Residential = balance.InitialDemand_R;
            state.Demand.Workplace = balance.InitialDemand_W;
            state.Demand.Commercial = balance.InitialDemand_C;
            return state;
        }

        /// <summary>
        /// Builds a simulation around loaded state: binds blueprints, rebuilds the grid, regions and
        /// transport graph. Returns false with a message instead of throwing when the state is not usable.
        /// </summary>
        public static bool TryFromState(BlueprintDatabase blueprints, TowerState state, out TowerSim sim, out string error)
        {
            sim = null;
            error = null;
            if (state == null || state.Grid == null || state.Clock == null || state.Economy == null || state.Demand == null || state.Rng == null)
            {
                error = "The save has no tower state.";
                return false;
            }
            if (state.Grid.Columns < 1 || state.Grid.Rows < 1 || state.Grid.MinFloor > 0 || state.Grid.MaxFloor < 0 ||
                state.Grid.Columns > 1024 || state.Grid.Rows > 1024 || state.Grid.MaxFloor - state.Grid.MinFloor > 1024)
            {
                error = "The save has invalid grid bounds.";
                return false;
            }
            var result = new TowerSim(blueprints, state);
            if (!result.BindLoadedState(out error)) return false;
            sim = result;
            return true;
        }

        private bool BindLoadedState(out string error)
        {
            error = null;
            foreach (RoomState room in State.Rooms)
            {
                RoomDef def;
                if (!Blueprints.TryGetRoom(room.BlueprintId, out def)) { error = "The save uses a room type this version does not have: '" + room.BlueprintId + "'."; return false; }
                BindRoom(room, def);
                if (!Grid.InBounds(room.Column, room.Row, room.Floor) || !Grid.InBounds(room.Column + room.Width - 1, room.Row + room.Depth - 1, room.Floor))
                { error = "Room " + room.Id + " lies outside the grid."; return false; }
                for (int r = 0; r < room.Depth; r++)
                    for (int c = 0; c < room.Width; c++)
                    {
                        int index = Grid.Index(room.Column + c, room.Row + r, room.Floor);
                        if (Grid.Kind[index] != CellKind.Empty) { error = "Room " + room.Id + " overlaps another object."; return false; }
                        Grid.Set(index, CellKind.Room, room.Id);
                    }
                RoomsById[room.Id] = room;
                if (def.Category == RoomCategory.Entrance) Entrances.Add(room);
            }
            if (State.Estate == null) State.Estate = new EstateState();
            if (State.Economy.Finance == null) State.Economy.Finance = new FinanceState();
            FinanceState funds = State.Economy.Finance;
            // A save from before the funds, or from before a sector was added, has shorter lists: the missing sectors hold nothing.
            if (funds.Backed == null || funds.Backed.Length != SectorKinds.Count) Array.Resize(ref funds.Backed, SectorKinds.Count);
            if (funds.Target == null || funds.Target.Length != SectorKinds.Count) Array.Resize(ref funds.Target, SectorKinds.Count);
            if (funds.SmoothedPerJob == null || funds.SmoothedPerJob.Length != SectorKinds.Count) Array.Resize(ref funds.SmoothedPerJob, SectorKinds.Count);
            if (funds.Seen == null || funds.Seen.Length != SectorKinds.Count) Array.Resize(ref funds.Seen, SectorKinds.Count);
            if (funds.OverCapDays == null || funds.OverCapDays.Length != SectorKinds.Count) Array.Resize(ref funds.OverCapDays, SectorKinds.Count);
            if (State.Estate.Pieces == null) State.Estate.Pieces = new List<HeldPiece>();
            if (State.Estate.Stock == null) State.Estate.Stock = new List<HeldStock>();
            foreach (HeldStock stock in State.Estate.Stock)
            {
                HoldingDef kind;
                if (stock == null || stock.Units <= 0 || !Blueprints.TryGetHolding(stock.Id, out kind) || kind.Class != HoldingClass.Precious) { error = "The save holds a precious resource this version does not have: '" + (stock == null ? "" : stock.Id) + "'."; return false; }
            }
            foreach (HeldPiece piece in State.Estate.Pieces)
            {
                HoldingDef held;
                if (piece == null || !Blueprints.TryGetHolding(piece.Id, out held)) { error = "The save holds a piece this version does not have: '" + (piece == null ? "" : piece.Id) + "'."; return false; }
            }
            int total = Grid.FloorCount * Grid.CellsPerFloor;
            int lastFloorCell = -1;
            foreach (int cell in State.FloorCells)
            {
                if (cell <= lastFloorCell || cell >= total) { error = "The floor plate list is damaged."; return false; }
                lastFloorCell = cell;
                Grid.SetPlate(cell, true);
            }
            foreach (TransportState transport in State.Transports)
            {
                TransportDef def;
                if (!Blueprints.TryGetTransport(transport.BlueprintId, out def)) { error = "The save uses a transport type this version does not have: '" + transport.BlueprintId + "'."; return false; }
                transport.Def = def;
                if (transport.TopFloor < transport.BottomFloor || !Grid.InBounds(transport.Column, transport.Row, transport.BottomFloor) ||
                    !Grid.InBounds(transport.Column + def.Width - 1, transport.Row, transport.TopFloor))
                { error = "Transport " + transport.Id + " lies outside the grid."; return false; }
                for (int f = transport.BottomFloor; f <= transport.TopFloor; f++)
                    for (int c = 0; c < def.Width; c++)
                        if (!Grid.Plate[Grid.Index(transport.Column + c, transport.Row, f)]) { error = "The save is damaged: transport " + transport.Id + " stands on no floor."; return false; }
                TransportsById[transport.Id] = transport;
                if (transport.Closing) ClosingTransports++;
            }
            for (int cell = 0; cell < total; cell++)
                if (Grid.Kind[cell] != CellKind.Empty && !Grid.Plate[cell]) { error = "The save is damaged: something stands on no floor."; return false; }
            foreach (BatchState batch in State.Batches)
            {
                if (batch.CohortRoomId > VisitorState.OutsideCohort && !RoomsById.ContainsKey(batch.CohortRoomId)) { error = "A trip batch refers to a missing room."; return false; }
                BatchesById[batch.Id] = batch;
            }
            TopologySystem.RebuildAll(this);
            return true;
        }

        internal void BindRoom(RoomState room, RoomDef def)
        {
            room.Def = def;
            CohortArchetypeDef cohort;
            Blueprints.TryGetCohort(def.CohortArchetypeId, out cohort);
            room.Cohort = cohort;
            int w, d;
            Footprint.Size(def, room.Rotation, out w, out d);
            if (room.StretchWidth > 0) w = room.StretchWidth;
            room.Width = w;
            room.Depth = d;
            int curves = cohort == null ? 0 : cohort.Schedules.Count;
            if (room.TripAccumulators == null || room.TripAccumulators.Length != curves) room.TripAccumulators = new float[curves];
        }

        // ---- Commands and queries ----

        /// <summary>Queues a command for the start of the next tick and returns its ID.</summary>
        public int Enqueue(Command command)
        {
            if (command == null) throw new ArgumentNullException("command");
            command.Id = State.NextCommandId++;
            State.PendingCommands.Add(command);
            return command.Id;
        }

        /// <summary>The same validation the command system uses, as a read-only query for build previews.</summary>
        public RejectReason Validate(Command command, out long cost)
        {
            return BuildRules.Validate(this, command, out cost);
        }

        /// <summary>True if a room placed by this command would be built flipped, so its door clears a shaft.</summary>
        public bool WouldMirrorRoom(Command command)
        {
            return BuildRules.WouldMirror(this, command);
        }

        public RejectReason Validate(Command command)
        {
            long cost;
            return BuildRules.Validate(this, command, out cost);
        }

        /// <summary>How well the best working maintenance bay reaches a room for repairs, 0 to 1, and that bay's room id (-1 for none). For the inspector (Formulas.md 46).</summary>
        public float MaintenanceReach(RoomState room, out int bayId) { return Game.Simulation.Economy.BreakdownSystem.BayReach(this, room, out bayId); }

        public RoomState FindRoom(int id)
        {
            RoomState room;
            RoomsById.TryGetValue(id, out room);
            return room;
        }

        public TransportState FindTransport(int id)
        {
            TransportState transport;
            TransportsById.TryGetValue(id, out transport);
            return transport;
        }

        public int CurrentDay { get { return GameClock.Day(State.Clock.Tick); } }

        public DayType CurrentDayType
        {
            get { return GameClock.DayTypeOf(CurrentDay, Balance.DaysPerWeek, Balance.WorkDaysPerWeek); }
        }

        /// <summary>Number of route computations since construction. Tests use it to check cache invalidation.</summary>
        public int RouteComputations { get { return Routes.Computations; } }

        /// <summary>Cost of the cheapest route between two rooms under Formulas.md section 3, or a negative value if there is none.</summary>
        public float RouteCost(int fromRoomId, int toRoomId)
        {
            RoomState from = FindRoom(fromRoomId), to = FindRoom(toRoomId);
            if (from == null || to == null) return -1f;
            RouteEntry entry = Routes.Get(from, to);
            return entry.Found ? entry.Cost : -1f;
        }

        public ulong ComputeStateHash()
        {
            return StateHasher.Hash(State);
        }

        // ---- Tick ----

        private readonly CommandSystem _commandSystem = new CommandSystem();
        private readonly TopologySystem _topologySystem = new TopologySystem();

        /// <summary>
        /// Applies queued commands now, without advancing the clock, so the player can build while
        /// paused. Runs the same two steps a tick starts with, so "apply, then tick" leaves the same
        /// state as "tick".
        /// </summary>
        public void ApplyPendingCommands()
        {
            if (State.PendingCommands.Count == 0) return;
            _commandSystem.Run(this);
            _topologySystem.Run(this);
            Events.Flush();
        }

        public void Tick()
        {
            Scheduler.RunTick(this, State.Clock.Tick + 1);
            Events.Flush();
        }

        // ---- Shared helpers for systems ----

        /// <summary>The stairs or elevator with a cell here, or null. An elevator wins over stairs, and open over closing.</summary>
        public TransportState TransportAt(int column, int row, int floor)
        {
            TransportState found = null;
            List<TransportState> transports = State.Transports;
            for (int i = 0; i < transports.Count; i++)
            {
                TransportState t = transports[i];
                if (!t.Covers(column, row, floor)) continue;
                if (found == null || (found.Closing && !t.Closing) || (found.Def.Kind != TransportKind.Elevator && t.Def.Kind == TransportKind.Elevator && !t.Closing)) found = t;
            }
            return found;
        }

        /// <summary>
        /// The run of cells a quick fill of floor would lay from this cell: outward both ways until
        /// floor that already exists, the edge of the plot, or the last cell the floors below can carry.
        /// False if the cell already has floor or cannot be built on.
        /// </summary>
        public bool FloorFillSpan(int column, int row, int floor, out int start, out int width)
        {
            start = column; width = 0;
            if (!Grid.InBounds(column, row, floor) || Grid.Plate[Grid.Index(column, row, floor)] || !Grid.IsSupported(column, row, floor)) return false;
            int left = column, right = column;
            while (left > 0 && !Grid.Plate[Grid.Index(left - 1, row, floor)] && Grid.IsSupported(left - 1, row, floor)) left--;
            while (right < Grid.Columns - 1 && !Grid.Plate[Grid.Index(right + 1, row, floor)] && Grid.IsSupported(right + 1, row, floor)) right++;
            start = left; width = right - left + 1;
            return true;
        }

        /// <summary>
        /// The floor a room placed by this command would lay for itself, for the build preview: the run of
        /// columns it covers on the room's level and how many cells of it are new. False if it lays none.
        /// </summary>
        public bool RoomFloorSpan(Command command, out int start, out int width, out int cells)
        {
            start = 0; width = 0; cells = 0;
            if (command.Kind != CommandKind.PlaceRoom || Validate(command) != RejectReason.None || PlatePlan.Count == 0) return false;
            int lo = int.MaxValue, hi = int.MinValue;
            for (int i = 0; i < PlatePlan.Count; i++)
            {
                int column, row, floor;
                Grid.Decompose(PlatePlan[i], out column, out row, out floor);
                if (column < lo) lo = column;
                if (column > hi) hi = column;
            }
            start = lo; width = hi - lo + 1; cells = PlatePlan.Count;
            return true;
        }

        /// <summary>Scratch list for the floor cells a shaft or a room would lay under itself.</summary>
        internal readonly List<int> PlatePlan = new List<int>();

        internal void MarkFloorDirty(int floor)
        {
            int i = floor - Grid.MinFloor;
            if (FloorDirty[i]) return;
            FloorDirty[i] = true;
            DirtyFloors.Add(floor);
        }

        /// <summary>The set of transports serving these floors changed.</summary>
/// <summary>Levels held of a standing programme (Formulas.md 68); 0 for an ordinary node or one not started.</summary>
        public int ProgrammeLevelOf(TechNodeDef node)
        {
            if (node.Programme == ProgrammeKind.None) return 0;
            List<ProgrammeLevel> held = State.Research.Programmes;
            for (int i = 0; i < held.Count; i++) if (held[i].TechId == node.Id) return held[i].Level;
            return 0;
        }

        internal void RaiseProgramme(TechNodeDef node)
        {
            List<ProgrammeLevel> held = State.Research.Programmes;
            for (int i = 0; i < held.Count; i++) if (held[i].TechId == node.Id) { held[i].Level++; return; }
            held.Add(new ProgrammeLevel { TechId = node.Id, Level = 1 });
        }

        /// <summary>What the programmes of one kind add up to today: levels held × each programme's step (Formulas.md 68). 0 with none.</summary>
        public float ProgrammeGain(ProgrammeKind kind)
        {
            List<ProgrammeLevel> held = State.Research.Programmes;
            float gain = 0f;
            for (int i = 0; i < held.Count; i++)
            {
                TechNodeDef node;
                if (held[i].Level > 0 && Blueprints.TryGetTech(held[i].TechId, out node) && node.Programme == kind) gain += Math.Min(held[i].Level, node.MaxLevel) * node.ProgrammeStep;
            }
            return gain;
        }

        public bool IsUnlocked(string unlockId)
        {
            return string.IsNullOrEmpty(unlockId) || State.Unlocked.Contains(unlockId);
        }

        /// <summary>The floor that needs a sky lobby before plate can be laid on this floor, or 0 if none does (spec step 4).</summary>
        public int SkyLobbyNeededFor(int floor)
        {
            return BuildRules.BlockNeedingSkyLobby(this, floor);
        }

        internal void MarkTransportDirty(TransportState t)
        {
            for (int f = t.BottomFloor; f <= t.TopFloor; f++)
            {
                MarkFloorDirty(f);
                FloorTransportDirty[f - Grid.MinFloor] = true;
            }
            TransportsDirty = true;
        }

        /// <summary>Every change to the balance goes through here, so the ledger always explains it.</summary>
        /// <summary>
        /// The goods and waste books (Formulas.md 37): everything bought or made is used, spoiled, on a shelf or with porters, and
        /// every unit of waste made is hauled out, in a room or with porters. Allows for rounding in single-precision stock.
        /// </summary>
        public bool CheckGoodsConservation(out string problem)
        {
            problem = null;
            GoodsLedger g = State.Economy.Goods;
            double held = 0.0, waste = 0.0;
            foreach (RoomState r in State.Rooms)
            {
                held += r.Stock + r.InputStock + r.InputStock2; waste += r.Waste;
                if (r.Stock < 0f || r.Waste < 0f || r.StockInside < 0f || r.StockInside > r.Stock + 1e-3f || float.IsNaN(r.Stock) || float.IsNaN(r.Waste))
                { problem = "Room " + r.Id + " has impossible goods: stock " + r.Stock + ", made here " + r.StockInside + ", waste " + r.Waste; return false; }
            }
            foreach (BatchState b in State.Batches)
            {
                if (b.CohortRoomId != VisitorState.FreightCohort || b.Count <= 0) continue;
                if (!b.Returning && !b.Collecting) held += b.Count * (double)Balance.CartLoad;
                waste += b.Waste;
            }
            double goodsIn = g.Bought + g.Made, goodsOut = g.Used + g.Spoiled + g.Exported + held;
            double slack = 1.0 + 1e-4 * Math.Max(goodsIn, goodsOut);
            if (Math.Abs(goodsIn - goodsOut) > slack) { problem = "Goods do not add up: bought and made " + goodsIn + ", used, spoiled and held " + goodsOut; return false; }
            double wasteOut = g.WasteHauled + waste;
            if (Math.Abs(g.WasteMade - wasteOut) > 1.0 + 1e-4 * Math.Max(g.WasteMade, wasteOut)) { problem = "Waste does not add up: made " + g.WasteMade + ", hauled and held " + wasteOut; return false; }
            return true;
        }

        /// <summary>The focus bonus at full strength today (Formulas.md 56): 0 with no focus, rising smoothly to FocusBonusMax over FocusRampDays.</summary>
        public float FocusBonus
        {
            get
            {
                FocusState focus = State.Economy.Focus;
                if (focus.Sector == SectorKind.None || Balance.FocusRampDays <= 0) return 0f;
                return Balance.FocusBonusMax * SimMath.Smoothstep(0f, Balance.FocusRampDays, focus.Days);
            }
        }

        /// <summary>The sector the focused sector buys its input from, which shares part of the bonus; None if there is none.</summary>
/// <summary>The share more rent an office pays because the tower leads with its sector (Formulas.md 56): FocusRentPremium at full focus, a share of it for the sector the focus buys from, nothing otherwise.</summary>
        public float FocusRentPremiumOf(RoomDef def) { return FocusRentPremiumOf(def.Sector); }

        public float FocusRentPremiumOf(SectorKind sector)
        {
            if (sector == SectorKind.None || Balance.FocusBonusMax <= 0f) return 0f;
            FocusState focus = State.Economy.Focus;
            if (focus.Sector == SectorKind.None) return 0f;
            float reached = FocusBonus / Balance.FocusBonusMax;
            return sector == focus.Sector ? Balance.FocusRentPremium * reached : sector == FocusLinkedSector ? Balance.FocusRentPremium * Balance.FocusLinkedShare * reached : 0f;
        }

        public SectorKind FocusLinkedSector
        {
            get
            {
                SectorKind focus = State.Economy.Focus.Sector;
                if (focus == SectorKind.None) return SectorKind.None;
                foreach (RoomDef r in Blueprints.Rooms) if (r.Sector == focus && r.InputSector != SectorKind.None) return r.InputSector;
                return SectorKind.None;
            }
        }

        internal readonly Game.Simulation.Economy.ResidentModel Residents = new Game.Simulation.Economy.ResidentModel();
        private readonly float[] _homeShares = new float[WorkerTypes.Count];

        /// <summary>The factor the training grant raises every skilled share by (Formulas.md 55): 1 with the policy off.</summary>
        public float TrainedFactor { get { return PolicyOn(PolicyKind.TrainingGrant) ? 1f + Balance.TrainingSkillGain : 1f; } }

        /// <summary>Who lives in a home and why (Formulas.md 58), worked out now, for the inspector. Null for a room that is not a home.</summary>
        public Game.Simulation.Economy.HomeProfile HomeProfileOf(RoomState room, Game.Simulation.Economy.HomeProfile into = null)
        {
            if (room == null || room.Def.Category != RoomCategory.Residential) return null;
            if (into == null) into = new Game.Simulation.Economy.HomeProfile();
            Residents.Educate(this);
            Residents.Prepare(this);
            Residents.Shares(this, room, TrainedFactor, _homeShares, into);
            return into;
        }

        public bool PolicyOn(PolicyKind kind) { return State.Economy.PoliciesOn[(int)kind]; }

        /// <summary>The rent multiplier a category is charged at: its slider, and for homes under rent control the cut (Formulas.md 55).</summary>
        public float RentFactor(RoomCategory category)
        {
            float slider = State.Economy.RentSliders[(int)category];
            return category == RoomCategory.Residential && PolicyOn(PolicyKind.RentControl) ? slider * (1f - Balance.RentControlCut) : slider;
        }

        /// <summary>The share of waste that is left after recycling (Formulas.md 55): 1 with the policy off.</summary>
        public float WasteFactor { get { return PolicyOn(PolicyKind.Recycling) ? 1f - Balance.RecyclingWasteCut : 1f; } }

        /// <summary>What a tech condition measures in this tower now (Formulas.md 54).</summary>
        public int TechMetricValue(TechConditionDef condition)
        {
            int value = 0;
            List<RoomState> rooms = State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                if (room.Occupancy != OccupancyState.Occupied) continue;
                RoomDef def = room.Def;
                if (condition.Metric == TechMetric.Residents) { if (def.Category == RoomCategory.Residential) value += def.OccupantCapacity; }
                else if (condition.Metric == TechMetric.SectorStaff) { if (def.Sector == condition.Sector && def.RevenuePerStaff > 0) value += (int)Math.Round(room.Headcount); }
                else if (condition.Metric == TechMetric.Shops) { if (def.Category == RoomCategory.Commercial) value++; }
            }
            return value;
        }

        /// <summary>The outside cycle on a day, -1 to 1 (Formulas.md 31), with this game's swing.</summary>
        public float OutsideCycleOn(int day) { return OutsideCycleModel.Value(this, day); }

        /// <summary>The scenario being played, or null in a sandbox (Formulas.md 66).</summary>
        public ScenarioDef Scenario
        {
            get { ScenarioDef def; return Blueprints.TryGetScenario(State.Scenario.Id, out def) ? def : null; }
        }

        /// <summary>What goal slot i of a scenario measures in this tower now (Formulas.md 66).</summary>
        public long ScenarioMetricValue(ScenarioDef scenario, int i) { return ScenarioModel.Value(this, scenario, i); }

        /// <summary>Day closes left in which the goals can still be met; zero in a sandbox and once the scenario has ended.</summary>
        public int ScenarioDaysLeft
        {
            get
            {
                ScenarioDef def = Scenario;
                if (def == null || State.Scenario.Status != ScenarioStatus.Running) return 0;
                return Math.Max(0, def.DeadlineDays - State.Scenario.DaysPlayed);
            }
        }

        /// <summary>A piece's price today before the dealer's spread, and what the dealer sells it for and buys it back at (Formulas.md 69).</summary>
        public long HoldingPrice(HoldingDef def) { return EstateModel.Price(this, def, CurrentDay); }
        public long HoldingBuyPrice(HoldingDef def) { return EstateModel.BuyPrice(this, def, CurrentDay); }
        public long HoldingSellPrice(HoldingDef def) { return EstateModel.SellPrice(this, def, CurrentDay); }
        /// <summary>What a piece costs to keep for a day at today's price.</summary>
        public long HoldingCarry(HoldingDef def) { return SimMath.RoundMoney(EstateModel.Price(this, def, CurrentDay) * EstateModel.CarryRate(Balance, def.Class)); }
        /// <summary>Fills the list with the lots the dealer offers today. For windows; it is not called inside a tick.</summary>
        public void LotsToday(List<HoldingDef> into) { EstateModel.Lots(this, CurrentDay, into); }
        public bool Holds(string holdingId) { return EstateModel.IndexOfHeld(this, holdingId) >= 0; }
        /// <summary>What everything the owner holds would fetch today, and what it costs to keep for a day.</summary>
        public long HoldingsSaleValue { get { return EstateModel.SaleValue(this); } }
        public long HoldingsCarryPerDay { get { return EstateModel.CarryPerDay(this); } }
        // The windows and views that show the estate ask one at a time on the main thread, between ticks, so one scratch list serves them.
        private readonly List<HoldingDef> _estateScratch = new List<HoldingDef>();
        /// <summary>The owner's standing (Formulas.md 70): the prestige of every piece on show in a room. Its rank is 0 to 5.</summary>
        public int Standing { get { return EstateModel.Standing(this, _estateScratch); } }
        public int StandingRank { get { return EstateModel.Rank(Balance, Standing); } }
        /// <summary>The standing the next rank needs, or 0 at the last.</summary>
        public int NextRankAt
        {
            get
            {
                switch (StandingRank)
                {
                    case 0: return Balance.StandingRank1;
                    case 1: return Balance.StandingRank2;
                    case 2: return Balance.StandingRank3;
                    case 3: return Balance.StandingRank4;
                    case 4: return Balance.StandingRank5;
                    default: return 0;
                }
            }
        }
        /// <summary>Fills the list with the pieces of a class shown in a room, best first.</summary>
        public void ShownIn(RoomState room, HoldingClass kind, List<HoldingDef> into) { EstateModel.ShownIn(this, room, kind, into); }
        /// <summary>The room a held piece is shown in, or null when it is in storage for want of a place.</summary>
        public RoomState RoomShowing(HoldingDef piece) { return EstateModel.RoomShowing(this, piece, _estateScratch); }
        /// <summary>Places for a class across every room, and how full a room looks, 0 bare to 4 lavish.</summary>
        public int PlacesFor(HoldingClass kind) { return EstateModel.Places(this, kind); }
        public int LookOf(RoomState room)
        {
            int shown = 0;
            for (int c = 0; c < HoldingClasses.Count; c++) { EstateModel.ShownIn(this, room, (HoldingClass)c, _estateScratch); shown += _estateScratch.Count; }
            return EstateModel.Look(shown, room.Def.ArtSlots + room.Def.LuxurySlots);
        }
        /// <summary>Precious resources and the vaults (Formulas.md 71): units held, room for them, and how well they are guarded.</summary>
        public int PreciousUnits(string holdingId) { return VaultModel.UnitsOf(this, holdingId); }
        public int VaultUnitsHeld { get { return VaultModel.Units(this); } }
        public int VaultCapacity { get { return VaultModel.Capacity(this); } }
        public int VaultUnitsIn(RoomState room) { return VaultModel.UnitsIn(this, room); }
        public float VaultCover { get { return VaultModel.Cover(this); } }
        public long PreciousCarryPerDay { get { return VaultModel.CarryPerDay(this); } }
        public long PreciousSaleValue { get { return VaultModel.SaleValue(this); } }
        public int VaultStanding { get { return VaultModel.Standing(this); } }
        public long DebtLimitFromHoldings { get { return SimMath.RoundMoney(Balance.CollateralShare * EstateModel.SaleValue(this)); } }

        /// <summary>The bank's credit line (Formulas.md 73): what is drawn, what the staffed branches allow, and what it costs a day.</summary>
        public long Credit { get { return State.Economy.Finance.Credit; } }
        public long CreditLimit { get { return FinanceModel.CreditLimit(this); } }
        public int BankBranches { get { return FinanceModel.Branches(this); } }
        public long CreditInterestPerDay { get { return FinanceModel.InterestPerDay(this); } }

        /// <summary>The brokerage (Formulas.md 74): the spread paid today, the lots on offer, and the Seawall bonds held and allowed.</summary>
        public double DealerSpreadNow { get { return BrokerModel.Spread(this); } }
        public int Brokerages { get { return BrokerModel.Brokerages(this); } }
        public int LotsOnOffer { get { return EstateModel.LotCount(this); } }
        public long Bonds { get { return State.Estate.Bonds; } }
        public long BondCap { get { return BrokerModel.BondCap(this); } }
        public long BondCouponPerDay { get { return BrokerModel.CouponPerDay(this); } }

        /// <summary>Sector funds (Formulas.md 75): a sector's businesses today, the price of a backed job, the stake and what it pays.</summary>
        public FundDay FundToday(SectorKind sector) { return FundModel.Gather(this, (int)sector); }
        public long FundPricePerJob(SectorKind sector) { return SimMath.RoundMoney(FundModel.PerJob(this, (int)sector)); }
        public float FundShare(SectorKind sector) { return FundModel.Share(this, (int)sector, FundModel.Gather(this, (int)sector).Jobs); }
        public float FundTarget(SectorKind sector) { return State.Economy.Finance.Target[(int)sector]; }
        public float FundCap(SectorKind sector) { return FundModel.Cap(this, (int)sector); }
        public double FundSpread(SectorKind sector) { return FundModel.Spread(this, (int)sector); }
        public float FundBackedJobs(SectorKind sector) { return State.Economy.Finance.Backed[(int)sector]; }
        public int FundOverCapDays(SectorKind sector) { return State.Economy.Finance.OverCapDays[(int)sector]; }
        public long FundSaleValue(SectorKind sector) { return FundModel.SaleValue(this, (int)sector, FundModel.Gather(this, (int)sector).Jobs); }
        /// <summary>What the stake pays today after duty, at the profit the sector's businesses last made.</summary>
        public long FundDividend(SectorKind sector) { long d = FundModel.Dividend(this, (int)sector, FundModel.Gather(this, (int)sector)); return d - SimMath.RoundMoney(d * (double)Balance.DividendDuty); }
        public long FundsSaleValue { get { return FundModel.SaleValue(this); } }
        /// <summary>Staffed investment houses, the funds they manage between them, and whether they manage this one (Formulas.md 76).</summary>
        public int InvestmentHouses { get { return FundModel.Houses(this); } }
        public bool ManagesFunds(RoomState room) { return FundModel.Manages(room); }
        public int FundsManaged { get { return FundModel.ManagedSlots(this); } }
        public bool FundManaged(SectorKind sector) { return FundModel.Managed(FundModel.ManagedMask(this), (int)sector); }
        /// <summary>The largest share any fund may reach today: the managed cap with a house at work, else the outside one.</summary>
        public float FundCapMost { get { return FundModel.ManagedSlots(this) > 0 ? Balance.StakeCapManaged : Balance.StakeCapOutside; } }

        /// <summary>Cash, less any loan and credit drawn, plus what the holdings would fetch today (Formulas.md 69, 73).</summary>
        public long NetWorth { get { return State.Economy.Balance - State.Economy.Solvency.Loan - State.Economy.Finance.Credit + EstateModel.SaleValue(this) + CommissionModel.Refundable(this); } }
        /// <summary>Commissions (Formulas.md 77): what a piece costs made here, the staff its sector has at work, and whether work on an order goes on today.</summary>
        public long CommissionCost(HoldingDef def) { return CommissionModel.Cost(this, def); }
        public float SectorStaffAtWork(SectorKind sector) { return CommissionModel.StaffAtWork(this, sector); }
        public bool CommissionAtWork(OpenOrder order) { return CommissionModel.AtWork(this, order); }
        public long CommissionsRefundable { get { return CommissionModel.Refundable(this); } }
        /// <summary>Compute (Formulas.md 78): the racks held and the places for them, what they make and who uses it.</summary>
        public int Racks { get { return State.Estate.Racks; } }
        public float RackHealth { get { return State.Estate.Racks > 0 ? State.Estate.RackHealth / State.Estate.Racks : 0f; } }
        public int RackCapacity { get { return ComputeModel.Capacity(this); } }
        public int RacksIn(RoomState room) { return ComputeModel.RacksIn(this, room); }
        public float ComputeOutputNow { get { return ComputeModel.Output(this); } }
        public float ComputeDemand { get { return ComputeModel.Demand(this); } }
        public float ComputeCover { get { return State.Estate.ComputeCover; } }
        public long ComputeIncomeNow { get { return ComputeModel.Income(this, ComputeModel.Output(this), ComputeModel.Demand(this)); } }
        public long RackSellPrice(int racks) { return ComputeModel.SellPrice(this, racks); }
        public int RackStanding { get { return ComputeModel.Standing(this); } }
        /// <summary>Training runs (Formulas.md 79): how many are done, what they multiply the racks' output by, and what the next costs in research points.</summary>
        public int TrainingRuns { get { return State.Estate.TrainingRuns; } }
        public float ComputeEfficiency { get { return ComputeModel.Efficiency(this); } }
        public float TrainingCost { get { return ComputeModel.TrainCost(this); } }
        /// <summary>Coupons and dividends after duty on the last settled day.</summary>
        public long InvestmentIncomeYesterday
        {
            get
            {
                List<LedgerDay> days = State.Economy.LedgerDays;
                return days.Count == 0 ? 0 : days[days.Count - 1].Amounts[(int)LedgerCategory.Investments];
            }
        }
        /// <summary>The crown the tower's roof wears for the owner's standing (Formulas.md 79): 0 for none, 1 to 3 from the third rank up.</summary>
        public int CrownRank { get { return Math.Max(0, StandingRank - 2); } }

        /// <summary>Whether the tower may spend this much on building now (Formulas.md 52): it has the money, and in receivership the day's allowance covers it.</summary>
        public RejectReason CanSpend(long cost)
        {
            SolvencyState solvency = State.Economy.Solvency;
            if (solvency.Status == SolvencyStatus.Failed || State.Scenario.Status == ScenarioStatus.Lost) return RejectReason.TowerClosed;
            if (cost > State.Economy.Balance) return RejectReason.InsufficientFunds;
            if (solvency.Status == SolvencyStatus.Receivership && cost > 0 && solvency.SpentToday + cost > Balance.ReceivershipSpendPerDay) return RejectReason.Receivership;
            return RejectReason.None;
        }

        internal void Post(LedgerCategory category, long amount)
        {
            if (amount == 0) return;
            if (category == LedgerCategory.Construction && amount < 0) State.Economy.Solvency.SpentToday -= amount;
            LedgerDay day = Ledger.Today(this);
            day.Amounts[(int)category] += amount;
            State.Economy.Balance += amount;
        }

        /// <summary>How long the people of a batch will wait in a queue before they look for another way.</summary>
        /// <summary>The traffic mode a car is in this hour: two-way on Automatic, otherwise what its plan for today says.</summary>
        public TrafficMode CarMode(CarState car)
        {
            if (!car.Scheduled) return TrafficMode.TwoWay;
            int[] plan = CurrentDayType == DayType.RestDay ? car.RestDayPlan : car.WorkDayPlan;
            return (TrafficMode)plan[GameClock.Hour(State.Clock.Tick)];
        }

        /// <summary>How a car answers calls this hour: selective collective on Automatic, otherwise what its plan for today says.</summary>
        public DispatchType CarDispatch(CarState car)
        {
            if (!car.Scheduled) return DispatchType.SelectiveCollective;
            int[] plan = CurrentDayType == DayType.RestDay ? car.RestDayDispatch : car.WorkDayDispatch;
            return (DispatchType)plan[GameClock.Hour(State.Clock.Tick)];
        }

        /// <summary>A shaft's daily upkeep before any surcharge (Formulas.md section 10).</summary>
        public long ShaftUpkeep(TransportState t)
        {
            return t.Def.UpkeepBase + t.Def.UpkeepPerFloor * (t.TopFloor - t.BottomFloor + 1) + t.Def.UpkeepPerCar * t.CarCount;
        }

        /// <summary>The daily surcharge for a shaft's cars that are off Automatic: a share of its upkeep per car, up to a cap.</summary>
        public long ScheduleSurcharge(TransportState t)
        {
            int scheduled = 0;
            for (int i = 0; i < t.Cars.Count; i++) if (t.Cars[i].Scheduled) scheduled++;
            if (scheduled == 0) return 0;
            float share = Math.Min(Balance.ScheduledUpkeepShareMax, Balance.ScheduledCarUpkeepShare * scheduled);
            return SimMath.RoundMoney((double)ShaftUpkeep(t) * share);
        }

        public int PatienceOf(BatchState batch)
        {
            RoomState cohort = CohortRoom(batch.CohortRoomId);
            return cohort == null || cohort.Cohort == null ? Balance.VisitorPatienceTicks : cohort.Cohort.PatienceTicks;
        }

        /// <summary>
        /// How far a queued batch is through its patience: 0 on joining the queue, 1 when patience runs
        /// out, more than 1 while it waits on toward giving up. 0 for a batch that is not queued.
        /// </summary>
        public float WaitedShare(BatchState batch)
        {
            if (batch.Phase != BatchPhase.Queued) return 0f;
            int patience = PatienceOf(batch);
            return patience > 0 ? (float)(State.Clock.Tick - batch.QueueEnterTick) / patience : 0f;
        }

        /// <summary>The hour of the day by this room's own clock: the tower's clock shifted by the tenant's offset.</summary>
        public int RoomHour(RoomState room)
        {
            long tick = State.Clock.Tick - room.ScheduleOffset;
            return GameClock.Hour(tick < 0 ? tick + GameClock.TicksPerDay : tick);
        }

        private static bool HourWithin(int hour, int from, int to)
        {
            return from <= to ? hour >= from && hour < to : hour >= from || hour < to;
        }

        /// <summary>
        /// Whether a room that takes visitors is open at this hour (Formulas.md 87). A room whose opening and closing hour are
        /// the same never closes: the garden. The hour is the tenant's own (Formulas.md 17), so doors open over two hours.
        /// </summary>
        public bool IsOpen(RoomState room)
        {
            RoomDef def = room.Def;
            return def.OpenHour == def.CloseHour || HourWithin(RoomHour(room), def.OpenHour, def.CloseHour);
        }

        /// <summary>
        /// Whether a room's lights are on. An office is lit while anyone is in it. A home is lit while
        /// someone is in and awake. A shop is lit during its opening hours and whenever it has customers.
        /// A room with no tenant is dark.
        /// </summary>
        public bool IsLit(RoomState room)
        {
            if (room.Occupancy == OccupancyState.Vacant) return false;
            RoomDef def = room.Def;
            int hour = RoomHour(room);
            if (def.VisitorCapacity > 0)
                return room.Visitors > 0 || (room.Occupancy == OccupancyState.Occupied && def.OpenHour != def.CloseHour && HourWithin(hour, def.OpenHour, def.CloseHour));
            if (room.Present <= 0) return false;
            if (def.Category == RoomCategory.Residential) return !HourWithin(hour, Balance.SleepStartHour, Balance.SleepEndHour);
            return true;
        }

        /// <summary>Whether a transport lets people on and off at a floor. An elevator opens on the ground floor only inside a lobby.</summary>
        public bool TransportOpensAt(TransportState transport, int floor)
        {
            return TransportGraph.OpensAt(this, transport, floor);
        }

        /// <summary>The room a batch or visit belongs to; null for outside visitors, who belong to none.</summary>
        internal RoomState CohortRoom(int cohortRoomId)
        {
            return cohortRoomId <= VisitorState.OutsideCohort ? null : RoomsById[cohortRoomId];
        }

        internal void AddBatch(BatchState batch)
        {
            State.Batches.Add(batch);
            BatchesById.Add(batch.Id, batch);
        }

        /// <summary>
        /// People conservation (ADR002): for every room, the cohort equals the people present,
        /// outside, visiting and in trip batches. Returns false with a description when broken.
        /// </summary>
        public bool CheckPeopleConservation(out string problem)
        {
            problem = null;
            var inBatches = new Dictionary<int, int>();
            foreach (BatchState b in State.Batches)
            {
                if (b.Count < 0) { problem = "Batch " + b.Id + " has count " + b.Count; return false; }
                int n;
                inBatches.TryGetValue(b.CohortRoomId, out n);
                inBatches[b.CohortRoomId] = n + b.Count;
            }
            var atVisit = new Dictionary<int, int>();
            var visitors = new Dictionary<int, int>();
            foreach (VisitState v in State.Visits)
            {
                int n;
                atVisit.TryGetValue(v.CohortRoomId, out n);
                atVisit[v.CohortRoomId] = n + v.Count;
                visitors.TryGetValue(v.RoomId, out n);
                visitors[v.RoomId] = n + v.Count;
            }
            {
                int walking, visiting;
                inBatches.TryGetValue(VisitorState.OutsideCohort, out walking);
                atVisit.TryGetValue(VisitorState.OutsideCohort, out visiting);
                if (State.Visitors.Inside != walking + visiting)
                { problem = "Outside visitors: " + State.Visitors.Inside + " inside but " + walking + " in batches + " + visiting + " visiting"; return false; }
            }
            foreach (RoomState r in State.Rooms)
            {
                int batches, visiting, visitorsHere;
                inBatches.TryGetValue(r.Id, out batches);
                atVisit.TryGetValue(r.Id, out visiting);
                visitors.TryGetValue(r.Id, out visitorsHere);
                if (r.OccupantCount < 0 || r.Present < 0 || r.Outside < 0 || r.AtVisit < 0 || r.Visitors < 0)
                { problem = "Room " + r.Id + " has a negative people count"; return false; }
                if (r.AtVisit != visiting) { problem = "Room " + r.Id + " AtVisit " + r.AtVisit + " but visits hold " + visiting; return false; }
                if (r.Visitors != visitorsHere) { problem = "Room " + r.Id + " Visitors " + r.Visitors + " but visits hold " + visitorsHere; return false; }
                if (r.OccupantCount != r.Present + r.Outside + r.AtVisit + batches)
                {
                    problem = "Room " + r.Id + ": " + r.OccupantCount + " occupants but " + r.Present + " present + " + r.Outside +
                              " outside + " + r.AtVisit + " visiting + " + batches + " in batches";
                    return false;
                }
            }
            return true;
        }
    }

    internal sealed class ClockSystem : ISimSystem
    {
        public string Name { get { return "Clock"; } }

        public void Run(TowerSim sim)
        {
            long tick = ++sim.State.Clock.Tick;
            if (GameClock.Minute(tick) != 0) return;
            int day = GameClock.Day(tick);
            if (GameClock.TickOfDay(tick) == 0)
                sim.Events.Raise(new DayChanged { Day = day, DayType = sim.CurrentDayType });
            sim.Events.Raise(new HourChanged { Tick = tick, Day = day, Hour = GameClock.Hour(tick) });
        }
    }
}
