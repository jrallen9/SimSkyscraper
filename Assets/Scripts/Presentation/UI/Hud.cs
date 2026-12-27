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
            _balance = Text(top, Loc.T("hud.balance"));
            _clock = Text(top, Loc.T("hud.day"));
            _demand = Text(top, "");
            _demand.tooltip = Loc.T("hud.click_to_see_why_demand_is");
            _demand.RegisterCallback<ClickEvent>(e => ToggleDemand());
            for (int i = 0; i < _speeds.Length; i++)
            {
                int speed = _speeds[i];
                _speedButtons.Add(NewButton(top, speed == 0 ? Loc.T("hud.pause") : Loc.T("hud.x", speed), () => Runner.SetSpeed(speed)));
            }
            NewButton(top, Loc.T("hud.waits"), () => View.WaitOverlay = !View.WaitOverlay);
            NewButton(top, Loc.T("hud.save"), () => { string saved; if (World.TryQuickSave(out saved)) _unsaved.MarkSaved(Runner.Sim); Flash(saved); });
            // Quick save stays one click. "Saves" lists every saved tower, to load, delete or save under a name.
            NewButton(top, Loc.T("hud.saves"), () => ToggleSaves());
            NewButton(top, Loc.T("hud.budget"), () => ToggleBudget());
            NewButton(top, Loc.T("hud.research"), () => ToggleResearch());
            NewButton(top, Loc.T("hud.estate"), () => ToggleEstate());
            NewButton(top, Loc.T("hud.investments"), () => ToggleInvestments());
            NewButton(top, Loc.T("hud.new_game"), () => ToggleNewGame());
            // Shown only while a scenario is played: goals met and days left; click for the goals window.
            _goalsButton = NewButton(top, "", () => ToggleGoals());
            _goalsButton.style.display = DisplayStyle.None;
            NewButton(top, Loc.T("hud.test_towers"), () => _sampleMenu.style.display = _sampleMenu.style.display == DisplayStyle.None ? DisplayStyle.Flex : DisplayStyle.None);
            NewButton(top, Loc.T("hud.rebuild_view"), () => View.Rebuild());
            // Leave: light red with a cross. It opens a menu that says whether anything is unsaved and offers
            // Exit to Menu, Save and Main Menu, and Save and Exit Game, so a stray click cannot throw away a tower.
            _quitButton = NewButton(top, QuitSymbol, OpenLeave);
            _quitButton.tooltip = Loc.T("hud.leave_this_tower_the_menu_or");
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
            Text(_sampleMenu, Loc.T("hud.replace_the_tower_with_a_ready")).style.fontSize = 11;
            NewButton(_sampleMenu, Loc.T("hud.small_test_tower_6_floors"), () => LoadSample(SampleTower.Small));
            NewButton(_sampleMenu, Loc.T("hud.large_test_tower_35_floors"), () => LoadSample(SampleTower.Large));
            NewButton(_sampleMenu, Loc.T("hud.benchmark_tower_61_floors"), () => LoadSample(SampleTower.Benchmark));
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
                case ToolKind.Room: _toolHint.text = Loc.T("hud.click_on_built_floor_to_place"); break;
                case ToolKind.Transport: _toolHint.text = Loc.T("hud.elevator_click_for_one_floor_or", Tool.TransportCars); break;
                case ToolKind.Floor: _toolHint.text = Loc.T("hud.drag_sideways_to_lay_floor_on"); break;
                case ToolKind.Demolish: _toolHint.text = Loc.T("hud.click_takes_what_is_in_front"); break;
                default: _toolHint.text = Loc.T("hud.click_an_elevator_then_drag_the"); break;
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
            _balance.text = Loc.T("hud.balance_2", Setting.Money(sim.State.Economy.Balance));
            _clock.text = Loc.T("hud.day_2", (GameClock.Day(tick) + 1), GameClock.Hour(tick).ToString("00"), GameClock.Minute(tick).ToString("00"), (sim.CurrentDayType == DayType.WorkDay ? Loc.T("hud.work_day") : Loc.T("hud.rest_day")));
            DemandState demand = sim.State.Demand;
            _demand.text = Loc.T("hud.demand_homes_shops_offices", demand.Residential.ToString("+0.00;-0.00"), demand.Commercial.ToString("+0.00;-0.00"), demand.Workplace.ToString("+0.00;-0.00"));
            // Outside visitors, with the parts the day's pool is made from, so the number is never a mystery.
            VisitorState visitors = sim.State.Visitors;
            _visitors.text = Loc.T("hud.visitors_inside_today_of_about", visitors.Inside, visitors.EnteredToday, visitors.PoolToday.ToString("0"), (visitors.ShopKinds == 0 ? Loc.T("hud.no_open_shop") : visitors.Connections == 0 ? Loc.T("hud.no_lobby") :
                             Loc.T(visitors.ShopKinds == 1 ? "hud.residents_workers_kind_of_shop" : "hud.residents_workers_kinds_of_shop", visitors.Residents, visitors.Workers, visitors.ShopKinds)), (visitors.TurnedBackToday > 0 ? Loc.T("hud.turned_back", visitors.TurnedBackToday) : ""));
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
                        Text = Loc.T("hud.floor", room.Floor, PlacementTool.DisplayName(room.Def.Id), (movingOut ? Loc.T("hud.moving_out") : Loc.T("hud.thinking_of_leaving")), (!movingOut && Game.Simulation.Economy.LossModel.Warned(sim.Balance, room) ? Loc.T("hud.losing_money") :
                                room.TopFactor != FactorId.None ? " (" + FactorName(room.TopFactor).ToLowerInvariant() + ")" : "")),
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
                    Text = Loc.T("hud.add_cars_or_another_shaft", PlacementTool.DisplayName(transport.Def.Id), (oneLanding ? Loc.T("hud.waiting_on_floor", worst.People, worst.Floor)
                                       : Loc.T("hud.waiting_across_landings_most_on_floor", waiting, landings, worst.Floor)), (worst.WaitEma >= 1f ? Loc.T("hud.about_min", worst.WaitEma.ToString("0")) : "")),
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
                        Text = Loc.T("hud.car_out_of_order_running_slowly", PlacementTool.DisplayName(transport.Def.Id), (c + 1), transport.Cars[c].Fault.ToString("0.0")),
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
                    Text = Loc.T("hud.floor_out_of_order_days_of", room.Floor, PlacementTool.DisplayName(room.Def.Id), room.Fault.ToString("0.0")),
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
                    Text = Loc.T("hud.floor_2", room.Floor, PlacementTool.DisplayName(room.Def.Id), IncidentText(sim, room)),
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
            _text.Append(Loc.T("hud.alerts"));
            if (inDebt)
            {
                BalanceDef rules = sim.Balance;
                if (solvency.Status == SolvencyStatus.Warning)
                {
                    long balanceNow = sim.State.Economy.Balance;
                    _text.Append(Loc.T("hud.in_debt_the_tower_pays_interest", rules.SolvencyRecoverBalance.ToString("N0")));
                    if (balanceNow < -solvency.DebtLimit || solvency.DaysOverLimit > 0)
                    {
                        int daysLeft = Mathf.Max(0, rules.InsolvencyGraceDays - solvency.DaysOverLimit);
                        _text.Append(Loc.T("hud.past_the_debt_limit_of_receivership", solvency.DebtLimit.ToString("N0"), daysLeft, daysLeft == 1 ? Loc.T("hud.day_3") : Loc.T("hud.days")));
                    }
                    else _text.Append(Loc.T("hud.debt_limit", solvency.DebtLimit.ToString("N0")));
                }
                else if (solvency.Status == SolvencyStatus.Receivership)
                {
                    long allowance = rules.ReceivershipSpendPerDay - solvency.SpentToday;
                    _text.Append(Loc.T("hud.receivership_the_lender_is_owed_earnings", solvency.Loan.ToString("N0"), rules.SolvencyRecoverBalance.ToString("N0"), rules.ReceivershipSpendPerDay.ToString("N0"), (allowance > 0 ? allowance : 0).ToString("N0"), solvency.TermDay, rules.ReceivershipTermDays));
                    if (solvency.FailedTerms > 0) _text.Append(Loc.T("hud.already_missed_so_the_loan_costs", solvency.FailedTerms, solvency.FailedTerms == 1 ? Loc.T("hud.term") : Loc.T("hud.terms")));
                    _text.Append(solvency.FailureEnds ? Loc.T("hud.if_the_loan_is_not_repaid") : Loc.T("hud.if_the_loan_is_not_repaid_2"));
                }
                else _text.Append(Loc.T("hud.the_tower_is_closed_the_receivership"));
            }
            if (crowded > 0) _text.Append(Loc.T("hud.crowded_elevators", crowded));
            if (brokenRooms + brokenCars > 0) _text.Append(Loc.T("hud.out_of_order", brokenRooms, brokenRooms == 1 ? Loc.T("hud.room") : Loc.T("hud.rooms"), brokenCars, brokenCars == 1 ? Loc.T("hud.elevator_car") : Loc.T("hud.elevator_cars")));
            if (incidents > 0) _text.Append(Loc.T("hud.incidents_since_yesterday", incidents));
            if (unhappy > 0) _text.Append(Loc.T("hud.tenants_thinking_of_leaving_yellow_rooms", unhappy));
            if (leaving > 0) _text.Append(Loc.T("hud.tenants_moving_out_orange_rooms", leaving));
            if (turning)
                _text.Append(Loc.T("hud.outside_economy_the_forecast_turns_in", outside.TurnIsDown ? Loc.T("hud.down_into_a_slump") : Loc.T("hud.up_into_a_recovery"), outside.TurnInDays, outside.TurnInDays == 1 ? Loc.T("hud.day_3") : Loc.T("hud.days")));
            if (left > 0) _text.Append(Loc.T("hud.rooms_a_tenant_has_left_click", left));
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
            button.text = reason == RejectReason.None ? Loc.T("hud.extend_one_floor", direction, cost.ToString("N0"))
                : reason == RejectReason.InvalidSpan ? Loc.T("hud.at_its_greatest_length")
                : reason == RejectReason.OutOfBounds ? atLimit
                : Loc.T("hud.cannot_extend", direction, PlacementTool.ReasonText(reason));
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
                RefreshExtendButton(_extendButton, sim, transport, transport.TopFloor + 1, Loc.T("hud.up"), Loc.T("hud.at_the_top_floor"));
                RefreshExtendButton(_extendDownButton, sim, transport, transport.BottomFloor - 1, Loc.T("hud.down"), Loc.T("hud.at_the_lowest_basement"));
            }
            long cost;
            RejectReason reason = sim.Validate(Command.AddTransportCars(transport.Id, 1), out cost);
            _addCarButton.SetEnabled(reason == RejectReason.None);
            _addCarButton.text = reason == RejectReason.None ? Loc.T("hud.add_a_car", cost.ToString("N0"))
                : reason == RejectReason.InvalidCarCount ? Loc.T("hud.has_all_cars", transport.Def.MaxCars)
                : Loc.T("hud.cannot_add_a_car", PlacementTool.ReasonText(reason));
        }

        private void DescribeRoom(TowerSim sim, RoomState room)
        {
            RoomDef def = room.Def;
            _text.Append(Loc.T("hud.floor_3", PlacementTool.DisplayName(def.Id), room.Floor));
            if (def.Category == RoomCategory.Entrance) { _text.Append(Loc.T("hud.entrance_people_arrive_and_leave_here")); return; }
            if (def.IsSkyLobby) { _text.Append(Loc.T("hud.sky_lobby_it_opens_floors_to", room.Floor + 1, room.Floor + sim.Balance.SkyLobbyEveryFloors, def.BaseUpkeep.ToString("N0"))); return; }
            if (def.BaseRent <= 0)
            {
                _text.Append(Loc.T("hud.facility_it_takes_no_tenant_so"));
                if (!room.Reachable) _text.Append(Loc.T("hud.not_reachable_from_an_entrance"));
                _text.Append('\n');
                if (def.ArtSlots + def.LuxurySlots > 0) _text.Append(EstateText.RoomLines(sim, room, _inspectorShown)).Append('\n');
                if (def.VaultUnits > 0) _text.Append(EstateText.VaultRoomLines(sim, room)).Append('\n');
                if (def.RackSlots > 0) _text.Append(EstateText.HallRoomLines(sim, room)).Append('\n');
                if (def.Teaches != TeachLevel.None)
                {
                    // Education (Formulas.md 63): who it teaches, how full it is, and what it costs whoever attends.
                    _text.Append(Loc.T("hud.to_residents_who_live_close_by", def.Teaches == TeachLevel.Vocational ? Loc.T("hud.teaches_trades_and_technical_skills") : Loc.T("hud.teaches_professional_and_research_skills"), (def.TeachGain * 100f).ToString("0")));
                    _text.Append(Loc.T("hud.students_of_places", room.Students.ToString("0"), def.StudentCapacity.ToString("0")));
                    if (room.Students > def.StudentCapacity) _text.Append(Loc.T("hud.over_full_so_each_learns_less"));
                    else if (room.Students <= 0f) _text.Append(Loc.T("hud.no_home_is_close_enough_to"));
                    _text.Append(".\n");
                    if (def.ResearchGain > 0f)
                        _text.Append(Loc.T("hud.laboratory_staff_working_with_it_of", room.ResearchStaffTaught.ToString("0"), def.ResearchStaffServed.ToString("0"), (def.ResearchGain * 100f).ToString("0")));
                    _text.Append(Loc.T("hud.upkeep_a_day_whoever_attends", def.BaseUpkeep.ToString("N0")));
                }
            }
            else
            {
                _text.Append(room.Occupancy == OccupancyState.Occupied ? Loc.T("hud.occupied") : room.Occupancy == OccupancyState.MovingOut ? Loc.T("hud.tenant_is_moving_out") : Loc.T("hud.vacant"));
                if (!room.Reachable) _text.Append(Loc.T("hud.not_reachable_from_an_entrance"));
                _text.Append('\n');
                if (room.Occupancy != OccupancyState.Vacant)
                {
                    string company = Setting.CompanyName(room);
                    if (company.Length > 0) _text.Append(Loc.T("hud.tenant", company));
                    _text.Append(Loc.T("hud.people_in_outside_visiting", room.OccupantCount, room.Present, room.Outside, room.AtVisit));
                    long rent = SimMath.RoundMoney((double)def.BaseRent * sim.State.Economy.RentSliders[(int)def.Category]);
                    _text.Append(Loc.T("hud.rent_per_day", rent.ToString("N0")));
                    _text.Append(Loc.T("hud.satisfaction", Percent(room.Satisfaction)));
                    if (room.WarningActive) _text.Append(Loc.T("hud.warning_tenant_is_thinking_of_leaving"));
                    if (room.Losses > 0f) _text.Append(Loc.T("hud.losing_money_of_days_before_the", room.Losses.ToString("0.0"), sim.Balance.LossGraceDays.ToString("0.0")));
                    if (room.IncidentDay >= 0 && sim.CurrentDay - room.IncidentDay <= 7) _text.Append(Loc.T("hud.last_incident", IncidentText(sim, room)));
                    if (room.Grievance > 0f) _text.Append(Loc.T("hud.grievance_of_days", room.Grievance.ToString("0.0"), sim.Balance.MoveOutGraceDays.ToString("0.0")));
                    if (room.HasTripStats) _text.Append(Loc.T("hud.average_trip_min_failed", room.AvgTripTicks.ToString("0"), Percent(room.FailedTripShare)));
                }
                else
                {
                    _text.Append(room.Reachable ? Loc.T("hud.to_let_a_tenant_can_move") : Loc.T("hud.cannot_be_let_until_its_door"));
                }
            }
            if (def.VisitorCapacity > 0) _text.Append(Loc.T("hud.visitors_now_visits_today", room.Visitors, room.VisitsToday));
            DescribeSurroundings(sim, room);

            if (room.LastBreakdown.Count > 0)
            {
                _text.Append(room.Occupancy != OccupancyState.Vacant ? Loc.T("hud.what_shapes_satisfaction") : room.TopFactor == FactorId.Losses ? Loc.T("hud.how_satisfied_the_last_tenant_was") : Loc.T("hud.why_the_last_tenant_left"));
                float sum = 0f;
                for (int i = 0; i < room.LastBreakdown.Count; i++) sum += room.LastBreakdown[i].Weight;
                for (int i = 0; i < room.LastBreakdown.Count; i++)
                {
                    FactorEntry entry = room.LastBreakdown[i];
                    float cost = sum > 0f ? entry.Weight * (entry.Value - 1f) / sum : 0f;
                    _text.Append(Loc.T("hud.points", FactorName(entry.Factor), Percent(entry.Value), (cost * 100f).ToString("0")));
                    if (entry.Factor == room.TopFactor) _text.Append(Loc.T("hud.biggest_problem"));
                    _text.Append('\n');
                }
            }
            else if (room.TopFactor == FactorId.Evicted) _text.Append(Loc.T("hud.the_last_tenant_was_evicted_for"));
        }

        private void DescribeTransport(TransportState transport)
        {
            _text.Append(Loc.T("hud.floors_to", PlacementTool.DisplayName(transport.Def.Id), transport.BottomFloor, transport.TopFloor));
            if (transport.Closing) _text.Append(Loc.T("hud.closing_no_new_riders"));
            if (!transport.Closing && transport.BottomFloor <= 0 && transport.TopFloor >= 0 && !Runner.Sim.TransportOpensAt(transport, 0))
                _text.Append(Loc.T("hud.shut_on_the_ground_floor_an"));
            for (int c = 0; c < transport.Cars.Count; c++)
            {
                CarState car = transport.Cars[c];
                if (car.Fault > 0f)
                {
                    _text.Append(Loc.T("hud.car_out_of_order_of_days", c + 1, car.Fault.ToString("0.0"), car.FaultWork.ToString("0.0"), Percent(Runner.Sim.Balance.FaultSpeedShare)));
                    RepairDay rd = car.Repair;
                    if (rd.FromBay > 0f) _text.Append(Loc.T("hud.maintenance_bay_yesterday", rd.FromBay.ToString("0.0")));
                    if (rd.FromTech > 0f) _text.Append(Loc.T("hud.repair_technicians_yesterday", rd.FromTech.ToString("0.0")));
                    if (rd.FromOutside > 0f) _text.Append(Loc.T("hud.outside_crew_yesterday", rd.FromOutside.ToString("0.0")));
                    if (rd.Fee > 0) _text.Append(Loc.T("hud.repair_bill_yesterday", (-rd.Fee).ToString("+#,##0;-#,##0;0")));
                    if (rd.FromBay <= 0f && rd.FromTech <= 0f && rd.FromOutside <= 0f) _text.Append(Loc.T("hud.nobody_in_reach_is_mending_it", Runner.Sim.Balance.OutsideCallDays));
                }
                else if (car.Wear > 0.4f) _text.Append(Loc.T("hud.car_wear_breakdowns_are_likelier_a", c + 1, Percent(car.Wear)));
            }
            if (transport.Cars.Count > 0) _text.Append(Loc.T("hud.cars_of", transport.Cars.Count, transport.Def.MaxCars));
            if (!transport.Closing && transport.Def.MaxFloorsSpanned > transport.Def.MinFloorsSpanned)
                _text.Append(Loc.T("hud.to_extend_it_drag_either_green"));
            int waiting = 0; float worst = 0f; int worstFloor = transport.BottomFloor;
            for (int i = 0; i < transport.Queues.Count; i++)
            {
                QueueState queue = transport.Queues[i];
                waiting += queue.People;
                if (queue.WaitEma > worst) { worst = queue.WaitEma; worstFloor = queue.Floor; }
            }
            _text.Append(Loc.T("hud.people_waiting", waiting));
            _text.Append(Loc.T("hud.longest_measured_wait_min_floor", worst.ToString("0"), worstFloor));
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
                case FactorId.Trip: return Loc.T("hud.getting_around");
                case FactorId.Rent: return Loc.T("hud.rent");
                case FactorId.Staff: return Loc.T("hud.staff_turning_up");
                case FactorId.Customer: return Loc.T("hud.customers");
                case FactorId.Evicted: return Loc.T("hud.evicted");
                case FactorId.Quiet: return Loc.T("hud.quiet");
                case FactorId.Variety: return Loc.T("hud.variety_of_shops");
                case FactorId.Utility: return Loc.T("hud.power_and_water");
                case FactorId.Fee: return Loc.T("hud.service_fees");
                case FactorId.Fault: return Loc.T("hud.out_of_order_2");
                case FactorId.Losses: return Loc.T("hud.losing_money_2");
                case FactorId.Incident: return Loc.T("hud.a_badly_handled_incident");
                default: return factor.ToString();
            }
        }
    }
}
