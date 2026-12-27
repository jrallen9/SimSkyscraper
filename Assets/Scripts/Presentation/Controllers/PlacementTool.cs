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
        // 2 was Corridor (retired with the side-on model: the floor is the walkway).
        Transport = 3,
        Demolish = 4,
        Floor = 5,
    }

    /// <summary>
    /// Turns mouse input into build commands. The tower is seen from the side, so the mouse picks
    /// a column and a floor directly: whatever floor it is over is the floor that is built on.
    /// Shows a preview coloured by the simulation's own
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

        private GameObject _preview;
        private GridOverlay _grid;
        private readonly System.Collections.Generic.List<GameObject> _doorMarks = new System.Collections.Generic.List<GameObject>();
        private bool _dragging;
        private int _dragColumn, _dragFloor;

        private static readonly Color32 HandleColour = new Color32(70, 240, 120, 255);
        /// <summary>How close, in pixels, a press has to be to an extend handle to grab it.</summary>
        public float HandleGrabPixels = 32f;
        private GameObject _handleUp, _handleDown;
        private int _selectedTransport;
        /// <summary>0 when no handle is held, +1 while the top handle is dragged, -1 while the bottom one is.</summary>
        private int _extending;
        private bool _handleHint;
        /// <summary>
        /// Set by a placement and held while the pointer stays on that cell, so the thing just built
        /// is not at once reported as being in its own way.
        /// </summary>
        private bool _quiet;
        private int _pointerColumn, _pointerFloor, _quietColumn, _quietFloor;

        public ToolKind Tool { get; private set; }
        public string BlueprintId { get; private set; }
        public int TransportCars { get; private set; } = 1;

        /// <summary>One line for the HUD: what would be built and its cost, or why it cannot be.</summary>
        public string Status { get; private set; } = "";

        /// <summary>False while the pointer is over the UI.</summary>
        public bool PointerInWorld = true;

        public int SelectedTransportId { get { return _selectedTransport; } }

        private Action<int> _floorPicked;
        private Action _floorPickCancelled;
        public bool FloorPickActive { get { return _floorPicked != null; } }

        /// <summary>The next click in the world, on any floor, hands that floor number to the callback instead of doing what the tool would. Escape cancels.</summary>
        public void BeginFloorPick(Action<int> picked, Action cancelled)
        {
            CancelFloorPick();
            _floorPicked = picked; _floorPickCancelled = cancelled;
        }

        public void CancelFloorPick()
        {
            Action cancelled = _floorPickCancelled;
            bool was = _floorPicked != null;
            _floorPicked = null; _floorPickCancelled = null;
            if (was && cancelled != null) cancelled();
        }

        public event Action<int> RoomSelected;
        public event Action<int> TransportSelected;
        public event Action SelectionCleared;
        public event Action ToolChanged;

        public void SetTool(ToolKind tool, string blueprintId = null)
        {
            Tool = tool;
            BlueprintId = blueprintId;
            _dragging = false;
            _extending = 0;
            // What the last tool said does not apply to this one.
            Status = "";
            _handleHint = false;
            _quiet = false;
            if (tool != ToolKind.Select) { _selectedTransport = 0; HideHandles(); }
            TransportDef transport;
            if (tool == ToolKind.Transport && Runner.Sim.Blueprints.TryGetTransport(blueprintId, out transport))
                TransportCars = Mathf.Clamp(TransportCars, transport.MaxCars > 0 ? 1 : 0, transport.MaxCars);
            if (ToolChanged != null) ToolChanged();
        }

        /// <summary>Selects a transport picked outside the world, such as from the alert list, so it gets the extend handles too.</summary>
        public void SelectTransport(int transportId)
        {
            _extending = 0;
            _selectedTransport = transportId;
        }

        /// <summary>Selects a room as if it had been clicked: the inspector opens on it. Used by debug captures and by anything that points at a room.</summary>
        public void SelectRoom(int roomId)
        {
            _selectedTransport = 0;
            if (RoomSelected != null) RoomSelected(roomId);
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
                if (keys.escapeKey.wasPressedThisFrame) { if (_floorPicked != null) { CancelFloorPick(); return; } SetTool(ToolKind.Select); }
                if (Tool == ToolKind.Transport)
                {
                    if (keys.minusKey.wasPressedThisFrame) AdjustTransportCars(-1);
                    if (keys.equalsKey.wasPressedThisFrame) AdjustTransportCars(1);
                }
            }
            bool shift = keys != null && (keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed);

            if (_floorPicked != null)
            {
                int pickColumn, pickFloor;
                if (PointerInWorld && mouse.leftButton.wasPressedThisFrame && Rig.ScreenToCell(mouse.position.ReadValue(), out pickColumn, out pickFloor))
                {
                    Action<int> picked = _floorPicked;
                    _floorPicked = null; _floorPickCancelled = null;
                    picked(pickFloor);
                }
                return;
            }

            if (Tool == ToolKind.Select && UpdateExtendHandles(Runner.Sim, mouse)) return;

            // One room deep: every command is on row 0.
            const int row = 0;
            int column = 0, floor = 0;
            bool overWorld = Rig.ScreenToCell(mouse.position.ReadValue(), out column, out floor) && PointerInWorld;
            if (!overWorld && !_dragging)
            {
                HidePreview();
                if (Tool != ToolKind.Select) Status = "";
                return;
            }

            TowerSim sim = Runner.Sim;
            bool pressed = overWorld && mouse.leftButton.wasPressedThisFrame;
            bool released = mouse.leftButton.wasReleasedThisFrame;
            _pointerColumn = column;
            _pointerFloor = floor;
            // Another cell, or another press, and refusals are reported again.
            if (pressed || column != _quietColumn || floor != _quietFloor) _quiet = false;
            switch (Tool)
            {
                case ToolKind.Select:
                    HidePreview();
                    if (pressed) Select(sim, column, row, floor);
                    break;

                case ToolKind.Room:
                {
                    RoomDef def;
                    if (!sim.Blueprints.TryGetRoom(BlueprintId, out def)) { HidePreview(); break; }
                    int start = column, width = def.Width;
                    bool stretch = def.MaxWidth > 0;
                    if (stretch)
                    {
                        // A room that stretches (the lobby) is dragged out sideways on the floor the drag began on.
                        if (!_dragging && pressed) { _dragging = true; _dragColumn = column; _dragFloor = floor; }
                        if (_dragging)
                        {
                            floor = _dragFloor;
                            start = Mathf.Min(_dragColumn, column);
                            // A click without a drag builds the standard width.
                            width = column == _dragColumn ? def.Width : Mathf.Clamp(Mathf.Abs(column - _dragColumn) + 1, Mathf.Max(1, def.MinWidth), def.MaxWidth);
                            if (column < _dragColumn) start = _dragColumn - width + 1;
                        }
                    }
                    Command command = Command.PlaceRoom(BlueprintId, start, row, floor, 0, stretch ? width : 0);
                    string label = DisplayName(def.Id) + (stretch ? Loc.T("build.tiles_wide", width, (_dragging ? "" : Loc.T("build.drag_sideways_to_set_the_width"))) : "");
                    // Where floor is missing and an elevator stops on the level, the room lays its own floor out to it.
                    int laidStart, laidWidth, laidCells;
                    bool lays = sim.RoomFloorSpan(command, out laidStart, out laidWidth, out laidCells);
                    if (lays) label += Loc.T("build.with_of_new_floor", laidCells, (laidCells == 1 ? Loc.T("build.tile") : Loc.T("build.tiles")));
                    bool valid = Preview(sim, command, start, floor, width, 1, WorldSpace.FloorHeight * 0.85f, label, false);
                    if (valid || !_quiet) ShowDoors(def, start, floor, sim.WouldMirrorRoom(command));
                    if (valid && lays) ShowFloorPreview(laidStart, floor, laidWidth);
                    if (stretch)
                    {
                        if (_dragging && (released || !mouse.leftButton.isPressed))
                        {
                            _dragging = false;
                            if (valid) Place(command);
                        }
                    }
                    else if (valid && pressed) Place(command);
                    break;
                }

                case ToolKind.Transport:
                {
                    TransportDef def;
                    if (!sim.Blueprints.TryGetTransport(BlueprintId, out def)) { HidePreview(); break; }
                    // An elevator starts on the floor that is pressed and reaches as far up or down as the
                    // drag goes; released where it was pressed it is one floor tall. Stairs are always one flight up.
                    bool draggable = def.MaxFloorsSpanned > def.MinFloorsSpanned;
                    if (draggable && !_dragging && pressed) { _dragging = true; _dragColumn = column; _dragFloor = floor; }
                    int bottom = floor, top = floor + def.MinFloorsSpanned, at = column;
                    if (!draggable && def.Kind == TransportKind.Stairs)
                    {
                        // Over the landing of a flight that is already built, carry on from it: snap to its column so
                        // any cell of the landing continues the stairwell, whether it is stairs or an escalator.
                        for (int i = 0; i < sim.State.Transports.Count; i++)
                        {
                            TransportState t = sim.State.Transports[i];
                            if (t.Def.Kind != TransportKind.Stairs || t.Closing || t.Row != row) continue;
                            if (column < t.Column || column >= t.Column + t.Def.Width) continue;
                            if (t.TopFloor == floor || t.BottomFloor == floor + def.MinFloorsSpanned) { at = t.Column; break; }
                        }
                    }
                    if (_dragging)
                    {
                        at = _dragColumn;
                        bottom = Mathf.Min(_dragFloor, floor);
                        top = Mathf.Max(_dragFloor, floor);
                    }
                    Command command = Command.PlaceTransport(BlueprintId, at, row, bottom, top, TransportCars);
                    string label = DisplayName(def.Id) + (top > bottom ? Loc.T("build.floors_to", bottom, top) : Loc.T("build.floor", bottom)) +
                                   (def.MaxCars > 0 ? Loc.T("build.car_s", TransportCars) : "") + (draggable && !_dragging ? Loc.T("build.drag_up_or_down_for_more") : "");
                    int floors = top - bottom + 1;
                    bool valid = Preview(sim, command, at, bottom, def.Width, floors, WorldSpace.FloorHeight * floors, label, false);
                    if (draggable)
                    {
                        if (_dragging && (released || !mouse.leftButton.isPressed))
                        {
                            _dragging = false;
                            if (valid) Place(command);
                        }
                    }
                    else if (valid && pressed) Place(command);
                    break;
                }

                case ToolKind.Floor:
                case ToolKind.Demolish:
                {
                    bool demolish = Tool == ToolKind.Demolish;
                    int fillStart, fillWidth;
                    if (!demolish && shift && !_dragging)
                    {
                        // Quick fill: Shift and one click lays floor across the open space, out to the nearest floor on this level.
                        if (!sim.FloorFillSpan(column, row, floor, out fillStart, out fillWidth)) { fillStart = column; fillWidth = 1; }
                        Command fill = Command.PlaceFloor(fillStart, row, floor, fillWidth, 1);
                        bool fits = Preview(sim, fill, fillStart, floor, fillWidth, 1, 0.25f, Loc.T("build.fill_floor_on_level", fillWidth, (fillWidth == 1 ? Loc.T("build.tile") : Loc.T("build.tiles")), floor), false);
                        if (fits && pressed) Place(fill);
                        break;
                    }
                    if (!_dragging && pressed) { _dragging = true; _dragColumn = column; _dragFloor = floor; }
                    if (_dragging) floor = _dragFloor; // a drag stays on the floor it started on
                    int c0 = _dragging ? Mathf.Min(_dragColumn, column) : column;
                    int w = _dragging ? Mathf.Abs(column - _dragColumn) + 1 : 1;
                    Command command = demolish ? Command.Demolish(c0, row, floor, w, 1) : Command.PlaceFloor(c0, row, floor, w, 1);
                    bool valid = Preview(sim, command, c0, floor, w, 1, demolish ? WorldSpace.FloorHeight * 0.85f : 0.25f,
                        demolish ? Loc.T("build.demolish") : Loc.T("build.floor_on_level", w, (w == 1 ? Loc.T("build.tile") : Loc.T("build.tiles")), floor), demolish);
                    if (_dragging && (released || !mouse.leftButton.isPressed))
                    {
                        _dragging = false;
                        if (valid) Place(command);
                    }
                    break;
                }
            }
        }

        private void Place(Command command)
        {
            Runner.Enqueue(command);
            _quiet = true;
            _quietColumn = _pointerColumn;
            _quietFloor = _pointerFloor;
        }

        // ---- Extending a built elevator by dragging the handle above its top or below its bottom ----

        private static Vector3 HandlePosition(TransportState t, int floor, int direction)
        {
            // Just above the given top floor, or just below the given bottom floor, in front of everything.
            Vector3 p = WorldSpace.LayerCentre(t.Column, direction > 0 ? floor + 1 : floor, t.Def.Width, 0.35f, WorldSpace.OverlayZ);
            p.y += direction > 0 ? 0.08f : -0.35f - WorldSpace.SlabThickness - 0.08f;
            return p;
        }

        private GameObject Handle(ref GameObject handle)
        {
            if (handle == null) handle = WorldSpace.NewBox("Extend handle", transform, Vector3.zero, new Vector3(0.7f, 0.35f, 0.3f), HandleColour);
            return handle;
        }

        /// <summary>
        /// Shows the handles on the selected transport and runs the drag. Returns true while a handle
        /// owns the mouse, so the press that grabs it does not also select what is behind it.
        /// </summary>
        private bool UpdateExtendHandles(TowerSim sim, Mouse mouse)
        {
            TransportState t = _selectedTransport != 0 ? sim.FindTransport(_selectedTransport) : null;
            if (t == null || t.Closing || Rig.Camera == null || t.Def.MaxFloorsSpanned <= t.Def.MinFloorsSpanned)
            {
                _extending = 0;
                HideHandles();
                return false;
            }
            int limitUp = Mathf.Min(sim.Grid.MaxFloor, t.BottomFloor + t.Def.MaxFloorsSpanned);
            int limitDown = Mathf.Max(sim.Grid.MinFloor, t.TopFloor - t.Def.MaxFloorsSpanned);
            bool canUp = t.TopFloor < limitUp, canDown = t.BottomFloor > limitDown;
            Handle(ref _handleUp).SetActive(canUp);
            Handle(ref _handleDown).SetActive(canDown);
            _handleUp.transform.position = HandlePosition(t, t.TopFloor, 1);
            _handleDown.transform.position = HandlePosition(t, t.BottomFloor, -1);
            Vector2 pointer = mouse.position.ReadValue();

            if (_extending == 0)
            {
                bool nearUp = canUp && NearHandle(_handleUp, pointer), nearDown = canDown && NearHandle(_handleDown, pointer);
                bool near = nearUp || nearDown;
                if (near) Status = Loc.T("build.drag_the_handle_to_extend_now", (nearUp ? Loc.T("build.up") : Loc.T("build.down")), DisplayName(t.Def.Id), t.BottomFloor, t.TopFloor);
                else if (_handleHint) Status = "";
                _handleHint = near;
                if (!(near && mouse.leftButton.wasPressedThisFrame)) return false;
                _extending = nearUp ? 1 : -1;
            }

            // The floor under the pointer, kept within what the shaft can reach.
            int column, target;
            Rig.ScreenToCell(pointer, out column, out target);
            target = _extending > 0 ? Mathf.Clamp(target, t.TopFloor, limitUp) : Mathf.Clamp(target, limitDown, t.BottomFloor);

            bool valid = false;
            Command command = Command.ExtendTransport(t.Id, target);
            bool grows = _extending > 0 ? target > t.TopFloor : target < t.BottomFloor;
            if (grows)
            {
                int lo = _extending > 0 ? t.TopFloor + 1 : target, hi = _extending > 0 ? target : t.BottomFloor - 1;
                valid = Preview(sim, command, t.Column, lo, t.Def.Width, hi - lo + 1, WorldSpace.FloorHeight * (hi - lo + 1),
                    Loc.T("build.extend_to_floor", DisplayName(t.Def.Id), target), false);
                (_extending > 0 ? _handleUp : _handleDown).transform.position = HandlePosition(t, target, _extending);
            }
            else
            {
                HidePreview();
                Status = Loc.T("build.drag_to_extend_release_here_to", (_extending > 0 ? Loc.T("build.up") : Loc.T("build.down")));
            }

            if (mouse.leftButton.wasReleasedThisFrame || !mouse.leftButton.isPressed)
            {
                _extending = 0;
                HidePreview();
                Status = ""; // the offer is over; at full height no handle is left to replace it
                if (valid) Runner.Enqueue(command);
            }
            return true;
        }

        private bool NearHandle(GameObject handle, Vector2 pointer)
        {
            Vector3 onScreen = Rig.Camera.WorldToScreenPoint(handle.transform.position);
            return PointerInWorld && Vector2.Distance(pointer, new Vector2(onScreen.x, onScreen.y)) <= HandleGrabPixels;
        }

        private void HideHandles()
        {
            if (_handleUp != null) _handleUp.SetActive(false);
            if (_handleDown != null) _handleDown.SetActive(false);
        }

        private void Select(TowerSim sim, int column, int row, int floor)
        {
            _selectedTransport = 0;
            if (sim.Grid.InBounds(column, row, floor))
            {
                // Stairs and elevators stand in front of rooms, so they are picked first.
                TransportState transport = sim.TransportAt(column, row, floor);
                if (transport != null)
                {
                    _selectedTransport = transport.Id;
                    if (TransportSelected != null) TransportSelected(_selectedTransport);
                    return;
                }
                int cell = sim.Grid.Index(column, row, floor);
                if (sim.Grid.Kind[cell] == CellKind.Room) { if (RoomSelected != null) RoomSelected(sim.Grid.Owner[cell]); return; }
            }
            if (SelectionCleared != null) SelectionCleared();
        }

        /// <summary>Draws the footprint of a command in front of the tower, green if the simulation would accept it, and sets the status line.</summary>
        private bool Preview(TowerSim sim, Command command, int column, int floor, int width, int floors, float height, string label, bool demolish)
        {
            long cost;
            RejectReason reason = sim.Validate(command, out cost);
            bool valid = reason == RejectReason.None;
            Status = valid ? label + (cost != 0 ? Loc.T("build.cost", cost.ToString("N0")) : "") : Loc.T("build.cannot_be_done", label, ReasonText(reason, sim, floor + (floors > 1 ? floors - 1 : 0)));

            if (_preview == null) _preview = WorldSpace.NewBox("Placement preview", transform, Vector3.zero, Vector3.one, ValidColour);
            _preview.SetActive(true);
            if (_floorPreview != null) _floorPreview.SetActive(false);
            _preview.transform.position = WorldSpace.LayerCentre(column, floor, width, height, WorldSpace.OverlayZ);
            _preview.transform.localScale = new Vector3(width * WorldSpace.CellSize, height, 0.3f);
            WorldSpace.SetColour(_preview, !valid ? InvalidColour : demolish ? DemolishColour : ValidColour);

            if (_grid == null)
            {
                _grid = new GameObject("Placement grid").AddComponent<GridOverlay>();
                _grid.transform.SetParent(transform, false);
            }
            _grid.Show(column, floor, width, floors, sim.Grid.Columns, sim.Grid.MinFloor, sim.Grid.MaxFloor);
            HideDoors();
            if (!valid && _quiet)
            {
                Status = "";
                _preview.SetActive(false);
                _grid.Hide();
            }
            return valid;
        }

        /// <summary>Marks each door of the room being placed, on the front of the preview: where its people will step onto the floor.</summary>
        private void ShowDoors(RoomDef def, int column, int floor, bool mirrored)
        {
            int used = 0;
            for (int i = 0; i < def.Doors.Count; i++)
            {
                int doorColumn, doorRow, stepColumn, stepRow;
                Footprint.Door(def, 0, def.Doors[i], out doorColumn, out doorRow, out stepColumn, out stepRow, mirrored);
                Vector3 centre, size;
                WorldSpace.DoorMarker(column + doorColumn, floor, WorldSpace.OverlayZ - 0.2f, out centre, out size);
                GameObject door = DoorMark(used++);
                door.transform.position = centre;
                door.transform.localScale = size;
                WorldSpace.SetColour(door, DoorColour);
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

        private GameObject _floorPreview;

        /// <summary>Marks the run of floor a room will lay for itself, as a thin slab along the level.</summary>
        private void ShowFloorPreview(int column, int floor, int width)
        {
            if (_floorPreview == null) _floorPreview = WorldSpace.NewBox("Floor preview", transform, Vector3.zero, Vector3.one, ValidColour);
            _floorPreview.SetActive(true);
            _floorPreview.transform.position = WorldSpace.LayerCentre(column, floor, width, 0.25f, WorldSpace.OverlayZ);
            _floorPreview.transform.localScale = new Vector3(width * WorldSpace.CellSize, 0.25f, 0.3f);
        }

        private void HidePreview()
        {
            if (_floorPreview != null) _floorPreview.SetActive(false);
            if (_preview != null) _preview.SetActive(false);
            if (_grid != null) _grid.Hide();
            HideDoors();
        }

        /// <summary>As <see cref="ReasonText(RejectReason)"/>, naming the floor of the sky lobby that a refused floor needs.</summary>
        public static string ReasonText(RejectReason reason, TowerSim sim, int topFloor)
        {
            if (reason != RejectReason.NeedsSkyLobby) return ReasonText(reason);
            int needed = sim.SkyLobbyNeededFor(topFloor);
            return needed > 0 ? Loc.T("build.needs_a_sky_lobby_on_floor", needed) : ReasonText(reason);
        }

        public static string ReasonText(RejectReason reason)
        {
            switch (reason)
            {
                case RejectReason.None: return "";
                case RejectReason.UnknownBlueprint: return Loc.T("build.unknown_building_type");
                case RejectReason.OutOfBounds: return Loc.T("build.outside_the_building_plot");
                case RejectReason.CellsOccupied: return Loc.T("build.the_space_is_already_built_on");
                case RejectReason.Unsupported: return Loc.T("build.the_floors_below_do_not_reach");
                case RejectReason.WrongFloor: return Loc.T("build.not_allowed_on_this_floor");
                case RejectReason.InsufficientFunds: return Loc.T("build.not_enough_money");
                case RejectReason.NothingToDemolish: return Loc.T("build.nothing_here_to_demolish");
                case RejectReason.WouldRemoveSupport: return Loc.T("build.something_above_rests_on_this");
                case RejectReason.CellsInUse: return Loc.T("build.still_in_use");
                case RejectReason.InvalidSpan: return Loc.T("build.it_cannot_span_these_floors");
                case RejectReason.InvalidCarCount: return Loc.T("build.wrong_number_of_cars");
                case RejectReason.InvalidRotation: return Loc.T("build.it_cannot_face_that_way");
                case RejectReason.NoFloor: return Loc.T("build.there_is_no_floor_here_build");
                case RejectReason.UnknownTarget: return Loc.T("build.it_is_no_longer_there");
                case RejectReason.BlocksDoor: return Loc.T("build.a_rooms_door_would_be_behind");
                case RejectReason.InvalidValue: return Loc.T("build.it_cannot_be_that_size");
                case RejectReason.Locked: return Loc.T("build.it_needs_research_first_see_the");
                case RejectReason.NotEnoughResearch: return Loc.T("build.not_enough_research_points");
                case RejectReason.ConditionNotMet: return Loc.T("build.the_tower_has_not_reached_what");
                case RejectReason.TooMany: return Loc.T("build.the_tower_already_has_as_many");
                case RejectReason.VaultFull: return Loc.T("build.the_vaults_are_full");
                case RejectReason.CreditLimit: return Loc.T("build.over_the_credit_limit");
                case RejectReason.BondLimit: return Loc.T("build.over_the_bond_limit");
                case RejectReason.Receivership: return Loc.T("build.the_tower_is_in_receivership_and");
                case RejectReason.TowerClosed: return Loc.T("build.the_tower_is_closed_its_lender");
                case RejectReason.NeedsOutsideEdge: return Loc.T("build.it_must_stand_at_an_end");
                case RejectReason.ClosesOutsideEdge: return Loc.T("build.floor_here_would_wall_in_a");
                case RejectReason.NeedsSkyLobby: return Loc.T("build.needs_a_sky_lobby_on_the");
                default: return reason.ToString();
            }
        }

        /// <summary>The name of a room or transport as the player reads it, from the text table: "room.office_small" gives "Office small".</summary>
        public static string DisplayName(string id)
        {
            return string.IsNullOrEmpty(id) ? "" : Loc.T(id + ".name");
        }
    }
}
