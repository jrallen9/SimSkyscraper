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
        /// <summary>What the New game window lists: both kinds from the top bar, one kind from each entry of the title screen.</summary>
        private enum NewGameMode { Both, Sandbox, Scenarios }

        private VisualElement _newGamePanel, _newGameRows, _goalsPanel;
        private Label _goalsText, _newGameHeading;
        private NewGameMode _newGameMode;
        private Button _goalsButton, _playOnButton, _fundsButton, _roomsButton, _economyButton;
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
            NewButton(title, Loc.T("scenario.close"), close);
            panel.Add(title);
            return panel;
        }

        private void BuildScenarioPanels(VisualElement root)
        {
            _newGamePanel = NewWindow(root, Loc.T("scenario.new_game"), () => ToggleNewGame(), 520);
            _newGameHeading = _newGamePanel.Q<Label>();
            var scroll = new ScrollView();
            scroll.style.maxHeight = 560;
            _newGamePanel.Add(scroll);
            _newGameRows = scroll;

            _goalsPanel = NewWindow(root, Loc.T("scenario.scenario_goals"), () => ToggleGoals(), 440);
            _goalsText = Text(_goalsPanel, "");
            _goalsText.style.whiteSpace = WhiteSpace.Normal;
            // Shown only while the scenario is lost: keeps the tower and plays on as a sandbox (Formulas.md 81).
            _playOnButton = NewButton(_goalsPanel, ScenarioText.PlayOnLabel, () =>
            {
                if (Runner == null || Runner.Sim == null || Runner.Sim.Validate(Command.PlayOn()) != RejectReason.None) return;
                Runner.Enqueue(Command.PlayOn());
                _playOnButton.style.display = DisplayStyle.None;
            });
            _playOnButton.style.backgroundColor = Active;
            _playOnButton.style.marginTop = 8;
            _playOnButton.style.display = DisplayStyle.None;
        }

        private bool NewGameOpen { get { return _newGamePanel != null && _newGamePanel.style.display != DisplayStyle.None; } }
        private bool GoalsOpen { get { return _goalsPanel != null && _goalsPanel.style.display != DisplayStyle.None; } }

        private void ToggleNewGame()
        {
            if (NewGameOpen) CloseNewGame();
            else OpenNewGame(NewGameMode.Both);
        }

        private void CloseNewGame()
        {
            _newGamePanel.style.display = DisplayStyle.None;
        }

        /// <summary>
        /// Opens the window on the sandbox, the scenarios or both. On the title screen it stands beside the menu column and
        /// above the title's layer; in a game it stands where it always did.
        /// </summary>
        private void OpenNewGame(NewGameMode mode)
        {
            _newGameMode = mode;
            if (SavesOpen) CloseSaves();
            _newGameHeading.text = mode == NewGameMode.Sandbox ? TitleMenu.Label(TitleChoice.NewTower) : mode == NewGameMode.Scenarios ? TitleMenu.Label(TitleChoice.ChallengeMode) : Loc.T("scenario.new_game");
            bool onTitle = TitleOpen;
            _newGamePanel.style.left = onTitle ? TitleColumnWidth + 32f : 250f;
            _newGamePanel.style.top = onTitle ? 96f : 56f;
            _newGamePanel.style.display = DisplayStyle.Flex;
            if (onTitle)
            {
                _newGamePanel.style.visibility = Visibility.Visible;
                _newGamePanel.BringToFront();
            }
            _goalsPanel.style.display = DisplayStyle.None;
            FillNewGame();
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
            string name = funds == SandboxFunds.Lean ? Loc.T("scenario.lean") : funds == SandboxFunds.Generous ? Loc.T("scenario.generous") : Loc.T("scenario.standard");
            return Loc.T("scenario.starting_money", name, ((long)(balance.StartingBalance * (double)scale)).ToString("N0"));
        }

        private static string EconomyText(SandboxEconomy economy)
        {
            return Loc.T("scenario.outside_economy", (economy == SandboxEconomy.Calm ? Loc.T("scenario.calm_half_the_swing") : economy == SandboxEconomy.Stormy ? Loc.T("scenario.stormy_half_as_much_swing_again") : Loc.T("scenario.standard")));
        }

        private void RefreshSandboxButtons(BalanceDef balance)
        {
            _fundsButton.text = FundsText(_sandbox.Funds, balance);
            _roomsButton.text = _sandbox.EverythingOpen ? Loc.T("scenario.rooms_every_room_open_from_the") : Loc.T("scenario.rooms_earned_through_research");
            _economyButton.text = EconomyText(_sandbox.Economy);
        }

        /// <summary>The window's entries are made each time it opens, from the scenarios in the game's data.</summary>
        private void FillNewGame()
        {
            _newGameRows.Clear();
            TowerSim sim = Runner.Sim;
            if (sim == null) return;
            BalanceDef balance = sim.Balance;
            // From the title screen nothing is replaced: the tower behind it is not the player's.
            string replaces = TitleOpen ? "" : Loc.T("scenario.replaces_this_tower");
            if (_newGameMode != NewGameMode.Scenarios)
            {
                Label sandbox = Text(_newGameRows, Loc.T("scenario.sandbox_a_plot_in_chartered_to", Setting.City, Setting.CharterBody));
                sandbox.style.whiteSpace = WhiteSpace.Normal;
                sandbox.style.marginBottom = 4;
                _fundsButton = NewButton(_newGameRows, "", () => { _sandbox.Funds = (SandboxFunds)(((int)_sandbox.Funds + 1) % 3); RefreshSandboxButtons(balance); });
                _roomsButton = NewButton(_newGameRows, "", () => { _sandbox.EverythingOpen = !_sandbox.EverythingOpen; RefreshSandboxButtons(balance); });
                _economyButton = NewButton(_newGameRows, "", () => { _sandbox.Economy = (SandboxEconomy)(((int)_sandbox.Economy + 1) % 3); RefreshSandboxButtons(balance); });
                RefreshSandboxButtons(balance);
                Button start = NewButton(_newGameRows, Loc.T("scenario.start_a_sandbox", replaces), () => { CloseNewGame(); AfterStart(World.NewSandbox(_sandbox)); });
                start.style.backgroundColor = Active;
                start.style.marginBottom = 12;
            }
            if (_newGameMode == NewGameMode.Sandbox) return;

            IReadOnlyList<ScenarioDef> scenarios = sim.Blueprints.Scenarios;
            if (scenarios.Count > 0)
            {
                Label heading = Text(_newGameRows, Loc.T("scenario.scenarios_a_start_goals_and_a"));
                heading.style.whiteSpace = WhiteSpace.Normal;
                heading.style.marginBottom = 4;
            }
            for (int i = 0; i < scenarios.Count; i++)
            {
                ScenarioDef def = scenarios[i];
                Label text = Text(_newGameRows, ScenarioText.Describe(def, balance));
                text.style.whiteSpace = WhiteSpace.Normal;
                string id = def.Id;
                Button play = NewButton(_newGameRows, Loc.T("scenario.play", def.Title, replaces), () => { CloseNewGame(); AfterStart(World.NewScenario(id)); });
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
                if (_playOnButton != null) _playOnButton.style.display = st.Status == ScenarioStatus.Lost ? DisplayStyle.Flex : DisplayStyle.None;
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
                if (st.Status == ScenarioStatus.PlayingOn)
                {
                    // The player's own choice: no pause, and the window shows what it now means.
                    if (GoalsOpen) _goalsText.text = ScenarioText.Full(sim, _text);
                    Flash(Loc.T("scenario.playing_on_as_a_sandbox"));
                    return;
                }
                Runner.SetSpeed(0);
                if (!GoalsOpen) ToggleGoals();
                else _goalsText.text = ScenarioText.Full(sim, _text);
                Flash(st.Status == ScenarioStatus.Won ? Loc.T("scenario.scenario_won") : Loc.T("scenario.scenario_lost"));
            }
        }
    }
}
