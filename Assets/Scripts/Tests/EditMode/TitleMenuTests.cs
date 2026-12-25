using Game.Simulation.Core;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// The title screen and the menu for leaving a game (owner's notes of 25 December 2026): the entries are the owner's
    /// own words in the owner's order, an entry that cannot work cannot be chosen, and the game knows when leaving
    /// without saving would lose something.
    /// </summary>
    public sealed class TitleMenuTests
    {
        [Test]
        public void TheTitleScreenHasTheOwnersFourEntriesInOrder()
        {
            var labels = new string[TitleMenu.Choices.Length];
            for (int i = 0; i < labels.Length; i++) labels[i] = TitleMenu.Label(TitleMenu.Choices[i]);
            Assert.AreEqual(new[] { "New Tower", "Challenge Mode", "Load Game", "Exit Game" }, labels);
            Assert.IsNotEmpty(TitleMenu.GameTitle);
        }

        [Test]
        public void TheLeaveMenuHasTheOwnersThreeEntriesAndOnlyTheFirstDoesNotSave()
        {
            var labels = new string[TitleMenu.LeaveChoices.Length];
            for (int i = 0; i < labels.Length; i++) labels[i] = TitleMenu.Label(TitleMenu.LeaveChoices[i]);
            Assert.AreEqual(new[] { "Exit to Menu", "Save and Main Menu", "Save and Exit Game" }, labels);
            Assert.IsFalse(TitleMenu.Saves(LeaveChoice.ExitToMenu));
            Assert.IsTrue(TitleMenu.Saves(LeaveChoice.SaveAndMainMenu));
            Assert.IsTrue(TitleMenu.Saves(LeaveChoice.SaveAndExitGame));
            Assert.IsFalse(TitleMenu.Quits(LeaveChoice.ExitToMenu));
            Assert.IsFalse(TitleMenu.Quits(LeaveChoice.SaveAndMainMenu));
            Assert.IsTrue(TitleMenu.Quits(LeaveChoice.SaveAndExitGame));
        }

        [Test]
        public void LoadGameNeedsASaveAndChallengeModeNeedsAScenario()
        {
            Assert.IsFalse(TitleMenu.Enabled(TitleChoice.LoadGame, false, 4));
            Assert.IsTrue(TitleMenu.Enabled(TitleChoice.LoadGame, true, 4));
            Assert.IsFalse(TitleMenu.Enabled(TitleChoice.ChallengeMode, true, 0));
            Assert.IsTrue(TitleMenu.Enabled(TitleChoice.ChallengeMode, false, 1));
            Assert.IsTrue(TitleMenu.Enabled(TitleChoice.NewTower, false, 0));
            Assert.IsTrue(TitleMenu.Enabled(TitleChoice.ExitGame, false, 0));
            // An entry that cannot be chosen says why.
            StringAssert.Contains("No saved game", TitleMenu.Hint(TitleChoice.LoadGame, false, 4, ""));
            StringAssert.Contains("25 Dec 2026", TitleMenu.Hint(TitleChoice.LoadGame, true, 4, "25 Dec 2026, 14:03"));
            StringAssert.Contains("No challenges", TitleMenu.Hint(TitleChoice.ChallengeMode, true, 0, ""));
        }

        [Test]
        public void TheLeaveMenuSaysWhenExitToMenuWouldLoseWork()
        {
            StringAssert.Contains("not saved", TitleMenu.LeaveNote(true));
            StringAssert.Contains("without saving", TitleMenu.LeaveNote(true));
            StringAssert.DoesNotContain("not saved", TitleMenu.LeaveNote(false));
        }

        [Test]
        public void ANewGameIsCleanAndTimeOrABuildWhilePausedMakesItUnsaved()
        {
            var unsaved = new UnsavedChanges();
            Assert.IsFalse(unsaved.Unsaved(null));
            TowerSim sim = new TowerSim(TestBlueprints.Build(), SimSettings.Default(1));
            Assert.IsFalse(unsaved.Unsaved(sim), "a game just started has nothing to lose");
            Assert.IsFalse(unsaved.Unsaved(sim), "asking again changes nothing");

            sim.Tick();
            Assert.IsTrue(unsaved.Unsaved(sim), "time has passed");
            unsaved.MarkSaved(sim);
            Assert.IsFalse(unsaved.Unsaved(sim));

            // Built while paused: the clock has not moved, but a command was given.
            sim.Enqueue(Command.PlaceFloor(10, 0, 0, 6, 1));
            sim.ApplyPendingCommands();
            Assert.IsTrue(unsaved.Unsaved(sim), "something was built while paused");
            unsaved.MarkSaved(sim);
            Assert.IsFalse(unsaved.Unsaved(sim));

            // Another game, new or loaded, starts clean.
            TowerSim other = new TowerSim(TestBlueprints.Build(), SimSettings.Default(2));
            other.Tick();
            Assert.IsFalse(unsaved.Unsaved(other));
            other.Tick();
            Assert.IsTrue(unsaved.Unsaved(other));
        }
    }
}
