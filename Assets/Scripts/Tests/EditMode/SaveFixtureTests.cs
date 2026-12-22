using System.IO;
using Game.Simulation.Core;
using Game.Simulation.Save;
using Game.Simulation.Tower;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// One reference save per save format (Sprint2 S2-10, ADR006). Each was written by the build that
    /// introduced its format: the small test tower, seed 7, saved at midday on day 3 with people mid-trip.
    /// Format 5 never reached main on its own (it merged together with format 6), so it has no file.
    /// When CurrentFormatVersion is raised, add that format's file here; the last test fails until you do.
    /// </summary>
    public class SaveFixtureTests
    {
        private static string PathOf(int format)
        {
            string folder = StressTests.ReferenceFolder();
            Assert.IsNotNull(folder, "Assets/Scripts/Tests/ReferenceSaves was not found.");
            return Path.Combine(folder, "Format" + format + "SmallTower.sav");
        }

        private static TowerSim Load(int format, out SaveHeader header)
        {
            string path = PathOf(format);
            Assert.IsTrue(File.Exists(path), path + " is missing.");
            TowerSim sim; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(path), TestBlueprints.Build(), out sim, out header, out error), error);
            return sim;
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        [TestCase(10)]
        public void AnOlderSaveLoadsAndKeepsRunning(int format)
        {
            SaveHeader header;
            TowerSim sim = Load(format, out header);

            Assert.AreEqual(format, header.SaveFormatVersion, "The header says which format the file was written in.");
            Assert.AreEqual(3, sim.CurrentDay);
            Assert.AreEqual(SimSettings.DefaultMaxFloor, sim.Grid.MaxFloor, "Towers from before the taller plot gain the room above.");
            Assert.Greater(sim.State.Rooms.Count, 20);
            int people = 0;
            foreach (RoomState room in sim.State.Rooms) people += room.OccupantCount;
            Assert.Greater(people, 50, "The tenants came through.");
            Assert.Greater(sim.State.Batches.Count, 0, "The save caught people mid-trip.");
            StressTests.AssertSane(sim);

            long balance = sim.State.Economy.Balance;
            for (int i = 0; i < 2 * GameClock.TicksPerDay; i++)
            {
                sim.Tick();
                if (i % 60 == 0) StressTests.AssertSane(sim);
            }
            Assert.AreEqual(5, sim.CurrentDay);
            Assert.AreNotEqual(balance, sim.State.Economy.Balance, "Rent and upkeep kept settling.");
        }

        [TestCase(2)]
        [TestCase(4)]
        [TestCase(7)]
        public void AMigratedSaveIsWrittenBackInTheCurrentFormatAndReloadsTheSame(int format)
        {
            SaveHeader header;
            TowerSim sim = Load(format, out header);
            string json = SaveCodec.Save(sim, "0.1.0", "Migrated", "");
            TowerSim again; SaveHeader newHeader; string error;
            Assert.IsTrue(SaveCodec.TryLoad(json, TestBlueprints.Build(), out again, out newHeader, out error), error);
            Assert.AreEqual(SaveCodec.CurrentFormatVersion, newHeader.SaveFormatVersion);
            Assert.AreEqual(sim.ComputeStateHash(), again.ComputeStateHash());
        }

        [Test]
        public void FieldsAnOlderSavePredatesStartAtTheirDefaults()
        {
            SaveHeader header;
            TowerSim sim = Load(4, out header);
            foreach (RoomState room in sim.State.Rooms)
            {
                Assert.AreEqual(1, room.Tier, "Tiers arrived in format 7.");
                Assert.AreEqual(0f, room.Wear, "Wear arrived in format 8.");
                Assert.IsFalse(room.HasServiceScore || room.HasAmenityScore, "Saved scores arrived in format 9.");
            }
            foreach (TransportState t in sim.State.Transports)
                foreach (CarState car in t.Cars)
                    for (int h = 0; h < 24; h++)
                        Assert.AreEqual((int)DispatchType.SelectiveCollective, car.WorkDayDispatch[h], "Dispatch types arrived in format 5.");
        }

        [Test]
        public void ATowerWithServicesAndAGardenSavedMidHourContinuesExactly()
        {
            // Rooms take their desirability step on different ticks of the hour, using scores from the top of the hour.
            TowerSim straight = WithServices();
            TowerSim first = WithServices();
            int ticks = 2 * GameClock.TicksPerDay + 9 * GameClock.TicksPerHour + 37;
            TestTower.Run(straight, ticks);
            TestTower.Run(first, ticks);
            bool scored = false;
            foreach (RoomState room in first.State.Rooms) if (room.HasServiceScore && room.HasAmenityScore) scored = true;
            Assert.IsTrue(scored, "The stage has rooms that count services and the garden.");

            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(first, "0.1.0", "t", ""), first.Blueprints, out loaded, out header, out error), error);
            Assert.AreEqual(first.ComputeStateHash(), loaded.ComputeStateHash());
            TestTower.Run(straight, GameClock.TicksPerDay);
            TestTower.Run(loaded, GameClock.TicksPerDay);
            Assert.AreEqual(straight.ComputeStateHash(), loaded.ComputeStateHash());
            Assert.AreEqual(SaveCodec.Save(straight, "0.1.0", "t", ""), SaveCodec.Save(loaded, "0.1.0", "t", ""));
        }

        private static TowerSim WithServices()
        {
            TowerSim sim = SampleTowers.Build(SampleTower.Small, TestBlueprints.BuildRich(), 7);
            TestTower.Do(sim, Command.PlaceFloor(30, 0, 0, 16, 1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Garden, 30, 0, 0));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.SecurityPost, 36, 0, 0));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Clinic, 39, 0, 0));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.MaintenanceBay, 43, 0, 0));
            return sim;
        }

        [Test]
        public void TheCurrentFormatHasAReferenceSave()
        {
            Assert.IsTrue(File.Exists(PathOf(SaveCodec.CurrentFormatVersion)),
                "Save format " + SaveCodec.CurrentFormatVersion + " has no reference save. Write one with this build before merging the format change.");
        }

        [Test]
        public void AFormatWithNoMigrationStepIsRefusedWithAMessage()
        {
            string json = SaveCodec.ReadFile(PathOf(2)).Replace("\"SaveFormatVersion\": 2", "\"SaveFormatVersion\": 0");
            TowerSim sim; SaveHeader header; string error;
            Assert.IsFalse(SaveCodec.TryLoad(json, TestBlueprints.Build(), out sim, out header, out error));
            StringAssert.Contains("format 0", error);
        }
    }
}
