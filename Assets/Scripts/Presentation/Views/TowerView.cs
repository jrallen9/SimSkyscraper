using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Tower;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Presentation.Views
{
    /// <summary>
    /// Greybox picture of the tower. Built from simulation events, and rebuilt from state alone by
    /// <see cref="Rebuild"/>. Reads simulation state and never writes it (anti-pattern A3): deleting
    /// every object here loses nothing.
    /// </summary>
    public sealed class TowerView : MonoBehaviour
    {
        public int MaxPedestrians = 256;
        /// <summary>Wait, in ticks, shown as fully red on the wait overlay.</summary>
        public float OverlayWorstWait = 60f;

        private static readonly Color32 Vacant = new Color32(150, 150, 150, 255);
        private static readonly Color32 MovingOut = new Color32(230, 140, 40, 255);
        /// <summary>A tenant who is thinking of leaving: the room turns yellow before it turns orange and empties.</summary>
        private static readonly Color32 Warning = new Color32(240, 215, 60, 255);
        private static readonly Color32 QueueOverflowColour = new Color32(120, 10, 10, 255);

        /// <summary>People waiting at one landing that draw the queue bar at full height.</summary>
        public int QueueBarFullPeople = 60;
        private static readonly Color32 Unreachable = new Color32(150, 40, 40, 255);
        private static readonly Color32 CorridorColour = new Color32(205, 205, 195, 255);
        private static readonly Color32 ShaftColour = new Color32(70, 80, 110, 255);
        private static readonly Color32 StairsColour = new Color32(140, 110, 80, 255);
        private static readonly Color32 CarColour = new Color32(250, 210, 60, 255);
        private static readonly Color32 CarFullColour = new Color32(235, 95, 30, 255);
        private static readonly Color32 PersonColour = new Color32(30, 30, 30, 255);
        private static readonly Color32 QueueColour = new Color32(200, 50, 50, 255);
        private static readonly Color32 DoorColour = new Color32(55, 40, 30, 255);
        private static readonly Color32 SlabColour = new Color32(96, 108, 124, 255);
        private static readonly Color32 WallColour = new Color32(52, 60, 74, 255);

        /// <summary>Height of the outer wall above its floor. Low, so it frames a floor without hiding the rooms on it.</summary>
        public float OuterWallHeight = 0.5f;
        private const float OuterWallThickness = 0.1f;
        private const float SlabThickness = 0.12f;

        /// <summary>One floor's plate: a slab mesh and the wall around its outer edge.</summary>
        private sealed class PlateView
        {
            public GameObject Root;
            public Mesh Slab;
            public Mesh Walls;
        }

        private sealed class TransportView
        {
            public int BottomFloor;
            public bool IsElevator;
            public readonly List<GameObject> Segments = new List<GameObject>();
            public readonly List<GameObject> Cars = new List<GameObject>();
            /// <summary>One bar per shaft floor, made when that landing first has a queue. Null until then.</summary>
            public readonly List<GameObject> QueueBars = new List<GameObject>();
        }

        private TowerSim _sim;
        private readonly Dictionary<int, GameObject> _rooms = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> _roomBodies = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> _corridors = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, TransportView> _transports = new Dictionary<int, TransportView>();
        private readonly Dictionary<int, Transform> _floors = new Dictionary<int, Transform>();
        private readonly Dictionary<int, PlateView> _plates = new Dictionary<int, PlateView>();
        private readonly List<Vector3> _meshVertices = new List<Vector3>();
        private readonly List<Vector3> _meshNormals = new List<Vector3>();
        private readonly List<int> _meshTriangles = new List<int>();
        private readonly List<GameObject> _pedestrians = new List<GameObject>();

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
        private int _topVisibleFloor = int.MaxValue;
        private bool _overlay;

        /// <summary>Number of structure objects (rooms, corridor cells, transport segments). Used by the rebuild test.</summary>
        public int StructureCount
        {
            get
            {
                int count = _rooms.Count + _corridors.Count;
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

        public void Bind(TowerSim sim)
        {
            Unsubscribe();
            _sim = sim;
            if (sim != null)
            {
                sim.Events.Subscribe<RoomPlaced>(OnRoomPlaced);
                sim.Events.Subscribe<RoomRemoved>(OnRoomRemoved);
                sim.Events.Subscribe<CorridorChanged>(OnCorridorChanged);
                sim.Events.Subscribe<FloorChanged>(OnFloorChanged);
                sim.Events.Subscribe<TransportPlaced>(OnTransportPlaced);
                sim.Events.Subscribe<TransportRemoved>(OnTransportRemoved);
                sim.Events.Subscribe<TransportChanged>(OnTransportChanged);
                sim.Events.Subscribe<RoomOccupancyChanged>(OnOccupancyChanged);
                sim.Events.Subscribe<RoomReachabilityChanged>(OnReachabilityChanged);
                sim.Events.Subscribe<RoomWarningRaised>(OnWarningRaised);
                sim.Events.Subscribe<RoomWarningCleared>(OnWarningCleared);
            }
            Rebuild();
        }

        private void Unsubscribe()
        {
            if (_sim == null) return;
            _sim.Events.Unsubscribe<RoomPlaced>(OnRoomPlaced);
            _sim.Events.Unsubscribe<RoomRemoved>(OnRoomRemoved);
            _sim.Events.Unsubscribe<CorridorChanged>(OnCorridorChanged);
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
            for (int i = 0; i < state.CorridorCells.Count; i++) AddCorridorCell(state.CorridorCells[i]);
            for (int i = 0; i < state.Transports.Count; i++) AddTransport(state.Transports[i]);
            RefreshMoving();
        }

        /// <summary>Destroys all view objects without rebuilding.</summary>
        public void Clear()
        {
            _rooms.Clear();
            _roomBodies.Clear();
            _corridors.Clear();
            _transports.Clear();
            _glides.Clear();
            _batchDrawn.Clear();
            _floors.Clear();
            foreach (PlateView plate in _plates.Values) { WorldSpace.Kill(plate.Slab); WorldSpace.Kill(plate.Walls); }
            _plates.Clear();
            _pedestrians.Clear();
            if (_structure != null) WorldSpace.Kill(_structure.gameObject);
            if (_moving != null) WorldSpace.Kill(_moving.gameObject);
            _structure = new GameObject("Structure").transform;
            _structure.SetParent(transform, false);
            _moving = new GameObject("Moving").transform;
            _moving.SetParent(transform, false);
        }

        /// <summary>Hides every floor above the given one.</summary>
        public void SetTopVisibleFloor(int floor)
        {
            _topVisibleFloor = floor;
            foreach (KeyValuePair<int, Transform> pair in _floors) pair.Value.gameObject.SetActive(pair.Key <= floor);
            RefreshMoving();
        }

        private Transform FloorRoot(int floor)
        {
            Transform root;
            if (_floors.TryGetValue(floor, out root)) return root;
            root = new GameObject("Floor " + floor).transform;
            root.SetParent(_structure, false);
            root.gameObject.SetActive(floor <= _topVisibleFloor);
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

        private static Color32 RoomColour(RoomState room)
        {
            if (room.Def.Category == RoomCategory.Entrance) return CategoryColour(RoomCategory.Entrance);
            if (!room.Reachable) return Unreachable;
            if (room.Occupancy == OccupancyState.Vacant) return Vacant;
            if (room.Occupancy == OccupancyState.MovingOut) return MovingOut;
            if (room.WarningActive) return Warning;
            return CategoryColour(room.Def.Category);
        }

        private void AddRoom(RoomState room)
        {
            if (_rooms.ContainsKey(room.Id)) return;
            bool lobby = room.Def.Walkable;
            float height = lobby ? 0.12f : WorldSpace.FloorHeight * 0.7f;
            const float inset = 0.08f;
            Vector3 centre = WorldSpace.BoxCentre(room.Column, room.Row, room.Floor, room.Width, room.Depth, height);
            var size = new Vector3(room.Width * WorldSpace.CellSize - inset, height, room.Depth * WorldSpace.CellSize - inset);
            var root = new GameObject("Room " + room.Id + " " + room.BlueprintId);
            root.transform.SetParent(FloorRoot(room.Floor), false);
            _rooms[room.Id] = root;
            _roomBodies[room.Id] = WorldSpace.NewBox("Body", root.transform, centre, size, RoomColour(room));

            // Door markers: which way the room faces, and so where a corridor has to meet it.
            // Taller than the room body, so a door on the far side still shows above the roof.
            float doorHeight = lobby ? 0.3f : WorldSpace.FloorHeight * 0.85f;
            for (int i = 0; i < room.Def.Doors.Count; i++)
            {
                int column, row, stepColumn, stepRow;
                Footprint.Door(room.Def, room.Rotation, room.Def.Doors[i], out column, out row, out stepColumn, out stepRow);
                Vector3 doorCentre, doorSize;
                WorldSpace.DoorMarker(room.Column + column, room.Row + row, room.Floor, stepColumn, stepRow, doorHeight, out doorCentre, out doorSize);
                WorldSpace.NewBox("Door", root.transform, doorCentre, doorSize, DoorColour);
            }
        }

        private void RemoveRoom(int id)
        {
            GameObject go;
            if (!_rooms.TryGetValue(id, out go)) return;
            _rooms.Remove(id);
            _roomBodies.Remove(id);
            WorldSpace.Kill(go);
        }

        private void RecolourRoom(int id)
        {
            GameObject go;
            RoomState room = _sim.FindRoom(id);
            if (room == null || !_roomBodies.TryGetValue(id, out go)) return;
            WorldSpace.SetColour(go, RoomColour(room));
        }

        private void AddCorridorCell(int cell)
        {
            if (_corridors.ContainsKey(cell)) return;
            int column, row, floor;
            _sim.Grid.Decompose(cell, out column, out row, out floor);
            const float height = 0.1f;
            Vector3 centre = WorldSpace.BoxCentre(column, row, floor, 1, 1, height);
            _corridors[cell] = WorldSpace.NewBox("Corridor", FloorRoot(floor), centre, new Vector3(WorldSpace.CellSize, height, WorldSpace.CellSize), CorridorColour);
        }

        private void RemoveCorridorCell(int cell)
        {
            GameObject go;
            if (!_corridors.TryGetValue(cell, out go)) return;
            _corridors.Remove(cell);
            WorldSpace.Kill(go);
        }

        // ---- Floor plate: one slab mesh and one wall mesh per floor, rebuilt when that floor's plate changes ----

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
                _plates[floor] = plate;
            }

            float y = WorldSpace.FloorY(floor);
            float cell = WorldSpace.CellSize;
            int cells = 0;

            // Slab: the top face of every plate cell, a hair under floor level so nothing standing on it flickers.
            ClearMeshLists();
            for (int row = 0; row < grid.Rows; row++)
                for (int column = 0; column < grid.Columns; column++)
                {
                    if (!grid.Plate[grid.Index(column, row, floor)]) continue;
                    cells++;
                    float x0 = column * cell, x1 = x0 + cell, z0 = row * cell, z1 = z0 + cell;
                    Quad(new Vector3(x0, y - 0.01f, z0), new Vector3(x0, y - 0.01f, z1), new Vector3(x1, y - 0.01f, z1), new Vector3(x1, y - 0.01f, z0), Vector3.up);
                }
            FillMesh(plate.Slab);

            // Outer wall: along every plate edge that has no plate on its other side. It also closes the slab's rim.
            ClearMeshLists();
            float bottom = y - SlabThickness, top = y + OuterWallHeight, t = OuterWallThickness;
            for (int row = 0; row < grid.Rows; row++)
                for (int column = 0; column < grid.Columns; column++)
                {
                    if (!grid.Plate[grid.Index(column, row, floor)]) continue;
                    float x0 = column * cell, x1 = x0 + cell, z0 = row * cell, z1 = z0 + cell;
                    if (!HasPlate(grid, column - 1, row, floor)) Box(new Vector3(x0, bottom, z0), new Vector3(x0 + t, top, z1));
                    if (!HasPlate(grid, column + 1, row, floor)) Box(new Vector3(x1 - t, bottom, z0), new Vector3(x1, top, z1));
                    if (!HasPlate(grid, column, row - 1, floor)) Box(new Vector3(x0, bottom, z0), new Vector3(x1, top, z0 + t));
                    if (!HasPlate(grid, column, row + 1, floor)) Box(new Vector3(x0, bottom, z1 - t), new Vector3(x1, top, z1));
                }
            FillMesh(plate.Walls);

            if (cells == 0)
            {
                WorldSpace.Kill(plate.Slab);
                WorldSpace.Kill(plate.Walls);
                WorldSpace.Kill(plate.Root);
                _plates.Remove(floor);
            }
        }

        private static bool HasPlate(TowerGrid grid, int column, int row, int floor)
        {
            return grid.InBounds(column, row, floor) && grid.Plate[grid.Index(column, row, floor)];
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
            var view = new TransportView { BottomFloor = transport.BottomFloor, IsElevator = def.Kind == TransportKind.Elevator };
            for (int floor = transport.BottomFloor; floor <= transport.TopFloor; floor++)
            {
                float height = view.IsElevator ? 0.1f : WorldSpace.FloorHeight * 0.45f;
                Vector3 centre = WorldSpace.BoxCentre(transport.Column, transport.Row, floor, def.Width, 1, height);
                var size = new Vector3(def.Width * WorldSpace.CellSize - 0.1f, height, WorldSpace.CellSize - 0.1f);
                view.Segments.Add(WorldSpace.NewBox("Transport " + transport.Id + " floor " + floor, FloorRoot(floor), centre, size,
                    view.IsElevator ? ShaftColour : StairsColour));
            }
            _transports[transport.Id] = view;
        }

        private void RemoveTransport(int id)
        {
            TransportView view;
            if (!_transports.TryGetValue(id, out view)) return;
            _transports.Remove(id);
            for (int i = 0; i < view.Segments.Count; i++) WorldSpace.Kill(view.Segments[i]);
            for (int i = 0; i < view.Cars.Count; i++) WorldSpace.Kill(view.Cars[i]);
            for (int i = 0; i < view.QueueBars.Count; i++) WorldSpace.Kill(view.QueueBars[i]);
        }

        // ---- Events ----

        private void OnRoomPlaced(RoomPlaced e) { RoomState room = _sim.FindRoom(e.RoomId); if (room != null) AddRoom(room); }
        private void OnRoomRemoved(RoomRemoved e) { RemoveRoom(e.RoomId); }
        private void OnOccupancyChanged(RoomOccupancyChanged e) { RecolourRoom(e.RoomId); }
        private void OnReachabilityChanged(RoomReachabilityChanged e) { RecolourRoom(e.RoomId); }
        private void OnWarningRaised(RoomWarningRaised e) { RecolourRoom(e.RoomId); }
        private void OnWarningCleared(RoomWarningCleared e) { RecolourRoom(e.RoomId); }

        private void OnCorridorChanged(CorridorChanged e)
        {
            for (int row = e.Rect.Row; row < e.Rect.Row + e.Rect.Depth; row++)
                for (int column = e.Rect.Column; column < e.Rect.Column + e.Rect.Width; column++)
                {
                    if (!_sim.Grid.InBounds(column, row, e.Rect.Floor)) continue;
                    int cell = _sim.Grid.Index(column, row, e.Rect.Floor);
                    if (e.Added) AddCorridorCell(cell); else RemoveCorridorCell(cell);
                }
        }

        private void OnTransportPlaced(TransportPlaced e) { TransportState t = _sim.FindTransport(e.TransportId); if (t != null) AddTransport(t); }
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
            TowerState state = _sim.State;

            // Finish the last glide where it is, then time the new one by the gap between refreshes.
            float now = Time.unscaledTime;
            _refreshInterval = _refreshTime < 0f ? 0f : Mathf.Min(MaxGlideSeconds, now - _refreshTime);
            _refreshTime = now;
            _glides.Clear();
            _batchDrawnNext.Clear();

            for (int i = 0; i < state.Transports.Count; i++)
            {
                TransportState transport = state.Transports[i];
                TransportView view;
                if (!_transports.TryGetValue(transport.Id, out view) || !view.IsElevator) continue;
                while (view.Cars.Count < transport.Cars.Count)
                    view.Cars.Add(WorldSpace.NewBox("Car", _moving, Vector3.zero, new Vector3(0.7f, WorldSpace.FloorHeight * 0.6f, 0.7f), CarColour));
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
                    car.SetActive(position <= _topVisibleFloor + 0.5f);
                    Vector3 p = WorldSpace.CellCentre(transport.Column + (width - 1) * 0.5f, transport.Row, position);
                    p.x += (c - (lanes - 1) * 0.5f) * lane;
                    p.y += WorldSpace.FloorHeight * 0.3f + 0.1f;
                    GlideTo(car.transform, car.transform.position, p, car.transform.position == Vector3.zero); // a new car appears in place
                    car.transform.localScale = new Vector3(carWidth, WorldSpace.FloorHeight * 0.6f, 0.7f);
                    // Riders are not drawn one by one: the car turns from yellow to orange as it fills.
                    int capacity = Mathf.Max(1, transport.Def.CarCapacity);
                    int load = Mathf.Min(4, Mathf.CeilToInt(4f * transport.Cars[c].RiderCount / capacity));
                    WorldSpace.SetColour(car, Color32.Lerp(CarColour, CarFullColour, load / 4f));
                }
                for (int s = 0; s < view.Segments.Count; s++)
                {
                    Color32 colour = ShaftColour;
                    if (_overlay)
                    {
                        int floor = view.BottomFloor + s;
                        float wait = Mathf.Max(transport.QueueAt(floor, 1).WaitEma, transport.QueueAt(floor, -1).WaitEma);
                        colour = Color.Lerp(new Color(0.2f, 0.75f, 0.3f), new Color(0.9f, 0.15f, 0.1f), Mathf.Clamp01(wait / OverlayWorstWait));
                    }
                    WorldSpace.SetColour(view.Segments[s], colour);
                    RefreshQueueBar(transport, view, s);
                }
            }

            int used = 0;
            for (int i = 0; i < state.Batches.Count && used < MaxPedestrians; i++)
            {
                BatchState batch = state.Batches[i];
                if (batch.Count <= 0 || batch.Phase == BatchPhase.Riding || batch.Floor > _topVisibleFloor) continue;
                float column = batch.Column, row = batch.Row;
                if (batch.Phase == BatchPhase.Walking && batch.LegIndex < batch.Legs.Count)
                {
                    // Straight line between the ends of the walk: a sample of where people are, not their path.
                    RouteLeg leg = batch.Legs[batch.LegIndex];
                    if (leg.Kind == LegKind.Walk && leg.Ticks > 0)
                    {
                        float t = Mathf.Clamp01(batch.LegProgressTicks / (float)leg.Ticks);
                        column = Mathf.Lerp(batch.Column, leg.ToColumn, t);
                        row = Mathf.Lerp(batch.Row, leg.ToRow, t);
                    }
                }
                GameObject person = Pedestrian(used++);
                float height = 0.45f + Mathf.Min(batch.Count, 12) * 0.05f;
                Vector3 p = WorldSpace.CellCentre(column, row, batch.Floor);
                // Spread batches sharing a cell so a queue reads as a crowd.
                p.x += ((batch.Id * 7) % 5 - 2) * 0.12f;
                p.z += ((batch.Id * 3) % 5 - 2) * 0.12f;
                p.y += height * 0.5f + 0.1f;
                // Pooled boxes change owner, so a person glides from where that batch was last drawn.
                // A batch seen for the first time, or on another floor than before, appears in place.
                Vector3 from;
                bool known = _batchDrawn.TryGetValue(batch.Id, out from) && Mathf.Abs(from.y - p.y) < WorldSpace.FloorHeight * 0.5f;
                GlideTo(person.transform, known ? from : p, p, !known);
                _batchDrawnNext[batch.Id] = p;
                person.transform.localScale = new Vector3(0.32f, height, 0.32f);
                WorldSpace.SetColour(person, batch.Phase == BatchPhase.Queued || batch.Phase == BatchPhase.Stranded ? QueueColour : PersonColour);
                person.SetActive(true);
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
        /// A red bar beside the landing that grows with the number of people waiting there, so a
        /// crowded elevator can be read from across the tower. Dark red once the queue overflows.
        /// </summary>
        private void RefreshQueueBar(TransportState transport, TransportView view, int segment)
        {
            int floor = view.BottomFloor + segment;
            QueueState up = transport.QueueAt(floor, 1), down = transport.QueueAt(floor, -1);
            int people = up.People + down.People;
            while (view.QueueBars.Count <= segment) view.QueueBars.Add(null);
            GameObject bar = view.QueueBars[segment];
            if (people <= 0 || floor > _topVisibleFloor)
            {
                if (bar != null) bar.SetActive(false);
                return;
            }
            if (bar == null)
            {
                bar = WorldSpace.NewBox("Queue", _moving, Vector3.zero, Vector3.one, QueueColour);
                view.QueueBars[segment] = bar;
            }
            float height = 0.25f + 1.1f * Mathf.Clamp01(people / (float)Mathf.Max(1, QueueBarFullPeople));
            Vector3 p = WorldSpace.CellCentre(transport.Column + (transport.Def.Width - 1) * 0.5f, transport.Row, floor);
            p.z -= WorldSpace.CellSize * 0.42f;
            p.y += height * 0.5f + 0.12f;
            bar.transform.position = p;
            bar.transform.localScale = new Vector3(transport.Def.Width * WorldSpace.CellSize * 0.9f, height, 0.14f);
            WorldSpace.SetColour(bar, up.Overflowing || down.Overflowing ? QueueOverflowColour : QueueColour);
            bar.SetActive(true);
        }

        private GameObject Pedestrian(int index)
        {
            while (_pedestrians.Count <= index)
                _pedestrians.Add(WorldSpace.NewBox("Person", _moving, Vector3.zero, Vector3.one, PersonColour));
            return _pedestrians[index];
        }
    }
}
