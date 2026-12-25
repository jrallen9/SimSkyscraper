using System;
using System.Collections.Generic;
using System.Text;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Economy;
using Game.Simulation.Tower;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Homes for each worker type and where each type prefers to live (Formulas.md 58).
    /// </summary>
    public sealed class ResidentTests
    {
        private static void SkillRow(TowerSim sim, StringBuilder report)
        {
            SkillMarket[] skills = sim.State.Demand.Skills;
            var profile = new HomeProfile();
            float[] fit = new float[WorkerTypes.Count], share = new float[WorkerTypes.Count];
            int homes = 0;
            foreach (RoomState r in sim.State.Rooms)
            {
                if (r.Def.Category != RoomCategory.Residential || r.Occupancy != OccupancyState.Occupied) continue;
                sim.HomeProfileOf(r, profile);
                homes++;
                for (int k = 1; k < WorkerTypes.Count; k++) { fit[k] += profile.Fit[k]; share[k] += profile.Share[k]; }
            }
            report.Append("    homes ").Append(homes);
            for (int k = 1; k < WorkerTypes.Count; k++)
                report.Append(" | ").Append((WorkerType)k).Append(": fit ").Append((homes > 0 ? fit[k] / homes : 0f).ToString("0.00")).Append(" share ").Append((homes > 0 ? share[k] / homes : 0f).ToString("0.00"))
                      .Append(" jobs ").Append(skills == null ? "-" : skills[k].Jobs.ToString("0")).Append(" residents ").Append(skills == null ? "-" : skills[k].Residents.ToString("0"))
                      .Append(" output ").Append(skills == null ? "-" : skills[k].Output.ToString("0.00"));
            report.Append('\n');
            float[] score = new float[ResidentWants.Count], near = new float[WorkerTypes.Count];
            foreach (RoomState r in sim.State.Rooms)
            {
                if (r.Def.Category != RoomCategory.Residential || r.Occupancy != OccupancyState.Occupied) continue;
                sim.HomeProfileOf(r, profile);
                for (int w = 0; w < ResidentWants.Count; w++) score[w] += profile.Score[(int)WorkerType.Professional][w];
                for (int k = 1; k < WorkerTypes.Count; k++) near[k] += profile.Score[k][(int)ResidentWant.NearWork];
            }
            report.Append("    near work by type:");
            for (int k = 1; k < WorkerTypes.Count; k++) report.Append(' ').Append((homes > 0 ? near[k] / homes : 0f).ToString("0.00"));
            report.Append("\n    professional scores:");
            for (int w = 0; w < ResidentWants.Count; w++) report.Append(' ').Append((ResidentWant)w).Append(' ').Append((homes > 0 ? score[w] / homes : 0f).ToString("0.00"));
            report.Append('\n');
        }

        /// <summary>
        /// A tower with an elevator from the lobby to the top floor. Workplaces go on floor 1 from column 0; homes go on <paramref name="homeFloor"/>
        /// from column 0 if that is another floor, or after the workplaces if it is the same one. Everything is let and run for a day.
        /// </summary>
        private static TowerSim Tower(string[] workplaces, string[] homes, int homeFloor, int topFloor = 8, Action<TowerSim> before = null)
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            before?.Invoke(sim);
            TestTower.BuildGround(sim);
            for (int f = 1; f <= topFloor; f++) TestTower.Do(sim, TestTower.UpperFloor(f));
            int column = 0;
            foreach (string id in workplaces) { TestTower.Do(sim, Command.PlaceRoom(id, column, 0, 1)); column += TestTower.LastRoom(sim).Width; }
            if (homeFloor != 1) column = 0;
            foreach (string id in homes) { TestTower.Do(sim, Command.PlaceRoom(id, column, 0, homeFloor)); column += TestTower.LastRoom(sim).Width; }
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, topFloor, 2));
            TestTower.OccupyAll(sim);
            TestTower.Run(sim, GameClock.TicksPerDay + 1);
            return sim;
        }

        private static RoomState First(TowerSim sim, string blueprint)
        {
            foreach (RoomState r in sim.State.Rooms) if (r.BlueprintId == blueprint) return r;
            return null;
        }

        private static readonly string[] None = new string[0];
        private static readonly string[] TypedHomes = { TestBlueprints.CrewQuarters, TestBlueprints.Studio, TestBlueprints.Suite, TestBlueprints.Residence };

        [Test]
        public void EachHomeBuiltForATypeHousesMostlyThatTypeAndTheApartmentStaysMixed()
        {
            TowerSim sim = Tower(None, new[] { TestBlueprints.CrewQuarters, TestBlueprints.Studio, TestBlueprints.Suite, TestBlueprints.Residence, TestBlueprints.Apartment }, 1);
            HomeProfile apartment = sim.HomeProfileOf(First(sim, TestBlueprints.Apartment));
            for (int i = 0; i < TypedHomes.Length; i++)
            {
                RoomState home = First(sim, TypedHomes[i]);
                int type = (int)home.Def.HousesType;
                Assert.AreEqual(i + 1, type, TypedHomes[i] + ": the homes run from tradespeople up to researchers.");
                HomeProfile p = sim.HomeProfileOf(home);
                for (int k = 1; k < WorkerTypes.Count; k++)
                    if (k != type) Assert.Greater(p.Share[type], p.Share[k], TypedHomes[i] + " houses more " + (WorkerType)type + " than " + (WorkerType)k);
                Assert.Greater(p.Share[type], 0.3f, TypedHomes[i]);
                Assert.Greater(p.Share[type], apartment.Share[type] + 0.05f, TypedHomes[i] + " houses more of its type than a mixed apartment beside it.");
                float all = 0f;
                for (int k = 0; k < WorkerTypes.Count; k++) { Assert.GreaterOrEqual(p.Share[k], 0f); all += p.Share[k]; }
                Assert.AreEqual(1f, all, 1e-4f, "Everyone is counted once.");
            }
        }

        [Test]
        public void AHomeForATypeHousesMoreOfThemAtAHigherTenantTier()
        {
            TowerSim sim = Tower(None, new[] { TestBlueprints.Residence, TestBlueprints.Suite }, 1);
            foreach (string id in new[] { TestBlueprints.Residence, TestBlueprints.Suite })
            {
                RoomState home = First(sim, id);
                int type = (int)home.Def.HousesType;
                float one = sim.HomeProfileOf(home).Share[type];
                home.TierIndex = 2;
                Assert.Greater(sim.HomeProfileOf(home).Share[type], one + 0.05f, id);
            }
        }

        [Test]
        public void HomesBesideTheirWorkplacesHouseMoreOfTheTypeThanTheSameHomesFarAway()
        {
            string[] labs = { TestBlueprints.Laboratory, TestBlueprints.Laboratory }, homes = { TestBlueprints.Residence, TestBlueprints.Residence };
            TowerSim near = Tower(labs, homes, 1), far = Tower(labs, homes, 8);
            int research = (int)WorkerType.Research, work = (int)ResidentWant.NearWork;
            HomeProfile a = near.HomeProfileOf(First(near, TestBlueprints.Residence)), b = far.HomeProfileOf(First(far, TestBlueprints.Residence));
            Assert.Greater(a.Score[research][work], 0.9f, "A lab along the corridor is as near as it gets.");
            Assert.Less(b.Score[research][work], a.Score[research][work] - 0.3f, "Seven floors away it counts for much less.");
            Assert.IsTrue(a.Counted[research][work]); Assert.IsTrue(b.Counted[research][work]);
            Assert.Greater(a.Fit[research], b.Fit[research]);
            Assert.Greater(a.Share[research], b.Share[research] * 1.25f, "So the cluster houses more researchers");
            Assert.Greater(near.State.Demand.Skills[research].Residents, far.State.Demand.Skills[research].Residents, "and the tower's labs have more of them to hire.");
            // Height is the one thing the far homes have more of; the cluster wins all the same.
            Assert.Greater(b.Score[research][(int)ResidentWant.Height], a.Score[research][(int)ResidentWant.Height]);
            StressTests.AssertSane(near); StressTests.AssertSane(far);
        }

        /// <summary>Fifteen laboratories on floors 1 to 3, more than the outside has researchers for, and eight homes of one kind on the two floors above.</summary>
        private static TowerSim LabTower(string home)
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            TestTower.BuildGround(sim);
            for (int f = 1; f <= 5; f++)
            {
                TestTower.Do(sim, TestTower.UpperFloor(f));
                if (f <= 3) for (int c = 0; c < 20; c += 4) TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Laboratory, c, 0, f));
                else for (int c = 0; c < 20; c += 5) TestTower.Do(sim, Command.PlaceRoom(home, c, 0, f));
            }
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn, 0, 0, 5, 2));
            TestTower.OccupyAll(sim);
            foreach (RoomState r in sim.State.Rooms) if (r.Def.Category == RoomCategory.Residential) r.TierIndex = 1;
            TestTower.Run(sim, GameClock.TicksPerDay + 1);
            return sim;
        }

        [Test]
        public void LaboratoriesEarnMoreWithResearchResidencesAboveThemThanWithApartments()
        {
            TowerSim mixed = LabTower(TestBlueprints.Apartment), built = LabTower(TestBlueprints.Residence);
            SkillMarket a = mixed.State.Demand.Skills[(int)WorkerType.Research], b = built.State.Demand.Skills[(int)WorkerType.Research];
            Assert.Less(a.Output, 1f, "The labs are short of researchers.");
            Assert.Greater(b.Residents, a.Residents * 3f, "The same number of homes houses several times the researchers.");
            Assert.Greater(b.Output, a.Output + 0.005f);
            Assert.Greater(First(built, TestBlueprints.Laboratory).Business.Revenue, First(mixed, TestBlueprints.Laboratory).Business.Revenue);
            Assert.Greater(First(built, TestBlueprints.Laboratory).Business.Research, First(mixed, TestBlueprints.Laboratory).Business.Research, "And they earn more research points.");
        }

        [Test]
        public void TradespeopleWillLiveFurtherFromTheirWorkThanResearchers()
        {
            // The lab is the nearer of the two to the elevator, and still counts for less at this distance.
            TowerSim sim = Tower(new[] { TestBlueprints.Construction, TestBlueprints.Laboratory }, new[] { TestBlueprints.Apartment }, 4);
            BalanceDef b = sim.Balance;
            Assert.Greater(b.ReachOf(WorkerType.Trades), b.ReachOf(WorkerType.Technical));
            Assert.Greater(b.ReachOf(WorkerType.Professional), b.ReachOf(WorkerType.Research));
            HomeProfile p = sim.HomeProfileOf(First(sim, TestBlueprints.Apartment));
            int work = (int)ResidentWant.NearWork;
            Assert.Greater(p.Score[(int)WorkerType.Trades][work], p.Score[(int)WorkerType.Research][work] + 0.1f);
            Assert.IsFalse(p.Offered[(int)WorkerType.Technical][work], "No workplace in the tower needs technicians, so nearness to one is not asked of the home.");
        }

        [Test]
        public void WorkNearbyAlwaysCountsAndTheOtherThingsATowerOffersCountOnlyWhereTheyRaiseTheFit()
        {
            float[] weights = { 0.25f, 0.15f, 0f, 0f, 0.3f, 0.1f, 0.1f, 0.05f, 0.05f };
            float[] score = { 0.8f, 0.4f, 1f, 1f, 0f, 0f, 0f, 0f, 0f };
            bool[] offered = { true, true, true, true, false, false, false, false, false }, counted = new bool[ResidentWants.Count];
            int[] order = new int[ResidentWants.Count];
            float alone = ResidentModel.Fit(weights, score, offered, counted, order);
            Assert.AreEqual((0.25f * 0.8f + 0.15f * 0.4f) / 0.4f, alone, 1e-5f, "Quiet and height, by their weights; a way out has no weight for this type.");

            // Once the tower has a workplace for the type, nearness to it counts for every home: far from it the home suits them less,
            offered[(int)ResidentWant.NearWork] = true;
            float far = ResidentModel.Fit(weights, score, offered, counted, order);
            Assert.AreEqual((0.25f * 0.8f + 0.15f * 0.4f) / 0.7f, far, 1e-5f);
            Assert.IsTrue(counted[(int)ResidentWant.NearWork]);
            // and beside it, more.
            score[(int)ResidentWant.NearWork] = 1f;
            float beside = ResidentModel.Fit(weights, score, offered, counted, order);
            Assert.AreEqual((0.25f * 0.8f + 0.15f * 0.4f + 0.3f) / 0.7f, beside, 1e-5f);
            Assert.Greater(beside, alone);

            // A clinic joins only if it is above what the home already has; whatever is offered, the fit never falls.
            offered[(int)ResidentWant.Clinic] = true;
            for (float clinic = 0f; clinic <= 1f; clinic += 0.1f)
            {
                score[(int)ResidentWant.Clinic] = clinic;
                float with = ResidentModel.Fit(weights, score, offered, counted, order);
                Assert.GreaterOrEqual(with, beside - 1e-6f);
                Assert.AreEqual(clinic > beside, counted[(int)ResidentWant.Clinic], "clinic " + clinic);
            }
            // Several at once: the garden and the lounge are above the home, the clinic and the shops are not.
            score[(int)ResidentWant.Clinic] = 0.2f; score[(int)ResidentWant.Garden] = 1f; score[(int)ResidentWant.Shops] = 0.5f; score[(int)ResidentWant.Leisure] = 0.95f;
            for (int w = (int)ResidentWant.Garden; w < ResidentWants.Count; w++) offered[w] = true;
            float many = ResidentModel.Fit(weights, score, offered, counted, order);
            Assert.AreEqual((0.25f * 0.8f + 0.15f * 0.4f + 0.3f + 0.1f + 0.05f * 0.95f) / 0.85f, many, 1e-5f);
            Assert.IsFalse(counted[(int)ResidentWant.Clinic]); Assert.IsFalse(counted[(int)ResidentWant.Shops]);
            Assert.AreEqual(0.5f, ResidentModel.Fit(new float[ResidentWants.Count], score, offered, counted, order), "No weights at all leaves the share as it is.");
        }

        [Test]
        public void WithTheFitFactorSetToOneAnApartmentHousesWhatItsTierAloneGives()
        {
            TowerSim sim = Tower(new[] { TestBlueprints.Laboratory }, new[] { TestBlueprints.Apartment }, 1, 2, s => { s.Balance.ResidentFitLow = 1f; s.Balance.ResidentFitHigh = 1f; });
            RoomState home = First(sim, TestBlueprints.Apartment);
            for (int tier = 1; tier <= 3; tier++)
            {
                home.TierIndex = tier - 1;
                HomeProfile p = sim.HomeProfileOf(home);
                for (int k = 1; k < WorkerTypes.Count; k++)
                {
                    Assert.AreEqual(sim.Balance.HomeSkillShare((WorkerType)k, tier), p.Share[k], 1e-5f);
                    Assert.AreEqual(p.BaseShare[k], p.Share[k], 1e-5f);
                }
            }
        }

        [Test]
        public void TheFitMovesAShareNoFurtherThanTheTwoEndsOfTheFactor()
        {
            TowerSim sim = Tower(new[] { TestBlueprints.Laboratory, TestBlueprints.Construction }, new[] { TestBlueprints.Apartment, TestBlueprints.CrewQuarters, TestBlueprints.Residence }, 1);
            BalanceDef b = sim.Balance;
            foreach (RoomState home in sim.State.Rooms)
            {
                if (home.Def.Category != RoomCategory.Residential) continue;
                HomeProfile p = sim.HomeProfileOf(home);
                for (int k = 1; k < WorkerTypes.Count; k++)
                {
                    Assert.That(p.Fit[k], Is.InRange(0f, 1f));
                    Assert.That(p.Multiplier[k], Is.InRange(b.ResidentFitLow, b.ResidentFitHigh));
                }
            }
        }

        [Test]
        public void WhoLivesWhereIsWorkedOutAgainAfterALoadAndNothingNewIsSaved()
        {
            TowerSim sim = Tower(new[] { TestBlueprints.Laboratory, TestBlueprints.Construction }, new[] { TestBlueprints.Residence, TestBlueprints.CrewQuarters, TestBlueprints.Studio, TestBlueprints.Suite }, 3, 4);
            TestTower.Run(sim, 7 * GameClock.TicksPerHour);
            TowerSim loaded; Game.Simulation.Save.SaveHeader header; string error;
            Assert.IsTrue(Game.Simulation.Save.SaveCodec.TryLoad(Game.Simulation.Save.SaveCodec.Save(sim, "0.1.0", "t", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            foreach (string id in TypedHomes)
            {
                HomeProfile a = sim.HomeProfileOf(First(sim, id)), b = loaded.HomeProfileOf(First(loaded, id));
                for (int k = 1; k < WorkerTypes.Count; k++) Assert.AreEqual(a.Share[k], b.Share[k], 1e-6f, id + " " + (WorkerType)k + " straight after the load");
            }
            TestTower.Run(sim, 2 * GameClock.TicksPerDay);
            TestTower.Run(loaded, 2 * GameClock.TicksPerDay);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            for (int k = 1; k < WorkerTypes.Count; k++)
                Assert.AreEqual(sim.State.Demand.Skills[k].Residents, loaded.State.Demand.Skills[k].Residents, 1e-5f);
        }

        /// <summary>The same towers with preferences on and off: what the rule does to towers that exist already.</summary>
        [Test, Explicit("A measurement, not a check.")]
        public void MeasureWhatPreferencesDoToExistingTowers()
        {
            var report = new StringBuilder();
            foreach (bool on in new[] { false, true })
            {
                report.Append(on ? "Preferences on\n" : "Preferences off (fit factor 1)\n");
                TuningMeasurement.Grown g = TuningMeasurement.Start(7);
                if (!on) { g.Sim.Balance.ResidentFitLow = 1f; g.Sim.Balance.ResidentFitHigh = 1f; }
                for (int day = 1; day <= 30; day++)
                {
                    for (int tick = 0; tick < GameClock.TicksPerDay; tick++)
                    {
                        if (tick % GameClock.TicksPerHour == 0) TuningMeasurement.BuildHour(g, true);
                        g.Sim.Tick();
                    }
                    if (day == 3 || day == 6 || day == 10 || day == 30) { report.Append("  grown ").Append(TuningMeasurement.Row(g, day)).Append('\n'); SkillRow(g.Sim, report); }
                }
                foreach (SampleTower kind in new[] { SampleTower.Small, SampleTower.Large })
                {
                    var s = new TuningMeasurement.Grown { Sim = SampleTowers.Build(kind, TestBlueprints.Build(), 7) };
                    if (!on) { s.Sim.Balance.ResidentFitLow = 1f; s.Sim.Balance.ResidentFitHigh = 1f; }
                    for (int day = 1; day <= 30; day++)
                    {
                        TestTower.Run(s.Sim, GameClock.TicksPerDay);
                        if (day == 10 || day == 30) { report.Append("  ").Append(kind).Append(' ').Append(TuningMeasurement.Row(s, day)).Append('\n'); SkillRow(s.Sim, report); }
                    }
                }
            }
            foreach (int floor in new[] { 1, 8 })
            {
                TowerSim sim = Tower(new[] { TestBlueprints.Laboratory, TestBlueprints.Laboratory }, new[] { TestBlueprints.Residence, TestBlueprints.Residence }, floor);
                HomeProfile p = sim.HomeProfileOf(First(sim, TestBlueprints.Residence));
                report.Append("Two research residences on floor ").Append(floor).Append(", labs on floor 1: near work ").Append(p.Score[4][(int)ResidentWant.NearWork].ToString("0.00")).Append(", fit ").Append(p.Fit[4].ToString("0.00"))
                      .Append(", share of researchers ").Append(p.Share[4].ToString("0.000")).Append(", resident researchers ").Append(sim.State.Demand.Skills[4].Residents.ToString("0.00")).Append('\n');
            }
            foreach (string home in new[] { TestBlueprints.Apartment, TestBlueprints.Residence })
            {
                TowerSim sim = LabTower(home);
                SkillMarket m = sim.State.Demand.Skills[(int)WorkerType.Research];
                RoomState lab = First(sim, TestBlueprints.Laboratory);
                report.Append("Fifteen labs under eight of ").Append(home).Append(": research jobs ").Append(m.Jobs.ToString("0")).Append(", resident researchers ").Append(m.Residents.ToString("0.0"))
                      .Append(", from outside ").Append(m.Outside.ToString("0")).Append(", output ").Append(m.Output.ToString("0.000")).Append(", a lab's revenue ").Append(lab.Business.Revenue).Append(", research points ").Append(sim.State.Research.PerDay.ToString("0.0")).Append('\n');
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tuning-" + TestContext.CurrentContext.Test.Name + ".txt"), report.ToString());
        }
    }
}
