using System.Collections.Generic;
using Game.Presentation.Controllers;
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
        private static readonly LocList DebugColumnTitles = new LocList("debug.system", "debug.total_ms", "debug.mean_ms", "debug.worst_ms", "debug.share");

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
            Label heading = Text(title, Loc.T("debug.debug_console_to_close"));
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            NewButton(title, Loc.T("debug.close"), () => ToggleDebug());
            _debugPanel.Add(title);

            _debugReadout = Text(_debugPanel, "");
            _debugReadout.style.whiteSpace = WhiteSpace.Normal;
            _debugReadout.style.fontSize = 12;

            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.marginTop = 4;
            _debugPanel.Add(buttons);
            Button unlockAll = NewButton(buttons, Loc.T("debug.unlock_all_research"), () =>
            {
                if (Runner.Sim == null) return;
                foreach (string unlock in ResearchRoster.Everything(Runner.Sim.Blueprints)) Runner.Enqueue(Command.Unlock(unlock));
            });
            unlockAll.tooltip = Loc.T("debug.hands_the_tower_every_room_and");
            _debugTimerButton = NewButton(buttons, Loc.T("debug.time_each_system_off"), () =>
            {
                TowerSim sim = Runner.Sim;
                if (sim == null) return;
                sim.Scheduler.Profiling = !sim.Scheduler.Profiling;
                if (sim.Scheduler.Profiling) sim.Scheduler.ResetProfile();
                RefreshDebug(sim);
            });
            NewButton(buttons, Loc.T("debug.reset_timings"), () =>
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
            AddCashButton(cash, Loc.T("debug.cash_1m"), 1000000L);
            AddCashButton(cash, Loc.T("debug.10m"), 10000000L);
            AddCashButton(cash, Loc.T("debug.100m"), 100000000L);
            AddCashButton(cash, Loc.T("debug.10m_2"), -10000000L);

            Button skyline = null;
            skyline = NewButton(cash, Loc.T("debug.skyline_follows_research"), () =>
            {
                Views.SkylineView view = World != null ? World.Skyline : null;
                if (view == null) return;
                view.ForceEra = view.ForceEra >= SkylineProgress.MaxEra ? -1 : view.ForceEra + 1;
                skyline.text = view.ForceEra < 0 ? Loc.T("debug.skyline_follows_research") : Loc.T("debug.skyline", SkylineProgress.EraName(view.ForceEra));
            });
            skyline.tooltip = Loc.T("debug.steps_the_city_behind_the_tower");

            // The made-up test language (Sprint5.md S5-03): every word from the text table comes back in marked letters, so
            // plain English on screen is a word that missed the table. Windows are built once, so it starts with the next run.
            Button language = null;
            language = NewButton(cash, TestLanguageLabel(), () =>
            {
                GameText.TestLanguageWanted = !GameText.TestLanguageWanted;
                language.text = TestLanguageLabel();
            });
            language.tooltip = Loc.T("debug.test_language_hint");

            _debugTable = new VisualElement();
            _debugTable.style.marginTop = 4;
            _debugPanel.Add(_debugTable);
            _debugNote = Text(_debugPanel, "");
            _debugNote.style.fontSize = 11;
            _debugNote.style.whiteSpace = WhiteSpace.Normal;
            _debugNote.style.marginTop = 4;
        }

        private static string TestLanguageLabel()
        {
            bool wanted = GameText.TestLanguageWanted;
            if (wanted == Loc.TestLanguage) return Loc.T(wanted ? "debug.test_language_on" : "debug.test_language_off");
            return Loc.T(wanted ? "debug.test_language_on_next_start" : "debug.test_language_off_next_start");
        }

        private void AddCashButton(VisualElement parent, string label, long amount)
        {
            Button button = NewButton(parent, label, () =>
            {
                if (Runner.Sim == null) return;
                Runner.Enqueue(Command.DebugAddCash(amount));
            });
            button.tooltip = Loc.T("debug.it_shows_in_the_budget_on", (amount > 0 ? Loc.T("debug.adds") : Loc.T("debug.takes_away")), System.Math.Abs(amount).ToString("N0"));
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
            _debugReadout.text = Loc.T("debug.tick_day_rooms_transports_batches_speed", tick.ToString("N0"), (GameClock.Day(tick) + 1), GameClock.Hour(tick).ToString("00"), GameClock.Minute(tick).ToString("00"), sim.State.Rooms.Count, sim.State.Transports.Count, sim.State.Batches.Count, Runner.Speed);
            SystemScheduler scheduler = sim.Scheduler;
            bool on = scheduler.Profiling;
            _debugTimerButton.text = on ? Loc.T("debug.time_each_system_on") : Loc.T("debug.time_each_system_off");
            _debugTimerButton.style.backgroundColor = on ? Active : Idle;

            int systems = scheduler.Count;
            EnsureDebugRows(on ? systems : 0);
            _debugTable.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on)
            {
                _debugNote.text = Loc.T("debug.timing_is_off_turn_it_on");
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
            _debugNote.text = Loc.T("debug.since_the_last_reset_mean_is");
        }
    }
}
