using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Fields;
using Game.Simulation.Population;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Noise refinement (Formulas.md 41): one loud neighbour counts in full, the sources are named, a better tenant minds more.</summary>
    public sealed class NoiseTests
    {
        private static TowerSim Ground()
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            TestTower.BuildGround(sim);
            return sim;
        }

        private static RoomState Place(TowerSim sim, string id, int column, int floor)
        {
            TestTower.Do(sim, Command.PlaceRoom(id, column, 0, floor));
            return TestTower.LastRoom(sim);
        }

        [Test]
        public void OneLoudNeighbourCountsInFullForAHomeAndByHalfForAnOffice()
        {
            // This is about how the kinds stack, so the lounge is made loud at every hour (by time of day: Formulas.md 85, below).
            BlueprintDatabase db = TestBlueprints.Build();
            RoomDef loud;
            Assert.IsTrue(db.TryGetRoom(TestBlueprints.Lounge, out loud));
            foreach (EmitterDef e in loud.Emitters) e.Hours = NuisanceHours.Always;
            TowerSim sim = TestTower.NewSim(1, db);
            TestTower.BuildGround(sim);
            RoomState home = Place(sim, TestBlueprints.Apartment, 14, 0);
            RoomState office = Place(sim, TestBlueprints.Office, 2, 0);
            RoomState lounge = Place(sim, TestBlueprints.Lounge, 8, 0);
            sim.Fields.EnsureCurrent();
            int noise = (int)NuisanceKind.Noise;
            Assert.Greater(home.Nuisance[noise], 0.1f);
            Assert.Greater(office.Nuisance[noise], 0.1f);
            Assert.AreEqual(home.Nuisance[noise], home.NuisanceLoad, 1e-5f, "Only noise reaches it, and a home's sensitivity to noise is 1.");
            Assert.AreEqual(office.Def.Sensitivity[noise] * office.Nuisance[noise], office.NuisanceLoad, 1e-5f);
            Assert.AreEqual(0f, lounge.NuisanceLoad, "The lounge does not mind itself.");
        }

        [Test]
        public void TheSourcesOfARoomsNuisanceAreNamedStrongestFirst()
        {
            TowerSim sim = Ground();
            TestTower.Do(sim, TestTower.UpperFloor(1));
            RoomState home = Place(sim, TestBlueprints.Apartment, 14, 0);
            RoomState counterBeside = Place(sim, TestBlueprints.FoodCounter, 17, 0);
            RoomState loungeAbove = Place(sim, TestBlueprints.Lounge, 14, 1);
            List<NuisanceSource> sources = new List<NuisanceSource>();
            sim.Fields.Sources(home, sources);
            Assert.GreaterOrEqual(sources.Count, 2);
            Assert.AreSame(counterBeside, sources[0].Room, "Next door on the same floor reaches further than through a floor.");
            Assert.AreEqual(NuisanceKind.Noise, sources[0].Kind);
            bool lounge = false;
            for (int i = 1; i < sources.Count; i++)
            {
                Assert.LessOrEqual(sources[i].Bother, sources[i - 1].Bother);
                lounge |= sources[i].Room == loungeAbove;
            }
            Assert.IsTrue(lounge);

            TestTower.Do(sim, Command.Demolish(17, 0, 0, counterBeside.Width, 1));
            sim.Fields.Sources(home, sources);
            foreach (NuisanceSource s in sources) Assert.AreNotSame(counterBeside, s.Room);
            TestTower.Do(sim, Command.Demolish(14, 0, 1, loungeAbove.Width, 1));
            sim.Fields.Sources(home, sources);
            Assert.AreEqual(0, sources.Count);
            Assert.AreEqual(0f, home.NuisanceLoad);
        }

        private static float SatisfactionBesideALounge(int tierIndex, float rentSlider, bool lounge, out RoomState home)
        {
            TowerSim sim = Ground();
            home = Place(sim, TestBlueprints.Apartment, 14, 0);
            // One lounge next door: loud, and bearable at the first tier (two are past bearing: Formulas.md 86).
            if (lounge) Place(sim, TestBlueprints.Lounge, 17, 0);
            TestTower.Occupy(sim, home);
            home.TierIndex = tierIndex;
            if (rentSlider != 1f) TestTower.Do(sim, Command.SetRentSlider(RoomCategory.Residential, rentSlider));
            TestTower.Run(sim, 3 * GameClock.TicksPerDay);
            return home.Satisfaction;
        }

        [Test]
        public void ATenantOfAHigherTierMindsTheSameNoiseMore()
        {
            RoomState home;
            float quiet = SatisfactionBesideALounge(0, 1f, false, out home);
            float first = SatisfactionBesideALounge(0, 1f, true, out home);
            float load = home.NuisanceLoad;
            float third = SatisfactionBesideALounge(2, 1f, true, out home);
            Assert.AreEqual(load, home.NuisanceLoad, 1e-5f);
            Assert.Greater(load, 0.3f);
            Assert.Less(first, quiet - 0.04f);
            Assert.Less(third, first - 0.02f);
            Assert.Greater(third, 0.45f, "One loud neighbour is bearable at any tier.");
        }

        private static TowerSim BetweenTwoLounges(int tierIndex, out RoomState home)
        {
            TowerSim sim = Ground();
            home = Place(sim, TestBlueprints.Apartment, 14, 0);
            Place(sim, TestBlueprints.Lounge, 17, 0); Place(sim, TestBlueprints.Lounge, 8, 0);
            TestTower.Occupy(sim, home);
            home.TierIndex = tierIndex;
            return sim;
        }

        private static TowerSim BesideOneLounge(out RoomState home)
        {
            TowerSim sim = Ground();
            home = Place(sim, TestBlueprints.Apartment, 14, 0);
            Place(sim, TestBlueprints.Lounge, 17, 0);
            TestTower.Occupy(sim, home);
            return sim;
        }

        private static FactorId WorstFactor(RoomState room)
        {
            FactorEntry worst = default(FactorEntry); float most = -1f;
            foreach (FactorEntry e in room.LastBreakdown)
                if (e.Weight * (1f - e.Value) > most) { most = e.Weight * (1f - e.Value); worst = e; }
            return worst.Factor;
        }

        [Test]
        public void OneLoudNeighbourLeavesTheTenantDiscontentedButDoesNotEmptyTheRoom()
        {
            RoomState home;
            TowerSim sim = BesideOneLounge(out home);
            TestTower.Run(sim, (int)(sim.Balance.MoveOutGraceDays + 6) * GameClock.TicksPerDay);
            Assert.Less(home.NuisanceLoad, sim.Balance.NoiseBearable, "One lounge next door is loud, and bearable.");
            Assert.Greater(home.NuisanceLoad, 0.2f);
            TestContext.WriteLine("One lounge next door: load " + home.NuisanceLoad + ", satisfaction " + home.Satisfaction);
            Assert.Greater(home.Satisfaction, sim.Balance.MoveOutThreshold, "This much noise costs comfort, not the tenancy.");
            Assert.AreEqual(OccupancyState.Occupied, home.Occupancy);
            Assert.IsFalse(home.WarningActive);
            Assert.AreEqual(FactorId.Quiet, WorstFactor(home), "And the inspector's breakdown shows quiet as what costs most.");
        }

        [Test]
        public void NoiseThatCannotBeLivedWithWarnsAndThenEmptiesTheRoomByItself()
        {
            // The owner's choice of 26 December 2026 (Formulas.md 86): in the worst cases noise alone moves a tenant out.
            RoomState home;
            TowerSim sim = BetweenTwoLounges(0, out home);
            BalanceDef b = sim.Balance;
            List<RoomWarningRaised> warnings = TestTower.Record<RoomWarningRaised>(sim);
            List<RoomOccupancyChanged> changes = TestTower.Record<RoomOccupancyChanged>(sim);
            int warnedOn = -1, leftOn = -1;
            for (int day = 1; day <= 80 && leftOn < 0; day++)
            {
                TestTower.Run(sim, GameClock.TicksPerDay);
                if (warnedOn < 0 && home.WarningActive) warnedOn = day;
                if (home.Occupancy != OccupancyState.Occupied) leftOn = day;
            }
            TestContext.WriteLine("Third tier between two lounges: load " + home.NuisanceLoad + ", satisfaction " + home.Satisfaction + ", grievance " + home.Grievance + ", warned on day " + warnedOn + ", moving out on day " + leftOn + ".");
            foreach (FactorEntry e in home.LastBreakdown) TestContext.WriteLine("  " + e.Factor + " weight " + e.Weight + " value " + e.Value);
            Assert.Greater(warnedOn, 0, "The player is warned first.");
            Assert.Greater(leftOn, warnedOn + 1, "And has days to act.");
            Assert.GreaterOrEqual(leftOn, (int)b.MoveOutGraceDays, "Never before the grace days.");
            RoomWarningRaised warned = default(RoomWarningRaised);
            foreach (RoomWarningRaised w in warnings) if (w.RoomId == home.Id) { warned = w; break; }
            Assert.AreEqual(FactorId.Quiet, warned.TopFactor, "The warning names the noise.");
            RoomOccupancyChanged left = default(RoomOccupancyChanged);
            foreach (RoomOccupancyChanged c in changes) if (c.RoomId == home.Id && c.New == OccupancyState.MovingOut) left = c;
            Assert.AreEqual(FactorId.Quiet, left.Reason, "And so does the move-out.");
        }

        [Test]
        public void TakingTheNoiseAwayInTimeKeepsTheTenant()
        {
            RoomState home;
            TowerSim sim = BetweenTwoLounges(0, out home);
            int days = 0;
            while (!home.WarningActive && days < 30) { TestTower.Run(sim, GameClock.TicksPerDay); days++; }
            Assert.IsTrue(home.WarningActive);
            for (int i = sim.State.Rooms.Count - 1; i >= 0; i--)
            {
                RoomState r = sim.State.Rooms[i];
                if (r.Def.Id == TestBlueprints.Lounge) TestTower.Do(sim, Command.Demolish(r.Column, 0, r.Floor, r.Width, 1));
            }
            TestTower.Run(sim, 12 * GameClock.TicksPerDay);
            Assert.AreEqual(OccupancyState.Occupied, home.Occupancy);
            Assert.IsFalse(home.WarningActive);
            Assert.AreEqual(0f, home.NuisanceLoad);
        }

        [Test]
        public void TheExtraWeightComesInSmoothlyAndCanBeSwitchedOff()
        {
            BalanceDef b = TestBlueprints.Build().Balance;
            float last = 0f;
            for (int i = 0; i <= 100; i++)
            {
                float heard = i / 100f, w = QuietModel.Weight(b, heard, heard);
                Assert.GreaterOrEqual(w, last);
                Assert.Less(w - last, 1.2f, "No jump at " + heard);
                if (heard <= b.NoiseBearable) Assert.AreEqual(b.SatWeightQuiet * heard, w, 1e-5f, "Bearable noise weighs as before.");
                last = w;
            }
            Assert.AreEqual(b.SatWeightQuiet * (1f + b.NoiseWorstGain), QuietModel.Weight(b, 1f, 1f), 1e-4f);
            b.NoiseWorstGain = 0f;
            Assert.AreEqual(b.SatWeightQuiet * 0.9f, QuietModel.Weight(b, 0.9f, 0.9f), 1e-5f);
        }

        // ---- Noise by time of day (Formulas.md 85) ----

        private static RoomState PlaceAt(TowerSim sim, string id, int column, bool occupy = true)
        {
            TestTower.Do(sim, Command.PlaceRoom(id, column, 0, 0));
            RoomState room = TestTower.LastRoom(sim);
            if (occupy && room.Def.BaseRent > 0) TestTower.Occupy(sim, room);
            return room;
        }

        private static TowerSim Beside(string emitter, out RoomState home, out RoomState office)
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            TestTower.BuildGround(sim);
            home = PlaceAt(sim, TestBlueprints.Apartment, 4);
            RoomState source = PlaceAt(sim, emitter, 4 + home.Def.Width);
            office = PlaceAt(sim, TestBlueprints.Office, source.Column + source.Width);
            TestTower.Run(sim, 2);
            return sim;
        }

        [Test]
        public void ALoungeIsHeardAtNightSoAHomeMindsItInFullAndAnOfficeHardlyAtAll()
        {
            RoomState home, office;
            TowerSim sim = Beside(TestBlueprints.Lounge, out home, out office);
            BalanceDef b = sim.Balance;
            Assert.Greater(home.NuisanceLoadNight, 0.2f);
            Assert.AreEqual(0f, home.NuisanceLoadDay, "A lounge is quiet by day.");
            Assert.AreEqual(b.MindNight_Home * home.NuisanceLoadNight, home.NuisanceLoad, 1e-5f);
            Assert.AreEqual(1f, b.MindNight_Home, "A home minds the night in full, so a lounge beside a home is what it was.");
            Assert.Greater(office.NuisanceLoadNight, 0.05f, "The noise reaches the office too,");
            Assert.AreEqual(b.MindNight_Work * office.NuisanceLoadNight, office.NuisanceLoad, 1e-5f, "but few are in at night to mind it.");
            Assert.Less(office.NuisanceLoad, 0.25f * office.NuisanceLoadNight);
            var sources = new List<NuisanceSource>();
            sim.NuisanceSources(home, sources);
            Assert.AreEqual(NuisanceHours.Night, sources[0].Hours);
        }

        [Test]
        public void ALoadingDockIsHeardByDaySoAnOfficeMindsItInFullAndAHomeByHalf()
        {
            RoomState home, office;
            TowerSim sim = Beside(TestBlueprints.LoadingDock, out home, out office);
            BalanceDef b = sim.Balance;
            Assert.Greater(home.NuisanceLoadDay, 0.2f);
            Assert.AreEqual(0f, home.NuisanceLoadNight);
            Assert.AreEqual(b.MindDay_Home * home.NuisanceLoadDay, home.NuisanceLoad, 1e-5f);
            Assert.Less(home.NuisanceLoad, home.NuisanceLoadDay);
            Assert.AreEqual(office.NuisanceLoadDay, office.NuisanceLoad, 1e-5f);
            Assert.Greater(office.NuisanceLoad, 0.05f);
        }

        [Test]
        public void ARoomThatIsLoudAtAnyHourCountsExactlyAsBefore()
        {
            RoomState home, office;
            TowerSim sim = Beside(TestBlueprints.PowerPlant, out home, out office);
            Assert.Greater(home.NuisanceLoad, 0.1f);
            Assert.AreEqual(home.NuisanceLoadDay, home.NuisanceLoadNight);
            Assert.AreEqual(home.NuisanceLoadNight, home.NuisanceLoad, 1e-6f);
            Assert.AreEqual(office.NuisanceLoadDay, office.NuisanceLoad, 1e-6f);
            // The overlay shows everything that is made at any hour.
            float shown = sim.GetLayer(FieldLayerId.Noise).At(home.Column, home.Floor);
            Assert.Greater(shown, 0f);
        }

        [Test]
        public void TheWorseOfDayAndNightCountsNotTheirSum()
        {
            // A home between a dock (day) and a lounge (night): it minds the lounge in full and the dock by half, and only the worse counts.
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            TestTower.BuildGround(sim);
            RoomState dock = PlaceAt(sim, TestBlueprints.LoadingDock, 2);
            RoomState home = PlaceAt(sim, TestBlueprints.Apartment, dock.Column + dock.Width);
            PlaceAt(sim, TestBlueprints.Lounge, home.Column + home.Def.Width);
            TestTower.Run(sim, 2);
            BalanceDef b = sim.Balance;
            Assert.Greater(home.NuisanceLoadDay, 0f);
            Assert.Greater(home.NuisanceLoadNight, 0f);
            Assert.AreEqual(System.Math.Max(b.MindDay_Home * home.NuisanceLoadDay, b.MindNight_Home * home.NuisanceLoadNight), home.NuisanceLoad, 1e-6f);
            Assert.LessOrEqual(home.NuisanceLoad, System.Math.Max(home.NuisanceLoadDay, home.NuisanceLoadNight));
        }

        /// <summary>
        /// How many rooms of towers tuned before the rule are past bearing, and how many leave. Run by hand:
        /// dotnet test Tools/Headless/Game.Tests --filter MeasureNoisePastBearing
        /// </summary>
        [Test, Explicit("A measurement, not a check.")]
        public void MeasureNoisePastBearing()
        {
            var report = new System.Text.StringBuilder();
            foreach (ulong seed in new ulong[] { 7, 11 })
            {
                Measure(report, "Small sample tower, seed " + seed, Game.Simulation.Tower.SampleTowers.Build(Game.Simulation.Tower.SampleTower.Small, TestBlueprints.Build(), seed), 60, null);
                Measure(report, "Large sample tower, seed " + seed, Game.Simulation.Tower.SampleTowers.Build(Game.Simulation.Tower.SampleTower.Large, TestBlueprints.Build(), seed), 60, null);
                TuningMeasurement.Grown g = TuningMeasurement.Start(seed, true);
                Measure(report, "Bot from an empty plot, seed " + seed, g.Sim, 60, g);
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tuning-noise.txt"), report.ToString());
        }

        private static void Measure(System.Text.StringBuilder report, string name, TowerSim sim, int days, TuningMeasurement.Grown bot)
        {
            int left = 0, warned = 0;
            sim.Events.Subscribe<RoomOccupancyChanged>(e => { if (e.New == OccupancyState.MovingOut && e.Reason == FactorId.Quiet) left++; });
            sim.Events.Subscribe<RoomWarningRaised>(e => { if (e.TopFactor == FactorId.Quiet) warned++; });
            for (int day = 0; day < days; day++)
                for (int tick = 0; tick < GameClock.TicksPerDay; tick++)
                {
                    if (bot != null && tick % GameClock.TicksPerHour == 0) TuningMeasurement.BuildHour(bot, true);
                    sim.Tick();
                }
            int tenants = 0, loud = 0, past = 0;
            float worst = 0f;
            foreach (RoomState r in sim.State.Rooms)
            {
                if (r.Def.BaseRent <= 0) continue;
                tenants++;
                if (r.NuisanceLoad > 0.3f) loud++;
                if (QuietModel.Unbearable(sim.Balance, r.NuisanceLoad) > 0f) past++;
                if (r.NuisanceLoad > worst) worst = r.NuisanceLoad;
            }
            report.Append(name).Append(": rooms to let ").Append(tenants).Append(", load over 0.3: ").Append(loud).Append(", past bearable: ").Append(past).Append(", worst load ").Append(worst.ToString("0.00"))
                  .Append(", warned over noise in ").Append(days).Append(" days: ").Append(warned).Append(", moved out over noise: ").Append(left).Append('\n');
        }
    }
}
