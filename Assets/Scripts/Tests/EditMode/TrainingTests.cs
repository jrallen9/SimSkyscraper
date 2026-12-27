using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Economy;
using Game.Simulation.Save;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Step F11 (Formulas.md 79): training runs spend research points to make the racks more efficient; standing and
    /// investment income can be scenario goals; the roof's crown follows the owner's rank; and when the lender comes in
    /// the liquid holdings go and the rest is kept.
    /// </summary>
    public sealed class TrainingTests
    {
        private static TowerSim Tower()
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            sim.State.Economy.Balance = 2000000000;
            TestTower.BuildGround(sim);
            for (int i = 0; i < 4; i++) Let(sim, TestBlueprints.SoftwareSystems, i * 4);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.DataHall, 16, 0, 0));
            Days(sim, 2);
            return sim;
        }

        private static RoomState Let(TowerSim sim, string id, int column)
        {
            TestTower.Do(sim, Command.PlaceRoom(id, column, 0, 0));
            RoomState room = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, room);
            return room;
        }

        private static void Days(TowerSim sim, int days) { TestTower.Run(sim, days * GameClock.TicksPerDay); }

        [Test]
        public void ATrainingRunSpendsResearchPointsAndMakesEveryRackMoreEfficientForGood()
        {
            TowerSim sim = Tower();
            BalanceDef b = sim.Balance;
            sim.State.Research.Points = 10000f;
            Assert.AreEqual(RejectReason.NoRackSpace, sim.Validate(Command.TrainingRun()), "There is nothing to train on yet.");
            TestTower.Do(sim, Command.BuyRacks(10));
            Assert.AreEqual(1f, sim.ComputeEfficiency);
            Assert.AreEqual(b.TrainBaseCost, sim.TrainingCost);
            float before = sim.ComputeOutputNow;

            TestTower.Do(sim, Command.TrainingRun());
            Assert.AreEqual(1, sim.TrainingRuns);
            Assert.AreEqual(10000f - b.TrainBaseCost, sim.State.Research.Points, 1e-3);
            Assert.AreEqual(1f + b.TrainGain, sim.ComputeEfficiency, 1e-6);
            Assert.AreEqual(before * (1f + b.TrainGain), sim.ComputeOutputNow, 1e-3);
            Assert.AreEqual((float)Math.Round(b.TrainBaseCost * b.TrainCostGrowth), sim.TrainingCost, "Each run is dearer than the last.");
            TestTower.Do(sim, Command.TrainingRun());
            Assert.AreEqual((float)Math.Round(b.TrainBaseCost * b.TrainCostGrowth * b.TrainCostGrowth), sim.TrainingCost);
            StringAssert.Contains("Training runs done: 2. Every rack makes 10% more", EstateText.TrainingLine(sim));

            sim.State.Research.Points = sim.TrainingCost - 1f;
            Assert.AreEqual(RejectReason.NotEnoughResearch, sim.Validate(Command.TrainingRun()));

            // The runs stay when the racks are sold and bought again, and through a save.
            TestTower.Do(sim, Command.SellRacks(10));
            TestTower.Do(sim, Command.BuyRacks(4));
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.5.0", "t", ""), TestBlueprints.Build(), out loaded, out header, out error), error);
            Assert.AreEqual(2, loaded.TrainingRuns);
            Assert.AreEqual(4f * (1f + 2f * b.TrainGain), loaded.ComputeOutputNow, 1e-3);
            Days(loaded, 1);
            StressTests.AssertSane(loaded);
        }

        [Test]
        public void StandingAndInvestmentIncomeCanBeScenarioGoals()
        {
            TowerSim sim = Tower();
            var def = new ScenarioDef { Id = "scenario.test" };
            def.GoalMetric[0] = ScenarioMetric.Standing; def.GoalValue[0] = 15;
            def.GoalMetric[1] = ScenarioMetric.InvestmentIncome; def.GoalValue[1] = 5000;
            Assert.AreEqual("a standing of 15", ScenarioText.Goal(def, 0));
            StringAssert.Contains("a day from coupons and dividends", ScenarioText.Goal(def, 1));
            Assert.AreEqual(0, ScenarioModel.Value(sim, def, 0));
            Assert.AreEqual(0, ScenarioModel.Value(sim, def, 1));
            Assert.IsFalse(ScenarioModel.AllMet(sim, def));

            TestTower.Do(sim, Command.BuyRacks(10));
            Assert.AreEqual(sim.Standing, ScenarioModel.Value(sim, def, 0));
            Assert.GreaterOrEqual(sim.Standing, 15);
            Assert.IsFalse(ScenarioModel.AllMet(sim, def), "Standing alone is one goal of two.");
            // Bonds pay a coupon a day; the goal reads what the last settled day paid.
            sim.State.Estate.Bonds = 20000000;
            Days(sim, 1);
            Assert.AreEqual(6000, ScenarioModel.Value(sim, def, 1));
            Assert.IsTrue(ScenarioModel.AllMet(sim, def));
        }

        [Test]
        public void TheRoofWearsACrownFromTheThirdRankUp()
        {
            TowerSim sim = Tower();
            Assert.AreEqual(0, sim.CrownRank);
            Assert.AreEqual("", EstateText.CrownLine(sim));
            BalanceDef b = sim.Balance;
            // Racks are the quickest standing to hand in a test: two a rack.
            int[] ranks = { b.StandingRank3, b.StandingRank4, b.StandingRank5 };
            Assert.Less(b.StandingRank2, b.StandingRank3);
            for (int crown = 1; crown <= 3; crown++)
            {
                sim.State.Estate.Racks = 40;
                sim.State.Estate.RackHealth = 40f;
                sim.Balance.RackPrestige = ranks[crown - 1] / 40f + 0.01f;
                Assert.AreEqual(crown, sim.CrownRank);
                Assert.IsNotEmpty(EstateText.CrownLine(sim));
                StringAssert.Contains(EstateText.CrownLine(sim), EstateText.Summary(sim));
            }
            sim.Balance.RackPrestige = b.StandingRank3 / 40f - 0.1f;
            Assert.AreEqual(0, sim.CrownRank, "Below the third rank the roof is bare.");
        }

        [Test]
        public void WhenTheLenderComesInTheLiquidHoldingsAreSoldAndTheRestIsKept()
        {
            TowerSim sim = Tower();
            TestTower.Do(sim, Command.BuyRacks(10));
            TestTower.Do(sim, Command.SetFundTarget(SectorKind.Software, 0.1f));
            List<HoldingDef> lots = new List<HoldingDef>();
            sim.LotsToday(lots);
            TestTower.Do(sim, Command.BuyLot(lots[0].Id));
            TestTower.Do(sim, Command.Commission("holding.household_system"));
            Days(sim, 3);
            sim.State.Estate.Bonds = 20000000;
            Assert.Greater(sim.FundsSaleValue, 0);
            long funds = sim.FundsSaleValue, cash = sim.State.Economy.Balance;

            VaultModel.SellEverything(sim);
            Assert.AreEqual(0, sim.State.Estate.Bonds, "Bonds are sold.");
            Assert.AreEqual(0, sim.FundsSaleValue, "Funds are sold.");
            Assert.AreEqual(cash + funds + 20000000, sim.State.Economy.Balance);
            Assert.AreEqual(10, sim.Racks, "Racks are kept.");
            Assert.AreEqual(1, sim.State.Estate.Pieces.Count, "Art and luxury goods are kept.");
            Assert.AreEqual(1, sim.State.Estate.Orders.Count, "A piece on order is kept.");

            // With the lender in, nothing may be bought.
            sim.State.Economy.Solvency.Status = SolvencyStatus.Receivership;
            Assert.AreEqual(RejectReason.Receivership, sim.Validate(Command.BuyRacks(1)));
            TestTower.Do(sim, Command.CancelCommission("holding.household_system"));
            Assert.AreEqual(RejectReason.Receivership, sim.Validate(Command.Commission("holding.household_system")));
            sim.LotsToday(lots);
            if (lots.Count > 0) Assert.AreEqual(RejectReason.Receivership, sim.Validate(Command.BuyLot(lots[0].Id)));
            Assert.AreEqual(RejectReason.None, sim.Validate(Command.SellRacks(1)), "Selling is always allowed.");
        }

        /// <summary>
        /// Writes the reference save of format 43: the format 42 tower with two training runs done.
        /// Run on purpose, once: dotnet test Tools/Headless/Game.Tests --filter WriteTheFormat43ReferenceSave
        /// </summary>
        [Test, Explicit("Writes a file into the repository.")]
        public void WriteTheFormat43ReferenceSave()
        {
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format42SmallTower.sav")), TestBlueprints.Build(), out sim, out header, out error), error);
            sim.State.Estate.TrainingRuns = 2;
            SaveCodec.WriteFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format43SmallTower.sav"), SaveCodec.Save(sim, "0.5.0", "Format 43 small tower", "2026-12-26T00:00:00Z"));
        }

        [Test]
        public void TheFormat43ReferenceSaveHasItsTrainingRunsAndOlderSavesHaveNone()
        {
            TowerSim sim; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format43SmallTower.sav")), TestBlueprints.Build(), out sim, out header, out error), error);
            Assert.AreEqual(2, sim.TrainingRuns);
            Assert.AreEqual(1.1f, sim.ComputeEfficiency, 1e-5);
            Days(sim, 2);
            StressTests.AssertSane(sim);

            TowerSim old;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.ReadFile(System.IO.Path.Combine(StressTests.ReferenceFolder(), "Format42SmallTower.sav")), TestBlueprints.Build(), out old, out header, out error), error);
            Assert.AreEqual(0, old.TrainingRuns);
        }
    }
}
