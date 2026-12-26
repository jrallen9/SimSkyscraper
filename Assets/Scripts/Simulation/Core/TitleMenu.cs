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
        public const string GameTitle = "SimSkyscraper";

        public static readonly TitleChoice[] Choices = { TitleChoice.NewTower, TitleChoice.ChallengeMode, TitleChoice.LoadGame, TitleChoice.ExitGame };
        public static readonly LeaveChoice[] LeaveChoices = { LeaveChoice.ExitToMenu, LeaveChoice.SaveAndMainMenu, LeaveChoice.SaveAndExitGame };

        public static string Label(TitleChoice choice)
        {
            switch (choice)
            {
                case TitleChoice.NewTower: return "New Tower";
                case TitleChoice.ChallengeMode: return "Challenge Mode";
                case TitleChoice.LoadGame: return "Load Game";
                default: return "Exit Game";
            }
        }

        /// <summary>One line under the entry: what it leads to, or why it cannot be chosen.</summary>
        public static string Hint(TitleChoice choice, bool hasSave, int scenarios, string savedAt)
        {
            switch (choice)
            {
                case TitleChoice.NewTower: return "A sandbox on an empty plot. It cannot be lost.";
                case TitleChoice.ChallengeMode:
                    return scenarios <= 0 ? "No challenges are installed." : scenarios == 1 ? "One challenge with goals and a last day." : scenarios + " challenges with goals and a last day.";
                case TitleChoice.LoadGame:
                    return !hasSave ? "No saved game yet." : string.IsNullOrEmpty(savedAt) ? "Carry on with the saved tower." : "Carry on with the tower saved " + savedAt + ".";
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
            if (!AnyLoadable(slots)) return "No saved game yet.";
            SaveSlot newest = null;
            for (int i = 0; i < slots.Count && newest == null; i++) if (slots[i].Readable) newest = slots[i];
            return slots.Count == 1 ? "One saved tower: " + newest.Name + "." : slots.Count + " saved towers. The newest is " + newest.Name + ".";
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
                case LeaveChoice.ExitToMenu: return "Exit to Menu";
                case LeaveChoice.SaveAndMainMenu: return "Save and Main Menu";
                default: return "Save and Exit Game";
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
                ? "This tower has changes that are not saved. Exit to Menu leaves without saving them."
                : "Nothing has changed since the last save.";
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
