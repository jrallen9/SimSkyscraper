using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using Game.Simulation.Tower;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Starting rooms and rooms earned through research (Formulas.md 54), by the owner's ruling of 25 December 2026 on what
    /// a new tower starts with. Towers from before, sample towers and test towers keep every room.
    /// </summary>
    public sealed class UnlockTests
    {
        private static TowerSim ResearchGame(ulong seed = 1)
        {
            SimSettings settings = SimSettings.Default(seed);
            settings.ResearchStart = true;
            var sim = new TowerSim(TestBlueprints.Build(), settings);
            sim.State.Economy.Balance = 2000000000;
            TestTower.BuildGround(sim);
            return sim;
        }

        private static readonly string[] StartingRooms =
        {
            TestBlueprints.Office, TestBlueprints.Apartment, TestBlueprints.FoodCounter, TestBlueprints.Provisions,
            TestBlueprints.Construction, TestBlueprints.CivilEngineering, TestBlueprints.SoftwareSystems, TestBlueprints.Laboratory,
            TestBlueprints.LoadingDock, TestBlueprints.MaintenanceBay, TestBlueprints.PowerPlant, TestBlueprints.WaterPlant,
            TestBlueprints.SecurityPost, TestBlueprints.Storage, TestBlueprints.Sanitation, TestBlueprints.SkyLobby, TestBlueprints.Lobby,
            TestBlueprints.CrewQuarters, TestBlueprints.Studio, TestBlueprints.Suite, TestBlueprints.Residence,
        };

        private static readonly string[] EarnedRooms =
        {
            TestBlueprints.Clinic, TestBlueprints.Pharmacy, TestBlueprints.Lounge, TestBlueprints.Garden, TestBlueprints.Hydroponics, TestBlueprints.Fabricator,
            TestBlueprints.Kitchen, TestBlueprints.ParkingGarage, TestBlueprints.TransitStation, TestBlueprints.DockingPort, TestBlueprints.ElevatedRail, TestBlueprints.AirTaxiDeck, TestBlueprints.Skybridge, TestBlueprints.School, TestBlueprints.University, TestBlueprints.Marketing, TestBlueprints.MedicalDevices,
            TestBlueprints.Automotive, TestBlueprints.RepairTechnicians, TestBlueprints.OwnersResidence, TestBlueprints.Gallery, TestBlueprints.Vault, TestBlueprints.DataHall, TestBlueprints.BankBranch, TestBlueprints.Brokerage, TestBlueprints.InvestmentHouse,
            TestBlueprints.DataRelay, TestBlueprints.SystemsOps, TestBlueprints.MarketHall, TestBlueprints.Outfitter, TestBlueprints.Bookshop,
            TestBlueprints.Restaurant, TestBlueprints.Club, TestBlueprints.Gym, TestBlueprints.Theatre,
        };

        [Test]
        public void ANewTowerStartsWithTheAgreedRoomsAndTheRestAreLocked()
        {
            TowerSim sim = ResearchGame();
            BlueprintDatabase db = sim.Blueprints;
            foreach (string id in StartingRooms)
            {
                RoomDef def; Assert.IsTrue(db.TryGetRoom(id, out def), id);
                Assert.IsEmpty(def.UnlockId, id + " is a starting room.");
            }
            foreach (string id in EarnedRooms)
            {
                RoomDef def; Assert.IsTrue(db.TryGetRoom(id, out def), id);
                Assert.IsNotEmpty(def.UnlockId, id + " is earned through research.");
                Assert.AreEqual(RejectReason.Locked, sim.Validate(Command.PlaceRoom(id, 0, 0, 0)), id);
            }
            // Every room is on one list or the other: a new room has to be placed on purpose.
            var listed = new HashSet<string>(StartingRooms); listed.UnionWith(EarnedRooms);
            foreach (RoomDef r in db.Rooms) Assert.IsTrue(listed.Contains(r.Id), r.Id + " is on neither list.");

            foreach (TransportDef t in db.Transports)
            {
                bool earned = t.Id == TestBlueprints.FreightElevator || t.Id == TestBlueprints.ExpressElevator;
                Assert.AreEqual(earned, !string.IsNullOrEmpty(t.UnlockId), t.Id);
            }
            Assert.AreEqual(RejectReason.Locked, sim.Validate(Command.PlaceTransport(TestBlueprints.FreightElevator, 3, 0, 0, 1, 1)));
            Assert.AreEqual(0, sim.State.Unlocked.Count);
        }

        [Test]
        public void ResearchingANodeOpensItsRooms()
        {
            TowerSim sim = ResearchGame();
            TestTower.Do(sim, TestTower.UpperFloor(1));
            Assert.AreEqual(RejectReason.Locked, sim.Validate(Command.PlaceRoom(TestBlueprints.Lounge, 0, 0, 1)));
            sim.State.Research.Points = 1000f;
            TestTower.Do(sim, Command.Research("tech.leisure"));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Lounge, 0, 0, 1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Garden, 8, 0, 1));
            Assert.AreEqual(RejectReason.Locked, sim.Validate(Command.PlaceRoom(TestBlueprints.Clinic, 14, 0, 1)), "Only what the node grants.");
        }

        [Test]
        public void ANodeWithATowerConditionWaitsForTheTowerToReachIt()
        {
            TowerSim sim = ResearchGame();
            sim.State.Research.Points = 1000f;
            TechNodeDef health; Assert.IsTrue(sim.Blueprints.TryGetTech("tech.health", out health));
            TechConditionDef residents = health.Conditions[0];
            Assert.AreEqual(TechMetric.Residents, residents.Metric);
            Assert.AreEqual(RejectReason.ConditionNotMet, sim.Validate(Command.Research(health.Id)), "Points alone are not enough.");
            Assert.AreEqual(0, sim.TechMetricValue(residents));

            int floor = 1;
            while (sim.TechMetricValue(residents) < residents.Value)
            {
                TestTower.Do(sim, TestTower.UpperFloor(floor));
                for (int c = 0; c < 18; c += 3) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Apartment, c, 0, floor));
                TestTower.OccupyAll(sim);
                floor++;
                Assert.Less(floor, 12);
            }
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.Research(health.Id)));
            TestTower.Do(sim, Command.Research(health.Id));

            // A sector condition counts the staff its businesses have hired.
            TechNodeDef marketing; Assert.IsTrue(sim.Blueprints.TryGetTech("tech.marketing", out marketing));
            Assert.AreEqual(RejectReason.ConditionNotMet, sim.Validate(Command.Research(marketing.Id)));
            TestTower.Do(sim, TestTower.UpperFloor(floor));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.SoftwareSystems, 0, 0, floor));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.SoftwareSystems, 4, 0, floor));
            TestTower.OccupyAll(sim);
            Assert.GreaterOrEqual(sim.TechMetricValue(marketing.Conditions[0]), marketing.Conditions[0].Value);
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.Research(marketing.Id)));
        }

        [Test]
        public void AResearchGameCanReachTheEndOfTheTree()
        {
            // A working tower: homes, shops, laboratories and software, then whatever each node asks for as it opens.
            TowerSim sim = ResearchGame(3);
            int floor = 1;
            for (; floor <= 6; floor++)
            {
                TestTower.Do(sim, TestTower.UpperFloor(floor));
                for (int c = 0; c < 18; c += 3) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Apartment, c, 0, floor));
            }
            TestTower.Do(sim, TestTower.UpperFloor(floor));
            for (int c = 0; c < 16; c += 4) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Laboratory, c, 0, floor));
            floor++;
            TestTower.Do(sim, TestTower.UpperFloor(floor));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.SoftwareSystems, 0, 0, floor));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.SoftwareSystems, 4, 0, floor));
            for (int c = 8; c < 20; c += 3) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.FoodCounter, c, 0, floor));
            int marketingFloor = ++floor;
            TestTower.Do(sim, TestTower.UpperFloor(marketingFloor));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, marketingFloor, 3));
            TestTower.OccupyAll(sim);

            var left = new List<TechNodeDef>(sim.Blueprints.Tech);
            int days = 0;
            bool marketingBuilt = false;
            while (left.Count > 0 && days < 150)
            {
                for (int i = left.Count - 1; i >= 0; i--)
                    if (sim.Validate(Command.Research(left[i].Id)) == RejectReason.None) { TestTower.Do(sim, Command.Research(left[i].Id)); left.RemoveAt(i); }
                if (!marketingBuilt && sim.IsUnlocked(TestBlueprints.UnlockMarketing))
                {
                    TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Marketing, 0, 0, marketingFloor));
                    TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Marketing, 4, 0, marketingFloor));
                    TestTower.OccupyAll(sim);
                    marketingBuilt = true;
                }
                if (left.Count > 0) { TestTower.Run(sim, GameClock.TicksPerDay); days++; }
            }
            Assert.AreEqual(0, left.Count, "Every node was researched; left: " + (left.Count > 0 ? left[0].Id : ""));
            Assert.GreaterOrEqual(days, 20, "The tree is a long game, not a week.");
            // Milestone 5 adds the owner's rooms, the vault and the three finance nodes (1,070 points) to the tree of milestone 4,
            // which this tower finished inside 90 days; the bound moves with them.
            Assert.LessOrEqual(days, 120, "Nor more than a third of a year with four laboratories.");
            foreach (RoomDef r in sim.Blueprints.Rooms) Assert.IsTrue(sim.IsUnlocked(r.UnlockId), r.Id);
            foreach (TransportDef t in sim.Blueprints.Transports) Assert.IsTrue(sim.IsUnlocked(t.UnlockId), t.Id);
            StressTests.AssertSane(sim);
        }

        [Test]
        public void TheFirstNodeComesInsideTheFirstTenDaysOfATowerWithOneLaboratory()
        {
            TowerSim sim = ResearchGame();
            TestTower.Do(sim, TestTower.UpperFloor(1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Laboratory, 0, 0, 1));
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, 1, 1));
            TestTower.OccupyAll(sim);
            int days = 0;
            while (sim.Validate(Command.Research("tech.leisure")) != RejectReason.None && days < 30) { TestTower.Run(sim, GameClock.TicksPerDay); days++; }
            Assert.LessOrEqual(days, 8, "One laboratory, staffed by whoever comes, opens the first node in about a week.");
            Assert.GreaterOrEqual(days, 2);
        }

        [Test]
        public void TowersFromBeforeAndSampleAndTestTowersKeepEveryRoom()
        {
            // A test tower and a sample tower.
            TowerSim plain = TestTower.NewSim(1, TestBlueprints.Build());
            TowerSim sample = SampleTowers.Build(SampleTower.Small, TestBlueprints.Build(), 7);
            // A save from before rooms were earned.
            TowerSim old; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format27SmallTower.sav")), TestBlueprints.Build(), out old, out header, out error), error);
            foreach (TowerSim sim in new[] { plain, sample, old })
            {
                foreach (RoomDef r in sim.Blueprints.Rooms) Assert.IsTrue(sim.IsUnlocked(r.UnlockId), r.Id);
                Assert.IsTrue(sim.IsUnlocked(TestBlueprints.UnlockFreightElevator));
                Assert.IsTrue(sim.IsUnlocked("tech.health"), "The node reads as researched, so the window does not offer it again.");
                Assert.IsFalse(sim.IsUnlocked(Unlocks.ExpressElevator), "What was held for research before is still held.");
                Assert.IsFalse(sim.IsUnlocked(Unlocks.DestinationControl));
                Assert.AreEqual(RejectReason.InvalidValue, sim.Validate(Command.Research("tech.health")));
            }
        }

        [Test]
        public void AResearchGameKeepsItsLocksThroughASave()
        {
            TowerSim sim = ResearchGame();
            sim.State.Research.Points = 100f;
            TestTower.Do(sim, Command.Research("tech.leisure"));
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            Assert.IsTrue(loaded.IsUnlocked(TestBlueprints.UnlockLeisure));
            Assert.IsFalse(loaded.IsUnlocked(TestBlueprints.UnlockHealth), "A save of the current format is not handed anything.");
        }
    }
}
