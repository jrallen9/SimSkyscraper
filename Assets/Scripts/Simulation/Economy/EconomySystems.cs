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
        private readonly float[] _satSum = new float[3];
        private readonly int[] _satCount = new int[3];
        private readonly float[] _a1 = new float[3], _a2 = new float[3], _a3 = new float[3], _pullBase = new float[3], _bal = new float[3];

        public void Run(TowerSim sim)
        {
            BalanceDef balance = sim.Balance;
            float jobs = 0f, localLabour = 0f, spending = 0f, shopCapacity = 0f;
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
                jobs += def.JobSlots;
                if (def.Category == RoomCategory.Residential && room.Cohort != null)
                    localLabour += room.OccupantCount * room.Cohort.WorkersPerOccupant;
                if (def.Category != RoomCategory.Commercial)
                    spending += room.OccupantCount * balance.SpendingPerOccupantPerDay * balance.TierSpendMult(room.Tier);
                else
                    shopCapacity += (float)def.ExpectedVisitsPerDay * def.SpendPerVisit;
            }
            float catchment = 0f, throughput = 0f;
            for (int i = 0; i < sim.Entrances.Count; i++)
            {
                catchment += sim.Entrances[i].Def.CatchmentWorkers;
                throughput += (float)sim.Entrances[i].Def.ThroughputPerTick * GameClock.TicksPerDay;
            }
            float outsideLabour = Math.Min(catchment, throughput * balance.CommuterShare);
            float labour = localLabour + balance.OutsideLabourWeight * outsideLabour;
            float jobBalance = (jobs - labour) / Math.Max(jobs + labour, 1f);
            float spendBalance = (spending - shopCapacity) / Math.Max(spending + shopCapacity, 1f);

            DemandState demand = sim.State.Demand;
            float[] sliders = sim.State.Economy.RentSliders;
            // Residential 0, commercial 1, workplace 2.
            float[] a1 = _a1, a2 = _a2, a3 = _a3, pullBase = _pullBase, bal = _bal;
            a1[0] = balance.aR1; a1[1] = balance.aC1; a1[2] = -balance.aW1;
            a2[0] = balance.aR2; a2[1] = balance.aC2; a2[2] = balance.aW2;
            a3[0] = balance.aR3; a3[1] = balance.aC3; a3[2] = balance.aW3;
            pullBase[0] = balance.OutsidePullBase_R; pullBase[1] = balance.OutsidePullBase_C; pullBase[2] = balance.OutsidePullBase_W;
            bal[0] = jobBalance; bal[1] = spendBalance; bal[2] = jobBalance;
            for (int c = 0; c < 3; c++)
            {
                DemandTerms t;
                t.Balance = a1[c] * bal[c];
                float avgSat = satCount[c] > 0 ? satSum[c] / satCount[c] : 0.5f;
                t.Satisfaction = a2[c] * (avgSat - 0.5f);
                t.RentPressure = -a3[c] * SimMath.Smoothstep(1f, balance.RentToleranceMax, sliders[c]);
                t.OutsidePull = pullBase[c] / (1f + rooms[c] / balance.OutsidePullHalfRooms);
                t.Raw = t.Balance + t.Satisfaction + t.RentPressure + t.OutsidePull;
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
        private static void UpdateWear(BalanceDef balance, RoomState room, bool occupied)
        {
            if (room.Def.Category == RoomCategory.Entrance) return;
            float usage = occupied ? 1f : 0f;
            float repair = balance.MaintenanceRepairPerDay * room.Coverage[(int)ServiceKind.Maintenance];
            room.Wear = SimMath.Clamp01(room.Wear + balance.WearPerDay * (1f + balance.WearUsageFactor * usage) - repair);
        }

        public void Run(TowerSim sim)
        {
            BalanceDef balance = sim.Balance;
            EconomyState economy = sim.State.Economy;
            long rent = 0, upkeep = 0, transportUpkeep = 0, surcharge = 0;
            List<RoomState> rooms = sim.State.Rooms;
            // Maintenance coverage is derived hourly; recompute so a loaded tower wears exactly as one that never stopped.
            sim.Fields.Services.Compute(sim);
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                RoomDef def = room.Def;
                bool occupied = room.Occupancy == OccupancyState.Occupied;
                UpdateWear(balance, room, occupied);
                if (occupied) rent += SimMath.RoundMoney((double)def.BaseRent * balance.TierRentMult(room.Tier) * economy.RentSliders[(int)def.Category]);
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

            sim.Post(LedgerCategory.Rent, rent);
            sim.Post(LedgerCategory.Upkeep, -upkeep);
            sim.Post(LedgerCategory.TransportUpkeep, -transportUpkeep);
            if (surcharge != 0) sim.Post(LedgerCategory.ScheduleSurcharge, -surcharge);
            sim.Post(LedgerCategory.StructuralUpkeep, -structural);
            sim.Post(LedgerCategory.CharterFee, -charter);
            long interest = 0;
            if (economy.Balance < 0)
            {
                interest = SimMath.RoundMoney(-economy.Balance * (double)balance.DebtInterestPerDay);
                sim.Post(LedgerCategory.Interest, -interest);
            }
            sim.Events.Raise(new DaySettled
            {
                Day = sim.CurrentDay,
                Income = rent,
                Expense = upkeep + transportUpkeep + surcharge + structural + charter + interest,
                Balance = economy.Balance,
            });
        }
    }
}
