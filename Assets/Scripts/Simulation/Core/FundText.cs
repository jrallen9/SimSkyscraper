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
                case SectorKind.None: return Loc.T("investments.plain_offices");
                case SectorKind.Construction: return Loc.T("investments.construction");
                case SectorKind.CivilEngineering: return Loc.T("investments.civil_engineering");
                case SectorKind.Software: return Loc.T("investments.software_and_systems");
                case SectorKind.Marketing: return Loc.T("investments.marketing");
                case SectorKind.Laboratory: return Loc.T("investments.laboratories");
                case SectorKind.MedicalDevices: return Loc.T("investments.medical_devices");
                case SectorKind.Automotive: return Loc.T("investments.vehicles");
                case SectorKind.Repair: return Loc.T("investments.repairs");
                case SectorKind.Finance: return Loc.T("investments.finance");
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
            sb.Append(Loc.T("investments.as_landlord_you_take_rent_and"));
            sb.Append(Loc.T("investments.funds_held_would_sell_for_dividends", Money(sim.FundsSaleValue), Setting.Currency, Money(dividends), Setting.CharterBody, Percent(sim.Balance.DividendDuty)));
            sb.Append(HouseLine(sim)).Append('\n');
            sb.Append(Loc.T("investments.a_share_is_built_or_sold", Percent(sim.Balance.StakeStepPerDay), Money(sim.NetWorth)));
            return sb.ToString();
        }

        /// <summary>What the investment houses do for the owner today, or what one would do (Formulas.md 76).</summary>
        public static string HouseLine(TowerSim sim)
        {
            BalanceDef b = sim.Balance;
            int houses = sim.InvestmentHouses, managed = sim.FundsManaged;
            string outside = Loc.T("investments.up_to_of_a_sector_at", Percent(b.StakeCapOutside), Percent(b.FundSpreadOutside));
            string inside = Loc.T("investments.up_to_at", Percent(b.StakeCapManaged), Percent(b.FundSpreadManaged));
            if (houses == 0)
                return Loc.T("investments.with_no_investment_house_at_work", outside, inside);
            return Loc.T("investments.your_the_you_aim_highest_in", (houses == 1 ? Loc.T("investments.investment_house_manages") : Loc.T("investments.investment_houses_manage", houses)), (managed == 1 ? Loc.T("investments.fund") : Loc.T("investments.funds", managed)), inside, outside);
        }

        /// <summary>The inspector's lines for an investment house.</summary>
        public static string HouseRoomLines(TowerSim sim, RoomState room)
        {
            var sb = new StringBuilder();
            bool atWork = sim.ManagesFunds(room);
            sb.Append(Loc.T("investments.sector_funds_which_may_then_reach", atWork ? Loc.T("investments.at_work_for_you_it_manages") : Loc.T("investments.not_at_work_for_you_it"), room.Def.ManagedSectors, Percent(sim.Balance.StakeCapManaged), Percent(sim.Balance.FundSpreadManaged)));
            var listed = new List<SectorKind>();
            Listed(sim, listed);
            int named = 0;
            for (int i = 0; i < listed.Count; i++)
            {
                if (!sim.FundManaged(listed[i])) continue;
                sb.Append(named == 0 ? Loc.T("investments.managed_now") : ", ").Append(SectorTitle(listed[i]));
                named++;
            }
            sb.Append(named == 0 ? Loc.T("investments.no_fund_is_managed_yet_set") : ".");
            return sb.ToString();
        }

        /// <summary>One fund as the window lists it.</summary>
        public static string Line(TowerSim sim, SectorKind sector)
        {
            FundDay day = sim.FundToday(sector);
            var sb = new StringBuilder();
            sb.Append(Loc.T("investments.jobs", SectorTitle(sector), day.Businesses, day.Businesses == 1 ? Loc.T("investments.business") : Loc.T("investments.businesses"), day.Jobs));
            if (day.Jobs == 0)
            {
                sb.Append(Loc.T("investments.no_business_of_this_sector_is"));
                if (sim.FundBackedJobs(sector) > 0f) sb.Append(WriteDownLine(sim, sector));
                return sb.ToString();
            }
            sb.Append(Loc.T("investments.profit_on_the_last_day_and", Money(day.Profit), Money(day.Levy)));
            long perJob = sim.FundPricePerJob(sector);
            double spread = sim.FundSpread(sector);
            sb.Append(Loc.T("investments.price_a_job_one_point_of", Money(perJob), Money(SimMath.RoundMoney(0.01 * day.Jobs * perJob * (1.0 + spread))), Money(SimMath.RoundMoney(0.01 * day.Jobs * perJob * (1.0 - spread)))));
            float share = sim.FundShare(sector), target = sim.FundTarget(sector), cap = sim.FundCap(sector);
            bool managed = sim.FundManaged(sector);
            sb.Append(Loc.T("investments.held_aiming_for_the_most_allowed", Percent(share), Percent(System.Math.Min(target, cap)), Percent(cap), managed ? Loc.T("investments.managed_by_your_investment_house") : ")."));
            if (!managed && target > cap + 1e-4f)
                sb.Append(Loc.T("investments.you_asked_for", Percent(target), sim.InvestmentHouses > 0 ? Loc.T("investments.your_investment_houses_are_full_with") : Loc.T("investments.that_needs_an_investment_house_at")));
            if (share > 0f)
                sb.Append(Loc.T("investments.it_would_sell_for_and_paid", Money(sim.FundSaleValue(sector)), Money(sim.FundDividend(sector)), day.Profit <= 0 ? Loc.T("investments.a_sector_at_a_loss_pays") : "."));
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
                return Loc.T("investments.is_still_over_in_starts_to", (anyLeft ? Loc.T("investments.businesses_have_left_so_you_hold") : Loc.T("investments.what")), left, (left == 1 ? Loc.T("investments.day") : Loc.T("investments.days")));
            }
            return Loc.T("investments.the_excess_is_being_written_off");
        }
    }
}
