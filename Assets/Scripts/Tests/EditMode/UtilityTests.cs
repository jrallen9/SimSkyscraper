using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using Game.Simulation.Tower;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Milestone 3 step S3-08: power and water as tower-wide pools (Formulas.md 39).</summary>
    public sealed class UtilityTests
    {
        private const int Power = (int)UtilityKind.Power, Water = (int)UtilityKind.Water;

        /// <summary>The scripted small tower on a site whose mains give the stated power and water.</summary>
        private static TowerSim Tower(float mainsPower, float mainsWater)
        {
            BlueprintDatabase blueprints = TestBlueprints.BuildRich();
            blueprints.Balance.MainsPower = mainsPower;
            blueprints.Balance.MainsWater = mainsWater;
            TowerSim sim = TestTower.NewSim(1, blueprints);
            TestTower.BuildScripted(sim, 5, 2);
            TestTower.OccupyAll(sim);
            return sim;
        }

        private static bool HasUtilityFactor(TowerSim sim, out float worst)
        {
            worst = 1f; bool any = false;
            foreach (RoomState r in sim.State.Rooms)
                foreach (FactorEntry e in r.LastBreakdown)
                    if (e.Factor == FactorId.Utility) { any = true; if (e.Value < worst) worst = e.Value; }
            return any;
        }

        private static float MeanSatisfaction(TowerSim sim)
        {
            float sum = 0f; int n = 0;
            foreach (RoomState r in sim.State.Rooms) if (r.Occupancy == OccupancyState.Occupied && r.Def.BaseRent > 0) { sum += r.Satisfaction; n++; }
            return sum / n;
        }

        [Test]
        public void ANewTowerOnTheShippedMainsIsFullySuppliedAndNobodyIsScoredOnUtilities()
        {
            TowerSim sim = Tower(TestBlueprints.Build().Balance.MainsPower, TestBlueprints.Build().Balance.MainsWater);
            TestTower.Run(sim, 3 * GameClock.TicksPerDay);
            UtilityState u = sim.State.Economy.Utilities;
            Assert.Greater(u.Demand[Power], 0f);
            Assert.Greater(u.Demand[Water], 0f);
            Assert.Less(u.Demand[Power], u.Supply[Power]);
            Assert.Less(u.Demand[Water], u.Supply[Water]);
            Assert.AreEqual(1f, u.Ratio[Power]);
            Assert.AreEqual(1f, u.Ratio[Water]);
            float worst;
            Assert.IsFalse(HasUtilityFactor(sim, out worst));
        }

        [Test]
        public void AShortfallDrainsTheBufferFirstAndThenBitesInProportion()
        {
            TowerSim sim = Tower(1000f, 1000f);
            TestTower.Run(sim, GameClock.TicksPerDay);
            UtilityState u = sim.State.Economy.Utilities;
            float demand = u.Demand[Water];
            Assert.Greater(u.Buffer[Water], 0f, "A surplus fills the buffer.");
            // The mains fail to three quarters of what the tower draws.
            sim.Balance.MainsWater = 0.75f * demand;
            TestTower.Run(sim, GameClock.TicksPerHour);
            Assert.AreEqual(1f, u.Ratio[Water], "While anything is stored nobody goes short.");
            float worst;
            Assert.IsFalse(HasUtilityFactor(sim, out worst));
            float before = MeanSatisfaction(sim);
            TestTower.Run(sim, 4 * GameClock.TicksPerDay);
            Assert.AreEqual(0f, u.Buffer[Water], 1e-3f);
            Assert.AreEqual(0.75f, u.Ratio[Water], 0.02f);
            Assert.AreEqual(1f, u.Ratio[Power]);
            Assert.IsTrue(HasUtilityFactor(sim, out worst));
            Assert.AreEqual(0.75f, worst, 0.02f);
            float after = MeanSatisfaction(sim);
            Assert.Less(after, before + 0.2f);
            foreach (RoomState r in sim.State.Rooms) if (r.Def.BaseRent > 0) Assert.AreEqual(OccupancyState.Occupied, r.Occupancy, "A quarter short costs comfort; it does not empty the tower.");
            StressTests.AssertSane(sim);
        }

        [Test]
        public void TheSameTowerIsLessSatisfiedShortOfWaterThanSupplied()
        {
            TowerSim supplied = Tower(1000f, 1000f), dry = Tower(1000f, 20f);
            TestTower.Run(supplied, 6 * GameClock.TicksPerDay);
            TestTower.Run(dry, 6 * GameClock.TicksPerDay);
            Assert.Less(dry.State.Economy.Utilities.Ratio[Water], 0.5f);
            Assert.Less(MeanSatisfaction(dry), MeanSatisfaction(supplied) - 0.05f);
            Assert.Greater(MeanSatisfaction(dry), dry.Balance.MoveOutThreshold, "Even badly short, six days in, tenants are unhappy but have not reached the point of leaving.");
        }

        [Test]
        public void APlantRoomMakesUpTheShortfall()
        {
            TowerSim sim = Tower(1000f, 20f);
            TestTower.Run(sim, GameClock.TicksPerDay);
            UtilityState u = sim.State.Economy.Utilities;
            Assert.Less(u.Ratio[Water], 1f);
            TestTower.Do(sim, Command.PlaceFloor(TestTower.GroundWidth, 0, 0, 8, 1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.WaterPlant, TestTower.GroundWidth, 0, 0));
            TestTower.Run(sim, 2 * GameClock.TicksPerHour);
            Assert.AreEqual(1f, u.Ratio[Water]);
            Assert.Greater(u.FromPlants[Water], 0f);
            Assert.Greater(u.Buffer[Water], 0f);
            Assert.Greater(u.Demand[Power], 0f);
        }

        [Test]
        public void ShortOfPowerElevatorsSlowButKeepRunningAndPeopleStillArrive()
        {
            TowerSim lit = Tower(1000f, 1000f), dim = Tower(10f, 1000f);
            TestTower.Run(lit, 2 * GameClock.TicksPerDay);
            TestTower.Run(dim, 2 * GameClock.TicksPerDay);
            Assert.Less(dim.State.Economy.Utilities.Ratio[Power], 0.2f);
            float litTrip = 0f, dimTrip = 0f; int n = 0;
            for (int i = 0; i < lit.State.Rooms.Count; i++)
            {
                RoomState a = lit.State.Rooms[i], b = dim.State.Rooms[i];
                if (a.Floor < 3 || !a.HasTripStats || !b.HasTripStats) continue;
                litTrip += a.AvgTripTicks; dimTrip += b.AvgTripTicks; n++;
            }
            Assert.Greater(n, 0);
            Assert.Greater(dimTrip, litTrip, "Trips take longer in slow elevators.");
            Assert.Less(dimTrip, 4f * litTrip, "They slow to half speed at worst; they do not stop.");
            StressTests.AssertSane(dim);
        }

        [Test]
        public void ATowerSavedBeforeUtilitiesExistedLoadsWithAConnectionThatCoversIt()
        {
            string path = System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format15SmallTower.sav");
            BlueprintDatabase blueprints = TestBlueprints.Build();
            blueprints.Balance.MainsPower = 5f; blueprints.Balance.MainsWater = 5f; // a site whose mains would never carry it
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(path), blueprints, out sim, out header, out error), error);
            UtilityState u = sim.State.Economy.Utilities;
            Assert.Greater(u.Grant[Power], 0f);
            Assert.Greater(u.Grant[Water], 0f);
            for (int h = 0; h < 72; h++)
            {
                TestTower.Run(sim, GameClock.TicksPerHour);
                Assert.AreEqual(1f, u.Ratio[Power], "hour " + h);
                Assert.AreEqual(1f, u.Ratio[Water], "hour " + h);
            }
            // Saved again in the current format, the connection is kept and not granted twice.
            TowerSim again;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", ""), blueprints, out again, out header, out error), error);
            Assert.AreEqual(u.Grant[Power], again.State.Economy.Utilities.Grant[Power]);
            Assert.AreEqual(u.Grant[Water], again.State.Economy.Utilities.Grant[Water]);
        }

        [Test]
        public void TheSampleTowersComeFullySupplied()
        {
            foreach (SampleTower kind in new[] { SampleTower.Small, SampleTower.Large })
            {
                TowerSim sim = SampleTowers.Build(kind, TestBlueprints.Build(), 7);
                TestTower.Run(sim, 3 * GameClock.TicksPerDay);
                Assert.AreEqual(1f, sim.State.Economy.Utilities.Ratio[Power], kind.ToString());
                Assert.AreEqual(1f, sim.State.Economy.Utilities.Ratio[Water], kind.ToString());
            }
        }

        [Test]
        public void AShortfallSurvivesASaveAndContinuesExactly()
        {
            TowerSim a = Tower(1000f, 30f), b = Tower(1000f, 30f);
            TestTower.Run(a, GameClock.TicksPerDay + 37);
            TestTower.Run(b, GameClock.TicksPerDay + 37);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(a, "0.1.0", "u", "t"), a.Blueprints, out loaded, out header, out error), error);
            Assert.AreEqual(0f, loaded.State.Economy.Utilities.Grant[Water], "A current save is not given a connection.");
            TestTower.Run(b, GameClock.TicksPerDay);
            TestTower.Run(loaded, GameClock.TicksPerDay);
            Assert.AreEqual(b.ComputeStateHash(), loaded.ComputeStateHash());
        }
    }
}
