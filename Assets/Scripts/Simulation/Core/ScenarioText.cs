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
                case WorkerType.Trades: return "trades workers";
                case WorkerType.Technical: return "technicians";
                case WorkerType.Professional: return "professionals";
                case WorkerType.Research: return "researchers";
                default: return "anyone";
            }
        }

        private static string SectorName(SectorKind sector)
        {
            switch (sector)
            {
                case SectorKind.Construction: return "construction";
                case SectorKind.CivilEngineering: return "civil engineering";
                case SectorKind.Software: return "software and systems";
                case SectorKind.Marketing: return "marketing";
                case SectorKind.Laboratory: return "laboratories";
                case SectorKind.MedicalDevices: return "medical devices";
                case SectorKind.Automotive: return "vehicles";
                case SectorKind.Repair: return "repairs";
                case SectorKind.Finance: return "finance";
                default: return sector.ToString();
            }
        }

        /// <summary>"room.elevated_rail_station" reads "elevated rail station".</summary>
        private static string RoomName(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            return id.Substring(id.IndexOf('.') + 1).Replace('_', ' ');
        }

        private static string Article(string noun)
        {
            return (noun.Length > 0 && "aeiou".IndexOf(noun[0]) >= 0 ? "an " : "a ") + noun;
        }

        /// <summary>What goal slot i asks for, in plain words, or an empty string for an empty slot.</summary>
        public static string Goal(ScenarioDef def, int i)
        {
            long value = def.GoalValue[i];
            switch (def.GoalMetric[i])
            {
                case ScenarioMetric.Residents: return Number(value) + " residents";
                case ScenarioMetric.ResidentsOfType: return Number(value) + " residents in homes built for " + TypeName(def.GoalType[i]);
                case ScenarioMetric.SectorStaff: return Number(value) + " staff at work in " + SectorName(def.GoalSector[i]);
                case ScenarioMetric.Shops: return Number(value) + " let shops";
                case ScenarioMetric.Balance: return "a balance of " + Setting.Money(value);
                case ScenarioMetric.ResearchEarned: return Number(value) + " research points earned";
                case ScenarioMetric.RoomsBuilt: return value == 1 ? Article(RoomName(def.GoalTarget[i])) : Number(value) + " of the " + RoomName(def.GoalTarget[i]);
                case ScenarioMetric.DebtCleared: return "the receivership loan repaid";
                case ScenarioMetric.TopFloor: return "the tower built up to floor " + Number(value);
                case ScenarioMetric.Standing: return "a standing of " + Number(value);
                case ScenarioMetric.InvestmentIncome: return Setting.Money(value) + " a day from coupons and dividends";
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

        private static string Days(int n) { return n == 1 ? "1 day" : n + " days"; }

        /// <summary>One short line for the top bar; empty in a sandbox.</summary>
        public static string Short(TowerSim sim)
        {
            ScenarioDef def = sim.Scenario;
            ScenarioState st = sim.State.Scenario;
            if (def == null || st.Status == ScenarioStatus.None) return "";
            if (st.Status == ScenarioStatus.Won) return "Goals: scenario won";
            if (st.Status == ScenarioStatus.Lost) return "Goals: scenario lost";
            if (st.Status == ScenarioStatus.PlayingOn) return "Goals: lost, playing on";
            int met, set;
            Count(sim, def, out met, out set);
            return "Goals " + met + " of " + set + ", " + Days(sim.ScenarioDaysLeft) + " left";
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
                    return "Every goal must hold when a day's books close. " + Days(sim.ScenarioDaysLeft) + " left of " + def.DeadlineDays + "." +
                           (def.LoseOnFailedReceivership ? " A receivership term that runs out unpaid also loses the scenario." : "");
                case ScenarioStatus.Won:
                    return "Won after " + Days(st.DaysPlayed) + ". The tower is yours to keep building, with nothing more to lose.";
                case ScenarioStatus.Lost:
                    return st.Loss == ScenarioLoss.Receivership
                        ? "Lost after " + Days(st.DaysPlayed) + ": the receivership term ran out with the loan unpaid. Nothing more can be built. " + PlayOnOffer(true)
                        : "Lost: the last day closed with a goal unmet. Nothing more can be built. " + PlayOnOffer(false);
                case ScenarioStatus.PlayingOn:
                    return (st.Loss == ScenarioLoss.Receivership
                        ? "Lost after " + Days(st.DaysPlayed) + ": the receivership term ran out with the loan unpaid."
                        : "Lost: the last day closed with a goal unmet.") + " You kept the tower and play on as a sandbox, with nothing more to lose.";
                default: return "";
            }
        }

        /// <summary>The label of the button that keeps a lost tower.</summary>
        public const string PlayOnLabel = "Play on as a sandbox";

        /// <summary>What playing on means, said before the player chooses it.</summary>
        public static string PlayOnOffer(bool lenderClosed)
        {
            return "Start again from New game, or play on: the scenario stays lost and the tower is yours to keep building as a sandbox." +
                   (lenderClosed ? " The loan stands, the lender starts a new term, and the term that ran out makes it dearer." : "");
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
                sb.Append('\n').Append(met ? "[met] " : "[not yet] ").Append(Goal(def, i));
                if (m == ScenarioMetric.DebtCleared) { if (!met) sb.Append(": ").Append(Setting.Money(sim.State.Economy.Solvency.Loan)).Append(" still owed"); }
                else if (m == ScenarioMetric.RoomsBuilt && def.GoalValue[i] == 1) { if (!met) sb.Append(": not built"); }
                else sb.Append(": now ").Append(Number(now));
            }
            sb.Append("\n\n").Append(Outcome(sim));
            return sb.ToString();
        }

        /// <summary>A scenario as the new game window lists it: the brief, the goals, the time allowed and what it starts from.</summary>
        public static string Describe(ScenarioDef def, BalanceDef balance)
        {
            var sb = new StringBuilder();
            sb.Append(def.Title).Append('\n').Append(def.Brief).Append("\nGoals: ");
            bool first = true;
            for (int i = 0; i < def.GoalMetric.Length; i++)
            {
                if (def.GoalMetric[i] == ScenarioMetric.None) continue;
                if (!first) sb.Append("; ");
                sb.Append(Goal(def, i));
                first = false;
            }
            sb.Append(".\n").Append(Days(def.DeadlineDays)).Append(". Starts from ")
              .Append(def.Start == ScenarioStart.EmptyPlot ? "an empty plot" : def.Start == ScenarioStart.SmallTower ? "a let tower of six levels" : "a let tower of thirty-five levels")
              .Append(" with ").Append(Setting.Money(def.StartingBalance > 0 ? def.StartingBalance : balance.StartingBalance)).Append(" in hand");
            if (def.StartingLoan > 0) sb.Append(" and ").Append(Setting.Money(def.StartingLoan)).Append(" owed to the lender");
            sb.Append(def.ResearchStart ? ". Rooms are earned through research." : ". Every room is open.");
            return sb.ToString();
        }
    }
}
