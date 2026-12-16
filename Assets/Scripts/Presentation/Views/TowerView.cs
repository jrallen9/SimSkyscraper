using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Tower;
using UnityEngine;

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
        private static readonly Color32 Unreachable = new Color32(150, 40, 40, 255);
        private static readonly Color32 CorridorColour = new Color32(205, 205, 195, 255);
        private static readonly Color32 ShaftColour = new Color32(70, 80, 110, 255);
        private static readonly Color32 StairsColour = new Color32(140, 110, 80, 255);
        private static readonly Color32 CarColour = new Color32(250, 210, 60, 255);
        private static readonly Color32 PersonColour = new Color32(30, 30, 30, 255);
        private static readonly Color32 QueueColour = new Color32(200, 50, 50, 255);
        private static readonly Color32 DoorColour = new Color32(55, 40, 30, 255);

        private sealed class TransportView
        {
            public int BottomFloor;
            public bool IsElevator;
            public readonly List<GameObject> Segments = new List<GameObject>();
            public readonly List<GameObject> Cars = new List<GameObject>();
        }

        private TowerSim _sim;
        private readonly Dictionary<int, GameObject> _rooms = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> _roomBodies = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> _corridors = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, TransportView> _transports = new Dictionary<int, TransportView>();
        private readonly Dictionary<int, Transform> _floors = new Dictionary<int, Transform>();
        private readonly List<GameObject> _pedestrians = new List<GameObject>();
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
                sim.Events.Subscribe<TransportPlaced>(OnTransportPlaced);
                sim.Events.Subscribe<TransportRemoved>(OnTransportRemoved);
                sim.Events.Subscribe<RoomOccupancyChanged>(OnOccupancyChanged);
                sim.Events.Subscribe<RoomReachabilityChanged>(OnReachabilityChanged);
            }
            Rebuild();
        }

        private void Unsubscribe()
        {
            if (_sim == null) return;
            _sim.Events.Unsubscribe<RoomPlaced>(OnRoomPlaced);
            _sim.Events.Unsubscribe<RoomRemoved>(OnRoomRemoved);
            _sim.Events.Unsubscribe<CorridorChanged>(OnCorridorChanged);
            _sim.Events.Unsubscribe<TransportPlaced>(OnTransportPlaced);
            _sim.Events.Unsubscribe<TransportRemoved>(OnTransportRemoved);
            _sim.Events.Unsubscribe<RoomOccupancyChanged>(OnOccupancyChanged);
            _sim.Events.Unsubscribe<RoomReachabilityChanged>(OnReachabilityChanged);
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
            _floors.Clear();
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
        }

        // ---- Events ----

        private void OnRoomPlaced(RoomPlaced e) { RoomState room = _sim.FindRoom(e.RoomId); if (room != null) AddRoom(room); }
        private void OnRoomRemoved(RoomRemoved e) { RemoveRoom(e.RoomId); }
        private void OnOccupancyChanged(RoomOccupancyChanged e) { RecolourRoom(e.RoomId); }
        private void OnReachabilityChanged(RoomReachabilityChanged e) { RecolourRoom(e.RoomId); }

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

        // ---- Things that move: cars, people, overlay. A once-per-tick snapshot. ----

        /// <summary>Call after ticks. Positions elevator cars and a pooled sample of people from live state.</summary>
        public void RefreshMoving()
        {
            if (_sim == null || _moving == null) return;
            TowerState state = _sim.State;

            for (int i = 0; i < state.Transports.Count; i++)
            {
                TransportState transport = state.Transports[i];
                TransportView view;
                if (!_transports.TryGetValue(transport.Id, out view) || !view.IsElevator) continue;
                while (view.Cars.Count < transport.Cars.Count)
                    view.Cars.Add(WorldSpace.NewBox("Car", _moving, Vector3.zero, new Vector3(0.7f, WorldSpace.FloorHeight * 0.6f, 0.7f), CarColour));
                int width = Mathf.Max(1, transport.Def.Width);
                for (int c = 0; c < view.Cars.Count; c++)
                {
                    GameObject car = view.Cars[c];
                    if (c >= transport.Cars.Count) { car.SetActive(false); continue; }
                    float position = transport.Cars[c].Position;
                    car.SetActive(position <= _topVisibleFloor + 0.5f);
                    Vector3 p = WorldSpace.CellCentre(transport.Column + c % width, transport.Row, position);
                    p.y += WorldSpace.FloorHeight * 0.3f + 0.1f;
                    car.transform.position = p;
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
                float height = 0.35f + Mathf.Min(batch.Count, 12) * 0.05f;
                Vector3 p = WorldSpace.CellCentre(column, row, batch.Floor);
                // Spread batches sharing a cell so a queue reads as a crowd.
                p.x += ((batch.Id * 7) % 5 - 2) * 0.12f;
                p.z += ((batch.Id * 3) % 5 - 2) * 0.12f;
                p.y += height * 0.5f + 0.1f;
                person.transform.position = p;
                person.transform.localScale = new Vector3(0.22f, height, 0.22f);
                WorldSpace.SetColour(person, batch.Phase == BatchPhase.Queued || batch.Phase == BatchPhase.Stranded ? QueueColour : PersonColour);
                person.SetActive(true);
            }
            for (int i = used; i < _pedestrians.Count; i++) _pedestrians[i].SetActive(false);
        }

        private GameObject Pedestrian(int index)
        {
            while (_pedestrians.Count <= index)
                _pedestrians.Add(WorldSpace.NewBox("Person", _moving, Vector3.zero, Vector3.one, PersonColour));
            return _pedestrians[index];
        }
    }
}
