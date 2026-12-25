using System.Collections.Generic;
using Game.Simulation.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Game.Presentation.UI
{
    /// <summary>
    /// The debug console, toggled with the backquote key: where the tick is, how much the tower
    /// holds, and the time each simulation system takes. It reads the simulation and switches the
    /// scheduler's timer on and off, which measures the machine and never feeds the simulation.
    /// The cash buttons are the one thing here that changes the tower, and they do it the way everything
    /// else does: a command, applied on the next tick, through the ledger's own Debug line.
    /// </summary>
    public sealed partial class Hud
    {
        private const int DebugColumns = 5;
        private VisualElement _debugPanel, _debugTable;
        private Label _debugReadout, _debugNote;
        private Button _debugTimerButton;
        private readonly List<Label[]> _debugRows = new List<Label[]>();
        private static readonly float[] DebugColumnWidths = { 150f, 70f, 70f, 70f, 50f };
        private static readonly string[] DebugColumnTitles = { "System", "Total ms", "Mean ms", "Worst ms", "Share" };

        private bool DebugOpen { get { return _debugPanel != null && _debugPanel.style.display != DisplayStyle.None; } }

        private void BuildDebugPanel(VisualElement root)
        {
            _debugPanel = new VisualElement();
            _debugPanel.style.position = Position.Absolute;
            _debugPanel.style.top = 56;
            _debugPanel.style.right = 316;
            _debugPanel.style.width = 480;
            _debugPanel.style.backgroundColor = new Color(0.1f, 0.06f, 0.12f, 1f);
            _debugPanel.style.paddingLeft = _debugPanel.style.paddingRight = 10;
            _debugPanel.style.paddingTop = _debugPanel.style.paddingBottom = 8;
            _debugPanel.style.display = DisplayStyle.None;
            root.Add(_debugPanel);

            var title = new VisualElement();
            title.style.flexDirection = FlexDirection.Row;
            title.style.justifyContent = Justify.SpaceBetween;
            title.style.alignItems = Align.Center;
            Label heading = Text(title, "Debug console  (` to close)");
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            NewButton(title, "Close", () => ToggleDebug());
            _debugPanel.Add(title);

            _debugReadout = Text(_debugPanel, "");
            _debugReadout.style.whiteSpace = WhiteSpace.Normal;
            _debugReadout.style.fontSize = 12;

            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.marginTop = 4;
            _debugPanel.Add(buttons);
            Button unlockAll = NewButton(buttons, "Unlock all research", () =>
            {
                if (Runner.Sim == null) return;
                foreach (string unlock in ResearchRoster.Everything(Runner.Sim.Blueprints)) Runner.Enqueue(Command.Unlock(unlock));
            });
            unlockAll.tooltip = "Hands the tower every room and upgrade on the research tree. It takes effect on the next tick, so not while paused.";
            _debugTimerButton = NewButton(buttons, "Time each system: off", () =>
            {
                TowerSim sim = Runner.Sim;
                if (sim == null) return;
                sim.Scheduler.Profiling = !sim.Scheduler.Profiling;
                if (sim.Scheduler.Profiling) sim.Scheduler.ResetProfile();
                RefreshDebug(sim);
            });
            NewButton(buttons, "Reset timings", () =>
            {
                TowerSim sim = Runner.Sim;
                if (sim == null) return;
                sim.Scheduler.ResetProfile();
                RefreshDebug(sim);
            });

            var cash = new VisualElement();
            cash.style.flexDirection = FlexDirection.Row;
            cash.style.marginTop = 4;
            _debugPanel.Add(cash);
            AddCashButton(cash, "Cash +1M", 1000000L);
            AddCashButton(cash, "+10M", 10000000L);
            AddCashButton(cash, "+100M", 100000000L);
            AddCashButton(cash, "-10M", -10000000L);

            Button skyline = null;
            skyline = NewButton(cash, "Skyline: follows research", () =>
            {
                Views.SkylineView view = World != null ? World.Skyline : null;
                if (view == null) return;
                view.ForceEra = view.ForceEra >= SkylineProgress.MaxEra ? -1 : view.ForceEra + 1;
                skyline.text = view.ForceEra < 0 ? "Skyline: follows research" : "Skyline: " + SkylineProgress.EraName(view.ForceEra);
            });
            skyline.tooltip = "Steps the city behind the tower through its five eras, to look at each. It changes nothing in the tower and is not saved.";

            _debugTable = new VisualElement();
            _debugTable.style.marginTop = 4;
            _debugPanel.Add(_debugTable);
            _debugNote = Text(_debugPanel, "");
            _debugNote.style.fontSize = 11;
            _debugNote.style.whiteSpace = WhiteSpace.Normal;
            _debugNote.style.marginTop = 4;
        }

        private void AddCashButton(VisualElement parent, string label, long amount)
        {
            Button button = NewButton(parent, label, () =>
            {
                if (Runner.Sim == null) return;
                Runner.Enqueue(Command.DebugAddCash(amount));
            });
            button.tooltip = (amount > 0 ? "Adds " : "Takes away ") + System.Math.Abs(amount).ToString("N0") +
                             ". It shows in the budget on its own line, Debug cash. It takes effect on the next tick, so not while paused.";
        }

        private void ToggleDebug()
        {
            bool show = _debugPanel.style.display == DisplayStyle.None;
            _debugPanel.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show && Runner.Sim != null) RefreshDebug(Runner.Sim);
        }

        /// <summary>Called from Update with the keyboard of the frame.</summary>
        private void UpdateDebugKeys(Keyboard keys)
        {
            if (keys.backquoteKey.wasPressedThisFrame) ToggleDebug();
        }

        private void EnsureDebugRows(int systems)
        {
            // One header row, then a row per system, each a row of cells.
            if (_debugRows.Count == systems + 1) return;
            _debugTable.Clear();
            _debugRows.Clear();
            for (int r = 0; r <= systems; r++)
            {
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                _debugTable.Add(row);
                var cells = new Label[DebugColumns];
                for (int c = 0; c < DebugColumns; c++)
                {
                    Label cell = Text(row, r == 0 ? DebugColumnTitles[c] : "");
                    cell.style.width = DebugColumnWidths[c];
                    cell.style.marginRight = 4;
                    cell.style.fontSize = 11;
                    cell.style.unityTextAlign = c == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
                    if (r == 0) cell.style.unityFontStyleAndWeight = FontStyle.Bold;
                    cells[c] = cell;
                }
                _debugRows.Add(cells);
            }
        }

        private void RefreshDebug(TowerSim sim)
        {
            long tick = sim.State.Clock.Tick;
            _debugReadout.text = "Tick " + tick.ToString("N0") + "   day " + (GameClock.Day(tick) + 1) + " " + GameClock.Hour(tick).ToString("00") + ":" + GameClock.Minute(tick).ToString("00") +
                                 "\nRooms " + sim.State.Rooms.Count + "   transports " + sim.State.Transports.Count + "   batches " + sim.State.Batches.Count + "   speed " + Runner.Speed + "x";
            SystemScheduler scheduler = sim.Scheduler;
            bool on = scheduler.Profiling;
            _debugTimerButton.text = on ? "Time each system: on" : "Time each system: off";
            _debugTimerButton.style.backgroundColor = on ? Active : Idle;

            int systems = scheduler.Count;
            EnsureDebugRows(on ? systems : 0);
            _debugTable.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on)
            {
                _debugNote.text = "Timing is off. Turn it on to see where each tick goes; it adds a little work to every tick.";
                return;
            }
            double sum = 0;
            for (int i = 0; i < systems; i++) sum += scheduler.TotalMilliseconds(i);
            for (int i = 0; i < systems; i++)
            {
                Label[] cells = _debugRows[i + 1];
                double total = scheduler.TotalMilliseconds(i);
                int runs = scheduler.Runs(i);
                cells[0].text = scheduler.SystemName(i);
                cells[1].text = total.ToString("N1");
                cells[2].text = runs > 0 ? (total / runs).ToString("0.000") : "-";
                cells[3].text = scheduler.WorstMilliseconds(i).ToString("0.00");
                cells[4].text = sum > 0 ? (total / sum * 100.0).ToString("0") + "%" : "-";
            }
            _debugNote.text = "Since the last reset. Mean is per run of the system, not per tick; a system with a slower cadence runs less often.";
        }
    }
}
