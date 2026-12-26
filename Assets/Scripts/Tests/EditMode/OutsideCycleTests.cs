using System;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Economy;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Outside economy spec step 4: the outside cycle, its forecast and what it moves (Formulas.md 31).</summary>
    public sealed class OutsideCycleTests
    {
        private static RoomState Place(TowerSim sim, string id, int column)
        {
            TestTower.Do(sim, Command.PlaceRoom(id, column, 0, 0));
            RoomState room = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, room);
            return room;
        }

        private static TowerSim Tower(bool engineering, out RoomState construction)
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            construction = Place(sim, TestBlueprints.Construction, 10);
            if (engineering) Place(sim, TestBlueprints.CivilEngineering, 14);
            return sim;
        }

        /// <summary>The first day from <paramref name="from"/> on which the cycle is past <paramref name="level"/> (below it when negative).</summary>
        private static int DayWhere(TowerSim sim, float level, int from = 21)
        {
            for (int day = from; day < from + 400; day++)
            {
                // Past the level for three days running, so it does not matter at which hour the daily run falls.
                bool all = true;
                for (int d = day - 1; d <= day + 1; d++)
                {
                    float c = OutsideCycleModel.Value(sim, d);
                    if (!(level < 0f ? c < level : c > level)) all = false;
                }
                if (all) return day;
            }
            Assert.Fail("The cycle never passed " + level + " in 400 days.");
            return -1;
        }

        /// <summary>Sprint3.md S3-04: the pool of outside visitors rises in a boom and falls in a slump, by the factor shop sales carry.</summary>
        [Test]
        public void OutsideVisitorsRiseAndFallWithTheCycle()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildScripted(sim, 5);
            TestTower.OccupyAll(sim);
            BalanceDef b = sim.Balance;
            Assert.Greater(b.SpendCycleGain, 0f);
            VisitorState v = sim.State.Visitors;
            float[] perPerson = new float[2];
            float[] cycle = new float[2];
            int from = 21;
            for (int k = 0; k < 2; k++)
            {
                // A work day well into a boom, then one well into a slump.
                int day = DayWhere(sim, k == 0 ? 0.15f : -0.15f, from);
                while (GameClock.DayTypeOf(day, b.DaysPerWeek, b.WorkDaysPerWeek) != DayType.WorkDay || Math.Abs(OutsideCycleModel.Value(sim, day)) < 0.1f) day = DayWhere(sim, k == 0 ? 0.15f : -0.15f, day + 1);
                while (sim.CurrentDay < day || GameClock.Hour(sim.State.Clock.Tick) < 12) sim.Tick();
                TestTower.OccupyAll(sim);
                sim.Tick();
                while (GameClock.Minute(sim.State.Clock.Tick) != 1) sim.Tick();
                cycle[k] = OutsideCycleModel.Today(sim);
                float people = b.VisitorBasePerDay + v.Residents * b.VisitorsPerResidentWorkDay + v.Workers * b.VisitorsPerWorkerWorkDay;
                float variety = 1f + b.VisitorVarietyBonus * (v.ShopKinds - 1);
                Assert.AreEqual(1, v.Connections);
                Assert.AreEqual(people * variety * (1f + b.SpendCycleGain * cycle[k]), v.PoolToday, 0.05f, "The pool carries the cycle.");
                perPerson[k] = v.PoolToday / (people * variety);
                from = day + 1;
            }
            Assert.Greater(cycle[0], 0.1f);
            Assert.Less(cycle[1], -0.1f);
            Assert.Greater(perPerson[0], 1f, "More visitors in a boom.");
            Assert.Less(perPerson[1], 1f, "Fewer in a slump.");
            StressTests.AssertSane(sim);
        }

        private static void RunToDay(TowerSim sim, int day)
        {
            while (sim.CurrentDay < day || GameClock.Hour(sim.State.Clock.Tick) < 23) sim.Tick();
        }

        [Test]
        public void TheFirstWeekIsQuietAndTheCycleStaysInRangeAndMovesSlowly()
        {
            TowerSim sim = TestTower.NewSim(3);
            for (int day = 0; day <= (int)sim.Balance.CycleQuietDays; day++) Assert.AreEqual(0f, OutsideCycleModel.Value(sim, day), 0f);
            float most = 0f, least = 0f, step = 0f;
            for (int day = 0; day < 600; day++)
            {
                float c = OutsideCycleModel.Value(sim, day);
                most = Math.Max(most, c); least = Math.Min(least, c);
                step = Math.Max(step, Math.Abs(OutsideCycleModel.Value(sim, day + 1) - c));
            }
            Assert.LessOrEqual(most, sim.Balance.CycleAmplitudeMax + 1e-5f);
            Assert.GreaterOrEqual(least, -sim.Balance.CycleAmplitudeMax - 1e-5f);
            Assert.Greater(most, 0.4f, "There are booms.");
            Assert.Less(least, -0.4f, "There are slumps.");
            Assert.Less(step, 0.2f, "No day jumps: the cycle is a slow wave.");
        }

        [Test]
        public void TheSeedSetsTheCycleAndTheSameSeedGivesTheSameOne()
        {
            TowerSim a = TestTower.NewSim(5), b = TestTower.NewSim(5), c = TestTower.NewSim(6);
            bool differs = false;
            for (int day = 20; day < 80; day++)
            {
                Assert.AreEqual(OutsideCycleModel.Value(a, day), OutsideCycleModel.Value(b, day));
                if (Math.Abs(OutsideCycleModel.Value(a, day) - OutsideCycleModel.Value(c, day)) > 0.05f) differs = true;
            }
            Assert.IsTrue(differs);
        }

        [Test]
        public void TheForecastIsAWeekAheadStaysInsideItsBandAndTheBandGrows()
        {
            RoomState construction;
            TowerSim sim = Tower(false, out construction);
            RunToDay(sim, 30);
            OutsideEconomy o = sim.State.Economy.Outside;
            Assert.IsTrue(o.Valid);
            Assert.AreEqual(7, o.Forecast.Length);
            for (int k = 0; k < o.Forecast.Length; k++)
            {
                float truth = OutsideCycleModel.Value(sim, o.Day + k + 1);
                Assert.LessOrEqual(Math.Abs(o.Forecast[k] - truth), o.ForecastBand[k] + 1e-5f, "Day ahead " + (k + 1));
                if (k > 0) Assert.Greater(o.ForecastBand[k], o.ForecastBand[k - 1]);
            }
            Assert.AreEqual(OutsideCycleModel.Value(sim, o.Day), o.Cycle);
        }

        [Test]
        public void ASlumpCutsRevenueByTheSectorsSensitivity()
        {
            RoomState construction;
            TowerSim sim = Tower(false, out construction);
            RoomState software = Place(sim, TestBlueprints.SoftwareSystems, 2);
            RunToDay(sim, 3);
            double quietC = construction.Business.Revenue / (double)construction.Business.Wages;
            double quietS = software.Business.Revenue / (double)software.Business.Wages;
            int day = DayWhere(sim, -0.4f);
            RunToDay(sim, day);
            float cycle = sim.State.Economy.Outside.Cycle;
            Assert.Less(cycle, -0.4f);
            double slumpC = construction.Business.Revenue / (double)construction.Business.Wages;
            double slumpS = software.Business.Revenue / (double)software.Business.Wages;
            Assert.AreEqual(1.0 + construction.Def.CycleSensitivity * cycle, slumpC / quietC, 1e-3);
            Assert.AreEqual(1.0 + software.Def.CycleSensitivity * cycle, slumpS / quietS, 1e-3);
            Assert.Less(slumpC / quietC, slumpS / quietS, "Construction swings harder than software.");
        }

        [Test]
        public void ABoomMakesOutsideInputsDearerAndLeavesInsidePricesAlone()
        {
            RoomState alone, linked;
            TowerSim outside = Tower(false, out alone);
            TowerSim inside = Tower(true, out linked);
            int day = DayWhere(outside, 0.4f);
            RunToDay(outside, day);
            RunToDay(inside, day);
            float cycle = outside.State.Economy.Outside.Cycle;
            // Against wages, so the tenant's tier cancels out.
            double perStaffOutside = alone.Business.InputCost / (double)alone.Business.Wages * alone.Def.WagePerStaff;
            Assert.AreEqual(alone.Def.InputOutsidePerStaff * (1.0 + outside.Balance.OutsidePriceCycleGain * cycle), perStaffOutside, 2.0);
            Assert.AreEqual(1f, linked.Business.InsideShare, 1e-3f);
            Assert.AreEqual(linked.Def.InputInsidePerStaff, linked.Business.InputCost / (double)linked.Business.Wages * linked.Def.WagePerStaff, 2.0);
            Assert.AreEqual(1f, outside.State.Economy.Outside.InputsBoughtOutside, 1e-4f, "Exposure: every input is bought outside.");
            Assert.Less(inside.State.Economy.Outside.InputsBoughtOutside, 0.9f, "Construction buys inside; engineering still buys its software outside.");
        }

        [Test]
        public void ABoomOpensOutsideJobsAndThinsTheOutsideWorkersAndASlumpDoesTheReverse()
        {
            RoomState construction;
            TowerSim sim = Tower(false, out construction);
            RunToDay(sim, 3);
            LabourMarket quiet = sim.State.Demand.Labour;
            int boom = DayWhere(sim, 0.4f);
            RunToDay(sim, boom);
            LabourMarket high = sim.State.Demand.Labour;
            Assert.Greater(high.OutsideJobs, quiet.OutsideJobs);
            Assert.Less(high.OutsideSupply, quiet.OutsideSupply);
            int slump = DayWhere(sim, -0.4f, boom);
            RunToDay(sim, slump);
            LabourMarket low = sim.State.Demand.Labour;
            Assert.Less(low.OutsideJobs, quiet.OutsideJobs);
            Assert.Greater(low.OutsideSupply, quiet.OutsideSupply);
        }

        [Test]
        public void ThroughAFullCycleNoBusinessStopsAndHeadcountStaysAtOrAboveTheFloor()
        {
            RoomState alone, linked;
            TowerSim outside = Tower(false, out alone);
            TowerSim inside = Tower(true, out linked);
            float leastAlone = 12f, leastLinked = 12f;
            for (int day = 0; day < 120; day++)
            {
                TestTower.Run(outside, GameClock.TicksPerDay);
                TestTower.Run(inside, GameClock.TicksPerDay);
                leastAlone = Math.Min(leastAlone, alone.Headcount);
                leastLinked = Math.Min(leastLinked, linked.Headcount);
                Assert.IsTrue(alone.Business.Valid && (alone.Business.Revenue > 0 || alone.Fault > 0f), "Only a breakdown stops a business.");
            }
            Assert.GreaterOrEqual(leastAlone, 12f * outside.Balance.MinHeadcountShare - 1e-3f);
            Assert.GreaterOrEqual(leastLinked, leastAlone - 1e-3f, "The business with a supplier in the tower holds its staff at least as well through the slump.");
        }

        [Test]
        public void ASaveKeepsTheCycleAndAnOlderSaveStartsItAtPhaseZero()
        {
            RoomState construction;
            TowerSim sim = Tower(false, out construction);
            RunToDay(sim, 25);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "cycle", "t"), sim.Blueprints, out loaded, out header, out error), error);
            Assert.AreEqual(sim.State.Economy.CyclePhaseLong, loaded.State.Economy.CyclePhaseLong);
            Assert.AreEqual(sim.State.Economy.CyclePhaseShort, loaded.State.Economy.CyclePhaseShort);
            TestTower.Run(sim, 2 * GameClock.TicksPerDay);
            TestTower.Run(loaded, 2 * GameClock.TicksPerDay);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            Assert.AreEqual(sim.State.Economy.Outside.Cycle, loaded.State.Economy.Outside.Cycle);
        }
    }
}
