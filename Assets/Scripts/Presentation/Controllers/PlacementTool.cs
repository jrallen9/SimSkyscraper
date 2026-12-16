using System;
using Game.Presentation.Views;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Tower;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Presentation.Controllers
{
    public enum ToolKind
    {
        Select = 0,
        Room = 1,
        Corridor = 2,
        Transport = 3,
        Demolish = 4,
        Floor = 5,
    }

    /// <summary>
    /// Turns mouse input into build commands. Shows a preview coloured by the simulation's own
    /// validation and the reason a placement is refused. Changes the simulation only by enqueueing
    /// commands on the runner.
    /// </summary>
    public sealed class PlacementTool : MonoBehaviour
    {
        public SimulationRunner Runner;
        public CameraRig Rig;

        private static readonly Color32 ValidColour = new Color32(60, 220, 90, 255);
        private static readonly Color32 InvalidColour = new Color32(230, 60, 50, 255);
        private static readonly Color32 DemolishColour = new Color32(240, 170, 40, 255);

        private static readonly Color32 DoorColour = new Color32(255, 235, 60, 255);
        private static readonly Color32 DoorMeetsWalkway = new Color32(60, 210, 230, 255);
        private static readonly Color32 DoorNeedsWalkway = new Color32(255, 235, 60, 255);

        private GameObject _preview;
        private GridOverlay _grid;
        private readonly System.Collections.Generic.List<GameObject> _doorMarks = new System.Collections.Generic.List<GameObject>();
        private bool _dragging;
        private int _dragColumn, _dragRow, _dragFloor;

        private static readonly Color32 HandleColour = new Color32(70, 240, 120, 255);
        /// <summary>How close, in pixels, a press has to be to the extend handle to grab it.</summary>
        public float HandleGrabPixels = 32f;
        private GameObject _handle;
        private int _selectedTransport;
        private bool _extending;
        private bool _handleHint;

        public ToolKind Tool { get; private set; }
        public string BlueprintId { get; private set; }
        public int Rotation { get; private set; }
        /// <summary>Floors a new transport spans, counted from the selected floor upward.</summary>
        public int TransportFloors { get; private set; } = 5;
        public int TransportCars { get; private set; } = 1;

        /// <summary>One line for the HUD: what would be built and its cost, or why it cannot be.</summary>
        public string Status { get; private set; } = "";

        /// <summary>False while the pointer is over the UI.</summary>
        public bool PointerInWorld = true;

        public event Action<int> RoomSelected;
        public event Action<int> TransportSelected;
        public event Action SelectionCleared;
        public event Action ToolChanged;

        public void SetTool(ToolKind tool, string blueprintId = null)
        {
            Tool = tool;
            BlueprintId = blueprintId;
            Rotation = 0;
            _dragging = false;
            _extending = false;
            if (tool != ToolKind.Select) { _selectedTransport = 0; HideHandle(); }
            TransportDef transport;
            if (tool == ToolKind.Transport && Runner.Sim.Blueprints.TryGetTransport(blueprintId, out transport))
            {
                TransportFloors = Mathf.Clamp(TransportFloors, 2, Mathf.Max(2, transport.MaxFloorsSpanned));
                TransportCars = Mathf.Clamp(TransportCars, transport.MaxCars > 0 ? 1 : 0, transport.MaxCars);
            }
            if (ToolChanged != null) ToolChanged();
        }

        /// <summary>Selects a transport picked outside the world, such as from the alert list, so it gets the extend handle too.</summary>
        public void SelectTransport(int transportId)
        {
            _extending = false;
            _selectedTransport = transportId;
        }

        public void AdjustTransportFloors(int delta)
        {
            TransportDef def;
            int max = Runner.Sim.Blueprints.TryGetTransport(BlueprintId, out def) ? Mathf.Max(2, def.MaxFloorsSpanned) : 2;
            TransportFloors = Mathf.Clamp(TransportFloors + delta, 2, max);
            if (ToolChanged != null) ToolChanged();
        }

        public void AdjustTransportCars(int delta)
        {
            TransportDef def;
            if (!Runner.Sim.Blueprints.TryGetTransport(BlueprintId, out def) || def.MaxCars <= 0) return;
            TransportCars = Mathf.Clamp(TransportCars + delta, 1, def.MaxCars);
            if (ToolChanged != null) ToolChanged();
        }

        private void Update()
        {
            if (Runner == null || Runner.Sim == null || Rig == null) return;
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            if (keys != null)
            {
                if (keys.escapeKey.wasPressedThisFrame) SetTool(ToolKind.Select);
                if (keys.tKey.wasPressedThisFrame && Tool == ToolKind.Room) Rotation = (Rotation + 1) % 4;
                if (Tool == ToolKind.Transport)
                {
                    if (keys.leftBracketKey.wasPressedThisFrame) AdjustTransportFloors(-1);
                    if (keys.rightBracketKey.wasPressedThisFrame) AdjustTransportFloors(1);
                    if (keys.minusKey.wasPressedThisFrame) AdjustTransportCars(-1);
                    if (keys.equalsKey.wasPressedThisFrame) AdjustTransportCars(1);
                }
            }

            if (Tool == ToolKind.Select && UpdateExtendHandle(Runner.Sim, mouse)) return;

            int floor = _dragging ? _dragFloor : Rig.SelectedFloor;
            int column = 0, row = 0;
            bool overWorld = PointerInWorld && Rig.ScreenToCell(mouse.position.ReadValue(), floor, out column, out row);
            if (!overWorld && !_dragging)
            {
                HidePreview();
                if (Tool != ToolKind.Select) Status = "";
                return;
            }

            TowerSim sim = Runner.Sim;
            switch (Tool)
            {
                case ToolKind.Select:
                    HidePreview();
                    if (overWorld && mouse.leftButton.wasPressedThisFrame) Select(sim, column, row, floor);
                    break;

                case ToolKind.Room:
                {
                    RoomDef def;
                    if (!sim.Blueprints.TryGetRoom(BlueprintId, out def)) { HidePreview(); break; }
                    int width, depth;
                    Footprint.Size(def, Rotation, out width, out depth);
                    Command command = Command.PlaceRoom(BlueprintId, column, row, floor, Rotation);
                    bool valid = Preview(sim, command, column, row, floor, width, depth, WorldSpace.FloorHeight * 0.7f, DisplayName(def.Id), false);
                    ShowDoors(sim, def, column, row, floor);
                    if (valid && mouse.leftButton.wasPressedThisFrame) Runner.Enqueue(command);
                    break;
                }

                case ToolKind.Transport:
                {
                    TransportDef def;
                    if (!sim.Blueprints.TryGetTransport(BlueprintId, out def)) { HidePreview(); break; }
                    // A shaft needs floor on every level it serves, so it reaches up only as far as
                    // floor has been built here, and no further than the span the player asked for.
                    int built = FloorsBuiltAbove(sim, column, row, floor, def.Width, TransportFloors);
                    int span = built >= 2 ? built : TransportFloors;
                    int top = floor + span - 1;
                    Command command = Command.PlaceTransport(BlueprintId, column, row, floor, top, TransportCars);
                    string label = DisplayName(def.Id) + ", floors " + floor + " to " + top + (def.MaxCars > 0 ? ", " + TransportCars + " car(s)" : "");
                    if (built >= 2 && built < TransportFloors) label += " (as high as floor is built here)";
                    bool valid = Preview(sim, command, column, row, floor, def.Width, 1, WorldSpace.FloorHeight * span, label, false);
                    if (!valid && built < 2 && sim.Validate(command) == RejectReason.NoFloor)
                        Status = label + "  cannot be done: it needs floor here on this level and the one above";
                    if (valid && mouse.leftButton.wasPressedThisFrame) Runner.Enqueue(command);
                    break;
                }

                case ToolKind.Floor:
                case ToolKind.Corridor:
                case ToolKind.Demolish:
                {
                    bool demolish = Tool == ToolKind.Demolish;
                    bool plate = Tool == ToolKind.Floor;
                    if (!_dragging && mouse.leftButton.wasPressedThisFrame && overWorld)
                    {
                        _dragging = true; _dragColumn = column; _dragRow = row; _dragFloor = floor;
                    }
                    int c0 = _dragging ? Mathf.Min(_dragColumn, column) : column;
                    int r0 = _dragging ? Mathf.Min(_dragRow, row) : row;
                    int w = _dragging ? Mathf.Abs(column - _dragColumn) + 1 : 1;
                    int d = _dragging ? Mathf.Abs(row - _dragRow) + 1 : 1;
                    Command command = demolish ? Command.Demolish(c0, r0, floor, w, d)
                        : plate ? Command.PlaceFloor(c0, r0, floor, w, d) : Command.PlaceCorridor(c0, r0, floor, w, d);
                    bool valid = Preview(sim, command, c0, r0, floor, w, d, demolish ? WorldSpace.FloorHeight * 0.8f : 0.2f,
                        demolish ? "Demolish" : (plate ? "Floor " : "Corridor ") + w + " by " + d, demolish);
                    if (_dragging && mouse.leftButton.wasReleasedThisFrame)
                    {
                        _dragging = false;
                        if (valid && overWorld) Runner.Enqueue(command);
                    }
                    break;
                }
            }
        }

        /// <summary>How many floors in a row, from the given floor upward, have floor plate under a shaft of this width. At most <paramref name="limit"/>.</summary>
        private static int FloorsBuiltAbove(TowerSim sim, int column, int row, int floor, int width, int limit)
        {
            TowerGrid grid = sim.Grid;
            int count = 0;
            for (int f = floor; count < limit; f++, count++)
                for (int c = 0; c < width; c++)
                    if (!grid.InBounds(column + c, row, f) || !grid.Plate[grid.Index(column + c, row, f)]) return count;
            return count;
        }

        // ---- Extending a built elevator or stairs by dragging the handle above its top floor ----

        private static Vector3 HandlePosition(TransportState t, float topFloor)
        {
            Vector3 p = WorldSpace.CellCentre(t.Column + (t.Def.Width - 1) * 0.5f, t.Row, topFloor);
            p.y += WorldSpace.FloorHeight * 0.95f;
            return p;
        }

        /// <summary>
        /// Shows the handle on the selected transport and runs the drag. Returns true while it owns
        /// the mouse, so the press that grabs the handle does not also select what is behind it.
        /// </summary>
        private bool UpdateExtendHandle(TowerSim sim, Mouse mouse)
        {
            TransportState t = _selectedTransport != 0 ? sim.FindTransport(_selectedTransport) : null;
            int limit = t == null ? 0 : Mathf.Min(sim.Grid.MaxFloor, t.BottomFloor + t.Def.MaxFloorsSpanned);
            if (t == null || t.Closing || Rig.Camera == null || t.TopFloor >= limit)
            {
                _extending = false;
                HideHandle();
                return false;
            }

            if (_handle == null) _handle = WorldSpace.NewBox("Extend handle", transform, Vector3.zero, new Vector3(0.7f, 0.35f, 0.7f), HandleColour);
            _handle.SetActive(true);
            _handle.transform.position = HandlePosition(t, t.TopFloor);
            Vector2 pointer = mouse.position.ReadValue();

            if (!_extending)
            {
                Vector3 onScreen = Rig.Camera.WorldToScreenPoint(_handle.transform.position);
                bool near = PointerInWorld && Vector2.Distance(pointer, new Vector2(onScreen.x, onScreen.y)) <= HandleGrabPixels;
                if (near) Status = "Drag the handle up to extend " + DisplayName(t.Def.Id) + " (now floors " + t.BottomFloor + " to " + t.TopFloor + ")";
                else if (_handleHint) Status = "";
                _handleHint = near;
                if (!(near && mouse.leftButton.wasPressedThisFrame)) return false;
                _extending = true;
            }

            // The floor whose handle position is nearest the pointer's height on screen.
            int target = t.TopFloor;
            float best = float.MaxValue;
            for (int f = t.TopFloor; f <= limit; f++)
            {
                float distance = Mathf.Abs(Rig.Camera.WorldToScreenPoint(HandlePosition(t, f)).y - pointer.y);
                if (distance < best) { best = distance; target = f; }
            }

            bool valid = false;
            Command command = Command.ExtendTransport(t.Id, target);
            if (target > t.TopFloor)
            {
                int added = target - t.TopFloor;
                valid = Preview(sim, command, t.Column, t.Row, t.TopFloor + 1, t.Def.Width, 1, WorldSpace.FloorHeight * added,
                    "Extend " + DisplayName(t.Def.Id) + " to floor " + target, false);
                _handle.transform.position = HandlePosition(t, target);
            }
            else
            {
                HidePreview();
                Status = "Drag up to extend. Release here to leave it as it is.";
            }

            if (mouse.leftButton.wasReleasedThisFrame || !mouse.leftButton.isPressed)
            {
                _extending = false;
                HidePreview();
                Status = ""; // the offer is over; at full height no handle is left to replace it
                if (valid) Runner.Enqueue(command);
            }
            return true;
        }

        private void HideHandle()
        {
            if (_handle != null) _handle.SetActive(false);
        }

        private void Select(TowerSim sim, int column, int row, int floor)
        {
            _selectedTransport = 0;
            if (sim.Grid.InBounds(column, row, floor))
            {
                int cell = sim.Grid.Index(column, row, floor);
                CellKind kind = sim.Grid.Kind[cell];
                if (kind == CellKind.Room || kind == CellKind.WalkableRoom) { if (RoomSelected != null) RoomSelected(sim.Grid.Owner[cell]); return; }
                if (kind == CellKind.Transport)
                {
                    _selectedTransport = sim.Grid.Owner[cell];
                    if (TransportSelected != null) TransportSelected(_selectedTransport);
                    return;
                }
            }
            if (SelectionCleared != null) SelectionCleared();
        }

        private bool Preview(TowerSim sim, Command command, int column, int row, int floor, int width, int depth, float height, string label, bool demolish)
        {
            long cost;
            RejectReason reason = sim.Validate(command, out cost);
            bool valid = reason == RejectReason.None;
            Status = valid ? label + (cost != 0 ? "  cost " + cost.ToString("N0") : "") : label + "  cannot be done: " + ReasonText(reason);

            if (_preview == null) _preview = WorldSpace.NewBox("Placement preview", transform, Vector3.zero, Vector3.one, ValidColour);
            _preview.SetActive(true);
            _preview.transform.position = WorldSpace.BoxCentre(column, row, floor, width, depth, height) + new Vector3(0f, 0.02f, 0f);
            _preview.transform.localScale = new Vector3(width * WorldSpace.CellSize, height, depth * WorldSpace.CellSize);
            WorldSpace.SetColour(_preview, !valid ? InvalidColour : demolish ? DemolishColour : ValidColour);

            if (_grid == null)
            {
                _grid = new GameObject("Placement grid").AddComponent<GridOverlay>();
                _grid.transform.SetParent(transform, false);
            }
            _grid.Show(column, row, floor, width, depth, sim.Grid.Columns, sim.Grid.Rows, floor > sim.Grid.MinFloor);
            HideDoors();
            return valid;
        }

        /// <summary>
        /// Marks each door of the room being placed and the cell it opens onto. The landing cell is
        /// cyan when a corridor, lobby or transport is already there, yellow when one is still needed.
        /// </summary>
        private void ShowDoors(TowerSim sim, RoomDef def, int column, int row, int floor)
        {
            int used = 0;
            for (int i = 0; i < def.Doors.Count; i++)
            {
                int doorColumn, doorRow, stepColumn, stepRow;
                Footprint.Door(def, Rotation, def.Doors[i], out doorColumn, out doorRow, out stepColumn, out stepRow);
                doorColumn += column; doorRow += row;

                Vector3 centre, size;
                WorldSpace.DoorMarker(doorColumn, doorRow, floor, stepColumn, stepRow, WorldSpace.FloorHeight * 0.85f, out centre, out size);
                GameObject door = DoorMark(used++);
                door.transform.position = centre;
                door.transform.localScale = size;
                WorldSpace.SetColour(door, DoorColour);

                int outColumn = doorColumn + stepColumn, outRow = doorRow + stepRow;
                bool meets = sim.Grid.InBounds(outColumn, outRow, floor) && sim.Grid.IsWalkableAt(outColumn, outRow, floor);
                GameObject landing = DoorMark(used++);
                landing.transform.position = WorldSpace.BoxCentre(outColumn, outRow, floor, 1, 1, 0.16f) + new Vector3(0f, 0.04f, 0f);
                landing.transform.localScale = new Vector3(0.8f, 0.16f, 0.8f);
                WorldSpace.SetColour(landing, meets ? DoorMeetsWalkway : DoorNeedsWalkway);
            }
            for (int i = used; i < _doorMarks.Count; i++) _doorMarks[i].SetActive(false);
        }

        private GameObject DoorMark(int index)
        {
            while (_doorMarks.Count <= index) _doorMarks.Add(WorldSpace.NewBox("Door preview", transform, Vector3.zero, Vector3.one, DoorColour));
            _doorMarks[index].SetActive(true);
            return _doorMarks[index];
        }

        private void HideDoors()
        {
            for (int i = 0; i < _doorMarks.Count; i++) _doorMarks[i].SetActive(false);
        }

        private void HidePreview()
        {
            if (_preview != null) _preview.SetActive(false);
            if (_grid != null) _grid.Hide();
            HideDoors();
        }

        public static string ReasonText(RejectReason reason)
        {
            switch (reason)
            {
                case RejectReason.None: return "";
                case RejectReason.UnknownBlueprint: return "unknown building type";
                case RejectReason.OutOfBounds: return "outside the building plot";
                case RejectReason.CellsOccupied: return "the space is already built on";
                case RejectReason.Unsupported: return "nothing underneath to stand on";
                case RejectReason.WrongFloor: return "not allowed on this floor";
                case RejectReason.InsufficientFunds: return "not enough money";
                case RejectReason.NothingToDemolish: return "nothing here to demolish";
                case RejectReason.WouldRemoveSupport: return "something above rests on this";
                case RejectReason.CellsInUse: return "still in use";
                case RejectReason.InvalidSpan: return "it cannot span these floors";
                case RejectReason.InvalidCarCount: return "wrong number of cars";
                case RejectReason.InvalidRotation: return "it cannot face that way";
                case RejectReason.NoFloor: return "build floor here first";
                case RejectReason.UnknownTarget: return "it is no longer there";
                default: return reason.ToString();
            }
        }

        /// <summary>Readable name from a blueprint ID until localisation exists: "room.office_small" gives "Office small".</summary>
        public static string DisplayName(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            int dot = id.IndexOf('.');
            string tail = (dot >= 0 ? id.Substring(dot + 1) : id).Replace('_', ' ');
            return tail.Length == 0 ? id : char.ToUpperInvariant(tail[0]) + tail.Substring(1);
        }
    }
}
