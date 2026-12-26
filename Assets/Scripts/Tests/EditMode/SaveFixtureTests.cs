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
        [TestCase(11)]
        [TestCase(12)]
        [TestCase(13)]
        [TestCase(14)]
        [TestCase(15)]
        [TestCase(16)]
        [TestCase(17)]
        [TestCase(18)]
        [TestCase(19)]
        [TestCase(20)]
        [TestCase(21)]
        [TestCase(22)]
        [TestCase(24)]
        [TestCase(25)]
        [TestCase(26)]
        [TestCase(27)]
        [TestCase(28)]
        [TestCase(29)]
        [TestCase(30)]
        [TestCase(31)]
        [TestCase(32)]
        [TestCase(33)]
        [TestCase(34)]
        [TestCase(36)]
        [TestCase(37)]
        [TestCase(38)]
        [TestCase(39)]
        [TestCase(40)]
        [TestCase(41)]
        [TestCase(42)]
        [TestCase(43)]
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

        [Test]
        public void DebugCashHasItsOwnLedgerLineAndOlderLedgersGainItAtZero()
        {
            SaveHeader header;
            TowerSim old = Load(10, out header);
            foreach (LedgerDay day in old.State.Economy.LedgerDays)
            {
                Assert.AreEqual((int)LedgerCategory.Count, day.Amounts.Length);
                Assert.AreEqual(0, day.Amounts[(int)LedgerCategory.Debug]);
            }

            TowerSim sim = Load(11, out header);
            long debug = 0;
            foreach (LedgerDay day in sim.State.Economy.LedgerDays) debug += day.Amounts[(int)LedgerCategory.Debug];
            Assert.AreEqual(250000, debug, "The reference save was given 250,000 on day 2.");

            long before = sim.State.Economy.Balance;
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.DebugAddCash(1000000)));
            sim.Enqueue(Command.DebugAddCash(1000000));
            sim.Enqueue(Command.DebugAddCash(-400000));
            sim.ApplyPendingCommands();
            Assert.AreEqual(before + 600000, sim.State.Economy.Balance);
            LedgerDay today = sim.State.Economy.LedgerDays[sim.State.Economy.LedgerDays.Count - 1];
            Assert.AreEqual(600000, today.Amounts[(int)LedgerCategory.Debug], "Both ways through the Debug line, so the books still add up.");
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.DebugAddCash(0)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.DebugAddCash(Command.DebugCashLimit + 1)));
            Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.DebugAddCash(-Command.DebugCashLimit - 1)));
        }
    }
}
