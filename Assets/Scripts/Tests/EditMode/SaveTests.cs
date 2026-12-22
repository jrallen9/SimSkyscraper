using System.IO;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>S1-09: minimal save and load.</summary>
    public class SaveTests
    {
        private static TowerSim Busy(ulong seed)
        {
            TowerSim sim = TestTower.NewSim(seed);
            TestTower.BuildScripted(sim, 8, 2);
            TestTower.OccupyAll(sim);
            return sim;
        }

        private static void Script(TowerSim sim, int i)
        {
            if (i == 1200) sim.Enqueue(Command.SetRentSlider(RoomCategory.Residential, 1.4f));
            if (i == 3500) sim.Enqueue(Command.Demolish(TestTower.StairsColumn, 0, 1));
            if (i == 4200) sim.Enqueue(Command.PlaceFloor(TestTower.GroundWidth, 0, 0, 4, 1));
        }

        private static TowerSim Load(string json)
        {
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(json, TestBlueprints.BuildRich(), out sim, out header, out error), error);
            return sim;
        }

        [Test]
        public void SaveAtThreeThousandLoadAndRunToSixThousandMatchesAnUninterruptedRun()
        {
            TowerSim straight = Busy(21);
            for (int i = 0; i < 6000; i++) { Script(straight, i); straight.Tick(); }

            TowerSim first = Busy(21);
            for (int i = 0; i < 3000; i++) { Script(first, i); first.Tick(); }
            Assert.Greater(first.State.Batches.Count, 0, "The save should catch people mid-trip.");
            string json = SaveCodec.Save(first, "0.1.0", "Test Tower", "2026-12-14T00:00:00Z");
            TowerSim loaded = Load(json);
            Assert.AreEqual(first.ComputeStateHash(), loaded.ComputeStateHash(), "Loading changes nothing.");
            for (int i = 3000; i < 6000; i++) { Script(loaded, i); loaded.Tick(); }

            Assert.AreEqual(straight.ComputeStateHash(), loaded.ComputeStateHash());
            Assert.AreEqual(SaveCodec.Save(straight, "0.1.0", "Test Tower", ""), SaveCodec.Save(loaded, "0.1.0", "Test Tower", ""));
        }

        [Test]
        public void SavingTwiceThroughALoadGivesIdenticalText()
        {
            TowerSim sim = Busy(5);
            TestTower.Run(sim, 1700);
            string json = SaveCodec.Save(sim, "0.1.0", "A \"quoted\" name\n", "t");
            TowerSim loaded = Load(json);
            Assert.AreEqual(json, SaveCodec.Save(loaded, "0.1.0", "A \"quoted\" name\n", "t"));
        }

        [Test]
        public void BareFloorSurvivesASave()
        {
            TowerSim sim = Busy(5);
            for (int f = 0; f <= 3; f++) TestTower.Do(sim, Command.PlaceFloor(40, 0, f, 6, 1));
            TowerSim loaded = Load(SaveCodec.Save(sim, "0.1.0", "Floors", "t"));
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            Assert.AreEqual(sim.Grid.BuiltCells, loaded.Grid.BuiltCells);
            Assert.IsTrue(loaded.Grid.Plate[loaded.Grid.Index(45, 0, 3)]);
            Assert.AreEqual(RejectReason.None, loaded.Validate(Command.PlaceRoom(TestBlueprints.Office, 40, 0, 3)));
        }

        [Test]
        public void ASaveWhoseRoomsStandOnNoFloorIsRefused()
        {
            TowerSim sim = Busy(5);
            string json = SaveCodec.Save(sim, "0.1.0", "Old", "t");
            int start = json.IndexOf("\"FloorCells\"");
            Assert.Greater(start, 0);
            int end = json.IndexOf(']', start);
            string old = json.Substring(0, start) + "\"FloorCells\":[" + json.Substring(end);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsFalse(SaveCodec.TryLoad(old, TestBlueprints.BuildRich(), out loaded, out header, out error));
            StringAssert.Contains("no floor", error);
        }

        [Test]
        public void HeaderCarriesVersionsAndSummary()
        {
            TowerSim sim = Busy(5);
            TestTower.Run(sim, 100);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "Spire", "2026-12-14T00:00:00Z"), TestBlueprints.BuildRich(), out loaded, out header, out error), error);
            Assert.AreEqual(SaveCodec.CurrentFormatVersion, header.SaveFormatVersion);
            Assert.AreEqual("0.1.0", header.GameVersion);
            Assert.AreEqual("Spire", header.TowerName);
            Assert.AreEqual(sim.Blueprints.ContentHash, header.BlueprintHash);
            Assert.AreEqual(sim.State.Economy.Balance, header.Summary.Balance);
            Assert.Greater(header.Summary.Population, 0);
        }

        [Test]
        public void PendingCommandsAreSavedAndApplyAfterLoad()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.Queue(sim, Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, 0));
            TowerSim loaded = Load(SaveCodec.Save(sim, "0.1.0", "", ""));
            Assert.AreEqual(0, loaded.State.Rooms.Count);
            loaded.Tick();
            Assert.AreEqual(1, loaded.State.Rooms.Count);
        }

        [Test]
        public void AnUnknownFormatVersionIsRefusedWithAClearErrorNotAnException()
        {
            TowerSim sim = Busy(5);
            string json = SaveCodec.Save(sim, "0.1.0", "", "");
            Assert.IsTrue(json.Contains("\"SaveFormatVersion\": " + SaveCodec.CurrentFormatVersion));
            TowerSim loaded; SaveHeader header; string error;

            Assert.IsFalse(SaveCodec.TryLoad(json.Replace("\"SaveFormatVersion\": " + SaveCodec.CurrentFormatVersion, "\"SaveFormatVersion\": 99"), TestBlueprints.BuildRich(), out loaded, out header, out error));
            Assert.IsNull(loaded);
            StringAssert.Contains("newer version", error);
            StringAssert.Contains("99", error);

            Assert.IsFalse(SaveCodec.TryLoad(json.Replace("\"SaveFormatVersion\": " + SaveCodec.CurrentFormatVersion, "\"SaveFormatVersion\": 0"), TestBlueprints.BuildRich(), out loaded, out header, out error));
            StringAssert.Contains("cannot read", error);

            // Format 1 held the deep-floor tower with corridors; the side-on model cannot carry it over.
            Assert.IsFalse(SaveCodec.TryLoad(json.Replace("\"SaveFormatVersion\": " + SaveCodec.CurrentFormatVersion, "\"SaveFormatVersion\": 1"), TestBlueprints.BuildRich(), out loaded, out header, out error));
            StringAssert.Contains("earlier tower layout", error);

            Assert.IsFalse(SaveCodec.TryLoad(json.Replace("\"SaveFormatVersion\": " + SaveCodec.CurrentFormatVersion + ",", ""), TestBlueprints.BuildRich(), out loaded, out header, out error));
            StringAssert.Contains("no format version", error);
        }

        [Test]
        public void DamagedOrForeignFilesAreRefusedWithoutThrowing()
        {
            TowerSim sim = Busy(5);
            string json = SaveCodec.Save(sim, "0.1.0", "", "");
            TowerSim loaded; SaveHeader header; string error;
            string[] bad =
            {
                null, "", "not json", "[1,2,3]", "{}", "{\"Header\":{\"SaveFormatVersion\":1}}",
                json.Substring(0, json.Length / 2),
                json.Replace(TestBlueprints.Office, "room.gone"),
                json.Replace("\"Columns\": 96", "\"Columns\": -5"),
                json.Replace("\"Occupied\"", "\"Haunted\""),
                json.Replace("\"Tick\": ", "\"Tick\": \"x\", \"Old\": "),
            };
            foreach (string text in bad)
            {
                Assert.DoesNotThrow(() => SaveCodec.TryLoad(text, TestBlueprints.BuildRich(), out loaded, out header, out error));
                Assert.IsFalse(SaveCodec.TryLoad(text, TestBlueprints.BuildRich(), out loaded, out header, out error));
                Assert.IsFalse(string.IsNullOrEmpty(error));
            }
            Assert.IsFalse(SaveCodec.TryLoad(json.Replace(TestBlueprints.Office, "room.gone"), TestBlueprints.BuildRich(), out loaded, out header, out error));
            StringAssert.Contains("room.gone", error, "A missing blueprint is reported by name.");
        }

        [Test]
        public void FloatsSurviveTheRoundTripExactly()
        {
            float[] values = { 0f, 1f, -1f, 0.1f, 1f / 3f, 16777217f, 1e-30f, 3.4028235e38f, 1.17549435e-38f, 12.8623009f, 0.6f * 0.7f };
            var holder = new EconomyState { RentSliders = values };
            string json = SaveJson.Write(holder);
            EconomyState back = SaveJson.Bind<EconomyState>(SaveJson.Parse(json));
            Assert.AreEqual(values.Length, back.RentSliders.Length);
            for (int i = 0; i < values.Length; i++)
                Assert.AreEqual(System.BitConverter.SingleToInt32Bits(values[i]), System.BitConverter.SingleToInt32Bits(back.RentSliders[i]), "Value " + values[i]);
        }

        [Test]
        public void SaveFilesAreCompressedAndReadBack()
        {
            TowerSim sim = Busy(5);
            TestTower.Run(sim, 500);
            string json = SaveCodec.Save(sim, "0.1.0", "", "");
            string path = Path.Combine(Path.GetTempPath(), "simskyscraper_test_" + System.Guid.NewGuid().ToString("N") + ".save");
            try
            {
                SaveCodec.WriteFile(path, json);
                SaveCodec.WriteFile(path, json); // overwriting an existing save works
                Assert.IsFalse(File.Exists(path + ".tmp"));
                Assert.Less(new FileInfo(path).Length, json.Length / 4);
                Assert.AreEqual(json, SaveCodec.ReadFile(path));
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }
    }
}
