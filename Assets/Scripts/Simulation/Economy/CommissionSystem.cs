using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;

namespace Game.Simulation.Economy
{
    /// <summary>
    /// Commissions (Formulas.md 77): the owner as a customer of the tower. A piece is ordered from one of the tower's
    /// sectors, paid for in full, and made over so many days of work. Each day of work passes a share of the price to the
    /// sector's businesses as revenue, so some of it comes back as levy and, where the owner holds the fund, as dividend. Most of it
    /// goes on materials, so what comes back is always far less than the spread lost by selling the piece.
    /// </summary>
    internal static class CommissionModel
    {
        /// <summary>What a piece costs made here: under what the outside dealer would ask, with no brokerage's help.</summary>
        public static long Cost(TowerSim sim, HoldingDef def)
        {
            BalanceDef b = sim.Balance;
            return SimMath.RoundMoney(EstateModel.Price(sim, def, sim.CurrentDay) * (1.0 + b.DealerSpread) * b.CommissionDiscount);
        }

        private static bool Works(RoomState room, SectorKind sector)
        {
            return room.Def.Sector == sector && room.Def.RevenuePerStaff > 0 && room.Occupancy == OccupancyState.Occupied && room.Business.Valid;
        }

        /// <summary>The sector's staff at work on the last business day.</summary>
        public static float StaffAtWork(TowerSim sim, SectorKind sector)
        {
            float staff = 0f;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++) if (Works(rooms[i], sector)) staff += rooms[i].Business.Staffed;
            return staff;
        }

        public static int IndexOf(TowerSim sim, string id)
        {
            List<OpenOrder> orders = sim.State.Estate.Orders;
            for (int i = 0; i < orders.Count; i++) if (orders[i].Id == id) return i;
            return -1;
        }

        /// <summary>The first order in the list for the same sector is the one being worked on; the rest wait their turn.</summary>
        private static bool First(TowerSim sim, int at, SectorKind sector)
        {
            List<OpenOrder> orders = sim.State.Estate.Orders;
            for (int i = 0; i < at; i++)
            {
                HoldingDef other;
                if (sim.Blueprints.TryGetHolding(orders[i].Id, out other) && other.MadeBy == sector) return false;
            }
            return true;
        }

        /// <summary>True when the order is its sector's first and the sector has the staff for it.</summary>
        public static bool AtWork(TowerSim sim, OpenOrder order)
        {
            HoldingDef def;
            int at = sim.State.Estate.Orders.IndexOf(order);
            if (at < 0 || !sim.Blueprints.TryGetHolding(order.Id, out def)) return false;
            return First(sim, at, def.MadeBy) && StaffAtWork(sim, def.MadeBy) >= sim.Balance.CommissionMinStaff;
        }

        /// <summary>What calling off every open order would give back: the part of each price that has not reached a business yet.</summary>
        public static long Refundable(TowerSim sim)
        {
            long total = 0;
            List<OpenOrder> orders = sim.State.Estate.Orders;
            for (int i = 0; i < orders.Count; i++) total += orders[i].Paid - orders[i].Credited;
            return total;
        }

        public static RejectReason Validate(TowerSim sim, Command c, out long cost)
        {
            cost = 0;
            HoldingDef def;
            if (!sim.Blueprints.TryGetHolding(c.BlueprintId, out def)) return RejectReason.UnknownTarget;
            if (def.MakeDays <= 0) return RejectReason.NotOffered;
            if (EstateModel.IndexOfHeld(sim, def.Id) >= 0 || IndexOf(sim, def.Id) >= 0) return RejectReason.InvalidValue;
            if (StaffAtWork(sim, def.MadeBy) < sim.Balance.CommissionMinStaff) return RejectReason.NotOffered;
            cost = Cost(sim, def);
            if (sim.State.Economy.Solvency.Status == SolvencyStatus.Receivership) return RejectReason.Receivership;
            return sim.CanSpend(cost);
        }

        public static void Place(TowerSim sim, string id, long cost)
        {
            HoldingDef def;
            if (!sim.Blueprints.TryGetHolding(id, out def)) return;
            sim.State.Estate.Orders.Add(new OpenOrder { Id = id, OrderedDay = sim.CurrentDay, DaysLeft = def.MakeDays, Paid = cost });
            sim.Post(LedgerCategory.Holdings, -cost);
        }

        public static void Cancel(TowerSim sim, string id)
        {
            int at = IndexOf(sim, id);
            if (at < 0) return;
            OpenOrder order = sim.State.Estate.Orders[at];
            sim.State.Estate.Orders.RemoveAt(at);
            if (order.Paid > order.Credited) sim.Post(LedgerCategory.Holdings, order.Paid - order.Credited);
        }

        /// <summary>
        /// A day's work, after the businesses' own day is worked out. Each sector works on its first order if it has the
        /// staff: an equal share of what is left of the price goes to its businesses by their staff at work, with the levy
        /// on it, and the last day delivers the piece. A sector without the staff does nothing and loses nothing.
        /// </summary>
        public static void Work(TowerSim sim)
        {
            List<OpenOrder> orders = sim.State.Estate.Orders;
            if (orders.Count == 0) return;
            List<RoomState> rooms = sim.State.Rooms;
            float[] levies = sim.State.Economy.LevyRates;
            int busy = 0;
            for (int o = 0; o < orders.Count; o++)
            {
                OpenOrder order = orders[o];
                HoldingDef def;
                if (!sim.Blueprints.TryGetHolding(order.Id, out def)) continue;
                int bit = 1 << (int)def.MadeBy;
                if ((busy & bit) != 0) continue;
                busy |= bit;
                float staff = StaffAtWork(sim, def.MadeBy);
                if (staff < sim.Balance.CommissionMinStaff || staff <= 0f) continue;

                long today = order.DaysLeft <= 1 ? order.Paid - order.Credited : (order.Paid - order.Credited) / order.DaysLeft;
                long left = today;
                int last = -1;
                for (int i = 0; i < rooms.Count; i++) if (Works(rooms[i], def.MadeBy) && rooms[i].Business.Staffed > 0f) last = i;
                for (int i = 0; i <= last; i++)
                {
                    RoomState room = rooms[i];
                    if (!Works(room, def.MadeBy) || room.Business.Staffed <= 0f) continue;
                    long share = i == last ? left : Math.Min(left, SimMath.RoundMoney(today * (double)(room.Business.Staffed / staff)));
                    left -= share;
                    BusinessDay day = room.Business;
                    long levy = SimMath.RoundMoney(share * (double)levies[(int)room.Def.LevyKind]);
                    // Most of the price is materials bought outside; what is left is the makers' margin.
                    long materials = SimMath.RoundMoney(share * (double)sim.Balance.CommissionCostShare);
                    day.Commission += share;
                    day.Revenue += share;
                    day.Levy += levy;
                    day.Supplies += materials;
                    day.Profit += share - levy - materials;
                    day.Margin = day.Revenue > 0 ? (float)((double)day.Profit / day.Revenue) : -1f;
                    room.Business = day;
                }
                order.Credited += today;
                order.DaysLeft--;
                if (order.DaysLeft <= 0)
                {
                    orders.RemoveAt(o--);
                    sim.State.Estate.Pieces.Add(new HeldPiece { Id = def.Id, BoughtDay = sim.CurrentDay, Paid = order.Paid });
                    sim.Events.Raise(new CommissionDelivered { HoldingId = def.Id, Paid = order.Paid });
                    sim.Events.Raise(new HoldingBought { HoldingId = def.Id, Price = order.Paid });
                }
            }
        }
    }
}
