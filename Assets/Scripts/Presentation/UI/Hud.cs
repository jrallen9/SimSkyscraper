using System.Collections.Generic;
using System.Text;
using Game.Presentation.Controllers;
using Game.Presentation.Views;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Greybox HUD built in code with UI Toolkit: balance, date and time, speed, build tools, a
    /// status line, and an inspector with the satisfaction breakdown. Text is refreshed from a
    /// snapshot after ticks, never polled per frame from simulation systems.
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        public UIDocument Document;
        public SimulationRunner Runner;
        public PlacementTool Tool;
        public CameraRig Rig;
        public TowerView View;
        public WorldBootstrap World;

        private Label _balance, _clock, _demand, _floor, _status, _inspector, _toolHint;
        private VisualElement _inspectorPanel;
        private readonly List<Button> _speedButtons = new List<Button>();
        private readonly int[] _speeds = { 0, 1, 2, 4, 8 };
        private int _selectedRoom, _selectedTransport;
        private Button _extendButton, _addCarButton;
        private readonly StringBuilder _text = new StringBuilder(512);
        private string _lastStatus = "";

        private static readonly Color Panel = new Color(0.08f, 0.09f, 0.12f, 0.88f);
        private static readonly Color Active = new Color(0.25f, 0.45f, 0.75f, 1f);
        private static readonly Color Idle = new Color(0.2f, 0.22f, 0.27f, 1f);

        public void Build()
        {
            VisualElement root = Document.rootVisualElement;
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            root.style.flexGrow = 1;

            VisualElement top = Bar(root);
            top.style.flexDirection = FlexDirection.Row;
            top.style.alignItems = Align.Center;
            _balance = Text(top, "Balance");
            _clock = Text(top, "Day");
            _demand = Text(top, "");
            for (int i = 0; i < _speeds.Length; i++)
            {
                int speed = _speeds[i];
                _speedButtons.Add(NewButton(top, speed == 0 ? "Pause" : speed + "x", () => Runner.SetSpeed(speed)));
            }
            NewButton(top, "Floor -", () => Rig.SetFloor(Rig.SelectedFloor - 1));
            _floor = Text(top, "Floor 0");
            NewButton(top, "Floor +", () => Rig.SetFloor(Rig.SelectedFloor + 1));
            NewButton(top, "Turn", () => Rig.Rotate(1));
            NewButton(top, "Waits", () => View.WaitOverlay = !View.WaitOverlay);
            NewButton(top, "Save", () => Flash(World.QuickSave()));
            NewButton(top, "Load", () => Flash(World.QuickLoad()));
            NewButton(top, "Rebuild view", () => View.Rebuild());

            var middle = new VisualElement();
            middle.pickingMode = PickingMode.Ignore;
            middle.style.flexGrow = 1;
            middle.style.flexDirection = FlexDirection.Row;
            middle.style.justifyContent = Justify.SpaceBetween;
            root.Add(middle);

            var tools = new VisualElement();
            tools.style.backgroundColor = Panel;
            tools.style.paddingLeft = tools.style.paddingRight = tools.style.paddingTop = tools.style.paddingBottom = 6;
            tools.style.alignSelf = Align.FlexStart;
            tools.style.width = 240;
            middle.Add(tools);
            NewButton(tools, "Select / inspect", () => Tool.SetTool(ToolKind.Select));
            NewButton(tools, "Floor (drag)  " + Runner.Sim.Balance.FloorBuildCost.ToString("N0") + " a tile", () => Tool.SetTool(ToolKind.Floor));
            NewButton(tools, "Corridor (drag)", () => Tool.SetTool(ToolKind.Corridor));
            BlueprintDatabase blueprints = Runner.Sim.Blueprints;
            for (int i = 0; i < blueprints.Rooms.Count; i++)
            {
                RoomDef def = blueprints.Rooms[i];
                NewButton(tools, PlacementTool.DisplayName(def.Id) + "  " + def.BuildCost.ToString("N0"), () => Tool.SetTool(ToolKind.Room, def.Id));
            }
            for (int i = 0; i < blueprints.Transports.Count; i++)
            {
                TransportDef def = blueprints.Transports[i];
                NewButton(tools, PlacementTool.DisplayName(def.Id), () => Tool.SetTool(ToolKind.Transport, def.Id));
            }
            NewButton(tools, "Demolish (drag)", () => Tool.SetTool(ToolKind.Demolish));
            _toolHint = Text(tools, "");
            _toolHint.style.whiteSpace = WhiteSpace.Normal;
            _toolHint.style.fontSize = 11;

            _inspectorPanel = new VisualElement();
            _inspectorPanel.style.backgroundColor = Panel;
            _inspectorPanel.style.paddingLeft = _inspectorPanel.style.paddingRight = 8;
            _inspectorPanel.style.paddingTop = _inspectorPanel.style.paddingBottom = 6;
            _inspectorPanel.style.alignSelf = Align.FlexStart;
            _inspectorPanel.style.width = 300;
            _inspectorPanel.style.display = DisplayStyle.None;
            middle.Add(_inspectorPanel);
            _inspector = Text(_inspectorPanel, "");
            _inspector.style.whiteSpace = WhiteSpace.Normal;
            _extendButton = NewButton(_inspectorPanel, "", () => { if (_selectedTransport != 0) Runner.Enqueue(Command.ExtendTransport(_selectedTransport, ExtendTarget())); });
            _addCarButton = NewButton(_inspectorPanel, "", () => { if (_selectedTransport != 0) Runner.Enqueue(Command.AddTransportCars(_selectedTransport, 1)); });

            VisualElement bottom = Bar(root);
            _status = Text(bottom, "");

            Runner.StateChanged += Refresh;
            Runner.SpeedChanged += OnSpeedChanged;
            Rig.FloorChanged += OnFloorChanged;
            Tool.ToolChanged += RefreshToolHint;
            Tool.RoomSelected += id => { _selectedRoom = id; _selectedTransport = 0; RefreshInspector(); };
            Tool.TransportSelected += id => { _selectedTransport = id; _selectedRoom = 0; RefreshInspector(); };
            Tool.SelectionCleared += () => { _selectedRoom = 0; _selectedTransport = 0; RefreshInspector(); };

            OnSpeedChanged(Runner.Speed);
            OnFloorChanged(Rig.SelectedFloor);
            RefreshToolHint();
            Refresh();
        }

        private static VisualElement Bar(VisualElement parent)
        {
            var bar = new VisualElement();
            bar.style.backgroundColor = Panel;
            bar.style.paddingLeft = bar.style.paddingRight = 8;
            bar.style.paddingTop = bar.style.paddingBottom = 4;
            bar.style.flexShrink = 0;
            parent.Add(bar);
            return bar;
        }

        private static Label Text(VisualElement parent, string text)
        {
            var label = new Label(text);
            label.style.color = Color.white;
            label.style.marginRight = 14;
            label.style.fontSize = 13;
            parent.Add(label);
            return label;
        }

        private static Button NewButton(VisualElement parent, string text, System.Action onClick)
        {
            var button = new Button(onClick) { text = text };
            button.style.backgroundColor = Idle;
            button.style.color = Color.white;
            button.style.marginRight = 4;
            button.style.marginBottom = 3;
            button.style.unityTextAlign = TextAnchor.MiddleLeft;
            button.style.whiteSpace = WhiteSpace.Normal;
            button.style.overflow = Overflow.Hidden;
            parent.Add(button);
            return button;
        }

        private void Update()
        {
            // Keep world input off while the pointer is over a panel.
            bool inWorld = true;
            Mouse mouse = Mouse.current;
            IPanel panel = Document != null ? Document.rootVisualElement.panel : null;
            if (mouse != null && panel != null)
            {
                Vector2 p = mouse.position.ReadValue();
                Vector2 panelPoint = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(p.x, Screen.height - p.y));
                inWorld = panel.Pick(panelPoint) == null;
            }
            Tool.PointerInWorld = inWorld;
            Rig.PointerInWorld = inWorld;

            Keyboard keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.spaceKey.wasPressedThisFrame) Runner.SetSpeed(Runner.Speed == 0 ? 1 : 0);
                if (keys.digit1Key.wasPressedThisFrame) Runner.SetSpeed(1);
                if (keys.digit2Key.wasPressedThisFrame) Runner.SetSpeed(2);
                if (keys.digit3Key.wasPressedThisFrame) Runner.SetSpeed(4);
                if (keys.digit4Key.wasPressedThisFrame) Runner.SetSpeed(8);
                if (keys.oKey.wasPressedThisFrame) View.WaitOverlay = !View.WaitOverlay;
            }

            // The status line follows the mouse, so it is the one text compared per frame.
            if (_status != null && Tool.Status != _lastStatus && _flashFrames <= 0)
            {
                _lastStatus = Tool.Status;
                _status.text = _lastStatus;
            }
            if (_flashFrames > 0) _flashFrames--;
        }

        private int _flashFrames;

        private void Flash(string message)
        {
            _status.text = message;
            _lastStatus = message;
            _flashFrames = 180;
        }

        private void OnSpeedChanged(int speed)
        {
            for (int i = 0; i < _speedButtons.Count; i++) _speedButtons[i].style.backgroundColor = _speeds[i] == speed ? Active : Idle;
        }

        private void OnFloorChanged(int floor)
        {
            _floor.text = "Floor " + floor;
        }

        private void RefreshToolHint()
        {
            switch (Tool.Tool)
            {
                case ToolKind.Room: _toolHint.text = "Click to place. T turns it. The yellow post is the door; the tile in front of it turns cyan when it meets a corridor."; break;
                case ToolKind.Transport: _toolHint.text = "Needs floor on every level it serves: build at least two floors first. Reaches up to " + Tool.TransportFloors + " floors from the selected floor ([ and ]), or as high as floor is built. Cars: " + Tool.TransportCars + " (- and =)."; break;
                case ToolKind.Floor: _toolHint.text = "Drag out floor first. Rooms, corridors, stairs and elevators can only go on floor. An upper floor needs floor beneath it. Outer walls follow the edge."; break;
                case ToolKind.Corridor: _toolHint.text = "Drag out a rectangle of corridor."; break;
                case ToolKind.Demolish: _toolHint.text = "Drag over what to remove. Bare floor goes only when nothing stands on it or above it."; break;
                default: _toolHint.text = "Click an elevator or stairs, then drag the green handle above its top to extend it over built floors. Click a room or elevator to inspect it. WASD pans, wheel zooms, Q and E turn, R and F change floor, Space pauses."; break;
            }
        }

        /// <summary>Once-per-tick snapshot of the numbers on screen.</summary>
        private void Refresh()
        {
            TowerSim sim = Runner.Sim;
            if (sim == null || _balance == null) return;
            long tick = sim.State.Clock.Tick;
            _balance.text = "Balance " + sim.State.Economy.Balance.ToString("N0");
            _clock.text = "Day " + (GameClock.Day(tick) + 1) + "  " + GameClock.Hour(tick).ToString("00") + ":" + GameClock.Minute(tick).ToString("00") +
                          (sim.CurrentDayType == DayType.WorkDay ? "  work day" : "  rest day");
            DemandState demand = sim.State.Demand;
            _demand.text = "Demand  homes " + demand.Residential.ToString("+0.00;-0.00") + "  shops " + demand.Commercial.ToString("+0.00;-0.00") +
                           "  offices " + demand.Workplace.ToString("+0.00;-0.00");
            RefreshInspector();
        }

        private void RefreshInspector()
        {
            TowerSim sim = Runner.Sim;
            if (sim == null || _inspector == null) return;
            _text.Length = 0;
            RoomState room = _selectedRoom != 0 ? sim.FindRoom(_selectedRoom) : null;
            TransportState transport = _selectedTransport != 0 ? sim.FindTransport(_selectedTransport) : null;
            if (room != null) DescribeRoom(sim, room);
            else if (transport != null) DescribeTransport(transport);
            _inspectorPanel.style.display = _text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _inspector.text = _text.ToString();
            RefreshTransportButtons(sim, room == null ? transport : null);
        }

        private int ExtendTarget()
        {
            TransportState transport = Runner.Sim.FindTransport(_selectedTransport);
            return transport != null ? transport.TopFloor + 1 : 0;
        }

        /// <summary>Upgrade buttons for the selected transport: one floor higher, one more car. Greyed out with the reason when refused.</summary>
        private void RefreshTransportButtons(TowerSim sim, TransportState transport)
        {
            bool show = transport != null && !transport.Closing;
            _extendButton.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            _addCarButton.style.display = show && transport.Def.Kind == TransportKind.Elevator ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;
            long cost;
            RejectReason reason = sim.Validate(Command.ExtendTransport(transport.Id, transport.TopFloor + 1), out cost);
            _extendButton.SetEnabled(reason == RejectReason.None);
            _extendButton.text = reason == RejectReason.None ? "Extend up one floor  " + cost.ToString("N0")
                : reason == RejectReason.InvalidSpan ? "At its greatest height"
                : "Cannot extend: " + PlacementTool.ReasonText(reason);
            reason = sim.Validate(Command.AddTransportCars(transport.Id, 1), out cost);
            _addCarButton.SetEnabled(reason == RejectReason.None);
            _addCarButton.text = reason == RejectReason.None ? "Add a car  " + cost.ToString("N0")
                : reason == RejectReason.InvalidCarCount ? "Has all " + transport.Def.MaxCars + " cars"
                : "Cannot add a car: " + PlacementTool.ReasonText(reason);
        }

        private void DescribeRoom(TowerSim sim, RoomState room)
        {
            RoomDef def = room.Def;
            _text.Append(PlacementTool.DisplayName(def.Id)).Append("  (floor ").Append(room.Floor).Append(")\n");
            if (def.Category == RoomCategory.Entrance) { _text.Append("Entrance. People arrive and leave here."); return; }
            _text.Append(room.Occupancy == OccupancyState.Occupied ? "Occupied" : room.Occupancy == OccupancyState.MovingOut ? "Tenant is moving out" : "Vacant");
            if (!room.Reachable) _text.Append("  NOT REACHABLE from an entrance");
            _text.Append('\n');
            if (room.Occupancy != OccupancyState.Vacant)
            {
                _text.Append("People ").Append(room.OccupantCount).Append(": in ").Append(room.Present).Append(", outside ").Append(room.Outside)
                     .Append(", visiting ").Append(room.AtVisit).Append('\n');
                long rent = SimMath.RoundMoney((double)def.BaseRent * sim.State.Economy.RentSliders[(int)def.Category]);
                _text.Append("Rent per day ").Append(rent.ToString("N0")).Append('\n');
                _text.Append("Satisfaction ").Append(Percent(room.Satisfaction)).Append('\n');
                if (room.WarningActive) _text.Append("WARNING: tenant is thinking of leaving\n");
                if (room.Grievance > 0f) _text.Append("Grievance ").Append(room.Grievance.ToString("0.0")).Append(" of ").Append(sim.Balance.MoveOutGraceDays.ToString("0.0")).Append(" days\n");
                if (room.HasTripStats) _text.Append("Average trip ").Append(room.AvgTripTicks.ToString("0")).Append(" min, failed ").Append(Percent(room.FailedTripShare)).Append('\n');
            }
            else
            {
                _text.Append(room.Reachable ? "To let: a tenant can move in at any hour, sooner when demand is high\n" : "Cannot be let until its door connects to an entrance\n");
            }
            if (def.VisitorCapacity > 0) _text.Append("Visitors now ").Append(room.Visitors).Append(", visits today ").Append(room.VisitsToday).Append('\n');

            if (room.LastBreakdown.Count > 0)
            {
                _text.Append(room.Occupancy == OccupancyState.Vacant ? "\nWhy the last tenant left:\n" : "\nWhat shapes satisfaction:\n");
                float sum = 0f;
                for (int i = 0; i < room.LastBreakdown.Count; i++) sum += room.LastBreakdown[i].Weight;
                for (int i = 0; i < room.LastBreakdown.Count; i++)
                {
                    FactorEntry entry = room.LastBreakdown[i];
                    float cost = sum > 0f ? entry.Weight * (entry.Value - 1f) / sum : 0f;
                    _text.Append("  ").Append(FactorName(entry.Factor)).Append(": ").Append(Percent(entry.Value))
                         .Append("  (").Append((cost * 100f).ToString("0")).Append(" points)");
                    if (entry.Factor == room.TopFactor) _text.Append("  biggest problem");
                    _text.Append('\n');
                }
            }
            else if (room.TopFactor == FactorId.Evicted) _text.Append("\nThe last tenant was evicted for demolition.\n");
        }

        private void DescribeTransport(TransportState transport)
        {
            _text.Append(PlacementTool.DisplayName(transport.Def.Id)).Append("  floors ").Append(transport.BottomFloor).Append(" to ").Append(transport.TopFloor).Append('\n');
            if (transport.Closing) _text.Append("Closing: no new riders\n");
            if (transport.Cars.Count > 0) _text.Append("Cars ").Append(transport.Cars.Count).Append(" of ").Append(transport.Def.MaxCars).Append('\n');
            if (!transport.Closing) _text.Append("To extend it, drag the green handle above its top floor upward, or use the button.\n");
            int waiting = 0; float worst = 0f; int worstFloor = transport.BottomFloor;
            for (int i = 0; i < transport.Queues.Count; i++)
            {
                QueueState queue = transport.Queues[i];
                waiting += queue.People;
                if (queue.WaitEma > worst) { worst = queue.WaitEma; worstFloor = queue.Floor; }
            }
            _text.Append("People waiting ").Append(waiting).Append('\n');
            _text.Append("Longest measured wait ").Append(worst.ToString("0")).Append(" min (floor ").Append(worstFloor).Append(")\n");
        }

        private static string Percent(float value) { return (value * 100f).ToString("0") + "%"; }

        private static string FactorName(FactorId factor)
        {
            switch (factor)
            {
                case FactorId.Trip: return "Getting around";
                case FactorId.Rent: return "Rent";
                case FactorId.Staff: return "Staff turning up";
                case FactorId.Customer: return "Customers";
                case FactorId.Evicted: return "Evicted";
                default: return factor.ToString();
            }
        }
    }
}
