using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Game.Simulation.Blueprints;
using Game.Simulation.Economy;

namespace Game.Simulation.Core
{
    /// <summary>
    /// The wording of the Investments window (Formulas.md 75). It lives with the simulation so that the headless tests
    /// read the same lines the player does; the window only lays them out.
    /// </summary>
    public static class FundText
    {
        private static string Money(long amount) { return amount.ToString("N0", CultureInfo.InvariantCulture); }
        private static string Percent(double share) { return (share * 100.0).ToString("0.#", CultureInfo.InvariantCulture) + "%"; }

        public static string SectorTitle(SectorKind sector)
        {
            switch (sector)
            {
                case SectorKind.None: return "Plain offices";
                case SectorKind.Construction: return "Construction";
                case SectorKind.CivilEngineering: return "Civil engineering";
                case SectorKind.Software: return "Software and systems";
                case SectorKind.Marketing: return "Marketing";
                case SectorKind.Laboratory: return "Laboratories";
                case SectorKind.MedicalDevices: return "Medical devices";
                case SectorKind.Automotive: return "Vehicles";
                case SectorKind.Repair: return "Repairs";
                case SectorKind.Finance: return "Finance";
                default: return sector.ToString();
            }
        }

        /// <summary>The funds the window lists: every sector with a let business, and any in which something is still held.</summary>
        public static void Listed(TowerSim sim, List<SectorKind> into)
        {
            into.Clear();
            for (int k = 0; k < SectorKinds.Count; k++)
            {
                var sector = (SectorKind)k;
                if (sim.FundToday(sector).Businesses > 0 || sim.FundBackedJobs(sector) > 0f || sim.FundTarget(sector) > 0f) into.Add(sector);
            }
        }

        public static string Summary(TowerSim sim)
        {
            var sb = new StringBuilder();
            long dividends = 0;
            for (int k = 0; k < SectorKinds.Count; k++) dividends += sim.FundDividend((SectorKind)k);
            sb.Append("As landlord you take rent and the levy, and a tenant's profit is the tenant's. As investor you can buy a share of a sector's businesses and be paid that share of their profit.\n");
            sb.Append("Funds held would sell for ").Append(Money(sim.FundsSaleValue)).Append(' ').Append(Setting.Currency)
              .Append(". Dividends on the last day's profit: ").Append(Money(dividends)).Append(" after the ").Append(Setting.CharterBody).Append("'s duty of ")
              .Append(Percent(sim.Balance.DividendDuty)).Append(".\n");
            sb.Append(HouseLine(sim)).Append('\n');
            sb.Append("A share is built or sold by at most ").Append(Percent(sim.Balance.StakeStepPerDay)).Append(" of the sector a day, and only with cash in hand. Net worth ")
              .Append(Money(sim.NetWorth)).Append('.');
            return sb.ToString();
        }

        /// <summary>What the investment houses do for the owner today, or what one would do (Formulas.md 76).</summary>
        public static string HouseLine(TowerSim sim)
        {
            BalanceDef b = sim.Balance;
            int houses = sim.InvestmentHouses, managed = sim.FundsManaged;
            string outside = "up to " + Percent(b.StakeCapOutside) + " of a sector at a spread of " + Percent(b.FundSpreadOutside) + " each way";
            string inside = "up to " + Percent(b.StakeCapManaged) + " at " + Percent(b.FundSpreadManaged);
            if (houses == 0)
                return "With no investment house at work in the tower a fund goes " + outside + ". A staffed investment house manages three funds: " + inside
                    + ". Research \"Investment houses\", build one and let it.";
            return "Your " + (houses == 1 ? "investment house manages" : houses + " investment houses manage") + " the " + (managed == 1 ? "fund" : managed + " funds")
                + " you aim highest in: " + inside + ". Any other fund goes " + outside + ".";
        }

        /// <summary>The inspector's lines for an investment house.</summary>
        public static string HouseRoomLines(TowerSim sim, RoomState room)
        {
            var sb = new StringBuilder();
            bool atWork = sim.ManagesFunds(room);
            sb.Append(atWork ? "At work for you: it manages " : "Not at work for you (it must be let, reachable, in working order and staffed). At work it manages ")
              .Append(room.Def.ManagedSectors).Append(" sector funds, which may then reach ").Append(Percent(sim.Balance.StakeCapManaged)).Append(" of their sector at a spread of ")
              .Append(Percent(sim.Balance.FundSpreadManaged)).Append(".");
            var listed = new List<SectorKind>();
            Listed(sim, listed);
            int named = 0;
            for (int i = 0; i < listed.Count; i++)
            {
                if (!sim.FundManaged(listed[i])) continue;
                sb.Append(named == 0 ? "\nManaged now: " : ", ").Append(SectorTitle(listed[i]));
                named++;
            }
            sb.Append(named == 0 ? "\nNo fund is managed yet: set a share to hold in the Investments window." : ".");
            return sb.ToString();
        }

        /// <summary>One fund as the window lists it.</summary>
        public static string Line(TowerSim sim, SectorKind sector)
        {
            FundDay day = sim.FundToday(sector);
            var sb = new StringBuilder();
            sb.Append(SectorTitle(sector)).Append(": ").Append(day.Businesses).Append(day.Businesses == 1 ? " business, " : " businesses, ").Append(day.Jobs).Append(" jobs\n");
            if (day.Jobs == 0)
            {
                sb.Append("No business of this sector is let. ");
                if (sim.FundBackedJobs(sector) > 0f) sb.Append(WriteDownLine(sim, sector));
                return sb.ToString();
            }
            sb.Append("Profit on the last day ").Append(Money(day.Profit)).Append(", and ").Append(Money(day.Levy)).Append(" paid to you in levy.\n");
            long perJob = sim.FundPricePerJob(sector);
            double spread = sim.FundSpread(sector);
            sb.Append("Price ").Append(Money(perJob)).Append(" a job; one point of the sector costs ").Append(Money(SimMath.RoundMoney(0.01 * day.Jobs * perJob * (1.0 + spread))))
              .Append(" and sells for ").Append(Money(SimMath.RoundMoney(0.01 * day.Jobs * perJob * (1.0 - spread)))).Append(".\n");
            float share = sim.FundShare(sector), target = sim.FundTarget(sector), cap = sim.FundCap(sector);
            bool managed = sim.FundManaged(sector);
            sb.Append("Held ").Append(Percent(share)).Append(", aiming for ").Append(Percent(System.Math.Min(target, cap))).Append(" (the most allowed is ").Append(Percent(cap))
              .Append(managed ? ", managed by your investment house)." : ").");
            if (!managed && target > cap + 1e-4f)
                sb.Append(" You asked for ").Append(Percent(target)).Append(sim.InvestmentHouses > 0 ? ": your investment houses are full with funds you aim higher in." : ": that needs an investment house at work.");
            if (share > 0f)
                sb.Append(" It would sell for ").Append(Money(sim.FundSaleValue(sector))).Append(" and paid ").Append(Money(sim.FundDividend(sector))).Append(" on the last day")
                  .Append(day.Profit <= 0 ? ": a sector at a loss pays nothing and costs nothing more." : ".");
            if (sim.FundOverCapDays(sector) > 0) sb.Append(' ').Append(WriteDownLine(sim, sector));
            return sb.ToString();
        }

        private static string WriteDownLine(TowerSim sim, SectorKind sector)
        {
            int days = sim.FundOverCapDays(sector), grace = sim.Balance.BackedGraceDays;
            bool anyLeft = sim.FundToday(sector).Jobs > 0;
            if (days <= grace)
            {
                int left = grace - days + 1;
                return (anyLeft ? "Businesses have left, so you hold more than is allowed. The excess is being sold at the daily step; what" : "What")
                    + " is still over in " + left + (left == 1 ? " day" : " days") + " starts to be written off, unless the rooms are let again.";
            }
            return "The excess is being written off, a tenth of it a day, until the rooms are let again.";
        }
    }
}
