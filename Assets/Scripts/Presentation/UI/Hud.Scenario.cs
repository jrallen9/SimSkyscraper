using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Starting a game and following a scenario (Formulas.md 66). "New game" in the top bar opens a window with the
    /// sandbox and its start options, and one entry per scenario. While a scenario is played, a button in the top bar
    /// shows goals met and days left, and opens the goals window; the window opens by itself when the scenario is won
    /// or lost. All the wording comes from <see cref="ScenarioText"/>, beside the rules.
    /// </summary>
    public sealed partial class Hud
    {
        private VisualElement _newGamePanel, _newGameRows, _goalsPanel;
        private Label _goalsText;
        private Button _goalsButton, _fundsButton, _roomsButton, _economyButton;
        private SandboxOptions _sandbox;
        private TowerSim _scenarioSim;
        private ScenarioStatus _scenarioStatus;
        private long _scenarioTick = -1;

        private VisualElement NewWindow(VisualElement root, string heading, System.Action close, int width)
        {
            var panel = new VisualElement();
            panel.style.position = Position.Absolute;
            panel.style.top = 56;
            panel.style.left = 250;
            panel.style.width = width;
            panel.style.backgroundColor = Window;
            panel.style.paddingLeft = panel.style.paddingRight = 12;
            panel.style.paddingTop = panel.style.paddingBottom = 8;
            panel.style.display = DisplayStyle.None;
            root.Add(panel);
            var title = new VisualElement();
            title.style.flexDirection = FlexDirection.Row;
            title.style.justifyContent = Justify.SpaceBetween;
            title.style.alignItems = Align.Center;
            Label text = Text(title, heading);
            text.style.unityFontStyleAndWeight = FontStyle.Bold;
            NewButton(title, "Close", close);
            panel.Add(title);
            return panel;
        }

        private void BuildScenarioPanels(VisualElement root)
        {
            _newGamePanel = NewWindow(root, "New game", () => ToggleNewGame(), 520);
            var scroll = new ScrollView();
            scroll.style.maxHeight = 560;
            _newGamePanel.Add(scroll);
            _newGameRows = scroll;

            _goalsPanel = NewWindow(root, "Scenario goals", () => ToggleGoals(), 440);
            _goalsText = Text(_goalsPanel, "");
            _goalsText.style.whiteSpace = WhiteSpace.Normal;
        }

        private bool NewGameOpen { get { return _newGamePanel != null && _newGamePanel.style.display != DisplayStyle.None; } }
        private bool GoalsOpen { get { return _goalsPanel != null && _goalsPanel.style.display != DisplayStyle.None; } }

        private void ToggleNewGame()
        {
            bool show = !NewGameOpen;
            _newGamePanel.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show) { _goalsPanel.style.display = DisplayStyle.None; FillNewGame(); }
        }

        private void ToggleGoals()
        {
            bool show = !GoalsOpen;
            _goalsPanel.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (show)
            {
                _newGamePanel.style.display = DisplayStyle.None;
                if (Runner.Sim != null) _goalsText.text = ScenarioText.Full(Runner.Sim);
            }
        }

        private static string FundsText(SandboxFunds funds, BalanceDef balance)
        {
            float scale = funds == SandboxFunds.Lean ? balance.SandboxFundsLean : funds == SandboxFunds.Generous ? balance.SandboxFundsGenerous : 1f;
            string name = funds == SandboxFunds.Lean ? "lean" : funds == SandboxFunds.Generous ? "generous" : "standard";
            return "Starting money: " + name + " (" + ((long)(balance.StartingBalance * (double)scale)).ToString("N0") + ")";
        }

        private static string EconomyText(SandboxEconomy economy)
        {
            return "Outside economy: " + (economy == SandboxEconomy.Calm ? "calm (half the swing)" : economy == SandboxEconomy.Stormy ? "stormy (half as much swing again)" : "standard");
        }

        private void RefreshSandboxButtons(BalanceDef balance)
        {
            _fundsButton.text = FundsText(_sandbox.Funds, balance);
            _roomsButton.text = _sandbox.EverythingOpen ? "Rooms: every room open from the start" : "Rooms: earned through research";
            _economyButton.text = EconomyText(_sandbox.Economy);
        }

        /// <summary>The window's entries are made each time it opens, from the scenarios in the game's data.</summary>
        private void FillNewGame()
        {
            _newGameRows.Clear();
            TowerSim sim = Runner.Sim;
            if (sim == null) return;
            BalanceDef balance = sim.Balance;

            Label sandbox = Text(_newGameRows, "Sandbox\nA plot in " + Setting.City + ", chartered to you by " + Setting.CharterBody + ". Build what you like for as long as you like. A sandbox cannot be lost: a tower that cannot pay gets a loan and a way back. Each button below changes one choice.");
            sandbox.style.whiteSpace = WhiteSpace.Normal;
            sandbox.style.marginBottom = 4;
            _fundsButton = NewButton(_newGameRows, "", () => { _sandbox.Funds = (SandboxFunds)(((int)_sandbox.Funds + 1) % 3); RefreshSandboxButtons(balance); });
            _roomsButton = NewButton(_newGameRows, "", () => { _sandbox.EverythingOpen = !_sandbox.EverythingOpen; RefreshSandboxButtons(balance); });
            _economyButton = NewButton(_newGameRows, "", () => { _sandbox.Economy = (SandboxEconomy)(((int)_sandbox.Economy + 1) % 3); RefreshSandboxButtons(balance); });
            RefreshSandboxButtons(balance);
            Button start = NewButton(_newGameRows, "Start a sandbox (replaces this tower)", () => { ToggleNewGame(); Flash(World.NewSandbox(_sandbox)); });
            start.style.backgroundColor = Active;
            start.style.marginBottom = 12;

            IReadOnlyList<ScenarioDef> scenarios = sim.Blueprints.Scenarios;
            if (scenarios.Count > 0)
            {
                Label heading = Text(_newGameRows, "Scenarios\nA start, goals and a last day. Only a scenario can be lost.");
                heading.style.whiteSpace = WhiteSpace.Normal;
                heading.style.marginBottom = 4;
            }
            for (int i = 0; i < scenarios.Count; i++)
            {
                ScenarioDef def = scenarios[i];
                Label text = Text(_newGameRows, ScenarioText.Describe(def, balance));
                text.style.whiteSpace = WhiteSpace.Normal;
                string id = def.Id;
                Button play = NewButton(_newGameRows, "Play " + def.Title + " (replaces this tower)", () => { ToggleNewGame(); Flash(World.NewScenario(id)); });
                play.style.backgroundColor = Active;
                play.style.marginBottom = 10;
            }
        }

        /// <summary>
        /// Keeps the goals button and window in step with the game. A new or loaded game closes the window, or opens it on
        /// the brief when a scenario has just begun; winning or losing pauses the game and opens it on the outcome.
        /// </summary>
        private void RefreshScenario(TowerSim sim)
        {
            if (_goalsButton == null) return;
            ScenarioState st = sim.State.Scenario;
            bool has = st.Status != ScenarioStatus.None && sim.Scenario != null;
            long tick = sim.State.Clock.Tick;
            bool newSim = sim != _scenarioSim;
            bool ended = !newSim && st.Status != _scenarioStatus;
            if (newSim || ended || tick < _scenarioTick || tick - _scenarioTick >= 30)
            {
                // The goals walk every room, so the line is rewritten twice a game hour, not every tick.
                _scenarioTick = tick;
                _goalsButton.style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
                if (has) _goalsButton.text = ScenarioText.Short(sim);
                if (has && GoalsOpen) _goalsText.text = ScenarioText.Full(sim, _text);
            }
            if (newSim)
            {
                _scenarioSim = sim;
                _scenarioStatus = st.Status;
                bool begin = has && st.Status == ScenarioStatus.Running && st.DaysPlayed == 0;
                if (GoalsOpen != begin) ToggleGoals();
            }
            else if (ended)
            {
                _scenarioStatus = st.Status;
                Runner.SetSpeed(0);
                if (!GoalsOpen) ToggleGoals();
                else _goalsText.text = ScenarioText.Full(sim, _text);
                Flash(st.Status == ScenarioStatus.Won ? "Scenario won." : "Scenario lost.");
            }
        }
    }
}
