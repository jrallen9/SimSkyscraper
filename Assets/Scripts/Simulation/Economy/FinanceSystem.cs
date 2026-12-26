using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;

namespace Game.Simulation.Economy
{
    /// <summary>
    /// The bank's doors (Formulas.md 73): a credit line the owner draws and repays by choice, as large as the staffed bank
    /// branches allow, and working capital that lets the businesses within a branch's reach let staff go more slowly.
    /// </summary>
    internal static class FinanceModel
    {
        /// <summary>A branch counts while it is let, reachable, in working order and has staff.</summary>
        public static bool Staffed(RoomState room)
        {
            return room.Def.CreditLine > 0 && room.Occupancy == OccupancyState.Occupied && room.HasAccess && room.Fault <= 0f && room.Headcount > 0f;
        }

        public static int Branches(TowerSim sim)
        {
            int n = 0;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++) if (Staffed(rooms[i])) n++;
            return n;
        }

        public static long CreditLimit(TowerSim sim)
        {
            long limit = 0;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++) if (Staffed(rooms[i])) limit += rooms[i].Def.CreditLine;
            return limit;
        }

        public static long InterestPerDay(TowerSim sim) { return SimMath.RoundMoney(sim.State.Economy.Finance.Credit * (double)sim.Balance.CreditInterestPerDay); }

        public static RejectReason ValidateBorrow(TowerSim sim, Command c)
        {
            if (c.Amount <= 0) return RejectReason.InvalidValue;
            SolvencyStatus status = sim.State.Economy.Solvency.Status;
            if (status == SolvencyStatus.Failed || sim.State.Scenario.Status == ScenarioStatus.Lost) return RejectReason.TowerClosed;
            if (status == SolvencyStatus.Receivership) return RejectReason.Receivership;
            return sim.State.Economy.Finance.Credit + c.Amount > CreditLimit(sim) ? RejectReason.CreditLimit : RejectReason.None;
        }

        public static RejectReason ValidateRepay(TowerSim sim, Command c)
        {
            if (c.Amount <= 0 || c.Amount > sim.State.Economy.Finance.Credit) return RejectReason.InvalidValue;
            return c.Amount > sim.State.Economy.Balance ? RejectReason.InsufficientFunds : RejectReason.None;
        }

        public static void Change(TowerSim sim, long amount)
        {
            FinanceState f = sim.State.Economy.Finance;
            f.Credit += amount;
            sim.Post(LedgerCategory.Credit, amount);
            sim.Events.Raise(new CreditChanged { Amount = amount, Credit = f.Credit });
        }

        /// <summary>
        /// Working capital. Each staffed branch can carry BankClients businesses; when more are within its reach each gets a
        /// share. A business's cover is what the branches that reach it give, never more than 1. Smooth in distance and in load.
        /// </summary>
        public static void Cover(TowerSim sim, float[] staffed, float[] cover)
        {
            List<RoomState> rooms = sim.State.Rooms;
            int n = rooms.Count;
            for (int i = 0; i < n; i++) cover[i] = 0f;
            for (int b = 0; b < n; b++)
            {
                RoomState branch = rooms[b];
                if (branch.Def.BankClients <= 0f || staffed[b] <= 0f) continue;
                float clients = 0f;
                for (int i = 0; i < n; i++)
                    if (i != b && staffed[i] > 0f) clients += BusinessSystem.Reach(sim, branch, rooms[i]);
                if (clients <= 0f) continue;
                float share = Math.Min(1f, branch.Def.BankClients / clients);
                for (int i = 0; i < n; i++)
                    if (i != b && staffed[i] > 0f) cover[i] += share * BusinessSystem.Reach(sim, branch, rooms[i]);
            }
            for (int i = 0; i < n; i++) cover[i] = SimMath.Clamp01(cover[i]);
        }
    }
}
