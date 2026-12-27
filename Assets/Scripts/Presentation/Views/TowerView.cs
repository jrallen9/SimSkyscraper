using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Tower;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Presentation.Views
{
    /// <summary>
    /// Greybox picture of the tower, seen from the side (ADR003): every floor is on screen at once,
    /// rooms stand at the back of their floor and people walk along the front of it. Built from simulation events, and rebuilt from state alone by
    /// <see cref="Rebuild"/>. Reads simulation state and never writes it (anti-pattern A3): deleting
    /// every object here loses nothing.
    /// </summary>
    public sealed class TowerView : MonoBehaviour
    {
        public int MaxPedestrians = 600;
        /// <summary>Most figures drawn for one walking group. A bigger group still shows as this many.</summary>
        public int MaxFiguresPerGroup = 5;
        /// <summary>People in one rank of a waiting line. A longer queue forms further ranks behind the first.</summary>
        public int QueueLineFullPeople = 48;
        /// <summary>Most figures drawn for one waiting line.</summary>
        public int MaxQueueFigures = 160;
        /// <summary>Distance between two people standing in a waiting line, in cells.</summary>
        public float QueueSpacing = 0.25f;
        /// <summary>Wait, in ticks, shown as fully red on the wait overlay.</summary>
        public float OverlayWorstWait = 60f;

        private static readonly Color32 Vacant = new Color32(150, 150, 150, 255);
        private static readonly Color32 MovingOut = new Color32(230, 140, 40, 255);
        /// <summary>A tenant who is thinking of leaving: the room turns yellow before it turns orange and empties.</summary>
        private static readonly Color32 Warning = new Color32(240, 215, 60, 255);
        /// <summary>People in a waiting line: a calm slate, going to red only as their patience runs out.</summary>
        private static readonly Color32 QueueNeutral = new Color32(104, 118, 152, 255);
        private static readonly Color32 QueueImpatient = new Color32(214, 48, 48, 255);
        private static readonly Color32 QueueBackRankColour = new Color32(196, 206, 228, 255);
        /// <summary>Share of patience used at which a waiting figure starts to turn red; it is fully red at 1.</summary>
        private const float ImpatientFrom = 0.6f;

        private static readonly Color32 Unreachable = new Color32(150, 40, 40, 255);
        private static readonly Color32 ShaftColour = new Color32(70, 80, 110, 255);
        private static readonly Color32 StairsColour = new Color32(140, 110, 80, 255);
        /// <summary>An express shaft is a darker, warmer panel with a bright edge, so the trunk of a tall tower is told from its local shafts.</summary>
        private static readonly Color32 ExpressShaftColour = new Color32(96, 70, 118, 255);
        private static readonly Color32 ExpressTrimColour = new Color32(236, 196, 96, 255);
        /// <summary>A service shaft (porters only) is a green-grey panel with a cyan edge; a freight shaft a rust-brown one with a hazard-orange edge.</summary>
        private static readonly Color32 ServiceShaftColour = new Color32(58, 100, 98, 255);
        private static readonly Color32 ServiceTrimColour = new Color32(120, 224, 230, 255);
        private static readonly Color32 FreightShaftColour = new Color32(120, 82, 58, 255);
        private static readonly Color32 FreightTrimColour = new Color32(255, 168, 40, 255);
        private static readonly Color32 EscalatorBodyColour = new Color32(86, 96, 116, 255);
        private static readonly Color32 EscalatorStepColour = new Color32(40, 44, 56, 255);
        private static readonly Color32 EscalatorRailColour = new Color32(120, 214, 226, 255);
        private static readonly Color32 KioskPostColour = new Color32(52, 58, 76, 255);
        private static readonly Color32 KioskScreenColour = new Color32(92, 240, 220, 255);
        private static readonly Color32 CarColour = new Color32(250, 210, 60, 255);
        private static readonly Color32 CarBrokenColour = new Color32(112, 50, 52, 255);
        private static readonly Color32 FaultLampColour = new Color32(255, 168, 40, 255);
        private static readonly Color32 CarFullColour = new Color32(235, 95, 30, 255);
        private static readonly Color32 PersonColour = new Color32(30, 30, 30, 255);
        /// <summary>People from outside, in to eat or shop: a warm colour against the tenants' dark one, and a little shorter, so a lobby full of visitors reads differently from a rush of tenants.</summary>
        private static readonly Color32 VisitorColour = new Color32(232, 150, 60, 255);
        /// <summary>Porters carrying goods (Formulas.md 34): a work-overall blue, so freight can be told from people and visitors.</summary>
        private static readonly Color32 PorterColour = new Color32(60, 120, 190, 255);
        private const float VisitorHeightShare = 0.86f;
        private static readonly Color32 DoorColour = new Color32(176, 136, 92, 255);
        private static readonly Color32 SlabColour = new Color32(96, 108, 124, 255);
        private static readonly Color32 WallColour = new Color32(52, 60, 74, 255);

        private const float OuterWallThickness = 0.1f;
        private const float SlabThickness = WorldSpace.SlabThickness;
        /// <summary>Clear height of a floor: from the top of its slab to the underside of the slab above.</summary>
        private const float ClearHeight = WorldSpace.FloorHeight - SlabThickness;
        private const float PersonHeight = 0.7f;
        private const float PersonWidth = 0.16f;
        private const int StairSteps = 6;

        /// <summary>One floor's plate: its slab, the wall behind it and the walls at the ends of each run of floor.</summary>
        private sealed class PlateView
        {
            public GameObject Root;
            public Mesh Slab;
            public Mesh Walls;
            public Mesh Backdrop;
        }

        private sealed class TransportView
        {
            public int BottomFloor;
            public bool IsElevator;
            public readonly List<GameObject> Segments = new List<GameObject>();
            public readonly List<GameObject> Cars = new List<GameObject>();
            /// <summary>A flashing orange lamp on top of each car that has a fault, made when the first fault appears.</summary>
            public readonly List<GameObject> CarLamps = new List<GameObject>();
            /// <summary>One per landing of an elevator: the post where riders give their floor. Shown only while a car of the shaft runs destination control.</summary>
            public readonly List<GameObject> Kiosks = new List<GameObject>();
            public bool KiosksShown;
            /// <summary>Fixed trim that belongs to the transport and goes when it goes.</summary>
            public readonly List<GameObject> Extras = new List<GameObject>();
            public bool Express;
            /// <summary>The colour of the shaft panel and of the strip down its edges; the trim is drawn only when <see cref="HasTrim"/>.</summary>
            public Color32 Shaft = ShaftColour, Trim;
            public bool HasTrim;
        }

        private TowerSim _sim;
        private readonly Dictionary<int, GameObject> _rooms = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> _roomBodies = new Dictionary<int, GameObject>();
        /// <summary>The cel-drawn rooms among <see cref="_roomBodies"/>, whose picture follows who is in and which interior the tenant brought.</summary>
        private readonly Dictionary<int, MeshFilter> _celRooms = new Dictionary<int, MeshFilter>();
        private readonly Dictionary<int, TransportView> _transports = new Dictionary<int, TransportView>();
        private readonly Dictionary<int, Transform> _floors = new Dictionary<int, Transform>();
        private readonly Dictionary<int, PlateView> _plates = new Dictionary<int, PlateView>();
        private readonly List<Vector3> _meshVertices = new List<Vector3>();
        private readonly List<Vector3> _meshNormals = new List<Vector3>();
        private readonly List<int> _meshTriangles = new List<int>();
        private readonly List<GameObject> _pedestrians = new List<GameObject>();
        /// <summary>Pool of figures for the waiting lines beside the shafts.</summary>
        private readonly List<GameObject> _queueFigures = new List<GameObject>();
        private int _queueFiguresUsed;
        /// <summary>Batches by id for this refresh, so a waiting line can find the batch of each entry.</summary>
        private readonly Dictionary<int, BatchState> _batchLookup = new Dictionary<int, BatchState>();

        // Smoothing between simulation steps. The simulation moves people and cars once a tick;
        // the view glides each one from where it was drawn to where it now is, over about one
        // tick, so slow speeds do not look like a slide show. Picture only: state is untouched.
        private struct Glide { public Transform Target; public Vector3 From; public Vector3 To; }
        private readonly List<Glide> _glides = new List<Glide>();
        private Dictionary<int, Vector3> _batchDrawn = new Dictionary<int, Vector3>();
        private Dictionary<int, Vector3> _batchDrawnNext = new Dictionary<int, Vector3>();
        private float _refreshTime = -1f, _refreshInterval;
        /// <summary>Longest glide, in seconds, so a refresh after a pause does not crawl.</summary>
        public float MaxGlideSeconds = 0.6f;
        private Transform _structure;
        private Transform _moving;
        private bool _overlay;

        /// <summary>Number of structure objects (rooms and transport segments). Used by the rebuild test.</summary>
        public int StructureCount
        {
            get
            {
                int count = _rooms.Count;
                foreach (TransportView t in _transports.Values) count += t.Segments.Count;
                return count;
            }
        }

        /// <summary>Number of floors that show a floor slab.</summary>
        public int FloorSlabCount { get { return _plates.Count; } }

        public bool WaitOverlay
        {
            get { return _overlay; }
            set { _overlay = value; RefreshMoving(); }
        }

        private FieldOverlayView _fieldOverlay;

        /// <summary>The map mode that tints the tower from a simulation field layer (noise, smells, vibration, crowding, desirability).</summary>
        public FieldOverlayView Fields
        {
            get
            {
                if (_fieldOverlay == null)
                {
                    var go = new GameObject("Field overlay");
                    go.transform.SetParent(transform, false);
                    _fieldOverlay = go.AddComponent<FieldOverlayView>();
                    _fieldOverlay.Bind(_sim);
                }
                return _fieldOverlay;
            }
        }

        /// <summary>True while a field layer is tinting the tower.</summary>
        public bool FieldOverlayOn { get { return _fieldOverlay != null && _fieldOverlay.On; } }

        /// <summary>Tints the tower from one field layer, or clears the tint.</summary>
        public void ShowFieldOverlay(bool on, Game.Simulation.Fields.FieldLayerId layer)
        {
            if (!on && _fieldOverlay == null) return;
            Fields.Show(on, layer);
        }

        public void Bind(TowerSim sim)
        {
            Unsubscribe();
            _sim = sim;
            if (_fieldOverlay != null) _fieldOverlay.Bind(sim);
            if (sim != null)
            {
                sim.Events.Subscribe<RoomPlaced>(OnRoomPlaced);
                sim.Events.Subscribe<RoomRemoved>(OnRoomRemoved);
                sim.Events.Subscribe<FloorChanged>(OnFloorChanged);
                sim.Events.Subscribe<TransportPlaced>(OnTransportPlaced);
                sim.Events.Subscribe<TransportRemoved>(OnTransportRemoved);
                sim.Events.Subscribe<TransportChanged>(OnTransportChanged);
                sim.Events.Subscribe<RoomOccupancyChanged>(OnOccupancyChanged);
                sim.Events.Subscribe<RoomReachabilityChanged>(OnReachabilityChanged);
                sim.Events.Subscribe<RoomWarningRaised>(OnWarningRaised);
                sim.Events.Subscribe<RoomWarningCleared>(OnWarningCleared);
                sim.Events.Subscribe<HoldingBought>(OnHoldingBought);
                sim.Events.Subscribe<HoldingSold>(OnHoldingSold);
            }
            Rebuild();
        }

        private void Unsubscribe()
        {
            if (_sim == null) return;
            _sim.Events.Unsubscribe<HoldingBought>(OnHoldingBought);
            _sim.Events.Unsubscribe<HoldingSold>(OnHoldingSold);
            _sim.Events.Unsubscribe<RoomPlaced>(OnRoomPlaced);
            _sim.Events.Unsubscribe<RoomRemoved>(OnRoomRemoved);
            _sim.Events.Unsubscribe<FloorChanged>(OnFloorChanged);
            _sim.Events.Unsubscribe<TransportPlaced>(OnTransportPlaced);
            _sim.Events.Unsubscribe<TransportRemoved>(OnTransportRemoved);
            _sim.Events.Unsubscribe<TransportChanged>(OnTransportChanged);
            _sim.Events.Unsubscribe<RoomOccupancyChanged>(OnOccupancyChanged);
            _sim.Events.Unsubscribe<RoomReachabilityChanged>(OnReachabilityChanged);
            _sim.Events.Unsubscribe<RoomWarningRaised>(OnWarningRaised);
            _sim.Events.Unsubscribe<RoomWarningCleared>(OnWarningCleared);
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        /// <summary>Throws away every view object and builds the picture again from simulation state.</summary>
        public void Rebuild()
        {
            Clear();
            if (_sim == null) return;
            TowerState state = _sim.State;
            int lastFloor = int.MinValue;
            for (int i = 0; i < state.FloorCells.Count; i++)
            {
                // The list is sorted, so the cells of one floor are together.
                int floor = state.FloorCells[i] / _sim.Grid.CellsPerFloor + _sim.Grid.MinFloor;
                if (floor == lastFloor) continue;
                lastFloor = floor;
                RebuildPlate(floor);
            }
            for (int i = 0; i < state.Rooms.Count; i++) AddRoom(state.Rooms[i]);
            for (int i = 0; i < state.Transports.Count; i++) AddTransport(state.Transports[i]);
            RefreshMoving();
        }

        /// <summary>Destroys all view objects without rebuilding.</summary>
        public void Clear()
        {
            _rooms.Clear();
            _roomBodies.Clear();
            _celRooms.Clear();
            _celCheckedTick = long.MinValue / 2;
            _transports.Clear();
            _glides.Clear();
            _batchDrawn.Clear();
            _floors.Clear();
            foreach (PlateView plate in _plates.Values) { WorldSpace.Kill(plate.Slab); WorldSpace.Kill(plate.Walls); WorldSpace.Kill(plate.Backdrop); }
            _plates.Clear();
            if (_crown != null) { WorldSpace.Kill(_crown); _crown = null; }
            _crownRank = -1;
            _pedestrians.Clear();
            _queueFigures.Clear();
            _queueFiguresUsed = 0;
            if (_structure != null) WorldSpace.Kill(_structure.gameObject);
            if (_moving != null) WorldSpace.Kill(_moving.gameObject);
            _structure = new GameObject("Structure").transform;
            _structure.SetParent(transform, false);
            _moving = new GameObject("Moving").transform;
            _moving.SetParent(transform, false);
        }

        private Transform FloorRoot(int floor)
        {
            Transform root;
            if (_floors.TryGetValue(floor, out root)) return root;
            root = new GameObject("Floor " + floor).transform;
            root.SetParent(_structure, false);
            _floors[floor] = root;
            return root;
        }

        // ---- Structure ----

        private static Color32 CategoryColour(RoomCategory category)
        {
            switch (category)
            {
                case RoomCategory.Residential: return new Color32(110, 190, 120, 255);
                case RoomCategory.Commercial: return new Color32(220, 120, 170, 255);
                case RoomCategory.Workplace: return new Color32(100, 150, 220, 255);
                default: return new Color32(230, 220, 170, 255);
            }
        }

        /// <summary>The same order of precedence as <see cref="RoomColour"/>, for rooms drawn in the cel look.</summary>
        private static CelState CelStateOf(RoomState room)
        {
            if (!room.Reachable) return CelState.Unreachable;
            if (room.Occupancy == OccupancyState.Vacant) return CelState.Vacant;
            if (room.Fault > 0f) return CelState.Broken;
            if (room.Occupancy == OccupancyState.MovingOut) return CelState.MovingOut;
            return room.WarningActive ? CelState.Warned : CelState.Occupied;
        }

        private static Color32 RoomColour(RoomState room)
        {
            if (room.Def.Category == RoomCategory.Entrance) return CategoryColour(RoomCategory.Entrance);
            if (!room.Reachable) return Unreachable;
            if (room.Occupancy == OccupancyState.Vacant) return Vacant;
            if (room.Occupancy == OccupancyState.MovingOut) return MovingOut;
            if (room.WarningActive) return Warning;
            return CategoryColour(room.Def.Category);
        }

        private Mesh CelMesh(RoomState room)
        {
            // A room with no tenant (lobby, sky lobby, garden, service rooms) is lit by the clock, not by who is in.
            if (room.Def.Category == RoomCategory.Entrance || room.Def.Category == RoomCategory.Structure)
            {
                int hour = GameClock.Hour(_sim.State.Clock.Tick);
                CelState state = !room.Reachable ? CelState.Unreachable : room.Fault > 0f ? CelState.Broken : CelState.Occupied;
                if (CelRooms.ShowsHoldings(room.BlueprintId))
                    return CelRooms.EstateMeshFor(room.BlueprintId, ShownCode(room), state, CelRooms.CommonRoomLit(room.BlueprintId, hour, room.Visitors), room.Width, ClearHeight - 0.06f, room.Mirrored);
                return CelRooms.MeshFor(room.BlueprintId, CelRooms.CommonLook(room.Id), state, CelRooms.CommonRoomLit(room.BlueprintId, hour, room.Visitors), room.Width, ClearHeight - 0.06f, room.Mirrored);
            }
            // One rule for the lights, kept by the simulation: who is in, who is awake, a shop's opening hours.
            return CelRooms.MeshFor(room.BlueprintId, room.Interior, CelStateOf(room), _sim.IsLit(room), room.Width, ClearHeight - 0.06f, room.Mirrored);
        }

        private readonly List<HoldingDef> _shown = new List<HoldingDef>();

        /// <summary>What an owner's room shows, four bits a place: its art places first, then its luxury places (Formulas.md 70).</summary>
        private long ShownCode(RoomState room)
        {
            if (room.Def.RackSlots > 0) return CelRooms.RackCode(_sim.RacksIn(room), room.Reachable && room.Fault <= 0f);
            if (room.Def.VaultUnits > 0) return CelRooms.VaultCode(_sim.VaultUnitsIn(room), room.Reachable && room.Coverage[(int)ServiceKind.Security] >= 0.5f);
            long code = 0;
            int at = 0;
            for (int kind = 0; kind < HoldingClasses.Count; kind++)
            {
                _sim.ShownIn(room, (HoldingClass)kind, _shown);
                for (int i = 0; i < _shown.Count; i++) code |= (long)CelRooms.PieceCode(_shown[i].BasePrice, _shown[i].Id) << ((at + i) * 4);
                at += kind == 0 ? room.Def.ArtSlots : room.Def.LuxurySlots;
            }
            return code;
        }

        private void AddRoom(RoomState room)
        {
            if (_rooms.ContainsKey(room.Id)) return;
            // The room fills the back of its floor from slab to ceiling. People pass in front of it.
            float height = ClearHeight - 0.06f;
            const float inset = 0.08f;
            Vector3 centre = WorldSpace.LayerCentre(room.Column, room.Floor, room.Width, height, WorldSpace.RoomZ);
            var size = new Vector3(room.Width * WorldSpace.CellSize - inset, height, WorldSpace.RoomDepth);
            var root = new GameObject("Room " + room.Id + " " + room.BlueprintId);
            root.transform.SetParent(FloorRoot(room.Floor), false);
            _rooms[room.Id] = root;
            // Every kind of room there is today is drawn cel-shaded on the box's front face; a kind with no look yet stays a plain box.
            bool cel = CelRooms.Draws(room.BlueprintId);
            if (cel)
            {
                GameObject body = CelRooms.Create(root.transform, room.Column, room.Floor, WorldSpace.RoomZ - WorldSpace.RoomDepth * 0.5f, CelMesh(room));
                _roomBodies[room.Id] = body;
                _celRooms[room.Id] = body.GetComponent<MeshFilter>();
            }
            else _roomBodies[room.Id] = WorldSpace.NewBox("Body", root.transform, centre, size, RoomColour(room));

            // Door markers on the front of the room: where its people step onto the floor.
            for (int i = 0; i < room.Def.Doors.Count; i++)
            {
                int column, row, stepColumn, stepRow;
                Footprint.Door(room.Def, room.Rotation, room.Def.Doors[i], out column, out row, out stepColumn, out stepRow, room.Mirrored);
                // A cel room draws its own door.
                if (cel && column == CelRooms.DoorColumnOf(room.Width, room.Mirrored)) continue;
                Vector3 doorCentre, doorSize;
                WorldSpace.DoorMarker(room.Column + column, room.Floor, WorldSpace.DoorZ, out doorCentre, out doorSize);
                WorldSpace.NewBox("Door", root.transform, doorCentre, doorSize, DoorColour);
            }
        }

        private void RemoveRoom(int id)
        {
            GameObject go;
            if (!_rooms.TryGetValue(id, out go)) return;
            _rooms.Remove(id);
            _roomBodies.Remove(id);
            _celRooms.Remove(id);
            WorldSpace.Kill(go);
        }

        private void RecolourRoom(int id)
        {
            GameObject go;
            RoomState room = _sim.FindRoom(id);
            if (room == null || !_roomBodies.TryGetValue(id, out go)) return;
            MeshFilter celRoom;
            if (_celRooms.TryGetValue(id, out celRoom)) celRoom.sharedMesh = CelMesh(room);
            else WorldSpace.SetColour(go, RoomColour(room));
        }

        /// <summary>People come and go and the clock moves lights (a home at bedtime, a shop at closing) without any room event, so every cel room is looked at every few ticks.</summary>
        private const int CelCheckTicks = 5;
        private long _celCheckedTick = long.MinValue / 2;

        private void RefreshCelRooms()
        {
            if (_celRooms.Count == 0) return;
            long now = _sim.State.Clock.Tick;
            if (now >= _celCheckedTick && now - _celCheckedTick < CelCheckTicks) return;
            _celCheckedTick = now;
            List<RoomState> rooms = _sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                MeshFilter filter;
                if (!_celRooms.TryGetValue(rooms[i].Id, out filter)) continue;
                Mesh mesh = CelMesh(rooms[i]);
                if (filter.sharedMesh != mesh) filter.sharedMesh = mesh;
            }
        }

        // ---- Floor plate: slab, back wall and end walls, one mesh each per floor, rebuilt when that floor's plate changes ----

        private void RebuildPlate(int floor)
        {
            TowerGrid grid = _sim.Grid;
            PlateView plate;
            if (!_plates.TryGetValue(floor, out plate))
            {
                plate = new PlateView { Root = new GameObject("Floor plate") };
                plate.Root.transform.SetParent(FloorRoot(floor), false);
                plate.Slab = PlateLayer(plate.Root.transform, "Slab", SlabColour);
                plate.Walls = PlateLayer(plate.Root.transform, "Outer walls", WallColour);
                plate.Backdrop = ShellLayer(plate.Root.transform);
                _plates[floor] = plate;
            }

            float y = WorldSpace.FloorY(floor);
            float cell = WorldSpace.CellSize;
            float back = WorldSpace.BackdropZ;
            int cells = 0;

            // Slab: one box per unbroken run of plate, hanging just below floor level.
            ClearMeshLists();
            for (int row = 0; row < grid.Rows; row++)
            {
                int runStart = -1;
                for (int column = 0; column <= grid.Columns; column++)
                {
                    bool has = column < grid.Columns && grid.Plate[grid.Index(column, row, floor)];
                    if (has) { cells++; if (runStart < 0) runStart = column; continue; }
                    if (runStart < 0) continue;
                    Box(new Vector3(runStart * cell, y - SlabThickness, 0f), new Vector3(column * cell, y - 0.01f, back));
                    runStart = -1;
                }
            }
            FillMesh(plate.Slab);

            // Back wall: the unfinished shell behind every run of plate, so bare floor reads as unbuilt space and rooms stand out from it.
            _runFrom.Clear();
            _runTo.Clear();
            int shellStart = -1;
            for (int column = 0; column <= grid.Columns; column++)
            {
                bool any = false;
                for (int row = 0; row < grid.Rows && column < grid.Columns; row++) any |= grid.Plate[grid.Index(column, row, floor)];
                if (any) { if (shellStart < 0) shellStart = column; continue; }
                if (shellStart < 0) continue;
                _runFrom.Add(shellStart); _runTo.Add(column);
                shellStart = -1;
            }
            CelRooms.FillShell(plate.Backdrop, floor, floor < 0, _runFrom, _runTo, ClearHeight);

            // Outer wall: at each end of a run of plate, the full height of the floor.
            ClearMeshLists();
            float t = OuterWallThickness;
            for (int row = 0; row < grid.Rows; row++)
                for (int column = 0; column < grid.Columns; column++)
                {
                    if (!grid.Plate[grid.Index(column, row, floor)]) continue;
                    float x0 = column * cell, x1 = x0 + cell;
                    if (!HasPlate(grid, column - 1, row, floor)) Box(new Vector3(x0, y - SlabThickness, -0.02f), new Vector3(x0 + t, y + ClearHeight, back));
                    if (!HasPlate(grid, column + 1, row, floor)) Box(new Vector3(x1 - t, y - SlabThickness, -0.02f), new Vector3(x1, y + ClearHeight, back));
                }
            FillMesh(plate.Walls);

            if (cells == 0)
            {
                WorldSpace.Kill(plate.Slab);
                WorldSpace.Kill(plate.Walls);
                WorldSpace.Kill(plate.Backdrop);
                WorldSpace.Kill(plate.Root);
                _plates.Remove(floor);
            }
        }

        private static bool HasPlate(TowerGrid grid, int column, int row, int floor)
        {
            return grid.InBounds(column, row, floor) && grid.Plate[grid.Index(column, row, floor)];
        }

        // ---- The crown on the roof: one mesh, redrawn when the owner's crown rank or the roof under it changes ----

        private Mesh _crown;
        private int _crownRank = -1, _crownFloor, _crownFrom, _crownTo;

        private void RefreshCrown()
        {
            int rank = _sim.CrownRank, floor = 0, from = 0, to = 0;
            if (rank > 0 && !CrownArt.Find(_sim.Grid, out floor, out from, out to)) rank = 0;
            if (rank == 0 && _crown == null) return;
            if (_crown != null && rank == _crownRank && floor == _crownFloor && from == _crownFrom && to == _crownTo) return;
            if (_crown == null)
            {
                _crown = ShellLayer(_structure);
                _crown.name = "Roof crown";
            }
            _crownRank = rank; _crownFloor = floor; _crownFrom = from; _crownTo = to;
            CelRooms.FillCrown(_crown, rank, floor, from, to);
        }

        private readonly List<int> _runFrom = new List<int>();
        private readonly List<int> _runTo = new List<int>();

        private static Mesh ShellLayer(Transform parent)
        {
            var go = new GameObject("Back wall");
            go.transform.SetParent(parent, false);
            var mesh = new Mesh { name = "Back wall", indexFormat = IndexFormat.UInt32 };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = CelRooms.Material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return mesh;
        }

        private static Mesh PlateLayer(Transform parent, string layerName, Color32 colour)
        {
            var go = new GameObject(layerName);
            go.transform.SetParent(parent, false);
            var mesh = new Mesh { name = layerName, indexFormat = IndexFormat.UInt32 };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = WorldSpace.MaterialFor(colour);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return mesh;
        }

        private void ClearMeshLists()
        {
            _meshVertices.Clear();
            _meshNormals.Clear();
            _meshTriangles.Clear();
        }

        private void FillMesh(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(_meshVertices);
            mesh.SetNormals(_meshNormals);
            mesh.SetTriangles(_meshTriangles, 0);
            mesh.RecalculateBounds();
        }

        /// <summary>Adds a quad that faces the given way, whatever order its corners come in.</summary>
        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            int first = _meshVertices.Count;
            _meshVertices.Add(a); _meshVertices.Add(b); _meshVertices.Add(c); _meshVertices.Add(d);
            for (int i = 0; i < 4; i++) _meshNormals.Add(outward);
            // Unity draws the side on which the corners run clockwise.
            bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f;
            _meshTriangles.Add(first); _meshTriangles.Add(flip ? first + 2 : first + 1); _meshTriangles.Add(flip ? first + 1 : first + 2);
            _meshTriangles.Add(first); _meshTriangles.Add(flip ? first + 3 : first + 2); _meshTriangles.Add(flip ? first + 2 : first + 3);
        }

        private void Box(Vector3 min, Vector3 max)
        {
            Vector3 a = new Vector3(min.x, min.y, min.z), b = new Vector3(max.x, min.y, min.z), c = new Vector3(max.x, min.y, max.z), d = new Vector3(min.x, min.y, max.z);
            Vector3 e = new Vector3(min.x, max.y, min.z), f = new Vector3(max.x, max.y, min.z), g = new Vector3(max.x, max.y, max.z), h = new Vector3(min.x, max.y, max.z);
            Quad(e, f, g, h, Vector3.up);
            Quad(a, b, c, d, Vector3.down);
            Quad(a, b, f, e, Vector3.back);
            Quad(d, c, g, h, Vector3.forward);
            Quad(a, d, h, e, Vector3.left);
            Quad(b, c, g, f, Vector3.right);
        }

        private void OnFloorChanged(FloorChanged e) { RebuildPlate(e.Rect.Floor); }

        private void AddTransport(TransportState transport)
        {
            if (_transports.ContainsKey(transport.Id)) return;
            TransportDef def = transport.Def;
            var view = new TransportView { BottomFloor = transport.BottomFloor, IsElevator = def.Kind == TransportKind.Elevator, Express = def.Kind == TransportKind.Elevator && def.StopEvery > 0 };
            if (view.IsElevator)
            {
                if (view.Express) { view.Shaft = ExpressShaftColour; view.Trim = ExpressTrimColour; view.HasTrim = true; }
                else if (def.Id == "transport.elevator_service") { view.Shaft = ServiceShaftColour; view.Trim = ServiceTrimColour; view.HasTrim = true; }
                else if (def.Id == "transport.elevator_freight") { view.Shaft = FreightShaftColour; view.Trim = FreightTrimColour; view.HasTrim = true; }
                for (int floor = transport.BottomFloor; floor <= transport.TopFloor; floor++)
                {
                    // A shaft is a thin panel from slab to ceiling in front of whatever room is behind it; cars and people are drawn in front of it.
                    float height = ClearHeight - 0.02f;
                    Vector3 centre = WorldSpace.LayerCentre(transport.Column, floor, def.Width, height, WorldSpace.ShaftZ);
                    var size = new Vector3(def.Width * WorldSpace.CellSize - 0.1f, height, 0.04f);
                    view.Segments.Add(WorldSpace.NewBox("Transport " + transport.Id + " floor " + floor, FloorRoot(floor), centre, size, view.Shaft));
                    if (view.HasTrim)
                    {
                        // A bright strip down each edge of an express, service or freight shaft.
                        for (int side = -1; side <= 1; side += 2)
                            view.Extras.Add(WorldSpace.NewBox("Express edge", FloorRoot(floor), centre + new Vector3(side * (size.x * 0.5f - 0.03f), 0f, -0.025f), new Vector3(0.04f, height, 0.01f), view.Trim));
                    }
                    view.Kiosks.Add(NewKiosk(transport, floor));
                }
            }
            else if (IsEscalator(def))
            {
                for (int floor = transport.BottomFloor; floor <= transport.TopFloor; floor++) AddEscalatorFlight(view, transport, floor);
            }
            else
            {
                // One object per floor, as for a shaft: a flight on each floor but the top, which gets the landing.
                for (int floor = transport.BottomFloor; floor <= transport.TopFloor; floor++) AddFlight(view, transport, floor);
            }
            _transports[transport.Id] = view;
        }

        /// <summary>
        /// One flight of stairs: steps climbing across the cell from one floor to the next. The direction
        /// turns with every floor, so flights stacked on one another read as a stairwell. On the top floor
        /// of the stairs there is only the landing the last flight arrives at.
        /// </summary>
        private void AddFlight(TransportView view, TransportState transport, int floor)
        {
            bool climbsRight = (floor & 1) == 0;
            float width = transport.Def.Width * WorldSpace.CellSize - 0.1f;
            float left = transport.Column * WorldSpace.CellSize + 0.05f;
            float stepWidth = width / StairSteps, rise = WorldSpace.FloorHeight / StairSteps;
            float thickness = rise * 1.5f;
            var flight = new GameObject("Transport " + transport.Id + " floor " + floor);
            flight.transform.SetParent(FloorRoot(floor), false);
            view.Segments.Add(flight);
            if (floor == transport.TopFloor)
            {
                // The flight below climbed the other way, so it arrives on this floor's opposite side.
                float arrival = climbsRight ? left + stepWidth : left + width - stepWidth;
                WorldSpace.NewBox("Landing", flight.transform, new Vector3(arrival, WorldSpace.FloorY(floor) + 0.05f, WorldSpace.ShaftZ - 0.01f),
                    new Vector3(stepWidth * 2f, 0.1f, 0.04f), StairsColour);
                return;
            }
            for (int i = 0; i < StairSteps; i++)
            {
                int across = climbsRight ? i : StairSteps - 1 - i;
                var centre = new Vector3(left + (across + 0.5f) * stepWidth, WorldSpace.FloorY(floor) + (i + 1) * rise - thickness * 0.5f, WorldSpace.ShaftZ);
                // The first tread would otherwise dip into the slab it stands on.
                float bottom = Mathf.Max(centre.y - thickness * 0.5f, WorldSpace.FloorY(floor));
                float top = centre.y + thickness * 0.5f;
                centre.y = (bottom + top) * 0.5f;
                WorldSpace.NewBox("Step " + i, flight.transform, centre, new Vector3(stepWidth, top - bottom, 0.04f), StairsColour);
            }
        }

        /// <summary>Moving stairs are a kind of stairs to the simulation (a faster, wider flight); only their look differs.</summary>
        private static bool IsEscalator(TransportDef def)
        {
            return def.Kind == TransportKind.Stairs && def.Id != null && def.Id.IndexOf("escalator", System.StringComparison.Ordinal) >= 0;
        }

        /// <summary>
        /// One flight of an escalator: a sloped body from this floor to the next with a band of dark steps on
        /// it and a bright handrail above, and a short level plate at each end. Like stairs, the direction
        /// turns with every floor, and the top floor gets only the plate the last flight arrives at.
        /// </summary>
        private void AddEscalatorFlight(TransportView view, TransportState transport, int floor)
        {
            bool climbsRight = (floor & 1) == 0;
            float width = transport.Def.Width * WorldSpace.CellSize - 0.1f;
            float left = transport.Column * WorldSpace.CellSize + 0.05f;
            const float plate = 0.3f;
            var flight = new GameObject("Transport " + transport.Id + " floor " + floor);
            flight.transform.SetParent(FloorRoot(floor), false);
            view.Segments.Add(flight);
            float y0 = WorldSpace.FloorY(floor);
            if (floor == transport.TopFloor)
            {
                float arrival = climbsRight ? left + plate * 0.5f : left + width - plate * 0.5f;
                WorldSpace.NewBox("Landing", flight.transform, new Vector3(arrival, y0 + 0.04f, WorldSpace.ShaftZ - 0.01f), new Vector3(plate, 0.08f, 0.04f), EscalatorBodyColour);
                return;
            }
            // The slope runs between the two plates and rises one whole floor.
            float run = width - plate * 2f, rise = WorldSpace.FloorHeight;
            float length = Mathf.Sqrt(run * run + rise * rise);
            float angle = Mathf.Atan2(rise, run) * Mathf.Rad2Deg * (climbsRight ? 1f : -1f);
            var middle = new Vector3(left + width * 0.5f, y0 + rise * 0.5f, WorldSpace.ShaftZ);
            Quaternion tilt = Quaternion.Euler(0f, 0f, angle);
            Vector3 up = tilt * Vector3.up;
            GameObject body = WorldSpace.NewBox("Body", flight.transform, middle - up * 0.02f, new Vector3(length, 0.2f, 0.04f), EscalatorBodyColour);
            body.transform.rotation = tilt;
            GameObject steps = WorldSpace.NewBox("Steps", flight.transform, middle + up * 0.1f + new Vector3(0f, 0f, -0.005f), new Vector3(length, 0.05f, 0.04f), EscalatorStepColour);
            steps.transform.rotation = tilt;
            GameObject rail = WorldSpace.NewBox("Handrail", flight.transform, middle + up * 0.36f + new Vector3(0f, 0f, -0.01f), new Vector3(length, 0.035f, 0.04f), EscalatorRailColour);
            rail.transform.rotation = tilt;
            float foot = climbsRight ? left + plate * 0.5f : left + width - plate * 0.5f;
            WorldSpace.NewBox("Foot", flight.transform, new Vector3(foot, y0 + 0.04f, WorldSpace.ShaftZ - 0.01f), new Vector3(plate, 0.08f, 0.04f), EscalatorBodyColour);
        }

        /// <summary>A destination-control kiosk at the left edge of a landing: a post with a lit screen. Hidden until the shaft runs that dispatch.</summary>
        private GameObject NewKiosk(TransportState transport, int floor)
        {
            var kiosk = new GameObject("Kiosk floor " + floor);
            kiosk.transform.SetParent(FloorRoot(floor), false);
            float x = transport.Column * WorldSpace.CellSize + 0.09f, y = WorldSpace.FloorY(floor);
            WorldSpace.NewBox("Post", kiosk.transform, new Vector3(x, y + 0.2f, WorldSpace.ShaftZ - 0.03f), new Vector3(0.05f, 0.4f, 0.02f), KioskPostColour);
            WorldSpace.NewBox("Head", kiosk.transform, new Vector3(x, y + 0.48f, WorldSpace.ShaftZ - 0.03f), new Vector3(0.14f, 0.2f, 0.02f), KioskPostColour);
            WorldSpace.NewBox("Screen", kiosk.transform, new Vector3(x, y + 0.49f, WorldSpace.ShaftZ - 0.045f), new Vector3(0.1f, 0.13f, 0.01f), KioskScreenColour);
            kiosk.SetActive(false);
            return kiosk;
        }

        private void RemoveTransport(int id)
        {
            TransportView view;
            if (!_transports.TryGetValue(id, out view)) return;
            _transports.Remove(id);
            for (int i = 0; i < view.Segments.Count; i++) WorldSpace.Kill(view.Segments[i]);
            for (int i = 0; i < view.Cars.Count; i++) WorldSpace.Kill(view.Cars[i]);
            for (int i = 0; i < view.CarLamps.Count; i++) WorldSpace.Kill(view.CarLamps[i]);
            for (int i = 0; i < view.Kiosks.Count; i++) WorldSpace.Kill(view.Kiosks[i]);
            for (int i = 0; i < view.Extras.Count; i++) WorldSpace.Kill(view.Extras[i]);
        }

        // ---- Events ----

        private void OnRoomPlaced(RoomPlaced e) { RoomState room = _sim.FindRoom(e.RoomId); if (room != null) AddRoom(room); }
        private void OnRoomRemoved(RoomRemoved e) { RemoveRoom(e.RoomId); }
        private void OnOccupancyChanged(RoomOccupancyChanged e) { RecolourRoom(e.RoomId); }
        private void OnReachabilityChanged(RoomReachabilityChanged e) { RecolourRoom(e.RoomId); }
        private void OnWarningRaised(RoomWarningRaised e) { RecolourRoom(e.RoomId); }
        private void OnWarningCleared(RoomWarningCleared e) { RecolourRoom(e.RoomId); }

        // A piece bought or sold changes what the owner's rooms show, at once and also while the clock is stopped.
        private void OnHoldingBought(HoldingBought e) { _celCheckedTick = long.MinValue / 2; }
        private void OnHoldingSold(HoldingSold e) { _celCheckedTick = long.MinValue / 2; }

        private void OnTransportPlaced(TransportPlaced e)
        {
            TransportState t = _sim.FindTransport(e.TransportId);
            if (t == null) return;
            AddTransport(t);
            // Draws the new cars now: while the game is paused there is no tick to do it.
            RefreshMoving();
        }
        private void OnTransportRemoved(TransportRemoved e) { RemoveTransport(e.TransportId); }

        /// <summary>An extended shaft or a new car: draw the transport again from its state.</summary>
        private void OnTransportChanged(TransportChanged e)
        {
            RemoveTransport(e.TransportId);
            TransportState t = _sim.FindTransport(e.TransportId);
            if (t != null) AddTransport(t);
            RefreshMoving();
        }

        // ---- Things that move: cars, people, overlay. A once-per-tick snapshot. ----

        /// <summary>Call after ticks. Positions elevator cars and a pooled sample of people from live state.</summary>
        public void RefreshMoving()
        {
            if (_sim == null || _moving == null) return;
            RefreshCelRooms();
            RefreshCrown();
            TowerState state = _sim.State;

            // Finish the last glide where it is, then time the new one by the gap between refreshes.
            float now = Time.unscaledTime;
            _refreshInterval = _refreshTime < 0f ? 0f : Mathf.Min(MaxGlideSeconds, now - _refreshTime);
            _refreshTime = now;
            _glides.Clear();
            _batchDrawnNext.Clear();
            _batchLookup.Clear();
            for (int i = 0; i < state.Batches.Count; i++) _batchLookup[state.Batches[i].Id] = state.Batches[i];
            _queueFiguresUsed = 0;
            float carHeight = ClearHeight * 0.8f;

            for (int i = 0; i < state.Transports.Count; i++)
            {
                TransportState transport = state.Transports[i];
                TransportView view;
                if (!_transports.TryGetValue(transport.Id, out view) || !view.IsElevator) continue;
                while (view.Cars.Count < transport.Cars.Count)
                    view.Cars.Add(WorldSpace.NewBox("Car", _moving, Vector3.zero, new Vector3(0.7f, carHeight, 0.3f), CarColour));
                int width = Mathf.Max(1, transport.Def.Width);
                // Cars share the shaft side by side, each in its own lane, so parked cars do not hide one another.
                int lanes = Mathf.Max(1, transport.Cars.Count);
                float lane = width * WorldSpace.CellSize * 0.9f / lanes;
                float carWidth = Mathf.Min(0.7f, lane * 0.85f);
                for (int c = 0; c < view.Cars.Count; c++)
                {
                    GameObject car = view.Cars[c];
                    if (c >= transport.Cars.Count) { car.SetActive(false); continue; }
                    float position = transport.Cars[c].Position;
                    car.SetActive(true);
                    Vector3 p = WorldSpace.LayerCentre(transport.Column, position, width, carHeight, WorldSpace.CarZ);
                    p.x += (c - (lanes - 1) * 0.5f) * lane;
                    p.y += 0.02f;
                    GlideTo(car.transform, car.transform.position, p, car.transform.position == Vector3.zero); // a new car appears in place
                    car.transform.localScale = new Vector3(carWidth, carHeight, 0.3f);
                    // Riders are not drawn one by one: the car turns from yellow to orange as it fills.
                    int capacity = Mathf.Max(1, transport.Def.CarCapacity);
                    int load = Mathf.Min(4, Mathf.CeilToInt(4f * transport.Cars[c].RiderCount / capacity));
                    bool broken = transport.Cars[c].Fault > 0f;
                    WorldSpace.SetColour(car, broken ? CarBrokenColour : Color32.Lerp(CarColour, CarFullColour, load / 4f));
                    // A broken car is dark red and carries a flashing lamp, so a crawling car is told from a slow one.
                    while (view.CarLamps.Count <= c) view.CarLamps.Add(WorldSpace.NewBox("Fault lamp", _moving, Vector3.zero, new Vector3(0.16f, 0.07f, 0.3f), FaultLampColour));
                    GameObject lamp = view.CarLamps[c];
                    lamp.SetActive(broken && Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.4f);
                    lamp.transform.position = car.transform.position + new Vector3(0f, carHeight * 0.5f + 0.06f, -0.02f);
                }
                // Kiosks stand at the landings while any car of the shaft takes riders by destination, and only where the shaft opens.
                bool byDestination = false;
                for (int c = 0; c < transport.Cars.Count && !byDestination; c++) byDestination = _sim.CarDispatch(transport.Cars[c]) == DispatchType.Destination;
                if (byDestination != view.KiosksShown)
                {
                    view.KiosksShown = byDestination;
                    for (int k = 0; k < view.Kiosks.Count; k++) view.Kiosks[k].SetActive(byDestination && _sim.TransportOpensAt(transport, view.BottomFloor + k));
                }
                for (int s = 0; s < view.Segments.Count; s++)
                {
                    Color32 colour = view.Shaft;
                    if (_overlay)
                    {
                        int floor = view.BottomFloor + s;
                        float wait = Mathf.Max(transport.QueueAt(floor, 1).WaitEma, transport.QueueAt(floor, -1).WaitEma);
                        colour = Color.Lerp(new Color(0.2f, 0.75f, 0.3f), new Color(0.9f, 0.15f, 0.1f), Mathf.Clamp01(wait / OverlayWorstWait));
                    }
                    WorldSpace.SetColour(view.Segments[s], colour);
                    DrawQueues(transport, view.BottomFloor + s);
                }
            }
            for (int i = _queueFiguresUsed; i < _queueFigures.Count; i++) _queueFigures[i].SetActive(false);

            int used = 0;
            for (int i = 0; i < state.Batches.Count && used < MaxPedestrians; i++)
            {
                BatchState batch = state.Batches[i];
                // Riders are inside a car, and people queueing for an elevator stand in the waiting line drawn above.
                if (batch.Count <= 0 || batch.Phase == BatchPhase.Riding) continue;
                if (batch.Phase == BatchPhase.Queued && batch.LegIndex < batch.Legs.Count)
                {
                    TransportView queuedAt;
                    if (_transports.TryGetValue(batch.Legs[batch.LegIndex].TransportId, out queuedAt) && queuedAt.IsElevator) continue;
                }
                float column = batch.Column;
                if (batch.Phase == BatchPhase.Walking && batch.LegIndex < batch.Legs.Count)
                {
                    RouteLeg leg = batch.Legs[batch.LegIndex];
                    if (leg.Kind == LegKind.Walk && leg.Ticks > 0)
                        column = Mathf.Lerp(batch.Column, leg.ToColumn, Mathf.Clamp01(batch.LegProgressTicks / (float)leg.Ticks));
                }
                Vector3 p = WorldSpace.LayerCentre(column, batch.Floor, 1f, PersonHeight, WorldSpace.PeopleZ);
                // Groups sharing a cell stand a little apart, so a crowd reads as a crowd.
                p.x += ((batch.Id * 7) % 5 - 2) * 0.07f;
                p.z += ((batch.Id * 3) % 5 - 2) * 0.012f;
                // Pooled boxes change owner, so a group glides from where it was last drawn.
                // A group seen for the first time, or on another floor than before, appears in place.
                Vector3 from;
                bool known = _batchDrawn.TryGetValue(batch.Id, out from) && Mathf.Abs(from.y - p.y) < WorldSpace.FloorHeight * 0.5f;
                if (!known) from = p;
                _batchDrawnNext[batch.Id] = p;
                // A sample of the group, walking in single file.
                int figures = Mathf.Min(Mathf.Min(batch.Count, MaxFiguresPerGroup), MaxPedestrians - used);
                // A visitor keeps its own colour while walking; once waiting, everyone shows how long they have waited.
                bool visitor = batch.CohortRoomId == VisitorState.OutsideCohort;
                bool porter = batch.CohortRoomId == VisitorState.FreightCohort;
                Color32 colour = porter ? PorterColour : batch.Phase == BatchPhase.Walking ? (visitor ? VisitorColour : PersonColour) : WaitColour(_sim.WaitedShare(batch));
                float tall = visitor ? PersonHeight * VisitorHeightShare : PersonHeight;
                var drop = new Vector3(0f, (tall - PersonHeight) * 0.5f, 0f);
                for (int k = 0; k < figures; k++)
                {
                    var offset = new Vector3((k - (figures - 1) * 0.5f) * 0.22f, 0f, 0f) + drop;
                    GameObject person = Pedestrian(used++);
                    GlideTo(person.transform, from + offset, p + offset, !known);
                    person.transform.localScale = new Vector3(PersonWidth, tall, 0.08f);
                    WorldSpace.SetColour(person, colour);
                    person.SetActive(true);
                }
            }
            for (int i = used; i < _pedestrians.Count; i++) _pedestrians[i].SetActive(false);
            Dictionary<int, Vector3> swap = _batchDrawn;
            _batchDrawn = _batchDrawnNext;
            _batchDrawnNext = swap;
        }

        private void GlideTo(Transform target, Vector3 from, Vector3 to, bool snap)
        {
            if (snap || _refreshInterval <= 0.02f || !Application.isPlaying)
            {
                target.position = to;
                return;
            }
            target.position = from;
            _glides.Add(new Glide { Target = target, From = from, To = to });
        }

        private void Update()
        {
            if (_glides.Count == 0) return;
            float t = _refreshInterval > 0f ? Mathf.Clamp01((Time.unscaledTime - _refreshTime) / _refreshInterval) : 1f;
            for (int i = 0; i < _glides.Count; i++)
            {
                Glide glide = _glides[i];
                if (glide.Target != null) glide.Target.position = Vector3.LerpUnclamped(glide.From, glide.To, t);
            }
            if (t >= 1f) _glides.Clear();
        }

        /// <summary>
        /// The people waiting at one landing, standing in line on the floor beside the shaft: those
        /// going up to its left, those going down to its right. One figure per person, so the length
        /// of the line is the size of the queue. Each figure takes its colour from the batch it belongs to, front of the line first.
        /// </summary>
        private void DrawQueues(TransportState transport, int floor)
        {
            QueueState up = transport.QueueAt(floor, 1), down = transport.QueueAt(floor, -1);
            float leftEdge = transport.Column - 0.5f + 0.2f, rightEdge = transport.Column + transport.Def.Width - 0.5f - 0.2f;
            bool floorLeft = HasPlate(_sim.Grid, transport.Column - 1, transport.Row, floor);
            bool floorRight = HasPlate(_sim.Grid, transport.Column + transport.Def.Width, transport.Row, floor);
            if (floorRight && !floorLeft)
            {
                // The shaft stands at the left end of the floor: both lines go right, the down line first.
                float used = DrawQueue(down, rightEdge, 1f, floor);
                DrawQueue(up, rightEdge + used, 1f, floor);
            }
            else if (floorLeft && !floorRight)
            {
                // The shaft stands at the right end of the floor: both lines go left, the up line first.
                float used = DrawQueue(up, leftEdge, -1f, floor);
                DrawQueue(down, leftEdge - used, -1f, floor);
            }
            else
            {
                DrawQueue(up, leftEdge, -1f, floor);
                DrawQueue(down, rightEdge, 1f, floor);
            }
        }

        /// <summary>
        /// Line of figures starting one step from <paramref name="edge"/> and running away from the shaft.
        /// Returns the length it took, in cells, with a gap after it, so a second line can follow on the same side.
        /// </summary>
        private float DrawQueue(QueueState queue, float edge, float direction, int floor)
        {
            int figures = Mathf.Min(queue.People, MaxQueueFigures);
            if (figures <= 0) return 0f;
            // Past a full line, people form further ranks behind the first: each standing higher and drawn lighter, so the front rank keeps its gaps and the heads behind show above it.
            int perRank = Mathf.Max(1, QueueLineFullPeople);
            float spacing = QueueSpacing;
            int entry = 0, left = 0;
            Color32 colour = QueueNeutral;
            for (int i = 0; i < figures; i++)
            {
                // The line is the queue's entries in order: the first batch's people stand at the front.
                while (left <= 0 && entry < queue.Entries.Count)
                {
                    BatchState batch;
                    if (_batchLookup.TryGetValue(queue.Entries[entry++].BatchId, out batch)) { left = batch.Count; colour = WaitColour(_sim.WaitedShare(batch)); }
                }
                left--;
                if (_queueFigures.Count <= _queueFiguresUsed)
                    _queueFigures.Add(WorldSpace.NewBox("Waiting", _moving, Vector3.zero, new Vector3(PersonWidth, PersonHeight, 0.08f), QueueNeutral));
                GameObject figure = _queueFigures[_queueFiguresUsed++];
                int rank = i / perRank;
                Vector3 p = WorldSpace.LayerCentre(edge + direction * (i % perRank + 1) * spacing, floor, 1f, PersonHeight, WorldSpace.QueueZ);
                p.y += rank * 0.32f;
                p.z += rank * 0.02f;
                figure.transform.position = p;
                WorldSpace.SetColour(figure, rank == 0 ? colour : Color32.Lerp(colour, QueueBackRankColour, Mathf.Min(rank, 2) * 0.5f));
                figure.SetActive(true);
            }
            return Mathf.Min(figures, perRank) * spacing + QueueSpacing * 3f;
        }

        /// <summary>Neutral until a queued batch has used 60% of its patience, then shading to red at 100%, in eighths so the number of materials stays small.</summary>
        private static Color32 WaitColour(float waitedShare)
        {
            float t = Mathf.Clamp01((waitedShare - ImpatientFrom) / (1f - ImpatientFrom));
            return Color32.Lerp(QueueNeutral, QueueImpatient, Mathf.Round(t * 8f) / 8f);
        }

        private GameObject Pedestrian(int index)
        {
            while (_pedestrians.Count <= index)
                _pedestrians.Add(WorldSpace.NewBox("Person", _moving, Vector3.zero, Vector3.one, PersonColour));
            return _pedestrians[index];
        }
    }
}
