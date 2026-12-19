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
    /// Reduced demand of Formulas.md section 8: job balance plus outside pull. Positive demand
    /// lets vacant rooms of that category fill.
    /// </summary>
    internal sealed class DemandSystem : ISimSystem
    {
        public string Name { get { return "Demand"; } }

        public void Run(TowerSim sim)
        {
            BalanceDef balance = sim.Balance;
            float jobs = 0f, localLabour = 0f;
            int roomsR = 0, roomsC = 0, roomsW = 0;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                RoomDef def = room.Def;
                if (def.Category == RoomCategory.Residential) roomsR++;
                else if (def.Category == RoomCategory.Commercial) roomsC++;
                else if (def.Category == RoomCategory.Workplace) roomsW++;
                if (room.Occupancy != OccupancyState.Occupied) continue;
                jobs += def.JobSlots;
                if (def.Category == RoomCategory.Residential && room.Cohort != null)
                    localLabour += room.OccupantCount * room.Cohort.WorkersPerOccupant;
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

            float rawR = balance.aR1 * jobBalance + balance.OutsidePullBase_R / (1f + roomsR / balance.OutsidePullHalfRooms);
            float rawW = -balance.aW1 * jobBalance + balance.OutsidePullBase_W / (1f + roomsW / balance.OutsidePullHalfRooms);
            float rawC = balance.OutsidePullBase_C / (1f + roomsC / balance.OutsidePullHalfRooms);

            DemandState demand = sim.State.Demand;
            demand.Residential = SimMath.Approach(demand.Residential, (float)Math.Tanh(rawR), balance.DemandTauDays, 1f);
            demand.Workplace = SimMath.Approach(demand.Workplace, (float)Math.Tanh(rawW), balance.DemandTauDays, 1f);
            demand.Commercial = SimMath.Approach(demand.Commercial, (float)Math.Tanh(rawC), balance.DemandTauDays, 1f);
            sim.Events.Raise(new DemandChanged { Residential = demand.Residential, Commercial = demand.Commercial, Workplace = demand.Workplace });
        }
    }

    /// <summary>Daily settlement: rent in; room, transport and structural upkeep, the charter fee and interest out (Formulas.md 9 and 10).</summary>
    internal sealed class EconomySystem : ISimSystem
    {
        public string Name { get { return "Economy"; } }

        public void Run(TowerSim sim)
        {
            BalanceDef balance = sim.Balance;
            EconomyState economy = sim.State.Economy;
            long rent = 0, upkeep = 0, transportUpkeep = 0, surcharge = 0;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                RoomDef def = room.Def;
                bool occupied = room.Occupancy == OccupancyState.Occupied;
                if (occupied) rent += SimMath.RoundMoney((double)def.BaseRent * balance.TierRentMult(room.Tier) * economy.RentSliders[(int)def.Category]);
                float usage = def.UpkeepIsFixed ? 1f : SimMath.Lerp(balance.VacantUpkeepShare, 1f, occupied ? 1f : 0f);
                upkeep += SimMath.RoundMoney((double)room.Scaled(def.BaseUpkeep) * usage);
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
