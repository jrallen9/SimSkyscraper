using System.Collections.Generic;
using System.Text;
using Game.Presentation.Controllers;
using Game.Presentation.Views;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Tower;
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
    public sealed partial class Hud : MonoBehaviour
    {
        public UIDocument Document;
        public SimulationRunner Runner;
        public PlacementTool Tool;
        public CameraRig Rig;
        public TowerView View;
        public WorldBootstrap World;

        private StatGrid _bizGrid;
        private StatTable _residentTable, _wantsTable;
        private Label _inspectorTail;
        /// <summary>Where in the inspector text the business grid goes; -1 when the room has none.</summary>
        private int _bizSplit = -1;
        private Label _balance, _clock, _demand, _visitors, _status, _inspector, _toolHint;
        private VisualElement _inspectorPanel;
        private readonly List<Button> _speedButtons = new List<Button>();
        private readonly int[] _speeds = SimulationRunner.AvailableSpeeds;
        private int _selectedRoom, _selectedTransport;
        private Button _extendButton, _extendDownButton, _addCarButton;

        /// <summary>One row of the alert list: where to look, and what to select when it is clicked.</summary>
        private struct Alert { public string Text; public int Column; public int Floor; public int RoomId; public int TransportId; }
        private const int MaxAlertRows = 6;
        private VisualElement _alertPanel;
        private Label _alertSummary;
        private readonly List<Button> _alertRows = new List<Button>();
        private readonly List<Alert> _alerts = new List<Alert>();
        private long _alertsTick = -1;
        private readonly StringBuilder _text = new StringBuilder(512);
        private string _lastStatus = "";

        private static readonly Color Panel = new Color(0.08f, 0.09f, 0.12f, 0.88f);
        /// <summary>Windows the player reads (budget, demand, debug): solid, so the tower does not show through the text and charts.</summary>
        private static readonly Color Window = new Color(0.09f, 0.10f, 0.13f, 1f);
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
            top.style.flexWrap = Wrap.Wrap; // the bar holds many buttons; on a narrow window they wrap instead of vanishing
            _balance = Text(top, "Balance");
            _clock = Text(top, "Day");
            _demand = Text(top, "");
            _demand.tooltip = "Click to see why demand is what it is";
            _demand.RegisterCallback<ClickEvent>(e => ToggleDemand());
            for (int i = 0; i < _speeds.Length; i++)
            {
                int speed = _speeds[i];
                _speedButtons.Add(NewButton(top, speed == 0 ? "Pause" : speed + "x", () => Runner.SetSpeed(speed)));
            }
            NewButton(top, "Waits", () => View.WaitOverlay = !View.WaitOverlay);
            NewButton(top, "Save", () => { string saved; if (World.TryQuickSave(out saved)) _unsaved.MarkSaved(Runner.Sim); Flash(saved); });
            // Quick save stays one click. "Saves" lists every saved tower, to load, delete or save under a name.
            NewButton(top, "Saves", () => ToggleSaves());
            NewButton(top, "Budget", () => ToggleBudget());
            NewButton(top, "Research", () => ToggleResearch());
            NewButton(top, "Estate", () => ToggleEstate());
            NewButton(top, "Investments", () => ToggleInvestments());
            NewButton(top, "New game", () => ToggleNewGame());
            // Shown only while a scenario is played: goals met and days left; click for the goals window.
            _goalsButton = NewButton(top, "", () => ToggleGoals());
            _goalsButton.style.display = DisplayStyle.None;
            NewButton(top, "Test towers", () => _sampleMenu.style.display = _sampleMenu.style.display == DisplayStyle.None ? DisplayStyle.Flex : DisplayStyle.None);
            NewButton(top, "Rebuild view", () => View.Rebuild());
            // Leave: light red with a cross. It opens a menu that says whether anything is unsaved and offers
            // Exit to Menu, Save and Main Menu, and Save and Exit Game, so a stray click cannot throw away a tower.
            _quitButton = NewButton(top, QuitSymbol, OpenLeave);
            _quitButton.tooltip = "Leave this tower: the menu or the desktop";
            _quitButton.style.backgroundColor = QuitColour;
            _quitButton.style.color = new Color(0.25f, 0.05f, 0.05f);
            _quitButton.style.unityFontStyleAndWeight = FontStyle.Bold;
            _quitButton.style.unityTextAlign = TextAnchor.MiddleCenter;
            _quitButton.style.fontSize = 15;
            _quitButton.style.minWidth = 30;
            // Last in the bar: its length changes through the day, and nothing should move when it does.
            _visitors = Text(top, "");
            _visitors.style.marginLeft = 10;

            // A small menu under the bar, shown by the Test towers button: ready-made towers to try a build on.
            _sampleMenu = new VisualElement();
            _sampleMenu.style.position = Position.Absolute;
            _sampleMenu.style.top = 52;
            _sampleMenu.style.left = 250;
            _sampleMenu.style.backgroundColor = Panel;
            _sampleMenu.style.paddingLeft = _sampleMenu.style.paddingRight = _sampleMenu.style.paddingTop = _sampleMenu.style.paddingBottom = 6;
            _sampleMenu.style.display = DisplayStyle.None;
            Text(_sampleMenu, "Replace the tower with a ready-made one:").style.fontSize = 11;
            NewButton(_sampleMenu, "Small test tower (6 floors)", () => LoadSample(SampleTower.Small));
            NewButton(_sampleMenu, "Large test tower (35 floors)", () => LoadSample(SampleTower.Large));
            NewButton(_sampleMenu, "Benchmark tower (61 floors)", () => LoadSample(SampleTower.Benchmark));
            root.Add(_sampleMenu);

            BuildBudget(root);
            BuildDemandPanel(root);
            BuildResearchPanel(root);
            BuildEstatePanel(root);
            BuildInvestmentsPanel(root);
            BuildScenarioPanels(root);
            BuildSavesPanel(root);
            BuildDebugPanel(root);
            BuildTooltip(root);

            var middle = new VisualElement();
            middle.pickingMode = PickingMode.Ignore;
            middle.style.flexGrow = 1;
            middle.style.flexDirection = FlexDirection.Row;
            middle.style.justifyContent = Justify.SpaceBetween;
            root.Add(middle);

            BuildPalette(middle);

            // Right column: the inspector.
            var right = new VisualElement();
            right.pickingMode = PickingMode.Ignore;
            right.style.alignSelf = Align.FlexStart;
            right.style.width = 300;
            middle.Add(right);

            _alertPanel = new VisualElement();
            _alertPanel.style.backgroundColor = Panel;
            _alertPanel.style.paddingLeft = _alertPanel.style.paddingRight = 8;
            _alertPanel.style.paddingTop = _alertPanel.style.paddingBottom = 6;
            // Alerts float along the bottom, out of the flow, so they never push the inspector up or down
            // while the player is reaching for its buttons. Their right edge stops just left of the overlay
            // legend (400 wide, right of the palette's ~250 px even at 1280 wide), so no panel covers another.
            _alertPanel.style.position = Position.Absolute;
            _alertPanel.style.bottom = 8;
            _alertPanel.style.right = OverlayIconRight + 400f + 12f;
            _alertPanel.style.width = 340;
            _alertPanel.style.display = DisplayStyle.None;
            root.Add(_alertPanel);
            _alertSummary = Text(_alertPanel, "");
            _alertSummary.style.whiteSpace = WhiteSpace.Normal;
            _alertSummary.style.color = new Color(1f, 0.85f, 0.35f, 1f);
            _alertRows.Clear();
            for (int i = 0; i < MaxAlertRows; i++)
            {
                int row = i;
                Button button = NewButton(_alertPanel, "", () => OpenAlert(row));
                button.style.fontSize = 11;
                _alertRows.Add(button);
            }
            _alertsTick = -1;

            _inspectorPanel = new VisualElement();
            _inspectorPanel.style.backgroundColor = Panel;
            _inspectorPanel.style.paddingLeft = _inspectorPanel.style.paddingRight = 8;
            _inspectorPanel.style.paddingTop = _inspectorPanel.style.paddingBottom = 6;
            _inspectorPanel.style.alignSelf = Align.FlexStart;
            _inspectorPanel.style.width = 300;
            _inspectorPanel.style.display = DisplayStyle.None;
            right.Add(_inspectorPanel);
            // The business grid makes a room's details tall; the body scrolls instead of running off the screen.
            var inspectorBody = new ScrollView();
            inspectorBody.style.maxHeight = 620;
            _inspectorPanel.Add(inspectorBody);
            _inspector = Text(inspectorBody, "");
            _inspector.style.whiteSpace = WhiteSpace.Normal;
            _bizGrid = new StatGrid(inspectorBody, 4);
            // A home's residents (Formulas.md 58): one row per worker type, then what each type wants of the home.
            _residentTable = new StatTable(inspectorBody, 4, 2.4f, 1f, 1f, 1f);
            _wantsTable = new StatTable(inspectorBody, 8, 2f, 1f, 1f, 1f, 1.35f);
            _inspectorTail = Text(inspectorBody, "");
            _inspectorTail.style.whiteSpace = WhiteSpace.Normal;
            _extendButton = NewButton(inspectorBody, "", () => { if (_selectedTransport != 0) Runner.Enqueue(Command.ExtendTransport(_selectedTransport, ExtendTarget())); });
            _extendDownButton = NewButton(inspectorBody, "", () => { TransportState t = Runner.Sim.FindTransport(_selectedTransport); if (t != null) Runner.Enqueue(Command.ExtendTransport(t.Id, t.BottomFloor - 1)); });
            _addCarButton = NewButton(inspectorBody, "", () => { if (_selectedTransport != 0) Runner.Enqueue(Command.AddTransportCars(_selectedTransport, 1)); });
            BuildScheduleBox(inspectorBody);

            VisualElement bottom = Bar(root);
            _status = Text(bottom, "");
            BuildOverlay(root);
            BuildMinimap(root);
            BuildTitle(root);

            Runner.StateChanged += Refresh;
            Runner.SpeedChanged += OnSpeedChanged;
            Tool.ToolChanged += RefreshToolHint;
            Tool.ToolChanged += RefreshPalette;
            Tool.RoomSelected += id => { _selectedRoom = id; _selectedTransport = 0; RefreshInspector(); };
            Tool.TransportSelected += id => { _selectedTransport = id; _selectedRoom = 0; RefreshInspector(); };
            Tool.SelectionCleared += () => { _selectedRoom = 0; _selectedTransport = 0; RefreshInspector(); };

            OnSpeedChanged(Runner.Speed);
            RefreshToolHint();
            RefreshPalette();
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

        private const string QuitSymbol = "\u00D7";
        private static readonly Color QuitColour = new Color(0.96f, 0.62f, 0.62f);
        private Button _quitButton;

        private readonly List<HoldingDef> _inspectorShown = new List<HoldingDef>();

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
            UpdateMinimap();
            Tool.PointerInWorld = inWorld;
            Rig.PointerInWorld = inWorld;

            Keyboard keys = Keyboard.current;
            // The title screen and the leave menu take the keyboard: none of the game's keys act under them.
            if (keys != null && !UpdateMenuKeys(keys))
            {
                if (keys.escapeKey.wasPressedThisFrame && _budget != null && _budget.style.display != DisplayStyle.None) ToggleBudget();
                if (keys.escapeKey.wasPressedThisFrame && DemandPanelOpen) ToggleDemand();
                if (keys.escapeKey.wasPressedThisFrame && ResearchPanelOpen) ToggleResearch();
                if (keys.escapeKey.wasPressedThisFrame && EstatePanelOpen) ToggleEstate();
                if (keys.escapeKey.wasPressedThisFrame && InvestmentsPanelOpen) ToggleInvestments();
                if (keys.escapeKey.wasPressedThisFrame && NewGameOpen) ToggleNewGame();
                if (keys.escapeKey.wasPressedThisFrame && GoalsOpen) ToggleGoals();
                UpdateDebugKeys(keys);
                if (keys.escapeKey.wasPressedThisFrame) EscapeClosesSchedule();
                if (keys.spaceKey.wasPressedThisFrame) Runner.SetSpeed(Runner.Speed == 0 ? 1 : 0);
                HandlePaletteKeys(keys);
                bool shiftHeld = keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed;
                if (!shiftHeld) {
                if (keys.digit1Key.wasPressedThisFrame) Runner.SetSpeed(1);
                if (keys.digit2Key.wasPressedThisFrame) Runner.SetSpeed(2);
                if (keys.digit3Key.wasPressedThisFrame) Runner.SetSpeed(4);
                if (keys.digit4Key.wasPressedThisFrame) Runner.SetSpeed(8);
                if (keys.digit5Key.wasPressedThisFrame) Runner.SetSpeed(16);
                if (keys.digit6Key.wasPressedThisFrame) Runner.SetSpeed(32);
                }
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
        private VisualElement _sampleMenu;

        private void LoadSample(SampleTower kind)
        {
            _sampleMenu.style.display = DisplayStyle.None;
            Flash(World.LoadSample(kind));
        }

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

        private void RefreshToolHint()
        {
            switch (Tool.Tool)
            {
                case ToolKind.Room: _toolHint.text = "Click on built floor to place. A lobby can be dragged sideways to any width. An elevator opens at ground level only where it stands in a lobby. The mark on the front is the door. People walk along the floor in front of the rooms."; break;
                case ToolKind.Transport: _toolHint.text = "Elevator: click for one floor, or press and drag up or down for more. It lays its own floor tile on each level and can go in front of a room, but not in front of a door. Later, select it and drag the green handles to extend it, down into the basement too. Stairs are one flight; put the next flight on top to make a stairwell. Cars: " + Tool.TransportCars + " (- and =)."; break;
                case ToolKind.Floor: _toolHint.text = "Drag sideways to lay floor on the level under the mouse. Hold Shift and click to fill the open space out to the nearest floor. A floor can reach 4 tiles past the floor below, then 3, 2 and 1 on the levels above that. Basements go down to level -10."; break;
                case ToolKind.Demolish: _toolHint.text = "Click takes what is in front: stairs or an elevator first, then the room behind. Drag to take everything in a stretch. Bare floor goes only when nothing stands on it and no floor above leans on it."; break;
                default: _toolHint.text = "Click an elevator, then drag the green handle above or below it to extend it. Click a room or elevator to inspect it. WASD or right-drag pans, wheel zooms, Space pauses. People waiting for an elevator stand in line beside it: going up on its left, going down on its right."; break;
            }
        }

        /// <summary>Once-per-tick snapshot of the numbers on screen.</summary>
        private void Refresh()
        {
            TowerSim sim = Runner.Sim;
            if (sim == null || _balance == null) return;
            _unsaved.Unsaved(sim); // a new or loaded game is noted here as the saved state
            RefreshPaletteLocks();
            if (_budget != null && _budget.style.display != DisplayStyle.None) RefreshBudget(sim);
            if (DemandPanelOpen) RefreshDemand(sim);
            if (ResearchPanelOpen) RefreshResearch(sim);
            if (EstatePanelOpen) RefreshEstate(sim);
            if (InvestmentsPanelOpen) RefreshInvestments(sim);
            RefreshScenario(sim);
            if (DebugOpen) RefreshDebug(sim);
            long tick = sim.State.Clock.Tick;
            _balance.text = "Balance " + Setting.Money(sim.State.Economy.Balance);
            _clock.text = "Day " + (GameClock.Day(tick) + 1) + "  " + GameClock.Hour(tick).ToString("00") + ":" + GameClock.Minute(tick).ToString("00") +
                          (sim.CurrentDayType == DayType.WorkDay ? "  work day" : "  rest day");
            DemandState demand = sim.State.Demand;
            _demand.text = "Demand  homes " + demand.Residential.ToString("+0.00;-0.00") + "  shops " + demand.Commercial.ToString("+0.00;-0.00") +
                           "  offices " + demand.Workplace.ToString("+0.00;-0.00");
            // Outside visitors, with the parts the day's pool is made from, so the number is never a mystery.
            VisitorState visitors = sim.State.Visitors;
            _visitors.text = "Visitors inside " + visitors.Inside + ", today " + visitors.EnteredToday + " of about " + visitors.PoolToday.ToString("0") +
                            (visitors.ShopKinds == 0 ? " (no open shop)" : visitors.Connections == 0 ? " (no lobby)" :
                             " (" + visitors.Residents + " residents, " + visitors.Workers + " workers, " + visitors.ShopKinds + " kind" + (visitors.ShopKinds == 1 ? "" : "s") + " of shop)") +
                            (visitors.TurnedBackToday > 0 ? ", " + visitors.TurnedBackToday + " turned back" : "");
            // The alert list walks every room, so it is rebuilt a few times a game hour, not every tick.
            if (_alertsTick < 0 || tick < _alertsTick || tick - _alertsTick >= 10) { _alertsTick = tick; RefreshAlerts(sim); }
            RefreshInspector();
        }

        /// <summary>
        /// The elevator lesson, in words: crowded landings, tenants thinking of leaving, tenants
        /// moving out, and rooms a tenant has left. Worst first; click a row to go there.
        /// </summary>
        private void RefreshAlerts(TowerSim sim)
        {
            _alerts.Clear();
            int crowded = 0, unhappy = 0, leaving = 0, left = 0;
            List<RoomState> rooms = sim.State.Rooms;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < rooms.Count; i++)
                {
                    RoomState room = rooms[i];
                    bool movingOut = room.Occupancy == OccupancyState.MovingOut && room.TopFactor != FactorId.Evicted;
                    bool warned = room.Occupancy == OccupancyState.Occupied && room.WarningActive;
                    if (pass == 0)
                    {
                        if (movingOut) leaving++;
                        else if (warned) unhappy++;
                        else if (room.Occupancy == OccupancyState.Vacant && room.LastBreakdown.Count > 0 && room.TopFactor != FactorId.None && room.TopFactor != FactorId.Evicted) left++;
                    }
                    if (!(pass == 0 ? movingOut : warned)) continue;
                    _alerts.Add(new Alert
                    {
                        Column = room.Column, Floor = room.Floor, RoomId = room.Id,
                        Text = "Floor " + room.Floor + "  " + PlacementTool.DisplayName(room.Def.Id) + (movingOut ? ": moving out" : ": thinking of leaving") +
                               (!movingOut && Game.Simulation.Economy.LossModel.Warned(sim.Balance, room) ? " (losing money)" :
                                room.TopFactor != FactorId.None ? " (" + FactorName(room.TopFactor).ToLowerInvariant() + ")" : ""),
                    });
                }
            int warnAt = Mathf.Max(1, sim.Balance.QueueOverflowPeople / 2);
            List<TransportState> transports = sim.State.Transports;
            for (int i = 0; i < transports.Count; i++)
            {
                TransportState transport = transports[i];
                if (transport.Closing || transport.Def.Kind != TransportKind.Elevator) continue;
                // A shaft is crowded when one landing is, or when the people waiting on all its landings together are:
                // twenty floors with a few people each is the same shortage of cars as one long line.
                QueueState worst = null;
                int waiting = 0, landings = 0;
                for (int q = 0; q < transport.Queues.Count; q++)
                {
                    QueueState queue = transport.Queues[q];
                    if (queue.People <= 0) continue;
                    waiting += queue.People;
                    landings++;
                    if (worst == null || queue.People > worst.People) worst = queue;
                }
                if (worst == null || !(worst.Overflowing || waiting >= warnAt)) continue;
                crowded++;
                bool oneLanding = worst.Overflowing || worst.People >= warnAt;
                // Crowded landings go first: they are the cause, the unhappy rooms are the effect.
                _alerts.Insert(crowded - 1, new Alert
                {
                    Column = transport.Column, Floor = worst.Floor, TransportId = transport.Id,
                    Text = PlacementTool.DisplayName(transport.Def.Id) + ": " +
                           (oneLanding ? worst.People + " waiting on floor " + worst.Floor
                                       : waiting + " waiting across " + landings + " landings, most on floor " + worst.Floor) +
                           (worst.WaitEma >= 1f ? ", about " + worst.WaitEma.ToString("0") + " min" : "") + ". Add cars or another shaft.",
                });
            }

            // Things out of order (Formulas.md 46 and 48): after the crowded landings, before the unhappy rooms. The panel floats, so a new row shifts nothing else.
            int brokenRooms = 0, brokenCars = 0;
            for (int i = 0; i < transports.Count; i++)
            {
                TransportState transport = transports[i];
                if (transport.Closing || transport.Def.Kind != TransportKind.Elevator) continue;
                for (int c = 0; c < transport.Cars.Count; c++)
                {
                    if (transport.Cars[c].Fault <= 0f) continue;
                    _alerts.Insert(crowded + brokenRooms + brokenCars, new Alert
                    {
                        Column = transport.Column, Floor = transport.EntryFloor, TransportId = transport.Id,
                        Text = PlacementTool.DisplayName(transport.Def.Id) + " car " + (c + 1) + ": out of order, running slowly (" + transport.Cars[c].Fault.ToString("0.0") + " days of repair left)",
                    });
                    brokenCars++;
                }
            }
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                if (room.Fault <= 0f) continue;
                _alerts.Insert(crowded + brokenRooms + brokenCars, new Alert
                {
                    Column = room.Column, Floor = room.Floor, RoomId = room.Id,
                    Text = "Floor " + room.Floor + "  " + PlacementTool.DisplayName(room.Def.Id) + ": out of order (" + room.Fault.ToString("0.0") + " days of repair left)",
                });
                brokenRooms++;
            }

            // Yesterday's and today's incidents (Formulas.md 83), after the things out of order: each says who answered and what it cost.
            int incidents = 0;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                if (room.IncidentDay < 0 || sim.CurrentDay - room.IncidentDay > 1) continue;
                _alerts.Insert(crowded + brokenRooms + brokenCars + incidents, new Alert
                {
                    Column = room.Column, Floor = room.Floor, RoomId = room.Id,
                    Text = "Floor " + room.Floor + "  " + PlacementTool.DisplayName(room.Def.Id) + ": " + IncidentText(sim, room),
                });
                incidents++;
            }

            // The outside economy is about to turn, by the forecast (Formulas.md 42): time to lean in or brace.
            OutsideEconomy outside = sim.State.Economy.Outside;
            bool turning = outside != null && outside.Valid && outside.TurnInDays > 0;
            // Solvency (Formulas.md 52): say where the tower stands and what happens next, before it happens.
            SolvencyState solvency = sim.State.Economy.Solvency;
            bool inDebt = solvency != null && solvency.Status != SolvencyStatus.Solvent;
            bool any = crowded + unhappy + leaving + left + brokenRooms + brokenCars > 0 || turning || inDebt;
            _alertPanel.style.display = any ? DisplayStyle.Flex : DisplayStyle.None;
            if (!any) return;
            _text.Length = 0;
            _text.Append("ALERTS");
            if (inDebt)
            {
                BalanceDef rules = sim.Balance;
                if (solvency.Status == SolvencyStatus.Warning)
                {
                    long balanceNow = sim.State.Economy.Balance;
                    _text.Append("\nIn debt: the tower pays interest until the balance is back above ").Append(rules.SolvencyRecoverBalance.ToString("N0")).Append('.');
                    if (balanceNow < -solvency.DebtLimit || solvency.DaysOverLimit > 0)
                    {
                        int daysLeft = Mathf.Max(0, rules.InsolvencyGraceDays - solvency.DaysOverLimit);
                        _text.Append("\nPast the debt limit of ").Append(solvency.DebtLimit.ToString("N0")).Append(": receivership in ")
                             .Append(daysLeft).Append(daysLeft == 1 ? " day" : " days").Append(" unless the debt comes back inside it.");
                    }
                    else _text.Append(" Debt limit: ").Append(solvency.DebtLimit.ToString("N0")).Append('.');
                }
                else if (solvency.Status == SolvencyStatus.Receivership)
                {
                    long allowance = rules.ReceivershipSpendPerDay - solvency.SpentToday;
                    _text.Append("\nRECEIVERSHIP: the lender is owed ").Append(solvency.Loan.ToString("N0")).Append(". Earnings above ")
                         .Append(rules.SolvencyRecoverBalance.ToString("N0")).Append(" repay it. Building is limited to ")
                         .Append(rules.ReceivershipSpendPerDay.ToString("N0")).Append(" a day (").Append((allowance > 0 ? allowance : 0).ToString("N0")).Append(" left today).")
                         .Append("\nDay ").Append(solvency.TermDay).Append(" of ").Append(rules.ReceivershipTermDays).Append(" of the term");
                    if (solvency.FailedTerms > 0) _text.Append(", ").Append(solvency.FailedTerms).Append(solvency.FailedTerms == 1 ? " term" : " terms").Append(" already missed, so the loan costs more");
                    _text.Append(solvency.FailureEnds ? ". If the loan is not repaid by the end, the tower is closed." : ". If the loan is not repaid by the end, the term starts again at a higher rate.");
                }
                else _text.Append("\nTHE TOWER IS CLOSED: the receivership loan was not repaid in time. Nothing more can be built.");
            }
            if (crowded > 0) _text.Append("\nCrowded elevators: ").Append(crowded);
            if (brokenRooms + brokenCars > 0) _text.Append("\nOut of order: ").Append(brokenRooms).Append(brokenRooms == 1 ? " room" : " rooms").Append(", ").Append(brokenCars).Append(brokenCars == 1 ? " elevator car" : " elevator cars");
            if (incidents > 0) _text.Append("\nIncidents since yesterday: ").Append(incidents);
            if (unhappy > 0) _text.Append("\nTenants thinking of leaving: ").Append(unhappy).Append(" (yellow rooms)");
            if (leaving > 0) _text.Append("\nTenants moving out: ").Append(leaving).Append(" (orange rooms)");
            if (turning)
                _text.Append("\nOutside economy: the forecast turns ").Append(outside.TurnIsDown ? "down into a slump" : "up into a recovery").Append(" in ")
                     .Append(outside.TurnInDays).Append(outside.TurnInDays == 1 ? " day" : " days").Append(". See the demand window.");
            if (left > 0) _text.Append("\nRooms a tenant has left: ").Append(left).Append(". Click one to see why.");
            _alertSummary.text = _text.ToString();
            for (int i = 0; i < _alertRows.Count; i++)
            {
                bool used = i < _alerts.Count;
                _alertRows[i].style.display = used ? DisplayStyle.Flex : DisplayStyle.None;
                if (used) _alertRows[i].text = _alerts[i].Text;
            }
        }

        /// <summary>Moves the view to what an alert is about and opens what it is about in the inspector.</summary>
        private void OpenAlert(int row)
        {
            if (row < 0 || row >= _alerts.Count) return;
            Alert alert = _alerts[row];
            Rig.LookAt(alert.Column, alert.Floor);
            _selectedRoom = alert.RoomId;
            _selectedTransport = alert.TransportId;
            Tool.SelectTransport(alert.TransportId);
            RefreshInspector();
        }

        private void RefreshInspector()
        {
            TowerSim sim = Runner.Sim;
            if (sim == null || _inspector == null) return;
            _text.Length = 0;
            _bizSplit = -1;
            _bizGrid.Begin();
            _residentTable.Begin();
            _wantsTable.Begin();
            RoomState room = _selectedRoom != 0 ? sim.FindRoom(_selectedRoom) : null;
            TransportState transport = _selectedTransport != 0 ? sim.FindTransport(_selectedTransport) : null;
            if (room != null) DescribeRoom(sim, room);
            else if (transport != null) DescribeTransport(transport);
            _inspectorPanel.style.display = _text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _bizGrid.End();
            _residentTable.End();
            _wantsTable.End();
            string all = _text.ToString();
            if (_bizSplit >= 0)
            {
                _inspector.text = KeepIndent(all.Substring(0, _bizSplit));
                _inspectorTail.text = KeepIndent("\n" + all.Substring(_bizSplit).TrimStart('\n'));
                _inspectorTail.style.display = DisplayStyle.Flex;
            }
            else
            {
                _inspector.text = KeepIndent(all);
                _inspectorTail.style.display = DisplayStyle.None;
            }
            RefreshTransportButtons(sim, room == null ? transport : null);
            RefreshSchedule(sim, room == null ? transport : null);
        }

        private int ExtendTarget()
        {
            TransportState transport = Runner.Sim.FindTransport(_selectedTransport);
            return transport != null ? transport.TopFloor + 1 : 0;
        }

        private static void RefreshExtendButton(Button button, TowerSim sim, TransportState transport, int target, string direction, string atLimit)
        {
            long cost;
            RejectReason reason = sim.Validate(Command.ExtendTransport(transport.Id, target), out cost);
            button.SetEnabled(reason == RejectReason.None);
            button.text = reason == RejectReason.None ? "Extend " + direction + " one floor  " + cost.ToString("N0")
                : reason == RejectReason.InvalidSpan ? "At its greatest length"
                : reason == RejectReason.OutOfBounds ? atLimit
                : "Cannot extend " + direction + ": " + PlacementTool.ReasonText(reason);
        }

        /// <summary>Upgrade buttons for the selected transport: one floor higher or lower, one more car. Greyed out with the reason when refused.</summary>
        private void RefreshTransportButtons(TowerSim sim, TransportState transport)
        {
            bool show = transport != null && !transport.Closing;
            bool extends = show && transport.Def.MaxFloorsSpanned > transport.Def.MinFloorsSpanned;
            _extendButton.style.display = extends ? DisplayStyle.Flex : DisplayStyle.None;
            _extendDownButton.style.display = extends ? DisplayStyle.Flex : DisplayStyle.None;
            _addCarButton.style.display = show && transport.Def.Kind == TransportKind.Elevator ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;
            if (extends)
            {
                RefreshExtendButton(_extendButton, sim, transport, transport.TopFloor + 1, "up", "At the top floor");
                RefreshExtendButton(_extendDownButton, sim, transport, transport.BottomFloor - 1, "down", "At the lowest basement");
            }
            long cost;
            RejectReason reason = sim.Validate(Command.AddTransportCars(transport.Id, 1), out cost);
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
            if (def.IsSkyLobby) { _text.Append("Sky lobby. It opens floors ").Append(room.Floor + 1).Append(" to ").Append(room.Floor + sim.Balance.SkyLobbyEveryFloors).Append(". Fixed upkeep ").Append(def.BaseUpkeep.ToString("N0")).Append(" a day."); return; }
            if (def.BaseRent <= 0)
            {
                _text.Append("Facility: it takes no tenant, so nothing is let here");
                if (!room.Reachable) _text.Append("  NOT REACHABLE from an entrance");
                _text.Append('\n');
                if (def.ArtSlots + def.LuxurySlots > 0) _text.Append(EstateText.RoomLines(sim, room, _inspectorShown)).Append('\n');
                if (def.VaultUnits > 0) _text.Append(EstateText.VaultRoomLines(sim, room)).Append('\n');
                if (def.RackSlots > 0) _text.Append(EstateText.HallRoomLines(sim, room)).Append('\n');
                if (def.Teaches != TeachLevel.None)
                {
                    // Education (Formulas.md 63): who it teaches, how full it is, and what it costs whoever attends.
                    _text.Append(def.Teaches == TeachLevel.Vocational ? "Teaches trades and technical skills" : "Teaches professional and research skills")
                         .Append(" to residents who live close by: up to +").Append((def.TeachGain * 100f).ToString("0")).Append("% of each.\n");
                    _text.Append("Students: ").Append(room.Students.ToString("0")).Append(" of ").Append(def.StudentCapacity.ToString("0")).Append(" places");
                    if (room.Students > def.StudentCapacity) _text.Append(". Over full, so each learns less. Build another or house fewer nearby");
                    else if (room.Students <= 0f) _text.Append(". No home is close enough to it");
                    _text.Append(".\n");
                    if (def.ResearchGain > 0f)
                        _text.Append("Laboratory staff working with it: ").Append(room.ResearchStaffTaught.ToString("0")).Append(" of ").Append(def.ResearchStaffServed.ToString("0"))
                             .Append(". Research of laboratories close by: up to +").Append((def.ResearchGain * 100f).ToString("0")).Append("%.\n");
                    _text.Append("Upkeep ").Append(def.BaseUpkeep.ToString("N0")).Append(" a day whoever attends.\n");
                }
            }
            else
            {
                _text.Append(room.Occupancy == OccupancyState.Occupied ? "Occupied" : room.Occupancy == OccupancyState.MovingOut ? "Tenant is moving out" : "Vacant");
                if (!room.Reachable) _text.Append("  NOT REACHABLE from an entrance");
                _text.Append('\n');
                if (room.Occupancy != OccupancyState.Vacant)
                {
                    string company = Setting.CompanyName(room);
                    if (company.Length > 0) _text.Append("Tenant: ").Append(company).Append('\n');
                    _text.Append("People ").Append(room.OccupantCount).Append(": in ").Append(room.Present).Append(", outside ").Append(room.Outside)
                         .Append(", visiting ").Append(room.AtVisit).Append('\n');
                    long rent = SimMath.RoundMoney((double)def.BaseRent * sim.State.Economy.RentSliders[(int)def.Category]);
                    _text.Append("Rent per day ").Append(rent.ToString("N0")).Append('\n');
                    _text.Append("Satisfaction ").Append(Percent(room.Satisfaction)).Append('\n');
                    if (room.WarningActive) _text.Append("WARNING: tenant is thinking of leaving\n");
                    if (room.Losses > 0f) _text.Append("Losing money: ").Append(room.Losses.ToString("0.0")).Append(" of ").Append(sim.Balance.LossGraceDays.ToString("0.0")).Append(" days before the business gives up the room\n");
                    if (room.IncidentDay >= 0 && sim.CurrentDay - room.IncidentDay <= 7) _text.Append("Last incident: ").Append(IncidentText(sim, room)).Append('\n');
                    if (room.Grievance > 0f) _text.Append("Grievance ").Append(room.Grievance.ToString("0.0")).Append(" of ").Append(sim.Balance.MoveOutGraceDays.ToString("0.0")).Append(" days\n");
                    if (room.HasTripStats) _text.Append("Average trip ").Append(room.AvgTripTicks.ToString("0")).Append(" min, failed ").Append(Percent(room.FailedTripShare)).Append('\n');
                }
                else
                {
                    _text.Append(room.Reachable ? "To let: a tenant can move in at any hour, sooner when demand is high\n" : "Cannot be let until its door connects to an entrance\n");
                }
            }
            if (def.VisitorCapacity > 0) _text.Append("Visitors now ").Append(room.Visitors).Append(", visits today ").Append(room.VisitsToday).Append('\n');
            DescribeSurroundings(sim, room);

            if (room.LastBreakdown.Count > 0)
            {
                _text.Append(room.Occupancy != OccupancyState.Vacant ? "\nWhat shapes satisfaction:\n" : room.TopFactor == FactorId.Losses ? "\nHow satisfied the last tenant was (it left over money, not over these):\n" : "\nWhy the last tenant left:\n");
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
            if (!transport.Closing && transport.BottomFloor <= 0 && transport.TopFloor >= 0 && !Runner.Sim.TransportOpensAt(transport, 0))
                _text.Append("Shut on the ground floor: an elevator takes people on at ground level only inside a lobby. Build a lobby around it, or drag a new lobby across it.\n");
            for (int c = 0; c < transport.Cars.Count; c++)
            {
                CarState car = transport.Cars[c];
                if (car.Fault > 0f)
                {
                    _text.Append("Car ").Append(c + 1).Append(" OUT OF ORDER  ").Append(car.Fault.ToString("0.0")).Append(" of ").Append(car.FaultWork.ToString("0.0")).Append(" days of repair left; it runs at ").Append(Percent(Runner.Sim.Balance.FaultSpeedShare)).Append(" speed\n");
                    RepairDay rd = car.Repair;
                    if (rd.FromBay > 0f) _text.Append("  Maintenance bay: ").Append(rd.FromBay.ToString("0.0")).Append(" yesterday\n");
                    if (rd.FromTech > 0f) _text.Append("  Repair technicians: ").Append(rd.FromTech.ToString("0.0")).Append(" yesterday\n");
                    if (rd.FromOutside > 0f) _text.Append("  Outside crew: ").Append(rd.FromOutside.ToString("0.0")).Append(" yesterday\n");
                    if (rd.Fee > 0) _text.Append("  Repair bill yesterday: ").Append((-rd.Fee).ToString("+#,##0;-#,##0;0")).Append('\n');
                    if (rd.FromBay <= 0f && rd.FromTech <= 0f && rd.FromOutside <= 0f) _text.Append("  Nobody in reach is mending it; an outside crew is called after ").Append(Runner.Sim.Balance.OutsideCallDays).Append(" days.\n");
                }
                else if (car.Wear > 0.4f) _text.Append("Car ").Append(c + 1).Append(" wear ").Append(Percent(car.Wear)).Append(": breakdowns are likelier. A maintenance bay near the shaft repairs it.\n");
            }
            if (transport.Cars.Count > 0) _text.Append("Cars ").Append(transport.Cars.Count).Append(" of ").Append(transport.Def.MaxCars).Append('\n');
            if (!transport.Closing && transport.Def.MaxFloorsSpanned > transport.Def.MinFloorsSpanned)
                _text.Append("To extend it, drag either green handle: up from its top or down from its bottom, or use the buttons.\n");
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

        /// <summary>A room's last incident in words (Formulas.md 83), naming the room that answered it.</summary>
        private static string IncidentText(TowerSim sim, RoomState room)
        {
            RoomState responder = room.IncidentResponder >= 0 ? sim.FindRoom(room.IncidentResponder) : null;
            return Game.Simulation.Economy.IncidentModel.Describe(room, responder != null ? PlacementTool.DisplayName(responder.Def.Id) : null, sim.CurrentDay);
        }

        private static string FactorName(FactorId factor)
        {
            switch (factor)
            {
                case FactorId.Trip: return "Getting around";
                case FactorId.Rent: return "Rent";
                case FactorId.Staff: return "Staff turning up";
                case FactorId.Customer: return "Customers";
                case FactorId.Evicted: return "Evicted";
                case FactorId.Quiet: return "Quiet";
                case FactorId.Variety: return "Variety of shops";
                case FactorId.Utility: return "Power and water";
                case FactorId.Fee: return "Service fees";
                case FactorId.Fault: return "Out of order";
                case FactorId.Losses: return "Losing money";
                case FactorId.Incident: return "A badly handled incident";
                default: return factor.ToString();
            }
        }
    }
}
