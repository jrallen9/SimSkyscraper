using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;

namespace Game.Simulation.Economy
{
    /// <summary>
    /// Tenant businesses (Formulas.md 29), worked out once a day before demand and the ledger. An office has revenue, wages,
    /// supplies, rent and the tower's levy, and from its margin it hires or lets staff go. A shop's day is its sales, which
    /// the levy on sales is taken from. The results are derived, kept in <see cref="RoomState.Business"/> for the inspector and the ledger;
    /// only the headcount a business has settled at (<see cref="RoomState.Unhired"/>) is saved.
    /// </summary>
    internal sealed class BusinessSystem : ISimSystem
    {
        public string Name { get { return "Business"; } }

        public void Run(TowerSim sim)
        {
            BalanceDef balance = sim.Balance;
            List<RoomState> rooms = sim.State.Rooms;
            float jobs = 0f, residentWorkers = 0f;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                if (room.Occupancy != OccupancyState.Occupied) continue;
                jobs += room.Headcount;
                if (room.Def.Category == RoomCategory.Residential && room.Cohort != null)
                    residentWorkers += room.OccupantCount * room.Cohort.WorkersPerOccupant;
            }
            LabourMarket labour = LabourMarketModel.Compute(sim, jobs, residentWorkers);
            // Jobs that nobody comes to do earn nothing, and the business still pays its rent.
            float fill = jobs > 0f ? (labour.FilledByResidents + labour.FilledByOutside) / jobs : 0f;
            float[] sliders = sim.State.Economy.RentSliders;
            float[] levies = sim.State.Economy.LevyRates;

            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                RoomDef def = room.Def;
                room.Business = default(BusinessDay);
                if (room.Occupancy != OccupancyState.Occupied) continue;
                if (def.RevenuePerStaff > 0)
                {
                    double tier = balance.TierRentMult(room.Tier);
                    float staffed = room.Headcount * fill;
                    BusinessDay day;
                    day.Valid = true;
                    day.Staffed = staffed;
                    day.Revenue = SimMath.RoundMoney(staffed * (double)def.RevenuePerStaff * tier);
                    day.Wages = SimMath.RoundMoney(staffed * (double)def.WagePerStaff * tier);
                    day.Supplies = SimMath.RoundMoney(staffed * (double)def.SuppliesPerStaff * tier);
                    day.Rent = SimMath.RoundMoney((double)def.BaseRent * tier * sliders[(int)def.Category]);
                    day.Levy = SimMath.RoundMoney(day.Revenue * (double)levies[(int)def.LevyKind]);
                    day.Profit = day.Revenue - day.Wages - day.Supplies - day.Rent - day.Levy;
                    day.Margin = day.Revenue > 0 ? (float)((double)day.Profit / day.Revenue) : -1f;
                    double levyRate = levies[(int)def.LevyKind];
                    double fullRevenue = def.JobSlots * (double)fill * def.RevenuePerStaff * tier;
                    double fullProfit = fullRevenue * (1.0 - levyRate) - def.JobSlots * (double)fill * (def.WagePerStaff + def.SuppliesPerStaff) * tier - day.Rent;
                    day.FullMargin = fullRevenue > 0.0 ? (float)(fullProfit / fullRevenue) : -1f;
                    room.Business = day;

                    // Hire when the business would do well fully staffed, let go when it would not, and change nothing in the band between.
                    float hire = balance.HireStepPerDay * SimMath.Smoothstep(balance.MarginHireLow, balance.MarginHireHigh, day.FullMargin);
                    float fire = balance.FireStepPerDay * (1f - SimMath.Smoothstep(balance.MarginFireLow, balance.MarginFireHigh, day.FullMargin));
                    room.Unhired = Math.Max(0f, Math.Min(1f - balance.MinHeadcountShare, room.Unhired - hire + fire));
                }
                else if (def.Category == RoomCategory.Commercial && def.SpendPerVisit > 0)
                {
                    BusinessDay day = default(BusinessDay);
                    day.Valid = true;
                    day.Revenue = room.VisitsYesterday * def.SpendPerVisit;
                    day.Levy = SimMath.RoundMoney(day.Revenue * (double)levies[(int)def.LevyKind]);
                    room.Business = day;
                }
            }
        }
    }
}
