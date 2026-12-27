using System.Globalization;
using System.Text;
using Game.Simulation.Blueprints;

namespace Game.Simulation.Core
{
    /// <summary>
    /// The words the game shows for a scenario (Formulas.md 66): each goal with where the tower stands on it, the days left,
    /// and how it ended. Kept beside the rules so that what the player reads is exactly what is judged.
    /// </summary>
    public static class ScenarioText
    {
        private static string Number(long value) { return value.ToString("N0", CultureInfo.InvariantCulture); }

        private static string TypeName(WorkerType type)
        {
            switch (type)
            {
                case WorkerType.Trades: return Loc.T("scenario.trades_workers");
                case WorkerType.Technical: return Loc.T("scenario.technicians");
                case WorkerType.Professional: return Loc.T("scenario.professionals");
                case WorkerType.Research: return Loc.T("scenario.researchers");
                default: return Loc.T("scenario.anyone");
            }
        }

        private static string SectorName(SectorKind sector)
        {
            switch (sector)
            {
                case SectorKind.Construction: return Loc.T("scenario.construction");
                case SectorKind.CivilEngineering: return Loc.T("scenario.civil_engineering");
                case SectorKind.Software: return Loc.T("scenario.software_and_systems");
                case SectorKind.Marketing: return Loc.T("scenario.marketing");
                case SectorKind.Laboratory: return Loc.T("scenario.laboratories");
                case SectorKind.MedicalDevices: return Loc.T("scenario.medical_devices");
                case SectorKind.Automotive: return Loc.T("scenario.vehicles");
                case SectorKind.Repair: return Loc.T("scenario.repairs");
                case SectorKind.Finance: return Loc.T("scenario.finance");
                default: return sector.ToString();
            }
        }

        /// <summary>The room's name from the text table, as it reads inside a sentence: "elevated rail station".</summary>
        private static string RoomName(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            return Loc.T(id + ".name").ToLowerInvariant();
        }

        private static string Article(string noun)
        {
            return (noun.Length > 0 && Loc.T("scenario.article_vowels").IndexOf(noun[0]) >= 0 ? Loc.T("scenario.article_before_vowel") : Loc.T("scenario.article_before_consonant")) + noun;
        }

        /// <summary>What goal slot i asks for, in plain words, or an empty string for an empty slot.</summary>
        public static string Goal(ScenarioDef def, int i)
        {
            long value = def.GoalValue[i];
            switch (def.GoalMetric[i])
            {
                case ScenarioMetric.Residents: return Loc.T("scenario.residents", Number(value));
                case ScenarioMetric.ResidentsOfType: return Loc.T("scenario.residents_in_homes_built_for", Number(value), TypeName(def.GoalType[i]));
                case ScenarioMetric.SectorStaff: return Loc.T("scenario.staff_at_work_in", Number(value), SectorName(def.GoalSector[i]));
                case ScenarioMetric.Shops: return Loc.T("scenario.let_shops", Number(value));
                case ScenarioMetric.Balance: return Loc.T("scenario.a_balance_of", Setting.Money(value));
                case ScenarioMetric.ResearchEarned: return Loc.T("scenario.research_points_earned", Number(value));
                case ScenarioMetric.RoomsBuilt: return value == 1 ? Article(RoomName(def.GoalTarget[i])) : Loc.T("scenario.of_the", Number(value), RoomName(def.GoalTarget[i]));
                case ScenarioMetric.DebtCleared: return Loc.T("scenario.the_receivership_loan_repaid");
                case ScenarioMetric.TopFloor: return Loc.T("scenario.the_tower_built_up_to_floor", Number(value));
                case ScenarioMetric.Standing: return Loc.T("scenario.a_standing_of", Number(value));
                case ScenarioMetric.InvestmentIncome: return Loc.T("scenario.a_day_from_coupons_and_dividends", Setting.Money(value));
                default: return "";
            }
        }

        /// <summary>Goals met of goals set.</summary>
        public static void Count(TowerSim sim, ScenarioDef def, out int met, out int set)
        {
            met = 0; set = 0;
            for (int i = 0; i < def.GoalMetric.Length; i++)
            {
                if (def.GoalMetric[i] == ScenarioMetric.None) continue;
                set++;
                if (sim.ScenarioMetricValue(def, i) >= def.GoalValue[i]) met++;
            }
        }

        private static string Days(int n) { return n == 1 ? Loc.T("scenario.1_day") : Loc.T("scenario.days", n); }

        /// <summary>One short line for the top bar; empty in a sandbox.</summary>
        public static string Short(TowerSim sim)
        {
            ScenarioDef def = sim.Scenario;
            ScenarioState st = sim.State.Scenario;
            if (def == null || st.Status == ScenarioStatus.None) return "";
            if (st.Status == ScenarioStatus.Won) return Loc.T("scenario.goals_scenario_won");
            if (st.Status == ScenarioStatus.Lost) return Loc.T("scenario.goals_scenario_lost");
            if (st.Status == ScenarioStatus.PlayingOn) return Loc.T("scenario.goals_lost_playing_on");
            int met, set;
            Count(sim, def, out met, out set);
            return Loc.T("scenario.goals_of_left", met, set, Days(sim.ScenarioDaysLeft));
        }

        /// <summary>How the scenario stands or ended, in a sentence; empty in a sandbox.</summary>
        public static string Outcome(TowerSim sim)
        {
            ScenarioDef def = sim.Scenario;
            ScenarioState st = sim.State.Scenario;
            if (def == null) return "";
            switch (st.Status)
            {
                case ScenarioStatus.Running:
                    return Loc.T("scenario.every_goal_must_hold_when_a", Days(sim.ScenarioDaysLeft), def.DeadlineDays, (def.LoseOnFailedReceivership ? Loc.T("scenario.a_receivership_term_that_runs_out") : ""));
                case ScenarioStatus.Won:
                    return Loc.T("scenario.won_after_the_tower_is_yours", Days(st.DaysPlayed));
                case ScenarioStatus.Lost:
                    return st.Loss == ScenarioLoss.Receivership
                        ? Loc.T("scenario.lost_after_the_receivership_term_ran", Days(st.DaysPlayed), PlayOnOffer(true))
                        : Loc.T("scenario.lost_the_last_day_closed_with", PlayOnOffer(false));
                case ScenarioStatus.PlayingOn:
                    return Loc.T("scenario.you_kept_the_tower_and_play", (st.Loss == ScenarioLoss.Receivership
                        ? Loc.T("scenario.lost_after_the_receivership_term_ran_2", Days(st.DaysPlayed))
                        : Loc.T("scenario.lost_the_last_day_closed_with_2")));
                default: return "";
            }
        }

        /// <summary>The label of the button that keeps a lost tower.</summary>
        public static string PlayOnLabel { get { return Loc.T("scenario.play_on_as_a_sandbox"); } }

        /// <summary>What playing on means, said before the player chooses it.</summary>
        public static string PlayOnOffer(bool lenderClosed)
        {
            return Loc.T("scenario.start_again_from_new_game_or", (lenderClosed ? Loc.T("scenario.the_loan_stands_the_lender_starts") : ""));
        }

        /// <summary>The goals window: the name, the brief, each goal with the tower's standing, and the outcome line.</summary>
        public static string Full(TowerSim sim, StringBuilder into = null)
        {
            ScenarioDef def = sim.Scenario;
            if (def == null) return "";
            StringBuilder sb = into ?? new StringBuilder();
            sb.Length = 0;
            sb.Append(def.Title).Append('\n').Append(def.Brief).Append('\n');
            for (int i = 0; i < def.GoalMetric.Length; i++)
            {
                ScenarioMetric m = def.GoalMetric[i];
                if (m == ScenarioMetric.None) continue;
                long now = sim.ScenarioMetricValue(def, i);
                bool met = now >= def.GoalValue[i];
                sb.Append('\n').Append(met ? Loc.T("scenario.met") : Loc.T("scenario.not_yet")).Append(Goal(def, i));
                if (m == ScenarioMetric.DebtCleared) { if (!met) sb.Append(Loc.T("scenario.still_owed", Setting.Money(sim.State.Economy.Solvency.Loan))); }
                else if (m == ScenarioMetric.RoomsBuilt && def.GoalValue[i] == 1) { if (!met) sb.Append(Loc.T("scenario.not_built")); }
                else sb.Append(Loc.T("scenario.now", Number(now)));
            }
            sb.Append("\n\n").Append(Outcome(sim));
            return sb.ToString();
        }

        /// <summary>A scenario as the new game window lists it: the brief, the goals, the time allowed and what it starts from.</summary>
        public static string Describe(ScenarioDef def, BalanceDef balance)
        {
            var sb = new StringBuilder();
            sb.Append(Loc.T("scenario.goals", def.Title, def.Brief));
            bool first = true;
            for (int i = 0; i < def.GoalMetric.Length; i++)
            {
                if (def.GoalMetric[i] == ScenarioMetric.None) continue;
                if (!first) sb.Append("; ");
                sb.Append(Goal(def, i));
                first = false;
            }
            sb.Append(Loc.T("scenario.starts_from_with_in_hand", Days(def.DeadlineDays), def.Start == ScenarioStart.EmptyPlot ? Loc.T("scenario.an_empty_plot") : def.Start == ScenarioStart.SmallTower ? Loc.T("scenario.a_let_tower_of_six_levels") : Loc.T("scenario.a_let_tower_of_thirty_five"), Setting.Money(def.StartingBalance > 0 ? def.StartingBalance : balance.StartingBalance)));
            if (def.StartingLoan > 0) sb.Append(Loc.T("scenario.and_owed_to_the_lender", Setting.Money(def.StartingLoan)));
            sb.Append(def.ResearchStart ? Loc.T("scenario.rooms_are_earned_through_research") : Loc.T("scenario.every_room_is_open"));
            return sb.ToString();
        }
    }
}
