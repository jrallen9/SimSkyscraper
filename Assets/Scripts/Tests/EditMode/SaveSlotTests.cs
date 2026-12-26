using System.Collections.Generic;
using System.IO;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using Game.Simulation.Tower;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>The list of saves (Sprint5.md S5-02): several named saves beside the quick save, listed newest first from their headers.</summary>
    public sealed class SaveSlotTests
    {
        private string _root;

        [SetUp]
        public void MakeFolder()
        {
            _root = Path.Combine(Path.GetTempPath(), "simskyscraper-saves-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [TearDown]
        public void RemoveFolder()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        private static TowerSim Tower(int days)
        {
            TowerSim sim = SampleTowers.Build(SampleTower.Small, TestBlueprints.Build(), 3);
            TestTower.Run(sim, days * GameClock.TicksPerDay);
            return sim;
        }

        [Test]
        public void NamesAreCleanedAndGiveSafeFileNames()
        {
            Assert.AreEqual("Tower", SaveSlots.CleanName(null));
            Assert.AreEqual("Tower", SaveSlots.CleanName("   "));
            Assert.AreEqual("Harbour view two", SaveSlots.CleanName("  Harbour   view\ttwo \n"));
            Assert.AreEqual(SaveSlots.MaxNameLength, SaveSlots.CleanName(new string('x', 200)).Length);
            Assert.AreEqual("harbour-view-2.sav", SaveSlots.FileNameFor("Harbour View: 2!"));
            Assert.AreEqual("tower.sav", SaveSlots.FileNameFor("../../"));
            Assert.AreEqual("tower.sav", SaveSlots.FileNameFor(""));
            foreach (char bad in Path.GetInvalidFileNameChars())
                Assert.AreEqual(-1, SaveSlots.FileNameFor("a" + bad + "b").IndexOf(bad), "No character a file system refuses.");
            StringAssert.StartsWith(SaveSlots.FolderPath(_root), SaveSlots.PathFor(_root, "..\\..\\elsewhere"), "A name cannot point outside the saves folder.");
        }

        [Test]
        public void SavesAreListedNewestFirstWithWhatTheirHeadersSay()
        {
            Assert.AreEqual(0, SaveSlots.List(_root).Count, "No folder yet reads as no saves.");
            TowerSim early = Tower(1), late = Tower(3);
            SaveSlots.Write(_root, "First tower", early, "0.5.0", "2026-12-26T10:00:00.0000000Z");
            SaveSlots.Write(_root, "Second tower", late, "0.5.0", "2026-12-26T12:30:00.0000000Z");
            SaveCodec.WriteFile(SaveSlots.QuickSavePath(_root), SaveCodec.Save(early, "0.5.0", "Tower", "2026-12-26T11:00:00.0000000Z"));

            List<SaveSlot> slots = SaveSlots.List(_root);
            Assert.AreEqual(3, slots.Count);
            Assert.AreEqual("Second tower", slots[0].Name);
            Assert.AreEqual(SaveSlots.QuickSaveName, slots[1].Name);
            Assert.IsTrue(slots[1].IsQuickSave);
            Assert.AreEqual("First tower", slots[2].Name);
            foreach (SaveSlot slot in slots) { Assert.IsTrue(slot.Readable, slot.Problem); Assert.AreEqual(SaveCodec.CurrentFormatVersion, slot.FormatVersion); }
            Assert.AreEqual(late.CurrentDay, slots[0].Day);
            Assert.AreEqual(late.State.Economy.Balance, slots[0].Balance);
            Assert.Greater(slots[0].Population, 0);
            StringAssert.Contains("Day " + (late.CurrentDay + 1), SaveSlots.Describe(slots[0], "26 Dec 2026, 12:30"));
            StringAssert.Contains("Saved 26 Dec 2026, 12:30", SaveSlots.Describe(slots[0], "26 Dec 2026, 12:30"));
            System.DateTime at;
            Assert.IsTrue(SaveSlots.TrySavedAt(slots[0], out at));
            Assert.AreEqual(new System.DateTime(2026, 12, 26, 12, 30, 0, System.DateTimeKind.Utc), at);

            // A listed save loads, and is the tower that was saved.
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(slots[0].Path), TestBlueprints.Build(), out loaded, out header, out error), error);
            Assert.AreEqual(late.ComputeStateHash(), loaded.ComputeStateHash());
            Assert.AreEqual("Second tower", header.TowerName);
        }

        [Test]
        public void SavingUnderTheSameNameOverwritesAndDeletingRemovesOnlyThatSave()
        {
            TowerSim sim = Tower(1);
            Assert.IsFalse(SaveSlots.Exists(_root, "Harbour view"));
            SaveSlots.Write(_root, "Harbour view", sim, "0.5.0", "2026-12-26T10:00:00.0000000Z");
            Assert.IsTrue(SaveSlots.Exists(_root, "harbour VIEW!"), "The same file, so the screen can ask before overwriting.");
            TestTower.Run(sim, GameClock.TicksPerDay);
            SaveSlots.Write(_root, "Harbour view", sim, "0.5.0", "2026-12-26T11:00:00.0000000Z");
            SaveSlots.Write(_root, "Other", sim, "0.5.0", "2026-12-26T09:00:00.0000000Z");
            List<SaveSlot> slots = SaveSlots.List(_root);
            Assert.AreEqual(2, slots.Count);
            Assert.AreEqual(sim.CurrentDay, slots[0].Day, "The later save replaced the earlier one.");

            Assert.IsTrue(SaveSlots.Delete(_root, slots[0]));
            Assert.IsFalse(SaveSlots.Delete(_root, slots[0]), "Already gone.");
            slots = SaveSlots.List(_root);
            Assert.AreEqual(1, slots.Count);
            Assert.AreEqual("Other", slots[0].Name);

            // Nothing outside the saves is ever deleted, whatever a slot claims.
            string outside = Path.Combine(_root, "notes.txt");
            File.WriteAllText(outside, "keep");
            Assert.IsFalse(SaveSlots.Delete(_root, new SaveSlot { Path = outside }));
            string stray = Path.Combine(_root, "Elsewhere.sav");
            File.WriteAllText(stray, "keep");
            Assert.IsFalse(SaveSlots.Delete(_root, new SaveSlot { Path = stray }));
            Assert.IsTrue(File.Exists(outside) && File.Exists(stray));
        }

        [Test]
        public void ADamagedOrNewerSaveIsListedWithTheReasonAndNotHidden()
        {
            Directory.CreateDirectory(SaveSlots.FolderPath(_root));
            File.WriteAllBytes(Path.Combine(SaveSlots.FolderPath(_root), "broken.sav"), new byte[] { 1, 2, 3, 4, 5 });
            SaveCodec.WriteFile(Path.Combine(SaveSlots.FolderPath(_root), "not-a-save.sav"), "{ \"Something\": 1 }");
            string newer = SaveCodec.Save(Tower(0), "9.9.9", "From the future", "2027-01-01T00:00:00.0000000Z")
                .Replace("\"SaveFormatVersion\": " + SaveCodec.CurrentFormatVersion, "\"SaveFormatVersion\": " + (SaveCodec.CurrentFormatVersion + 5));
            SaveCodec.WriteFile(Path.Combine(SaveSlots.FolderPath(_root), "future.sav"), newer);

            List<SaveSlot> slots = SaveSlots.List(_root);
            Assert.AreEqual(3, slots.Count);
            foreach (SaveSlot slot in slots)
            {
                Assert.IsFalse(slot.Readable, slot.Name);
                Assert.IsNotEmpty(slot.Problem);
                Assert.AreEqual(slot.Problem, SaveSlots.Describe(slot, ""));
            }
            Assert.AreEqual("From the future", slots[0].Name);
            StringAssert.Contains("newer version", slots[0].Problem);
        }

        [Test]
        public void ASuggestedNameSaysWhatIsBeingPlayedAndTheDay()
        {
            BlueprintDatabase db = TestBlueprints.Build();
            Assert.AreEqual("Tower, day 1", SaveSlots.SuggestName(new TowerSim(db, SimSettings.Default(1))));
            StringAssert.StartsWith("Sky link, day 1", SaveSlots.SuggestName(Scenarios.Start(db, TestBlueprints.SkyLink, 1)));
        }

        [Test]
        public void TheTitleScreenOffersLoadWhenAnySaveCanBeRead()
        {
            Assert.IsFalse(TitleMenu.AnyLoadable(SaveSlots.List(_root)));
            Directory.CreateDirectory(SaveSlots.FolderPath(_root));
            File.WriteAllBytes(Path.Combine(SaveSlots.FolderPath(_root), "broken.sav"), new byte[] { 1, 2, 3 });
            Assert.IsFalse(TitleMenu.AnyLoadable(SaveSlots.List(_root)), "A damaged file alone is nothing to load.");
            SaveSlots.Write(_root, "Mine", Tower(0), "0.5.0", "2026-12-26T10:00:00.0000000Z");
            List<SaveSlot> slots = SaveSlots.List(_root);
            Assert.IsTrue(TitleMenu.AnyLoadable(slots));
            StringAssert.Contains("Mine", TitleMenu.LoadHint(slots));
            StringAssert.Contains("2 saved", TitleMenu.LoadHint(slots));
            Assert.AreEqual("No saved game yet.", TitleMenu.LoadHint(new List<SaveSlot>()));
        }
    }
}
