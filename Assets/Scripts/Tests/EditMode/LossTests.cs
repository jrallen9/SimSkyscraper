using System.Collections.Generic;
using System.Text;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Economy;
using Game.Simulation.Population;
using Game.Simulation.Save;
using Game.Simulation.Tower;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// A business that loses money leaves its room (Formulas.md 82; Sprint3.md S3-02). Like every other move-out it has a
    /// grace period, a warning the player sees, a way back, and a reason left on the empty room.
    /// </summary>
    public sealed class LossTests
    {
        private static TowerSim OneOffice(out RoomState office)
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, 0, 0, 0));
            office = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, office);
            return sim;
        }

        private static void Days(TowerSim sim, int days) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        [Test]
        public void ABusinessThatKeepsLosingMoneyIsWarnedAboutAndThenLeaves()
        {
            RoomState office;
            TowerSim sim = OneOffice(out office);
            BalanceDef b = sim.Balance;
            List<RoomWarningRaised> warnings = TestTower.Record<RoomWarningRaised>(sim);
            List<RoomOccupancyChanged> changes = TestTower.Record<RoomOccupancyChanged>(sim);
            Days(sim, 2);
            Assert.Greater(office.Business.Profit, 0);
            Assert.AreEqual(0f, office.Losses, "A business in profit counts nothing.");
            Assert.IsFalse(office.WarningActive);

            // A rent it cannot carry: at 1.6 times the rent it loses about a fifth of its rent a day once staff are let go.
            TestTower.Do(sim, Command.SetRentSlider(RoomCategory.Workplace, 1.6f));
            int warnedAfter = -1, leftAfter = -1;
            float last = 0f;
            for (int day = 1; day <= 80 && leftAfter < 0; day++)
            {
                Days(sim, 1);
                if (office.Occupancy == OccupancyState.Occupied)
                {
                    Assert.GreaterOrEqual(office.Losses, last, "Losses only build while it loses.");
                    Assert.LessOrEqual(office.Losses - last, 1f + 1e-4f, "Never more than a day's worth in a day.");
                    last = office.Losses;
                }
                if (warnedAfter < 0 && office.WarningActive) warnedAfter = day;
                if (office.Occupancy != OccupancyState.Occupied) leftAfter = day;
            }
            TestContext.WriteLine("Rent at 1.6: warned after " + warnedAfter + " days, moving out after " + leftAfter + ".");
            Assert.Greater(warnedAfter, 0, "The player is warned.");
            Assert.Greater(leftAfter, (int)b.LossGraceDays, "Not before the grace days have passed, however bad the loss.");
            Assert.GreaterOrEqual(leftAfter - warnedAfter, 3, "The warning comes days before the move-out: warned after " + warnedAfter + " days, left after " + leftAfter + ".");
            Assert.AreEqual(1, warnings.Count);
            Assert.AreEqual(FactorId.Losses, office.TopFactor);
            Assert.AreEqual(FactorId.Losses, changes[changes.Count - 1].Reason, "The move-out says why.");

            // The room empties, says why, and stands empty for a while before it lets as any other.
            while (office.Occupancy != OccupancyState.Vacant) Days(sim, 1);
            Assert.AreEqual(0f, office.Losses);
            Assert.AreEqual(0f, office.ProfitTrend);
            Assert.AreEqual(FactorId.Losses, office.TopFactor, "The empty room still shows why the business left.");
            Assert.IsTrue(TenantProspect.Abandoned(office));
            office.VacatedOnDay = sim.CurrentDay;
            Assert.AreEqual(0f, TenantProspect.LetFactor(sim, office), "Nobody takes it the day a business failed in it.");
            office.VacatedOnDay = sim.CurrentDay - 2;
            Assert.That(TenantProspect.LetFactor(sim, office), Is.InRange(0.05f, 0.95f), "It lets slowly at first.");
            office.VacatedOnDay = sim.CurrentDay - (int)b.LossVacancyDays;
            Assert.AreEqual(1f, TenantProspect.LetFactor(sim, office), "Then as any other room.");
            StressTests.AssertSane(sim);
        }

        [Test]
        public void ALossThatIsPutRightInTimeIsForgiven()
        {
            RoomState office;
            TowerSim sim = OneOffice(out office);
            BalanceDef b = sim.Balance;
            List<RoomWarningCleared> cleared = TestTower.Record<RoomWarningCleared>(sim);
            TestTower.Do(sim, Command.SetRentSlider(RoomCategory.Workplace, 1.6f));
            int days = 0;
            while (!office.WarningActive && days < 60) { Days(sim, 1); days++; }
            Assert.IsTrue(office.WarningActive);
            Assert.IsTrue(LossModel.Warned(b, office));
            float atWarning = office.Losses;
            Assert.Less(atWarning, b.LossGraceDays);

            // The rent goes back to fair: the losses run down again and the business stays.
            TestTower.Do(sim, Command.SetRentSlider(RoomCategory.Workplace, 1f));
            Days(sim, 30);
            Assert.AreEqual(OccupancyState.Occupied, office.Occupancy);
            Assert.AreEqual(0f, office.Losses, 1e-4f);
            Assert.IsFalse(office.WarningActive);
            Assert.AreEqual(1, cleared.Count);
            Assert.Greater(office.ProfitTrend, 0f);
        }

        [Test]
        public void ASmallLossCountsLessThanALargeOne()
        {
            RoomState small, large;
            TowerSim a = OneOffice(out small), c = OneOffice(out large);
            TestTower.Do(a, Command.SetRentSlider(RoomCategory.Workplace, 1.45f));
            TestTower.Do(c, Command.SetRentSlider(RoomCategory.Workplace, 1.9f));
            Days(a, 8); Days(c, 8);
            Assert.Less(small.Business.Profit, 0);
            Assert.Less(large.Business.Profit, small.Business.Profit);
            Assert.Greater(small.Losses, 0f);
            Assert.Greater(large.Losses, small.Losses * 1.5f, "Proportional, not a cliff: " + small.Losses + " against " + large.Losses);
        }

        [Test]
        public void OneBadDayIsNotABadWeek()
        {
            RoomState office;
            TowerSim sim = OneOffice(out office);
            Days(sim, 6);
            float trend = office.ProfitTrend;
            Assert.Greater(trend, 0f);
            // One day at a ruinous rent, then back.
            TestTower.Do(sim, Command.SetRentSlider(RoomCategory.Workplace, 1.9f));
            Days(sim, 1);
            Assert.Less(office.Business.Profit, 0);
            TestTower.Do(sim, Command.SetRentSlider(RoomCategory.Workplace, 1f));
            Assert.Less(office.Losses, 0.5f, "The smoothed profit barely dips below zero, if at all.");
            Days(sim, 3);
            Assert.AreEqual(0f, office.Losses, 1e-4f);
            Assert.IsFalse(office.WarningActive);
        }

        [Test]
        public void HomesAndShopsAreNotJudgedOnProfitAndTheRuleCanBeSwitchedOff()
        {
            TowerSim sim = SampleTowers.Build(SampleTower.Small, TestBlueprints.Build(), 3);
            Days(sim, 12);
            foreach (RoomState room in sim.State.Rooms)
                if (room.Def.RevenuePerStaff <= 0) { Assert.AreEqual(0f, room.Losses, room.Def.Id); Assert.AreEqual(0f, room.ProfitTrend, room.Def.Id); }

            RoomState office;
            TowerSim off = OneOffice(out office);
            off.Balance.LossGraceDays = 0f;
            TestTower.Do(off, Command.SetRentSlider(RoomCategory.Workplace, 1.9f));
            Days(off, 40);
            Assert.AreEqual(OccupancyState.Occupied, office.Occupancy);
            Assert.AreEqual(0f, office.Losses);
        }

        [Test]
        public void LossesComeThroughASave()
        {
            RoomState office;
            TowerSim sim = OneOffice(out office);
            TestTower.Do(sim, Command.SetRentSlider(RoomCategory.Workplace, 1.6f));
            Days(sim, 6);
            Assert.Greater(office.Losses, 0f);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "test", "", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            RoomState again = null;
            foreach (RoomState r in loaded.State.Rooms) if (r.Id == office.Id) again = r;
            Assert.IsNotNull(again);
            Assert.AreEqual(office.Losses, again.Losses);
            Assert.AreEqual(office.ProfitTrend, again.ProfitTrend);
            Days(sim, 3); Days(loaded, 3);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
        }

        /// <summary>
        /// How many businesses the rule moves out of towers that were tuned without it. Run by hand:
        /// dotnet test Tools/Headless/Game.Tests --filter MeasureBusinessesLeavingForLosses
        /// </summary>
        [Test, Explicit("A measurement, not a check.")]
        public void MeasureBusinessesLeavingForLosses()
        {
            var report = new StringBuilder();
            foreach (ulong seed in new ulong[] { 7, 11 })
            {
                foreach (SampleTower kind in new[] { SampleTower.Small, SampleTower.Large })
                    foreach (bool on in new[] { false, true })
                    {
                        TowerSim sim = SampleTowers.Build(kind, TestBlueprints.Build(), seed);
                        if (!on) sim.Balance.LossGraceDays = 0f;
                        Row(report, kind + " seed " + seed + (on ? " rule on " : " rule off"), sim, 120, null);
                    }
                foreach (bool on in new[] { false, true })
                {
                    BlueprintDatabase db = TestBlueprints.Build();
                    TuningMeasurement.Grown g = TuningMeasurement.Start(seed, true);
                    if (!on) g.Sim.Balance.LossGraceDays = 0f;
                    Row(report, "Bot from empty, seed " + seed + (on ? " rule on " : " rule off"), g.Sim, 60, g);
                }
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "tuning-losses.txt"), report.ToString());
        }

        private static void Row(StringBuilder report, string name, TowerSim sim, int days, TuningMeasurement.Grown bot)
        {
            int left = 0, warned = 0;
            sim.Events.Subscribe<RoomOccupancyChanged>(e => { if (e.New == OccupancyState.MovingOut && e.Reason == FactorId.Losses) left++; });
            long start = sim.State.Economy.Balance;
            report.Append(name).Append('\n');
            for (int day = 1; day <= days; day++)
            {
                for (int tick = 0; tick < GameClock.TicksPerDay; tick++)
                {
                    if (bot != null && tick % GameClock.TicksPerHour == 0) TuningMeasurement.BuildHour(bot, true);
                    sim.Tick();
                }
                if (day == 3 || day == 6 || day == 10 || day % 20 == 0)
                {
                    int businesses = 0, losing = 0, rooms = 0, vacant = 0;
                    warned = 0;
                    foreach (RoomState r in sim.State.Rooms)
                    {
                        if (r.Def.BaseRent > 0) rooms++;
                        if (r.Def.RevenuePerStaff <= 0) continue;
                        if (r.Occupancy != OccupancyState.Occupied) { vacant++; continue; }
                        businesses++;
                        if (r.ProfitTrend < 0f) losing++;
                        if (LossModel.Warned(sim.Balance, r)) warned++;
                    }
                    report.Append("  day ").Append(day.ToString().PadLeft(3)).Append("  rooms ").Append(rooms).Append("  businesses ").Append(businesses).Append("  losing ").Append(losing)
                          .Append("  warned ").Append(warned).Append("  left so far ").Append(left).Append("  offices empty ").Append(vacant)
                          .Append("  cycle ").Append(OutsideCycleModel.Today(sim).ToString("0.00")).Append("  net/day ").Append(((sim.State.Economy.Balance - start) / day / 1000)).Append("k\n");
                }
            }
            StressTests.AssertSane(sim);
        }
    }
}
