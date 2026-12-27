using System;
using System.Collections.Generic;
using System.Text;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using Game.Simulation.Tower;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>
    /// Scenarios (Formulas.md 66, milestone 4 step S4-08). Each shipped scenario is played twice by a scripted player
    /// using only the commands a person has: once to a win and once, by sitting on its hands, to a loss.
    /// </summary>
    public class ScenarioTests
    {
        private const int SmallWidth = 30;

        /// <summary>A scripted player of the small tower: it adds floors above, reached by the tower's own elevator and a new flight of stairs, and rooms on them.</summary>
        internal sealed class Player
        {
            public readonly TowerSim Sim;
            public int Top;
            private readonly int[] _next = new int[64];

            public Player(TowerSim sim) { Sim = sim; Top = sim.Grid.TopBuiltFloor; }

            public bool Try(Command c)
            {
                if (Sim.Validate(c) != RejectReason.None) return false;
                Sim.Enqueue(c); Sim.ApplyPendingCommands();
                return true;
            }

            private int _stage;

            /// <summary>
            /// One more floor on top, as wide as the tower: the plate, then the elevator, then the stairs. False while a step
            /// cannot be paid for today; calling again carries on from that step.
            /// </summary>
            public bool AddFloor()
            {
                int f = Top + 1;
                if (_stage == 0) { if (!Try(Command.PlaceFloor(0, 0, f, SmallWidth, 1))) return false; _stage = 1; }
                if (_stage == 1)
                {
                    int elevator = 0;
                    foreach (TransportState t in Sim.State.Transports) if (t.Def.Kind == TransportKind.Elevator) elevator = t.Id;
                    if (!Try(Command.ExtendTransport(elevator, f))) return false;
                    _stage = 2;
                }
                if (!Try(Command.PlaceTransport(TestBlueprints.Stairs, 1, 0, f - 1, f))) return false;
                _stage = 0;
                Top = f;
                _next[f] = 2;
                return true;
            }

            /// <summary>The next free place on a floor this player added. False when the floor is full or the room cannot be paid for today.</summary>
            public bool Place(string roomId, int floor)
            {
                RoomDef def;
                Assert.IsTrue(Sim.Blueprints.TryGetRoom(roomId, out def));
                if (_next[floor] + def.Width > SmallWidth) return false;
                if (!Try(Command.PlaceRoom(roomId, _next[floor], 0, floor))) return false;
                _next[floor] += def.Width;
                return true;
            }

            /// <summary>Places the room on the floor until the floor holds this many of it, as far as space and today's money go. True once it does.</summary>
            public bool FillTo(string roomId, int floor, int total)
            {
                int have = 0;
                foreach (RoomState r in Sim.State.Rooms) if (r.Floor == floor && r.Def.Id == roomId) have++;
                while (have < total && Place(roomId, floor)) have++;
                return have >= total;
            }

            /// <summary>Adds floors until the tower reaches this one. True once it does.</summary>
            public bool BuildUpTo(int floor)
            {
                while (Top < floor) if (!AddFloor()) return false;
                return true;
            }

            public int Count(string roomId)
            {
                int n = 0;
                foreach (RoomState r in Sim.State.Rooms) if (r.Def.Id == roomId) n++;
                return n;
            }

            public bool HasFloor(int floor) { return floor <= Top; }
        }

        /// <summary>What a scripted player does each morning.</summary>
        internal delegate void Plan(Player p, int day);

        /// <summary>Plays until the scenario ends or the days run out, the plan acting once each morning. Returns the days played.</summary>
        internal static int Play(TowerSim sim, Plan plan, int mostDays, StringBuilder report = null)
        {
            var p = new Player(sim);
            ScenarioDef def = sim.Scenario;
            int days = 0;
            while (days < mostDays && sim.State.Scenario.Status == ScenarioStatus.Running)
            {
                if (plan != null) plan(p, days);
                TestTower.Run(sim, GameClock.TicksPerDay);
                days++;
                if (report != null) report.AppendLine(Row(sim, def, days));
            }
            return days;
        }

        private static string Row(TowerSim sim, ScenarioDef def, int days)
        {
            var sb = new StringBuilder();
            sb.Append("  day ").Append(days.ToString().PadLeft(2)).Append("  balance ").Append((sim.State.Economy.Balance / 1000).ToString().PadLeft(7)).Append("k  loan ")
              .Append((sim.State.Economy.Solvency.Loan / 1000).ToString().PadLeft(6)).Append("k  ").Append(sim.State.Economy.Solvency.Status.ToString().PadRight(12));
            for (int i = 0; i < ScenarioDef.GoalSlots; i++)
                if (def.GoalMetric[i] != ScenarioMetric.None)
                    sb.Append("  ").Append(def.GoalMetric[i]).Append(' ').Append(sim.ScenarioMetricValue(def, i)).Append('/').Append(def.GoalValue[i]);
            sb.Append("  ").Append(sim.State.Scenario.Status);
            return sb.ToString();
        }

        // The winning plans. Each is what a person who read the brief would do, with nothing a person could not do.

        /// <summary>Out of the red: the allowance is too small to build a way out, so the money has to come from what is already let. Rents go up by a fifth.</summary>
        internal static void ClearTheDebt(Player p, int day)
        {
            if (day != 0) return;
            foreach (RoomCategory c in new[] { RoomCategory.Residential, RoomCategory.Workplace, RoomCategory.Commercial })
                Assert.IsTrue(p.Try(Command.SetRentSlider(c, 1.2f)));
        }

        /// <summary>Research campus: two floors of laboratories with the university on the first of them, built as the money comes in.</summary>
        internal static void BuildTheCampus(Player p, int day)
        {
            const int first = SampleTowers.SmallTopFloor + 1;
            if (!p.BuildUpTo(first) || !p.FillTo(TestBlueprints.University, first, 1) || !p.FillTo(TestBlueprints.Laboratory, first, 4)) return;
            if (p.BuildUpTo(first + 1)) p.FillTo(TestBlueprints.Laboratory, first + 1, 7);
        }

        /// <summary>Trades quarter: three floors, each with two construction offices and ten crew quarters beside them.</summary>
        internal static void BuildTheQuarter(Player p, int day)
        {
            for (int f = SampleTowers.SmallTopFloor + 1; f <= SampleTowers.SmallTopFloor + 3; f++)
                if (!p.BuildUpTo(f) || !p.FillTo(TestBlueprints.Construction, f, 2) || !p.FillTo(TestBlueprints.CrewQuarters, f, 10)) return;
        }

        /// <summary>Sky link: build up to floor ten, a station on the line at floor eight, and homes on the floors around it.</summary>
        internal static void MeetTheLine(Player p, int day)
        {
            if (!p.BuildUpTo(8) || !p.FillTo(TestBlueprints.ElevatedRail, 8, 1) || !p.BuildUpTo(10)) return;
            for (int f = SampleTowers.SmallTopFloor + 1; f <= 10; f++)
                if (!p.FillTo(TestBlueprints.Apartment, f, f == 8 ? 4 : 9)) return;
        }

        /// <summary>The collector: up to the tenth floor, the residence and a gallery there, then the day's lots, dearest first, while twenty million stays in hand.</summary>
        internal static void CollectPieces(Player p, int day)
        {
            if (!p.BuildUpTo(10) || !p.FillTo(TestBlueprints.OwnersResidence, 10, 1) || !p.FillTo(TestBlueprints.Gallery, 10, 1)) return;
            var lots = new List<HoldingDef>();
            p.Sim.LotsToday(lots);
            lots.Sort((a, b) => p.Sim.HoldingBuyPrice(b).CompareTo(p.Sim.HoldingBuyPrice(a)));
            foreach (HoldingDef lot in lots)
                if (p.Sim.State.Economy.Balance - p.Sim.HoldingBuyPrice(lot) >= 20000000) p.Try(Command.BuyLot(lot.Id));
        }

        /// <summary>
        /// First charter, from an empty plot: a lobby floor with two food counters and a provisions shop, an elevator and stairs,
        /// then eight floors of nine homes each, with another elevator car every fourth floor, every step taken as soon as the money covers it.
        /// </summary>
        internal static Plan RaiseTheTower()
        {
            var steps = new List<Command>
            {
                Command.PlaceFloor(0, 0, 0, SmallWidth, 1),
                Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, 0, 0, 8),
                Command.PlaceRoom(TestBlueprints.FoodCounter, 8, 0, 0),
                Command.PlaceRoom(TestBlueprints.Provisions, 14, 0, 0),
                Command.PlaceRoom(TestBlueprints.FoodCounter, 20, 0, 0),
            };
            for (int f = 1; f <= 8; f++)
            {
                steps.Add(Command.PlaceFloor(0, 0, f, SmallWidth, 1));
                // The first elevator and stairs a tower builds have ids 1 and up, in the order they are placed.
                steps.Add(f == 1 ? Command.PlaceTransport(TestBlueprints.Elevator, 0, 0, 0, 1, 1) : Command.ExtendTransport(1, f));
                steps.Add(Command.PlaceTransport(TestBlueprints.Stairs, 1, 0, f - 1, f));
                if (f % 4 == 0) steps.Add(Command.AddTransportCars(1, 1));
                for (int k = 0; k < 9; k++) steps.Add(Command.PlaceRoom(TestBlueprints.Apartment, 2 + 3 * k, 0, f));
            }
            int next = 0;
            return (p, day) => { while (next < steps.Count && p.Try(steps[next])) next++; };
        }

        internal static Plan WinningPlan(string scenarioId)
        {
            switch (scenarioId)
            {
                case TestBlueprints.FirstCharter: return RaiseTheTower();
                case TestBlueprints.OutOfTheRed: return ClearTheDebt;
                case TestBlueprints.ResearchCampus: return BuildTheCampus;
                case TestBlueprints.TradesQuarter: return BuildTheQuarter;
                case TestBlueprints.SkyLink: return MeetTheLine;
                case TestBlueprints.Collector: return CollectPieces;
            }
            return null;
        }

        private static readonly string[] Shipped = { TestBlueprints.FirstCharter, TestBlueprints.OutOfTheRed, TestBlueprints.ResearchCampus, TestBlueprints.TradesQuarter, TestBlueprints.SkyLink, TestBlueprints.Collector };

        /// <summary>The exit test of S4-08: every shipped scenario can be won and can be lost by a scripted player, on more than one world.</summary>
        [Test]
        public void EveryShippedScenarioCanBeWonAndLostByAScriptedPlayer([Values(1UL, 7UL)] ulong seed)
        {
            BlueprintDatabase db = TestBlueprints.Build();
            Assert.AreEqual(Shipped.Length, db.Scenarios.Count, "A new scenario needs a scripted winner here.");
            foreach (string id in Shipped)
            {
                ScenarioDef def;
                Assert.IsTrue(db.TryGetScenario(id, out def));

                TowerSim won = Scenarios.Start(db, id, seed);
                List<ScenarioEnded> ended = TestTower.Record<ScenarioEnded>(won);
                int days = Play(won, WinningPlan(id), def.DeadlineDays + 1);
                Assert.AreEqual(ScenarioStatus.Won, won.State.Scenario.Status, id + " after " + days + " days");
                Assert.LessOrEqual(days, def.DeadlineDays);
                Assert.AreEqual(1, ended.Count);
                Assert.AreEqual(ScenarioStatus.Won, ended[0].Status);
                Assert.AreEqual(days, ended[0].DaysPlayed);
                Assert.IsFalse(won.State.Economy.Solvency.FailureEnds, "A won scenario plays on as a sandbox.");
                StressTests.AssertSane(won);

                TowerSim lost = Scenarios.Start(db, id, seed);
                days = Play(lost, null, def.DeadlineDays + 1);
                Assert.AreEqual(ScenarioStatus.Lost, lost.State.Scenario.Status, id);
                Assert.AreEqual(def.DeadlineDays, days, "Doing nothing loses on the last day, not before.");
                Assert.AreEqual(def.StartingLoan > 0 ? ScenarioLoss.Receivership : ScenarioLoss.OutOfTime, lost.State.Scenario.Loss, id);
                Assert.AreEqual(RejectReason.TowerClosed, lost.Validate(Command.PlaceFloor(0, 0, lost.State.FloorCells.Count == 0 ? 0 : lost.Grid.TopBuiltFloor + 1, 4, 1)), "Nothing more is built in a lost scenario.");
                StressTests.AssertSane(lost);
            }
        }

        /// <summary>Formulas.md 81: a lost scenario can be played on as a sandbox, and the choice is the player's.</summary>
        [Test]
        public void ALostScenarioCanBePlayedOnAsASandbox()
        {
            BlueprintDatabase db = TestBlueprints.Build();
            // Out of time: the tower is closed until the player chooses to keep it.
            TowerSim late = Scenarios.Start(db, TestBlueprints.SkyLink, 3);
            Assert.AreEqual(RejectReason.NothingToPlayOn, late.Validate(Command.PlayOn()), "A running scenario has nothing to play on from.");
            ScenarioDef def = late.Scenario;
            Play(late, null, def.DeadlineDays + 1);
            Assert.AreEqual(ScenarioStatus.Lost, late.State.Scenario.Status);
            Command floor = Command.PlaceFloor(0, 0, late.Grid.TopBuiltFloor + 1, 4, 1);
            Assert.AreEqual(RejectReason.TowerClosed, late.Validate(floor));
            StringAssert.Contains("play on", ScenarioText.Outcome(late));
            List<ScenarioEnded> ended = TestTower.Record<ScenarioEnded>(late);
            TestTower.Do(late, Command.PlayOn());
            Assert.AreEqual(ScenarioStatus.PlayingOn, late.State.Scenario.Status);
            Assert.AreEqual(ScenarioLoss.OutOfTime, late.State.Scenario.Loss, "The loss stays on the record.");
            Assert.IsFalse(late.State.Economy.Solvency.FailureEnds, "Nothing more can be lost.");
            Assert.AreEqual(RejectReason.None, late.Validate(floor), "The tower can be built on again.");
            Assert.AreEqual(RejectReason.NothingToPlayOn, late.Validate(Command.PlayOn()));
            Assert.AreEqual(0, late.ScenarioDaysLeft);
            StringAssert.Contains("play on as a sandbox", ScenarioText.Outcome(late));
            StringAssert.Contains("playing on", ScenarioText.Short(late));
            TestTower.Run(late, 5 * GameClock.TicksPerDay);
            Assert.AreEqual(ScenarioStatus.PlayingOn, late.State.Scenario.Status, "It is not judged again, even with every goal met later.");
            Assert.AreEqual(0, ended.Count);
            StressTests.AssertSane(late);

            // The choice comes through a save.
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(late, "test", "", ""), db, out loaded, out header, out error), error);
            Assert.AreEqual(ScenarioStatus.PlayingOn, loaded.State.Scenario.Status);
            Assert.AreEqual(late.ComputeStateHash(), loaded.ComputeStateHash());

            // Closed by the lender: playing on brings the lender back on sandbox terms, with the missed term on the loan.
            TowerSim closed = Scenarios.Start(db, TestBlueprints.OutOfTheRed, 3);
            Play(closed, null, closed.Scenario.DeadlineDays + 1);
            Assert.AreEqual(ScenarioLoss.Receivership, closed.State.Scenario.Loss);
            SolvencyState s = closed.State.Economy.Solvency;
            Assert.AreEqual(SolvencyStatus.Failed, s.Status);
            long loan = s.Loan;
            List<SolvencyChanged> changes = TestTower.Record<SolvencyChanged>(closed);
            TestTower.Do(closed, Command.PlayOn());
            Assert.AreEqual(SolvencyStatus.Receivership, s.Status);
            Assert.AreEqual(loan, s.Loan, "The loan stands.");
            Assert.AreEqual(0, s.TermDay, "A new term starts.");
            Assert.AreEqual(1, s.FailedTerms, "The term that ran out makes the loan dearer, as in a sandbox.");
            Assert.AreEqual(1, changes.Count);
            Assert.AreEqual(RejectReason.None, closed.Validate(Command.SetRentSlider(RoomCategory.Residential, 1.2f)));
            TestTower.Run(closed, 40 * GameClock.TicksPerDay);
            Assert.AreNotEqual(SolvencyStatus.Failed, s.Status, "A second term that runs out no longer closes the tower.");
            Assert.AreEqual(ScenarioStatus.PlayingOn, closed.State.Scenario.Status);
            StressTests.AssertSane(closed);
        }

        [Test]
        public void TheEmptyPlotScenarioStartsWithNothingBuiltOnTheStandardMoney()
        {
            BlueprintDatabase db = TestBlueprints.Build();
            TowerSim sim = Scenarios.Start(db, TestBlueprints.FirstCharter, 5);
            Assert.AreEqual(0, sim.State.Rooms.Count);
            Assert.AreEqual(0, sim.State.FloorCells.Count);
            Assert.AreEqual(db.Balance.StartingBalance, sim.State.Economy.Balance);
            Assert.AreEqual(ScenarioStart.EmptyPlot, sim.Scenario.Start);
            Assert.IsFalse(sim.IsUnlocked(TestBlueprints.UnlockHealth), "Rooms are earned through research, as in a new sandbox.");
            StringAssert.Contains("an empty plot", ScenarioText.Describe(sim.Scenario, db.Balance));
        }

        private static ScenarioDef Simple(ScenarioMetric metric, long value, int days)
        {
            var s = new ScenarioDef { Id = "scenario.test", Title = "Test", Start = ScenarioStart.EmptyPlot, StartingBalance = 5000000, DeadlineDays = days };
            for (int i = 0; i < ScenarioDef.GoalSlots; i++) s.GoalTarget[i] = "";
            s.GoalMetric[0] = metric; s.GoalValue[0] = value;
            return s;
        }

        private static BlueprintDatabase With(params ScenarioDef[] scenarios)
        {
            return new BlueprintDatabase(TestBlueprints.Rooms(), TestBlueprints.Transports(), TestBlueprints.Cohorts(), TestBlueprints.Balance(), TestBlueprints.Tech(), scenarios);
        }

        [Test]
        public void AScenarioIsJudgedAtEachDaysCloseAndTheLastCloseIsTheDeadline()
        {
            // A goal that is already met wins at the first close; one that cannot be met loses at close number DeadlineDays.
            TowerSim easy = Scenarios.Start(With(Simple(ScenarioMetric.Balance, 1000000, 3)), "scenario.test", 1);
            Assert.AreEqual(5000000, easy.State.Economy.Balance, "The scenario's own starting balance.");
            Assert.AreEqual(3, easy.ScenarioDaysLeft);
            TestTower.Run(easy, GameClock.TicksPerDay - 1);
            // The books close in the small hours, so the first close falls inside the first day of play.
            Assert.AreEqual(ScenarioStatus.Won, easy.State.Scenario.Status);
            Assert.AreEqual(1, easy.State.Scenario.DaysPlayed);
            Assert.AreEqual(0, easy.ScenarioDaysLeft);
            TestTower.Run(easy, 5 * GameClock.TicksPerDay);
            Assert.AreEqual(ScenarioStatus.Won, easy.State.Scenario.Status, "A won scenario stays won.");
            Assert.AreEqual(1, easy.State.Scenario.DaysPlayed);

            TowerSim hard = Scenarios.Start(With(Simple(ScenarioMetric.Residents, 10, 3)), "scenario.test", 1);
            List<ScenarioEnded> ended = TestTower.Record<ScenarioEnded>(hard);
            TestTower.Run(hard, 2 * GameClock.TicksPerDay);
            Assert.AreEqual(ScenarioStatus.Running, hard.State.Scenario.Status);
            Assert.AreEqual(1, hard.ScenarioDaysLeft);
            Assert.AreEqual(RejectReason.None, hard.Validate(Command.PlaceFloor(0, 0, 0, 8, 1)));
            TestTower.Run(hard, GameClock.TicksPerDay);
            Assert.AreEqual(ScenarioStatus.Lost, hard.State.Scenario.Status);
            Assert.AreEqual(ScenarioLoss.OutOfTime, hard.State.Scenario.Loss);
            Assert.AreEqual(1, ended.Count);
            Assert.AreEqual(RejectReason.TowerClosed, hard.Validate(Command.PlaceFloor(0, 0, 0, 8, 1)));
        }

        [Test]
        public void ASandboxIsNeverJudgedAndCannotBeLost()
        {
            // The owner's ruling of 25 December 2026: a game is lost only in a scenario.
            TowerSim sim = new TowerSim(TestBlueprints.Build(), SimSettings.Default(1));
            Assert.IsNull(sim.Scenario);
            Assert.AreEqual(ScenarioStatus.None, sim.State.Scenario.Status);
            Assert.IsFalse(sim.State.Economy.Solvency.FailureEnds);
            List<ScenarioEnded> ended = TestTower.Record<ScenarioEnded>(sim);
            TestTower.Run(sim, 3 * GameClock.TicksPerDay);
            Assert.AreEqual(ScenarioStatus.None, sim.State.Scenario.Status);
            Assert.AreEqual(0, sim.State.Scenario.DaysPlayed);
            Assert.IsEmpty(ended);
            Assert.AreEqual(0, sim.ScenarioDaysLeft);
        }

        [Test]
        public void EachGoalMeasuresWhatThePlayerCanRead()
        {
            BlueprintDatabase db = TestBlueprints.Build();
            TowerSim sim = Scenarios.Start(db, TestBlueprints.TradesQuarter, 3);
            ScenarioDef def = sim.Scenario;
            Assert.AreEqual(TestBlueprints.TradesQuarter, def.Id);
            Assert.AreEqual(0, sim.ScenarioMetricValue(def, 0), "No crew quarters yet.");
            Assert.AreEqual(0, sim.ScenarioMetricValue(def, 1), "No construction offices yet.");
            Assert.AreEqual(sim.State.Economy.Balance, sim.ScenarioMetricValue(def, 2));
            var p = new Player(sim);
            Assert.IsTrue(p.AddFloor());
            Assert.IsTrue(p.FillTo(TestBlueprints.CrewQuarters, p.Top, 2));
            Assert.IsTrue(p.FillTo(TestBlueprints.Apartment, p.Top, 1));
            Assert.AreEqual(0, sim.ScenarioMetricValue(def, 0), "A home counts once it is let.");
            foreach (RoomState r in sim.State.Rooms) if (r.Floor == p.Top) TestTower.Occupy(sim, r);
            RoomDef crew; db.TryGetRoom(TestBlueprints.CrewQuarters, out crew);
            Assert.AreEqual(2 * crew.OccupantCapacity, sim.ScenarioMetricValue(def, 0), "Only homes built for the trades count toward the trades goal.");

            var all = Simple(ScenarioMetric.RoomsBuilt, 1, 5);
            all.GoalTarget[0] = TestBlueprints.Lobby;
            all.GoalMetric[1] = ScenarioMetric.TopFloor; all.GoalValue[1] = 1;
            all.GoalMetric[2] = ScenarioMetric.DebtCleared; all.GoalValue[2] = 1;
            all.StartingLoan = 2000000;
            TowerSim plot = Scenarios.Start(With(all), "scenario.test", 1);
            Assert.AreEqual(SolvencyStatus.Receivership, plot.State.Economy.Solvency.Status, "A starting loan starts the tower in receivership.");
            Assert.AreEqual(2000000, plot.State.Economy.Solvency.Loan);
            Assert.IsTrue(plot.State.Economy.Solvency.FailureEnds);
            Assert.AreEqual(0, plot.ScenarioMetricValue(all, 0));
            Assert.AreEqual(0, plot.ScenarioMetricValue(all, 2));
            TestTower.Do(plot, Command.PlaceFloor(0, 0, 0, 8, 1));
            TestTower.Do(plot, Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, 0, 0, 8));
            Assert.AreEqual(1, plot.ScenarioMetricValue(all, 0));
            Assert.AreEqual(0, plot.ScenarioMetricValue(all, 1));
        }

        [Test]
        public void AScenarioSurvivesSavingAndASaveFromBeforeScenariosIsASandbox()
        {
            BlueprintDatabase db = TestBlueprints.Build();
            TowerSim sim = Scenarios.Start(db, TestBlueprints.OutOfTheRed, 5);
            TestTower.Run(sim, 2 * GameClock.TicksPerDay);
            string json = SaveCodec.Save(sim, "test", "Tower", "");
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(json, db, out loaded, out header, out error), error);
            Assert.AreEqual(TestBlueprints.OutOfTheRed, loaded.State.Scenario.Id);
            Assert.AreEqual(ScenarioStatus.Running, loaded.State.Scenario.Status);
            Assert.AreEqual(2, loaded.State.Scenario.DaysPlayed);
            Assert.AreEqual(sim.ScenarioDaysLeft, loaded.ScenarioDaysLeft);
            Assert.IsTrue(loaded.State.Economy.Solvency.FailureEnds);
            TestTower.Run(sim, GameClock.TicksPerDay); TestTower.Run(loaded, GameClock.TicksPerDay);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash(), "The loaded game plays on exactly as the saved one.");

            // A scenario that has gone from the data cannot be judged: the game plays on and is never lost.
            TowerSim orphan;
            Assert.IsTrue(SaveCodec.TryLoad(json, With(), out orphan, out header, out error), error);
            Assert.IsNull(orphan.Scenario);
            TestTower.Run(orphan, 3 * GameClock.TicksPerDay);
            Assert.AreEqual(ScenarioStatus.Running, orphan.State.Scenario.Status);
        }

        [Test]
        public void TheSandboxStartOptionsSetTheMoneyTheResearchAndTheSwingOfTheOutsideEconomy()
        {
            BlueprintDatabase db = TestBlueprints.Build();
            TowerSim standard = new TowerSim(db, SandboxOptions.Settings(new SandboxOptions(), 4, db.Balance));
            Assert.AreEqual(db.Balance.StartingBalance, standard.State.Economy.Balance);
            Assert.AreEqual(1f, standard.State.Economy.CycleScale);
            Assert.IsEmpty(standard.State.Unlocked, "The standard sandbox earns its rooms through research.");

            var options = new SandboxOptions { Funds = SandboxFunds.Lean, Economy = SandboxEconomy.Stormy, EverythingOpen = true };
            TowerSim hard = new TowerSim(db, SandboxOptions.Settings(options, 4, db.Balance));
            Assert.Less(hard.State.Economy.Balance, standard.State.Economy.Balance);
            Assert.IsNotEmpty(hard.State.Unlocked);
            options.Funds = SandboxFunds.Generous; options.Economy = SandboxEconomy.Calm;
            TowerSim easy = new TowerSim(db, SandboxOptions.Settings(options, 4, db.Balance));
            Assert.Greater(easy.State.Economy.Balance, standard.State.Economy.Balance);

            // The swing: the same world on the same day, further from the long-run level when stormy and nearer when calm.
            int day = (int)(db.Balance.CycleQuietDays + db.Balance.CycleRampDays) + 3;
            float calm = Math.Abs(easy.OutsideCycleOn(day)), normal = Math.Abs(standard.OutsideCycleOn(day)), stormy = Math.Abs(hard.OutsideCycleOn(day));
            Assert.Greater(normal, 0f);
            Assert.AreEqual(normal * db.Balance.SandboxCycleCalm, calm, 1e-4f);
            Assert.AreEqual(Math.Min(1f, normal * db.Balance.SandboxCycleStormy), stormy, 1e-4f);
            Assert.IsNull(hard.Scenario, "A sandbox, whatever its options, has nothing to lose.");
        }

        [Test]
        public void TheWordsOnScreenSayWhatIsJudged()
        {
            BlueprintDatabase db = TestBlueprints.Build();
            TowerSim sandbox = new TowerSim(db, SimSettings.Default(1));
            Assert.AreEqual("", ScenarioText.Short(sandbox));
            Assert.AreEqual("", ScenarioText.Full(sandbox));

            TowerSim sim = Scenarios.Start(db, TestBlueprints.OutOfTheRed, 7);
            ScenarioDef def = sim.Scenario;
            Assert.AreEqual("Goals 1 of 2, 30 days left", ScenarioText.Short(sim), "The homes are let; the loan is not repaid.");
            string full = ScenarioText.Full(sim);
            StringAssert.Contains("[not yet] the receivership loan repaid: 66,000,000 " + Setting.Currency + " still owed", full);
            StringAssert.Contains("[met] 60 residents: now 63", full);
            StringAssert.Contains("30 days left of 30", full);
            StringAssert.Contains("66,000,000 " + Setting.Currency + " owed to the lender", ScenarioText.Describe(def, db.Balance));
            foreach (ScenarioDef s in db.Scenarios)
                for (int i = 0; i < ScenarioDef.GoalSlots; i++)
                    Assert.AreEqual(s.GoalMetric[i] == ScenarioMetric.None, ScenarioText.Goal(s, i).Length == 0, s.Id + " goal " + i);
            ScenarioDef link; db.TryGetScenario(TestBlueprints.SkyLink, out link);
            Assert.AreEqual("an elevated rail station", ScenarioText.Goal(link, 0));

            Play(sim, null, def.DeadlineDays);
            Assert.AreEqual("Goals: scenario lost", ScenarioText.Short(sim));
            StringAssert.Contains("the receivership term ran out", ScenarioText.Outcome(sim));
            TowerSim won = Scenarios.Start(db, TestBlueprints.SkyLink, 7);
            int days = Play(won, MeetTheLine, 15);
            Assert.AreEqual("Goals: scenario won", ScenarioText.Short(won));
            StringAssert.Contains("Won after " + days + " days", ScenarioText.Outcome(won));
        }

        [Test]
        public void TheShippedScenarioTableAgreesWithTheCodeAndIsValid()
        {
            List<ScenarioDef> coded = TestBlueprints.Scenarios(), tabled = TestBlueprints.Scenarios();
            Assert.IsEmpty(BlueprintValidator.ValidateScenarios(coded, TestBlueprints.Rooms()));
            string path = System.IO.Path.Combine(StressTests.ReferenceFolder(), "..", "..", "..", "Data", "Csv", "Scenarios.csv");
            Assert.IsEmpty(BlueprintCsv.Apply(System.IO.File.ReadAllText(path), tabled, "Scenarios.csv"));
            Assert.AreEqual(BlueprintCsv.Export(coded), BlueprintCsv.Export(tabled), "Scenarios.csv differs from the code. Change both, or run AssetGen after deleting the table.");

            List<ScenarioDef> bad = TestBlueprints.Scenarios();
            bad[0].DeadlineDays = 0;
            bad[2].GoalTarget[0] = "room.no_such_room";
            bad[3].GoalType[0] = WorkerType.General;
            for (int i = 0; i < ScenarioDef.GoalSlots; i++) bad[4].GoalMetric[i] = ScenarioMetric.None;
            Assert.AreEqual(4, BlueprintValidator.ValidateScenarios(bad, TestBlueprints.Rooms()).Count);
        }

        [Test, Explicit("A measurement, not a check: how each scenario runs for a player who does nothing and for the scripted winner.")]
        public void MeasureTheScenarios()
        {
            var report = new StringBuilder();
            BlueprintDatabase db = TestBlueprints.Build();
            foreach (string id in Shipped)
            {
                ScenarioDef def; db.TryGetScenario(id, out def);
                report.AppendLine(id + ", doing nothing");
                Play(Scenarios.Start(db, id, 7), null, def.DeadlineDays + 2, report);
                report.AppendLine(id + ", scripted winner");
                Play(Scenarios.Start(db, id, 7), WinningPlan(id), def.DeadlineDays + 2, report);
            }
            System.IO.File.WriteAllText("/tmp/tuning-scenarios.txt", report.ToString());
        }
    }
}
