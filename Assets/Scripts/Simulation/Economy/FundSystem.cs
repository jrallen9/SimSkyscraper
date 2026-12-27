using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;

namespace Game.Simulation.Economy
{
    /// <summary>One sector's businesses as its fund sees them today.</summary>
    public struct FundDay
    {
        public int Businesses;
        public int Jobs;
        public long Profit;
        public long Levy;
    }

    /// <summary>
    /// Sector funds (Formulas.md 75). As landlord the tower takes rent and the levy and a tenant's profit is the tenant's.
    /// As investor the owner buys a share of a sector's businesses at a price and is paid that share of their profit.
    /// What is held is a number of backed jobs, so new businesses are not owned for free and ones that leave take their
    /// share with them.
    /// </summary>
    internal static class FundModel
    {
        /// <summary>A business a fund holds: a let workplace that earns by its staff. Shops are left out until they have a margin model.</summary>
        public static bool Counts(RoomState room)
        {
            return room.Occupancy == OccupancyState.Occupied && room.Def.Category == RoomCategory.Workplace && room.Def.RevenuePerStaff > 0 && room.Def.JobSlots > 0;
        }

        public static FundDay Gather(TowerSim sim, int sector)
        {
            var day = new FundDay();
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                if ((int)room.Def.Sector != sector || !Counts(room)) continue;
                day.Businesses++;
                day.Jobs += room.Def.JobSlots;
                if (room.Business.Valid) { day.Profit += room.Business.Profit; day.Levy += room.Business.Levy; }
            }
            return day;
        }

        /// <summary>What one backed job costs before the spread: so many days of the sector's smoothed profit a job, with a floor.</summary>
        public static double PerJob(TowerSim sim, int sector)
        {
            BalanceDef b = sim.Balance;
            return b.ValuationDays * Math.Max(sim.State.Economy.Finance.SmoothedPerJob[sector], b.FundFloorPerJob);
        }

        /// <summary>An investment house at work (Formulas.md 76): let, reachable, in working order and with staff in.</summary>
        public static bool Manages(RoomState room)
        {
            return room.Def.ManagedSectors > 0 && room.Occupancy == OccupancyState.Occupied && room.HasAccess && room.Fault <= 0f && room.Headcount > 0f;
        }

        public static int Houses(TowerSim sim)
        {
            int n = 0;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++) if (Manages(rooms[i])) n++;
            return n;
        }

        /// <summary>How many funds the staffed investment houses manage between them.</summary>
        public static int ManagedSlots(TowerSim sim)
        {
            int slots = 0;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++) if (Manages(rooms[i])) slots += rooms[i].Def.ManagedSectors;
            return Math.Min(slots, SectorKinds.Count);
        }

        /// <summary>
        /// The funds the houses manage, one bit a sector: the ones the owner aims highest in, the larger stake first among
        /// equals and then the earlier sector. A fund the owner aims at nothing in is not managed.
        /// </summary>
        public static int ManagedMask(TowerSim sim)
        {
            int slots = ManagedSlots(sim), mask = 0;
            FinanceState f = sim.State.Economy.Finance;
            for (int n = 0; n < slots; n++)
            {
                int best = -1;
                for (int k = 0; k < SectorKinds.Count; k++)
                {
                    if ((mask & (1 << k)) != 0 || f.Target[k] <= 0f) continue;
                    if (best < 0 || f.Target[k] > f.Target[best] || (f.Target[k] == f.Target[best] && f.Backed[k] > f.Backed[best])) best = k;
                }
                if (best < 0) break;
                mask |= 1 << best;
            }
            return mask;
        }

        public static bool Managed(int mask, int sector) { return (mask & (1 << sector)) != 0; }
        public static float Cap(TowerSim sim, int sector, int mask) { return Managed(mask, sector) ? sim.Balance.StakeCapManaged : sim.Balance.StakeCapOutside; }
        public static double Spread(TowerSim sim, int sector, int mask) { return Managed(mask, sector) ? sim.Balance.FundSpreadManaged : sim.Balance.FundSpreadOutside; }
        public static float Cap(TowerSim sim, int sector) { return Cap(sim, sector, ManagedMask(sim)); }
        public static double Spread(TowerSim sim, int sector) { return Spread(sim, sector, ManagedMask(sim)); }

        public static float Share(TowerSim sim, int sector, int jobs) { return jobs > 0 ? Math.Min(1f, sim.State.Economy.Finance.Backed[sector] / jobs) : 0f; }

        /// <summary>What the stake in one sector would fetch today. Jobs backed in a sector with no business left fetch nothing.</summary>
        public static long SaleValue(TowerSim sim, int sector, int jobs) { return SaleValue(sim, sector, jobs, ManagedMask(sim)); }

        public static long SaleValue(TowerSim sim, int sector, int jobs, int mask)
        {
            if (jobs <= 0) return 0;
            float backed = Math.Min(sim.State.Economy.Finance.Backed[sector], jobs);
            return SimMath.RoundMoney(backed * PerJob(sim, sector) * (1.0 - Spread(sim, sector, mask)));
        }

        public static long SaleValue(TowerSim sim)
        {
            long value = 0;
            FinanceState f = sim.State.Economy.Finance;
            int mask = -1;
            for (int k = 0; k < SectorKinds.Count; k++)
            {
                if (f.Backed[k] <= 0f) continue;
                if (mask < 0) mask = ManagedMask(sim);
                value += SaleValue(sim, k, Gather(sim, k).Jobs, mask);
            }
            return value;
        }

        /// <summary>The dividend a sector pays today on what is held, before duty: the share held of its profit, nothing in a loss.</summary>
        public static long Dividend(TowerSim sim, int sector, FundDay day)
        {
            return day.Profit > 0 ? SimMath.RoundMoney(Share(sim, sector, day.Jobs) * (double)day.Profit) : 0;
        }

        public static RejectReason ValidateTarget(TowerSim sim, Command c)
        {
            if (!Enum.IsDefined(typeof(SectorKind), c.Sector)) return RejectReason.InvalidValue;
            return c.Value >= 0f && c.Value <= 1f ? RejectReason.None : RejectReason.InvalidValue;
        }

        /// <summary>Before the lender lends, the funds are sold with the bonds and the precious resources (Formulas.md 71).</summary>
        public static void SellEverything(TowerSim sim)
        {
            FinanceState f = sim.State.Economy.Finance;
            int mask = ManagedMask(sim);
            for (int k = 0; k < SectorKinds.Count; k++)
            {
                if (f.Backed[k] <= 0f) continue;
                long got = SaleValue(sim, k, Gather(sim, k).Jobs, mask);
                f.Backed[k] = 0f;
                f.Target[k] = 0f;
                f.OverCapDays[k] = 0;
                if (got > 0) sim.Post(LedgerCategory.Holdings, got);
            }
        }
    }

    /// <summary>Daily, after the businesses have been worked out and before the books are settled (Formulas.md 75).</summary>
    internal sealed class FundSystem : ISimSystem
    {
        public string Name { get { return "Funds"; } }

        public void Run(TowerSim sim)
        {
            BalanceDef b = sim.Balance;
            FinanceState f = sim.State.Economy.Finance;
            bool lenderIn = sim.State.Economy.Solvency.Status == SolvencyStatus.Receivership;
            long dividends = 0;
            // Which funds the houses manage is settled once, on the targets as the day began.
            int mask = FundModel.ManagedMask(sim);
            for (int k = 0; k < SectorKinds.Count; k++)
            {
                FundDay day = FundModel.Gather(sim, k);
                if (day.Jobs > 0)
                {
                    float perJob = (float)((double)day.Profit / day.Jobs);
                    if (!f.Seen[k]) { f.Seen[k] = true; f.SmoothedPerJob[k] = perJob; }
                    else if (b.ValuationTauDays > 0f) f.SmoothedPerJob[k] += (perJob - f.SmoothedPerJob[k]) / b.ValuationTauDays;
                }
                if (f.Backed[k] <= 0f && f.Target[k] <= 0f) { f.OverCapDays[k] = 0; continue; }

                // The dividend is paid on what was held through the day, before today's buying and selling.
                dividends += FundModel.Dividend(sim, k, day);

                float cap = FundModel.Cap(sim, k, mask) * day.Jobs;
                if (day.Jobs > 0)
                {
                    float goal = Math.Min(f.Target[k], FundModel.Cap(sim, k, mask)) * day.Jobs;
                    float step = b.StakeStepPerDay * day.Jobs;
                    double perJob = FundModel.PerJob(sim, k), spread = FundModel.Spread(sim, k, mask);
                    // The owner asked for less, or the cap came down on what is held. A cap that fell is given a day
                    // before anything is sold, so that a house shut for a day costs nothing.
                    bool asked = f.Target[k] * day.Jobs < f.Backed[k] - 1e-4f;
                    if (goal > f.Backed[k] + 1e-4f && !lenderIn)
                    {
                        float d = Math.Min(step, goal - f.Backed[k]);
                        long cost = SimMath.RoundMoney(d * perJob * (1.0 + spread));
                        // Bought only with cash in hand: a fund is never a reason to go into debt.
                        if (cost > 0 && sim.CanSpend(cost) == RejectReason.None) { f.Backed[k] += d; sim.Post(LedgerCategory.Holdings, -cost); }
                    }
                    else if (goal < f.Backed[k] - 1e-4f && (asked || f.OverCapDays[k] >= 1))
                    {
                        float d = Math.Min(step, f.Backed[k] - goal);
                        f.Backed[k] -= d;
                        sim.Post(LedgerCategory.Holdings, SimMath.RoundMoney(d * perJob * (1.0 - spread)));
                    }
                }
                // Businesses that left took their share with them: what is still over the cap after the grace days is written off.
                if (f.Backed[k] > cap + 1e-3f)
                {
                    f.OverCapDays[k]++;
                    if (f.OverCapDays[k] > b.BackedGraceDays) f.Backed[k] -= b.BackedDecayPerDay * (f.Backed[k] - cap);
                }
                else f.OverCapDays[k] = 0;
                if (f.Backed[k] < 1e-3f) f.Backed[k] = 0f;
            }
            if (dividends > 0) sim.Post(LedgerCategory.Investments, dividends - SimMath.RoundMoney(dividends * (double)b.DividendDuty));
        }
    }
}
