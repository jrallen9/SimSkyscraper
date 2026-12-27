using System.Collections.Generic;
using Game.Simulation.Save;

namespace Game.Simulation.Core
{
    /// <summary>The entries of the title screen, in the order they are shown.</summary>
    public enum TitleChoice { NewTower, ChallengeMode, LoadGame, ExitGame }

    /// <summary>The entries of the menu the red cross opens in a running game, in the order they are shown.</summary>
    public enum LeaveChoice { ExitToMenu, SaveAndMainMenu, SaveAndExitGame }

    /// <summary>
    /// The wording and the rules of the title screen and of the menu for leaving a game (owner's notes of 25 December 2026).
    /// Kept beside the rules, away from the screen code, so the words can be tested and changed in one place. The game's
    /// name is not final: <see cref="GameTitle"/> is the only place the title screen reads it from.
    /// </summary>
    public static class TitleMenu
    {
        /// <summary>The name on the title screen. A working title until the setting brief (Sprint4.md S4-09) names the game.</summary>
        public static string GameTitle { get { return Loc.T("title.game_title"); } }

        public static readonly TitleChoice[] Choices = { TitleChoice.NewTower, TitleChoice.ChallengeMode, TitleChoice.LoadGame, TitleChoice.ExitGame };
        public static readonly LeaveChoice[] LeaveChoices = { LeaveChoice.ExitToMenu, LeaveChoice.SaveAndMainMenu, LeaveChoice.SaveAndExitGame };

        public static string Label(TitleChoice choice)
        {
            switch (choice)
            {
                case TitleChoice.NewTower: return Loc.T("title.new_tower");
                case TitleChoice.ChallengeMode: return Loc.T("title.challenge_mode");
                case TitleChoice.LoadGame: return Loc.T("title.load_game");
                default: return Loc.T("title.exit_game");
            }
        }

        /// <summary>One line under the entry: what it leads to, or why it cannot be chosen.</summary>
        public static string Hint(TitleChoice choice, bool hasSave, int scenarios, string savedAt)
        {
            switch (choice)
            {
                case TitleChoice.NewTower: return Loc.T("title.a_sandbox_on_an_empty_plot");
                case TitleChoice.ChallengeMode:
                    return scenarios <= 0 ? Loc.T("title.no_challenges_are_installed") : scenarios == 1 ? Loc.T("title.one_challenge_with_goals_and_a") : Loc.T("title.challenges_with_goals_and_a_last", scenarios);
                case TitleChoice.LoadGame:
                    return !hasSave ? Loc.T("title.no_saved_game_yet") : string.IsNullOrEmpty(savedAt) ? Loc.T("title.carry_on_with_the_saved_tower") : Loc.T("title.carry_on_with_the_tower_saved", savedAt);
                default: return "";
            }
        }

        /// <summary>True when the list of saves holds one that can be loaded (Sprint5.md S5-02).</summary>
        public static bool AnyLoadable(IList<SaveSlot> slots)
        {
            if (slots == null) return false;
            for (int i = 0; i < slots.Count; i++) if (slots[i].Readable) return true;
            return false;
        }

        /// <summary>The line under Load Game when there is a list of saves: how many, and the newest by name.</summary>
        public static string LoadHint(IList<SaveSlot> slots)
        {
            if (!AnyLoadable(slots)) return Loc.T("title.no_saved_game_yet");
            SaveSlot newest = null;
            for (int i = 0; i < slots.Count && newest == null; i++) if (slots[i].Readable) newest = slots[i];
            return slots.Count == 1 ? Loc.T("title.one_saved_tower", newest.Name) : Loc.T("title.saved_towers_the_newest_is", slots.Count, newest.Name);
        }

        /// <summary>Load Game needs a save and Challenge Mode needs a scenario; the other two can always be chosen.</summary>
        public static bool Enabled(TitleChoice choice, bool hasSave, int scenarios)
        {
            if (choice == TitleChoice.LoadGame) return hasSave;
            if (choice == TitleChoice.ChallengeMode) return scenarios > 0;
            return true;
        }

        public static string Label(LeaveChoice choice)
        {
            switch (choice)
            {
                case LeaveChoice.ExitToMenu: return Loc.T("title.exit_to_menu");
                case LeaveChoice.SaveAndMainMenu: return Loc.T("title.save_and_main_menu");
                default: return Loc.T("title.save_and_exit_game");
            }
        }

        /// <summary>Only Exit to Menu leaves without saving.</summary>
        public static bool Saves(LeaveChoice choice) { return choice != LeaveChoice.ExitToMenu; }

        /// <summary>True when the choice closes the game; false when it goes to the title screen.</summary>
        public static bool Quits(LeaveChoice choice) { return choice == LeaveChoice.SaveAndExitGame; }

        /// <summary>The line at the top of the leave menu. It says plainly when Exit to Menu would throw work away.</summary>
        public static string LeaveNote(bool unsaved)
        {
            return unsaved
                ? Loc.T("title.this_tower_has_changes_that_are")
                : Loc.T("title.nothing_has_changed_since_the_last");
        }
    }

    /// <summary>
    /// Knows whether the game on screen differs from what was last saved, loaded or started. It compares the clock and the
    /// count of commands given, so time passing and anything built, demolished or switched while paused all count, and being
    /// asked twice about the same moment does not.
    /// </summary>
    public sealed class UnsavedChanges
    {
        private object _game;
        private long _tick;
        private int _commands;

        /// <summary>Marks the game as it stands now as saved. A game that was never marked counts as newly started, so it is clean.</summary>
        public void MarkSaved(TowerSim sim)
        {
            _game = sim;
            if (sim == null) return;
            _tick = sim.State.Clock.Tick;
            _commands = sim.State.NextCommandId;
        }

        public bool Unsaved(TowerSim sim)
        {
            if (sim == null) return false;
            if (!ReferenceEquals(sim, _game)) { MarkSaved(sim); return false; }
            return sim.State.Clock.Tick != _tick || sim.State.NextCommandId != _commands;
        }
    }
}
