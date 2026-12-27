using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Tower;

namespace Game.Simulation.Core
{
    /// <summary>
    /// Starting a scenario (Formulas.md 66). A scenario is a row of data: where the game starts, what must be reached,
    /// by when, and whether a failed receivership loses it. A sandbox is a game with no scenario.
    /// </summary>
    public static class Scenarios
    {
        /// <summary>A new game of the scenario, on its first morning.</summary>
        public static TowerSim Start(BlueprintDatabase blueprints, string scenarioId, ulong seed)
        {
            if (blueprints == null) throw new ArgumentNullException("blueprints");
            ScenarioDef def;
            if (!blueprints.TryGetScenario(scenarioId, out def)) throw new ArgumentException("There is no scenario '" + scenarioId + "'.");

            TowerSim sim;
            if (def.Start == ScenarioStart.EmptyPlot)
            {
                SimSettings settings = SimSettings.Default(seed);
                settings.ResearchStart = def.ResearchStart;
                sim = new TowerSim(blueprints, settings);
            }
            else
            {
                sim = SampleTowers.Build(def.Start == ScenarioStart.SmallTower ? SampleTower.Small : SampleTower.Large, blueprints, seed);
                // A ready-made tower holds every room; a scenario that starts on research gives them up again.
                if (def.ResearchStart) sim.State.Unlocked.Clear();
            }

            TowerState state = sim.State;
            if (def.StartingBalance > 0) state.Economy.Balance = def.StartingBalance;
            state.Research.Points += def.StartingResearch;
            SolvencyState solvency = state.Economy.Solvency;
            solvency.FailureEnds = def.LoseOnFailedReceivership;
            if (def.StartingLoan > 0)
            {
                // The lender is already in: the loan is owed, building is on the daily allowance, and the first term starts today.
                solvency.Loan = def.StartingLoan;
                solvency.Status = SolvencyStatus.Receivership;
                solvency.TermDay = 0;
            }
            state.Scenario.Id = def.Id;
            state.Scenario.Status = ScenarioStatus.Running;
            state.Scenario.Loss = ScenarioLoss.None;
            state.Scenario.DaysPlayed = 0;
            state.Scenario.ResearchAtStart = state.Research.Earned;
            return sim;
        }

        /// <summary>
        /// Playing on after a loss (Formulas.md 81). The scenario stays lost and is not judged again; the tower becomes a
        /// sandbox. A lender who had closed it comes back on sandbox terms: the loan stands, a new term starts, and the term
        /// that ran out makes the loan dearer, exactly as a failed term does in a sandbox.
        /// </summary>
        internal static void PlayOn(TowerSim sim)
        {
            ScenarioState st = sim.State.Scenario;
            if (st.Status != ScenarioStatus.Lost) return;
            st.Status = ScenarioStatus.PlayingOn;
            SolvencyState solvency = sim.State.Economy.Solvency;
            solvency.FailureEnds = false;
            if (solvency.Status == SolvencyStatus.Failed)
            {
                solvency.Status = SolvencyStatus.Receivership;
                solvency.TermDay = 0;
                sim.Events.Raise(new SolvencyChanged { From = SolvencyStatus.Failed, To = SolvencyStatus.Receivership, Loan = solvency.Loan, FailedTerms = solvency.FailedTerms });
            }
        }
    }

    public enum SandboxFunds { Standard = 0, Lean = 1, Generous = 2 }

    public enum SandboxEconomy { Standard = 0, Calm = 1, Stormy = 2 }

    /// <summary>
    /// What a player chooses at the start of a sandbox (Formulas.md 66): how much money, whether rooms are earned through
    /// research or all open, and how hard the outside economy swings. The default is the game as tuned. None of them can
    /// lose the game: a sandbox has no scenario.
    /// </summary>
    public struct SandboxOptions
    {
        public SandboxFunds Funds;
        public SandboxEconomy Economy;
        /// <summary>True starts with every room open; false (the default) earns them through research.</summary>
        public bool EverythingOpen;

        public static SimSettings Settings(SandboxOptions options, ulong seed, BalanceDef balance)
        {
            SimSettings settings = SimSettings.Default(seed);
            settings.ResearchStart = !options.EverythingOpen;
            float funds = options.Funds == SandboxFunds.Lean ? balance.SandboxFundsLean : options.Funds == SandboxFunds.Generous ? balance.SandboxFundsGenerous : 1f;
            settings.StartingBalance = SimMath.RoundMoney(balance.StartingBalance * (double)funds);
            settings.CycleScale = options.Economy == SandboxEconomy.Calm ? balance.SandboxCycleCalm : options.Economy == SandboxEconomy.Stormy ? balance.SandboxCycleStormy : 1f;
            return settings;
        }
    }

    /// <summary>What a scenario's goals measure (Formulas.md 66).</summary>
    internal static class ScenarioModel
    {
        public static long Value(TowerSim sim, ScenarioDef def, int i)
        {
            ScenarioMetric metric = def.GoalMetric[i];
            switch (metric)
            {
                case ScenarioMetric.None: return 0;
                case ScenarioMetric.Balance: return sim.State.Economy.Balance;
                case ScenarioMetric.ResearchEarned: return (long)Math.Floor(sim.State.Research.Earned - sim.State.Scenario.ResearchAtStart);
                case ScenarioMetric.TopFloor: return sim.Grid.TopBuiltFloor;
                case ScenarioMetric.Standing: return sim.Standing;
                case ScenarioMetric.InvestmentIncome: return sim.InvestmentIncomeYesterday;
                case ScenarioMetric.DebtCleared:
                {
                    SolvencyState s = sim.State.Economy.Solvency;
                    return s.Status == SolvencyStatus.Solvent && s.Loan <= 0 ? 1 : 0;
                }
            }
            long value = 0;
            List<RoomState> rooms = sim.State.Rooms;
            for (int r = 0; r < rooms.Count; r++)
            {
                RoomState room = rooms[r];
                RoomDef d = room.Def;
                if (metric == ScenarioMetric.RoomsBuilt) { if (string.Equals(d.Id, def.GoalTarget[i], StringComparison.Ordinal)) value++; continue; }
                if (room.Occupancy != OccupancyState.Occupied) continue;
                if (metric == ScenarioMetric.Residents) { if (d.Category == RoomCategory.Residential) value += d.OccupantCapacity; }
                else if (metric == ScenarioMetric.ResidentsOfType) { if (d.Category == RoomCategory.Residential && d.HousesType == def.GoalType[i]) value += d.OccupantCapacity; }
                else if (metric == ScenarioMetric.SectorStaff) { if (d.Sector == def.GoalSector[i] && d.RevenuePerStaff > 0) value += (long)Math.Round(room.Headcount); }
                else if (metric == ScenarioMetric.Shops) { if (d.Category == RoomCategory.Commercial) value++; }
            }
            return value;
        }

        public static bool AllMet(TowerSim sim, ScenarioDef def)
        {
            for (int i = 0; i < def.GoalMetric.Length; i++)
                if (def.GoalMetric[i] != ScenarioMetric.None && Value(sim, def, i) < def.GoalValue[i]) return false;
            return true;
        }
    }

    /// <summary>
    /// Judges the scenario once a day, after the day's books and solvency are settled (Formulas.md 66). Won: every goal
    /// holds at a day's close on or before the last day; the game then goes on as a sandbox. Lost: the last day closes with
    /// a goal unmet, or a receivership term runs out in a scenario that says so. A sandbox is never judged.
    /// </summary>
    internal sealed class ScenarioSystem : ISimSystem
    {
        public string Name { get { return "Scenario"; } }

        public void Run(TowerSim sim)
        {
            ScenarioState st = sim.State.Scenario;
            if (st.Status != ScenarioStatus.Running) return;
            ScenarioDef def = sim.Scenario;
            // A scenario that is no longer in the data cannot be judged: the game goes on as it stands.
            if (def == null) return;
            SolvencyState solvency = sim.State.Economy.Solvency;
            st.DaysPlayed++;
            int day = st.DaysPlayed;
            if (solvency.Status == SolvencyStatus.Failed) End(sim, st, ScenarioStatus.Lost, ScenarioLoss.Receivership, day);
            else if (ScenarioModel.AllMet(sim, def))
            {
                // Won: from here it is a sandbox, where a failed term only makes the loan dearer.
                solvency.FailureEnds = false;
                End(sim, st, ScenarioStatus.Won, ScenarioLoss.None, day);
            }
            else if (day >= def.DeadlineDays) End(sim, st, ScenarioStatus.Lost, ScenarioLoss.OutOfTime, day);
        }

        private static void End(TowerSim sim, ScenarioState st, ScenarioStatus status, ScenarioLoss loss, int day)
        {
            st.Status = status;
            st.Loss = loss;
            sim.Events.Raise(new ScenarioEnded { ScenarioId = st.Id, Status = status, Loss = loss, DaysPlayed = day });
        }
    }
}
