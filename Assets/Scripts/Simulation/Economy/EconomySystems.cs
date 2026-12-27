using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;

namespace Game.Simulation.Economy
{
    /// <summary>Integer-money ledger (OD-16). Every balance change is an entry in the current day's record.</summary>
    internal static class Ledger
    {
        public static LedgerDay Today(TowerSim sim)
        {
            List<LedgerDay> days = sim.State.Economy.LedgerDays;
            int day = sim.CurrentDay;
            if (days.Count > 0 && days[days.Count - 1].Day == day) return days[days.Count - 1];
            var record = new LedgerDay { Day = day, StartBalance = sim.State.Economy.Balance };
            days.Add(record);
            int keep = sim.Balance.LedgerDetailDays;
            if (days.Count > keep) days.RemoveRange(0, days.Count - keep);
            return record;
        }

        public static long Sum(LedgerDay day)
        {
            long sum = 0;
            for (int i = 0; i < day.Amounts.Length; i++) sum += day.Amounts[i];
            return sum;
        }
    }

    /// <summary>
    /// Solvency (Formulas.md section 52), settled once a day after everything else is posted. Debt is a warning first; past the
    /// debt limit for the grace days the tower goes into receivership, where a loan covers the debt, building is limited, and
    /// what the tower earns above a cushion repays the loan. A term that runs out starts again at a higher rate, or in a
    /// scenario closes the tower.
    /// </summary>
    internal static class SolvencyModel
    {
        public static long DebtLimit(BalanceDef balance, int cells) { return balance.DebtLimitBase + balance.DebtLimitPerCell * cells; }

        public static double LoanRate(BalanceDef balance, SolvencyState s) { return balance.LoanInterestPerDay * (1.0 + balance.LoanInterestStep * s.FailedTerms); }

        /// <summary>Returns the loan interest charged today.</summary>
        public static long Settle(TowerSim sim, int cells)
        {
            BalanceDef balance = sim.Balance;
            EconomyState economy = sim.State.Economy;
            SolvencyState s = economy.Solvency;
            SolvencyStatus was = s.Status;
            // What the owner holds stands behind the debt (Formulas.md 71): a share of its sale value is added to the limit.
            s.DebtLimit = DebtLimit(balance, cells) + SimMath.RoundMoney(balance.CollateralShare * EstateModel.SaleValue(sim));
            s.SpentToday = 0;
            long interest = 0;
            switch (s.Status)
            {
                case SolvencyStatus.Solvent:
                    if (economy.Balance < 0) s.Status = SolvencyStatus.Warning;
                    break;
                case SolvencyStatus.Warning:
                    if (economy.Balance >= balance.SolvencyRecoverBalance) { s.Status = SolvencyStatus.Solvent; s.DaysOverLimit = 0; }
                    else if (economy.Balance < -s.DebtLimit)
                    {
                        s.DaysOverLimit++;
                        if (s.DaysOverLimit >= balance.InsolvencyGraceDays)
                        {
                            // Before the lender lends, the precious resources are sold (Formulas.md 71). If that clears the debt there is no loan.
                            VaultModel.SellEverything(sim);
                            if (economy.Balance >= 0) { s.DaysOverLimit = 0; break; }
                            // The lender steps in: a loan that clears the debt and leaves a small cushion to run on.
                            long lent = balance.SolvencyRecoverBalance - economy.Balance;
                            s.Loan += lent;
                            sim.Post(LedgerCategory.Loan, lent);
                            s.Status = SolvencyStatus.Receivership;
                            s.TermDay = 0;
                            s.DaysOverLimit = 0;
                        }
                    }
                    else if (s.DaysOverLimit > 0) s.DaysOverLimit--;
                    break;
                case SolvencyStatus.Receivership:
                    interest = SimMath.RoundMoney(s.Loan * LoanRate(balance, s));
                    sim.Post(LedgerCategory.Interest, -interest);
                    if (economy.Balance < 0)
                    {
                        // Still losing money: the lender covers the day's shortfall and adds it to the loan.
                        long lent = -economy.Balance;
                        s.Loan += lent;
                        sim.Post(LedgerCategory.Loan, lent);
                    }
                    else if (economy.Balance > balance.SolvencyRecoverBalance && s.Loan > 0)
                    {
                        long repaid = Math.Min(s.Loan, economy.Balance - balance.SolvencyRecoverBalance);
                        s.Loan -= repaid;
                        sim.Post(LedgerCategory.Loan, -repaid);
                    }
                    s.TermDay++;
                    if (s.Loan <= 0 && economy.Balance >= balance.SolvencyRecoverBalance)
                    {
                        s.Status = SolvencyStatus.Solvent; s.Loan = 0; s.TermDay = 0; s.FailedTerms = 0;
                    }
                    else if (s.TermDay >= balance.ReceivershipTermDays)
                    {
                        s.FailedTerms++;
                        s.TermDay = 0;
                        if (s.FailureEnds) s.Status = SolvencyStatus.Failed;
                        else sim.Events.Raise(new SolvencyChanged { From = was, To = s.Status, Loan = s.Loan, FailedTerms = s.FailedTerms });
                    }
                    break;
            }
            if (s.Status != was) sim.Events.Raise(new SolvencyChanged { From = was, To = s.Status, Loan = s.Loan, FailedTerms = s.FailedTerms });
            return interest;
        }
    }

    /// <summary>The labour market of Formulas.md section 28: who fills the tower's jobs and who works outside.</summary>
    internal static class LabourMarketModel
    {
        public static LabourMarket Compute(TowerSim sim, float jobs, float residentWorkers)
        {
            float supply = 0f, outsideJobs = 0f, capacity = 0f;
            for (int i = 0; i < sim.Entrances.Count; i++)
            {
                RoomDef def = sim.Entrances[i].Def;
                // Free transit (Formulas.md 57): with fares paid, more people will ride in through a station, and more outside jobs are worth the ride out.
                float reach = FeeSystem.TransitReach(sim, def);
                supply += def.OutsideWorkerPool * FeeSystem.Welcome(sim, def) * reach;
                outsideJobs += def.OutsideJobPool * reach;
                capacity += def.FlowPerTick * GameClock.TicksPerHour * sim.Balance.CommutePeakHours;
            }
            // The outside cycle (Formulas.md 31): in a boom there are more jobs outside and fewer people free to come in; in a slump the reverse.
            float cycle = OutsideCycleModel.Today(sim);
            supply *= Math.Max(0f, 1f - sim.Balance.SlackCycleGain * cycle);
            outsideJobs *= Math.Max(0f, 1f + sim.Balance.JobCycleGain * cycle);
            float inbound = Math.Min(supply, capacity);
            float outboundJobs = Math.Min(outsideJobs, capacity);
            LabourMarket m;
            m.Jobs = jobs;
            m.ResidentWorkers = residentWorkers;
            m.OutsideSupply = supply;
            m.OutsideJobs = outsideJobs;
            m.CommuteCapacity = capacity;
            m.FilledByResidents = Math.Min(residentWorkers, jobs);
            m.FilledByOutside = Math.Min(jobs - m.FilledByResidents, inbound);
            m.Vacant = jobs - m.FilledByResidents - m.FilledByOutside;
            float surplus = residentWorkers - m.FilledByResidents;
            m.WorkOutside = Math.Min(surplus, outboundJobs);
            m.Unemployed = surplus - m.WorkOutside;
            m.SpareInbound = inbound - m.FilledByOutside;
            float spare = m.Unemployed + m.SpareInbound;
            m.WorkerBalance = (spare - m.Vacant) / Math.Max(jobs + spare, 1f);
            // Homes are wanted in step with the work there is for the people in them (Formulas.md 38): 1 with nobody living here,
            // falling in a straight line to 0 where residents of working age match the jobs in the tower and outside, then on toward -1.
            float work = jobs + outboundJobs;
            m.JobsBalance = (work - residentWorkers) / Math.Max(Math.Max(work, residentWorkers), 1f);
            return m;
        }
    }

    /// <summary>
    /// The labour market by worker type (Formulas.md section 50). The market of section 28 still decides how many jobs are
    /// filled. This decides how many of each type's jobs are done by someone with the skill: residents who have it first,
    /// then people from outside who have it. The rest are done by people without it, at UnskilledOutput of the usual.
    /// </summary>
    internal static class SkillMarketModel
    {
        public static SkillMarket[] Compute(TowerSim sim, LabourMarket labour, SkillMarket[] into)
        {
            if (into == null || into.Length != WorkerTypes.Count) into = new SkillMarket[WorkerTypes.Count];
            Array.Clear(into, 0, into.Length);
            BalanceDef balance = sim.Balance;
            List<RoomState> rooms = sim.State.Rooms;
            float[] shares = sim.Residents.SharesScratch;
            bool prepared = false;
            for (int i = 0; i < rooms.Count; i++) rooms[i].LocalStaff = 0f;
            // Education (Formulas.md 63): what schools and universities add, to homes and to laboratories, before either is counted.
            sim.Residents.Educate(sim);
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                room.NearWorkShare = 0f;
                if (room.Occupancy != OccupancyState.Occupied) continue;
                into[(int)room.Def.WorkerType].Jobs += room.Headcount;
                if (room.Def.Category == RoomCategory.Residential && room.Cohort != null)
                {
                    float workers = room.OccupantCount * room.Cohort.WorkersPerOccupant;
                    // The home's share of each skill: its kind and tier, and how well it fits what each type wants (Formulas.md 58).
                    // The training grant (Formulas.md 55) raises every skilled share by the same factor, never past everyone.
                    if (!prepared) { sim.Residents.Prepare(sim); prepared = true; }
                    sim.Residents.Shares(sim, room, sim.TrainedFactor, shares, sim.Residents.Scratch);
                    for (int k = 1; k < WorkerTypes.Count; k++) into[k].Residents += workers * shares[k];
                    // Clusters (Formulas.md 59): what the home's rent gains from work nearby, and whose staff its residents are.
                    // A home built for one kind of worker counts in full; the mixed apartment counts ClusterMixedHomeShare of it, so a cluster is planned.
                    float counts = room.Def.HousesType != WorkerType.General ? 1f : balance.ClusterMixedHomeShare;
                    room.NearWorkShare = sim.Residents.Scratch.NearWorkShare * counts;
                    sim.Residents.CreditLocalStaff(workers * counts, shares);
                }
            }
            float inbound = Math.Min(labour.OutsideSupply, labour.CommuteCapacity);
            float fill = labour.Jobs > 0f ? (labour.FilledByResidents + labour.FilledByOutside) / labour.Jobs : 0f;
            into[0].Output = 1f;
            into[0].Matched = into[0].Jobs * fill;
            // Entrances that carry more of a skill than the usual mix (Formulas.md 64): the extra skilled people in their pools,
            // cut by the same factor as everyone outside when the cycle or the commute limit lets fewer in.
            float pools = 0f;
            float[] extra = sim.Residents.ArrivalScratch;
            Array.Clear(extra, 0, extra.Length);
            for (int i = 0; i < sim.Entrances.Count; i++)
            {
                RoomDef def = sim.Entrances[i].Def;
                float pool = def.OutsideWorkerPool * FeeSystem.Welcome(sim, def) * FeeSystem.TransitReach(sim, def);
                pools += pool;
                for (int k = 1; k < WorkerTypes.Count; k++)
                {
                    float above = def.ArrivalSkillShare[k] - balance.OutsideSkillShare((WorkerType)k);
                    if (above > 0f) extra[k] += pool * above;
                }
            }
            float riding = pools > 0f ? inbound / pools : 0f;
            for (int k = 1; k < WorkerTypes.Count; k++)
            {
                into[k].Outside = inbound * balance.OutsideSkillShare((WorkerType)k) + extra[k] * riding;
                float worked = into[k].Jobs * fill;
                into[k].Matched = Math.Min(worked, into[k].Residents + into[k].Outside);
                float share = worked > 0f ? into[k].Matched / worked : 1f;
                into[k].Output = SimMath.Lerp(balance.UnskilledOutput, 1f, share);
            }
            return into;
        }
    }

    /// <summary>
    /// Demand of Formulas.md section 8, without the commerce levy (there is none yet) and without
    /// visitors in the spending (they arrive from the visitor pool, not from demand). Positive
    /// demand lets vacant rooms of that category fill. Every term is kept in
    /// <see cref="DemandState.Terms"/> so the player can see why.
    /// </summary>
    internal sealed class DemandSystem : ISimSystem
    {
        public string Name { get { return "Demand"; } }

        // Reused every run so a day boundary allocates nothing.
        private readonly int[] _rooms = new int[3];
        private readonly float[] _kindCapacity = new float[ShopKinds.Count];
        private readonly int[] _kindShops = new int[ShopKinds.Count];
        private readonly float[] _satSum = new float[3];
        private readonly int[] _satCount = new int[3];
        private readonly float[] _a1 = new float[3], _a2 = new float[3], _a3 = new float[3], _pullBase = new float[3], _bal = new float[3];

        public void Run(TowerSim sim)
        {
            BalanceDef balance = sim.Balance;
            float jobs = 0f, residentWorkers = 0f, residentSpending = 0f, otherSpending = 0f, shopCapacity = 0f, marginSum = 0f;
            int businesses = 0;
            Array.Clear(_kindCapacity, 0, _kindCapacity.Length);
            Array.Clear(_kindShops, 0, _kindShops.Length);
            int[] rooms = _rooms; float[] satSum = _satSum; int[] satCount = _satCount;
            for (int c = 0; c < 3; c++) { rooms[c] = 0; satSum[c] = 0f; satCount[c] = 0; }
            List<RoomState> all = sim.State.Rooms;
            for (int i = 0; i < all.Count; i++)
            {
                RoomState room = all[i];
                RoomDef def = room.Def;
                int cat = (int)def.Category;
                if (cat < 3) rooms[cat]++;
                if (room.Occupancy != OccupancyState.Occupied) continue;
                if (cat < 3) { satSum[cat] += room.Satisfaction; satCount[cat]++; }
                if (def.RevenuePerStaff > 0 && room.Business.Valid) { marginSum += room.Business.FullMargin; businesses++; }
                jobs += room.Headcount;
                if (def.Category == RoomCategory.Residential && room.Cohort != null)
                    residentWorkers += room.OccupantCount * room.Cohort.WorkersPerOccupant;
                if (def.Category == RoomCategory.Residential)
                    residentSpending += room.OccupantCount * balance.SpendingPerOccupantPerDay * balance.TierSpendMult(room.Tier);
                else if (def.Category != RoomCategory.Commercial)
                    otherSpending += room.OccupantCount * balance.SpendingPerOccupantPerDay * balance.TierSpendMult(room.Tier);
                else
                {
                    float cap = (float)def.ExpectedVisitsPerDay * def.SpendPerVisit;
                    shopCapacity += cap;
                    _kindCapacity[(int)def.ShopKind] += cap;
                    _kindShops[(int)def.ShopKind]++;
                }
            }
            LabourMarket labour = LabourMarketModel.Compute(sim, jobs, residentWorkers);
            // Residents of working age with no job anywhere spend less (Formulas.md 28).
            float jobless = labour.ResidentWorkers > 0f ? labour.Unemployed / labour.ResidentWorkers : 0f;
            float spending = otherSpending + residentSpending * (1f - (1f - balance.UnemployedSpendShare) * jobless);
            // In a boom people spend more, in a slump less (Formulas.md 31, 32).
            spending *= Math.Max(0f, 1f + balance.SpendCycleGain * OutsideCycleModel.Today(sim));
            // Spending is split across the shop kinds; what a kind's shops cannot take leaves the tower (Formulas.md 32).
            float spendBalance = 0f, shares = 0f;
            ShopKindDay[] kinds = sim.State.Demand.Shops;
            for (int k = 1; k < ShopKinds.Count; k++)
            {
                float share = balance.SpendShare((ShopKind)k);
                ShopKindDay d;
                d.Wanted = spending * share;
                d.Capacity = _kindCapacity[k];
                d.Leakage = Math.Max(0f, d.Wanted - d.Capacity);
                d.Shops = _kindShops[k];
                d.Balance = (d.Wanted - d.Capacity) / Math.Max(d.Wanted + d.Capacity, 1f);
                kinds[k] = d;
                spendBalance += share * d.Balance;
                shares += share;
            }
            // Shops with no kind (none today) and a data set with no shares fall back to the single total.
            if (shares <= 0f) spendBalance = (spending - shopCapacity) / Math.Max(spending + shopCapacity, 1f);
            else spendBalance /= shares;

            DemandState demand = sim.State.Demand;
            demand.Labour = labour;
            float[] sliders = sim.State.Economy.RentSliders;
            // Residential 0, commercial 1, workplace 2.
            float[] a1 = _a1, a2 = _a2, a3 = _a3, pullBase = _pullBase, bal = _bal;
            a1[0] = balance.aR1; a1[1] = balance.aC1; a1[2] = balance.aW1;
            a2[0] = balance.aR2; a2[1] = balance.aC2; a2[2] = balance.aW2;
            a3[0] = balance.aR3; a3[1] = balance.aC3; a3[2] = balance.aW3;
            pullBase[0] = balance.OutsidePullBase_R; pullBase[1] = balance.OutsidePullBase_C; pullBase[2] = balance.OutsidePullBase_W;
            bal[0] = labour.JobsBalance; bal[1] = spendBalance; bal[2] = labour.WorkerBalance;
            for (int c = 0; c < 3; c++)
            {
                DemandTerms t;
                t.Balance = a1[c] * bal[c];
                float avgSat = satCount[c] > 0 ? satSum[c] / satCount[c] : 0.5f;
                t.Satisfaction = a2[c] * (avgSat - 0.5f);
                t.RentPressure = -a3[c] * SimMath.Smoothstep(1f, balance.RentToleranceMax, c == 0 ? sim.RentFactor(RoomCategory.Residential) : sliders[c]);
                // Rent control (Formulas.md 55): homes below the going rent are wanted more.
                if (c == 0 && sim.PolicyOn(PolicyKind.RentControl)) t.RentPressure += balance.RentControlDemand;
                t.OutsidePull = pullBase[c] / (1f + rooms[c] / balance.OutsidePullHalfRooms);
                t.Profit = c == 2 && businesses > 0 ? balance.aW4 * (marginSum / businesses - balance.MarginNeutral) : 0f;
                t.Levy = c == 1 ? -balance.aC4 * SimMath.Smoothstep(balance.LevyFree, balance.LevyMax, sim.State.Economy.LevyRates[(int)LevyKind.Sales]) : 0f;
                t.Raw = t.Balance + t.Satisfaction + t.RentPressure + t.OutsidePull + t.Profit + t.Levy;
                demand.Terms[c] = t;
            }
            float approachR = (float)Math.Tanh(demand.Terms[0].Raw);
            float approachC = (float)Math.Tanh(demand.Terms[1].Raw);
            float approachW = (float)Math.Tanh(demand.Terms[2].Raw);
            demand.Residential = SimMath.Approach(demand.Residential, approachR, balance.DemandTauDays, 1f);
            demand.Commercial = SimMath.Approach(demand.Commercial, approachC, balance.DemandTauDays, 1f);
            demand.Workplace = SimMath.Approach(demand.Workplace, approachW, balance.DemandTauDays, 1f);
            sim.Events.Raise(new DemandChanged { Residential = demand.Residential, Commercial = demand.Commercial, Workplace = demand.Workplace });
        }
    }

    /// <summary>Daily settlement: rent in; room, transport and structural upkeep, the charter fee and interest out (Formulas.md 9 and 10).</summary>
    internal sealed class EconomySystem : ISimSystem
    {
        public string Name { get { return "Economy"; } }

        /// <summary>Formulas.md 10: wear grows with age and use and is repaired by maintenance coverage.</summary>
        private static void UpdateWear(BalanceDef balance, RoomState room, bool occupied, float slower)
        {
            if (room.Def.Category == RoomCategory.Entrance) return;
            float usage = occupied ? 1f : 0f;
            float repair = balance.MaintenanceRepairPerDay * room.Coverage[(int)ServiceKind.Maintenance];
            room.Wear = SimMath.Clamp01(room.Wear + balance.WearPerDay * (1f + balance.WearUsageFactor * usage) * (1f - slower) - repair);
        }

        public void Run(TowerSim sim)
        {
            BalanceDef balance = sim.Balance;
            EconomyState economy = sim.State.Economy;
            long rent = 0, upkeep = 0, transportUpkeep = 0, surcharge = 0, rentForgone = 0;
            // The materials programme (Formulas.md 68): rooms wear more slowly, never backwards.
            float slowerWear = Math.Min(0.9f, sim.ProgrammeGain(ProgrammeKind.Materials));
            int letRooms = 0;
            List<RoomState> rooms = sim.State.Rooms;
            // Maintenance coverage is derived hourly; recompute so a loaded tower wears exactly as one that never stopped.
            sim.Fields.Services.Compute(sim);
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                RoomDef def = room.Def;
                bool occupied = room.Occupancy == OccupancyState.Occupied;
                UpdateWear(balance, room, occupied, slowerWear);
                if (occupied)
                {
                    // A home whose residents have matching work nearby pays a premium (Formulas.md 59); NearWorkShare is zero for every other room.
                    // So does a home taught by a school or a university (Formulas.md 63).
                    // And so does an office of the sector the tower leads with (Formulas.md 56).
                    double premium = 1.0 + balance.NearWorkRentPremium * room.NearWorkShare + room.TaughtRentPremium + sim.FocusRentPremiumOf(def);
                    double full = (double)def.BaseRent * balance.TierRentMult(room.Tier) * economy.RentSliders[(int)def.Category] * premium;
                    long charged = SimMath.RoundMoney((double)def.BaseRent * balance.TierRentMult(room.Tier) * sim.RentFactor(def.Category) * premium);
                    rent += charged;
                    rentForgone += SimMath.RoundMoney(full) - charged;
                    letRooms++;
                }
                float usage = def.UpkeepIsFixed ? 1f : SimMath.Lerp(balance.VacantUpkeepShare, 1f, occupied ? 1f : 0f);
                upkeep += SimMath.RoundMoney((double)room.Scaled(def.BaseUpkeep) * usage * (1.0 + balance.WearUpkeepFactor * room.Wear));
            }
            List<TransportState> transports = sim.State.Transports;
            for (int i = 0; i < transports.Count; i++)
            {
                TransportState t = transports[i];
                transportUpkeep += sim.ShaftUpkeep(t);
                surcharge += sim.ScheduleSurcharge(t);
            }
            int cells = sim.Grid.BuiltCells;
            double height = Math.Pow(sim.Grid.TopBuiltFloor / (double)balance.StructuralHeightScale, balance.StructuralExponent);
            long structural = SimMath.RoundMoney((double)balance.StructuralBase * cells * (1.0 + height));
            long charter = balance.CharterBase + SimMath.RoundMoney((double)balance.CharterPerCell * cells);

            long levy = 0;
            for (int i = 0; i < rooms.Count; i++)
                if (rooms[i].Business.Valid && rooms[i].Occupancy == OccupancyState.Occupied) levy += rooms[i].Business.Levy;
            long maintenanceFee = FeeSystem.Collect(sim, FeeKind.Maintenance), securityFee = FeeSystem.Collect(sim, FeeKind.Security), parkingFee = FeeSystem.Collect(sim, FeeKind.Parking);
            // A transit station's fares (Formulas.md 57): kept by the tower, or given up while free transit is on.
            long fares = FeeSystem.Fares(sim), faresKept = sim.PolicyOn(PolicyKind.FreeTransit) ? 0 : fares;
            FeeSystem.EndOfDay(sim);
            sim.Post(LedgerCategory.Rent, rent);
            sim.Post(LedgerCategory.MaintenanceFee, maintenanceFee);
            sim.Post(LedgerCategory.SecurityFee, securityFee);
            sim.Post(LedgerCategory.ParkingFee, parkingFee);
            if (faresKept != 0) sim.Post(LedgerCategory.TransitFares, faresKept);
            if (levy != 0) sim.Post(LedgerCategory.BusinessLevy, levy);
            sim.Post(LedgerCategory.Upkeep, -upkeep);
            sim.Post(LedgerCategory.TransportUpkeep, -transportUpkeep);
            if (surcharge != 0) sim.Post(LedgerCategory.ScheduleSurcharge, -surcharge);
            sim.Post(LedgerCategory.StructuralUpkeep, -structural);
            sim.Post(LedgerCategory.CharterFee, -charter);
            // Policies (Formulas.md 55): each one that is on is paid for today, on its own ledger line.
            LabourMarket labour = sim.State.Demand.Labour;
            long[] policyCost = economy.PolicyCost;
            // Free transit and rent control cost what the tower does not take, so they are not posted: they show as fares and rent that are missing.
            policyCost[(int)PolicyKind.FreeTransit] = fares - faresKept;
            policyCost[(int)PolicyKind.Recycling] = sim.PolicyOn(PolicyKind.Recycling) ? balance.RecyclingCostPerRoom * letRooms : 0;
            policyCost[(int)PolicyKind.TrainingGrant] = sim.PolicyOn(PolicyKind.TrainingGrant) ? SimMath.RoundMoney((double)balance.TrainingCostPerWorker * labour.ResidentWorkers) : 0;
            policyCost[(int)PolicyKind.RentControl] = rentForgone;
            long policies = policyCost[(int)PolicyKind.Recycling] + policyCost[(int)PolicyKind.TrainingGrant];
            if (policies != 0) sim.Post(LedgerCategory.Policies, -policies);
            long interest = 0;
            // Repairs were posted earlier in the day by the breakdown run (Formulas.md 46).
            long repairs = -Ledger.Today(sim).Amounts[(int)LedgerCategory.Repairs];
            // What the owner's holdings cost to keep was posted just before, by the estate run (Formulas.md 69).
            long carrying = -Ledger.Today(sim).Amounts[(int)LedgerCategory.Carrying];
            if (economy.Balance < 0 && economy.Solvency.Status != SolvencyStatus.Receivership)
            {
                interest = SimMath.RoundMoney(-economy.Balance * (double)balance.DebtInterestPerDay);
                sim.Post(LedgerCategory.Interest, -interest);
            }
            // Bank credit costs its interest whatever else happens (Formulas.md 73).
            long creditInterest = FinanceModel.InterestPerDay(sim);
            if (creditInterest > 0) { sim.Post(LedgerCategory.Interest, -creditInterest); interest += creditInterest; }
            interest += SolvencyModel.Settle(sim, cells);
            sim.Events.Raise(new DaySettled
            {
                Day = sim.CurrentDay,
                // Bond coupons were posted just before, by the estate run (Formulas.md 74).
                Income = rent + levy + maintenanceFee + securityFee + parkingFee + faresKept + Ledger.Today(sim).Amounts[(int)LedgerCategory.Investments] + Ledger.Today(sim).Amounts[(int)LedgerCategory.ComputeSales],
                Expense = upkeep + transportUpkeep + surcharge + structural + charter + interest + repairs + carrying,
                Balance = economy.Balance,
            });
        }
    }
}
