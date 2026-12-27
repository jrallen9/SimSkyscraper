using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;

namespace Game.Simulation.Economy
{
    /// <summary>
    /// The data hall (Formulas.md 78). The owner buys racks of compute and keeps them in data halls. What they make is used
    /// first by the tower's own software, laboratory and finance businesses and the rest is sold outside for much less.
    /// Racks lose a little of their output and their resale value every day, so a cluster is kept current by buying.
    /// </summary>
    internal static class ComputeModel
    {
        public static int Capacity(TowerSim sim)
        {
            int capacity = 0;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++) capacity += rooms[i].Def.RackSlots;
            return capacity;
        }

        /// <summary>The racks standing in one hall: the halls fill in the order they were built.</summary>
        public static int RacksIn(TowerSim sim, RoomState room)
        {
            if (room.Def.RackSlots <= 0) return 0;
            int before = 0;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count && rooms[i].Id < room.Id; i++) before += rooms[i].Def.RackSlots;
            return Math.Max(0, Math.Min(room.Def.RackSlots, sim.State.Estate.Racks - before));
        }

        /// <summary>
        /// Racks' worth of compute made today: each hall's racks at the cluster's average health, by how well power and
        /// water reach the hall. A hall that cannot be reached or is out of order makes nothing.
        /// </summary>
        public static float Output(TowerSim sim)
        {
            EstateState estate = sim.State.Estate;
            if (estate.Racks <= 0) return 0f;
            float health = estate.RackHealth / estate.Racks, output = 0f;
            int left = estate.Racks;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count && left > 0; i++)
            {
                RoomState room = rooms[i];
                if (room.Def.RackSlots <= 0) continue;
                int here = Math.Min(room.Def.RackSlots, left);
                left -= here;
                if (!room.HasAccess || room.Fault > 0f) continue;
                output += here * health * sim.State.Economy.Utilities.RatioFor(room.Def, room.Floor, sim.Balance);
            }
            return output * Efficiency(sim);
        }

        /// <summary>Training runs (Formulas.md 79): what every rack makes is multiplied by this, for good.</summary>
        public static float Efficiency(TowerSim sim) { return 1f + sim.Balance.TrainGain * sim.State.Estate.TrainingRuns; }

        /// <summary>What the next run costs in research points: each is dearer than the last.</summary>
        public static float TrainCost(TowerSim sim)
        {
            return (float)Math.Round(sim.Balance.TrainBaseCost * Math.Pow(sim.Balance.TrainCostGrowth, sim.State.Estate.TrainingRuns));
        }

        /// <summary>A run needs racks in a hall to train on, and the points.</summary>
        public static RejectReason ValidateTraining(TowerSim sim)
        {
            if (sim.State.Estate.Racks <= 0 || Capacity(sim) <= 0) return RejectReason.NoRackSpace;
            return sim.State.Research.Points >= TrainCost(sim) ? RejectReason.None : RejectReason.NotEnoughResearch;
        }

        public static void Train(TowerSim sim)
        {
            sim.State.Research.Points -= TrainCost(sim);
            sim.State.Estate.TrainingRuns++;
        }

        private static bool Uses(SectorKind sector) { return sector == SectorKind.Software || sector == SectorKind.Laboratory || sector == SectorKind.Finance; }

        /// <summary>Racks' worth the tower's own businesses would use: so much for each of their staff at work on the last business day.</summary>
        public static float Demand(TowerSim sim)
        {
            float staff = 0f;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                if (Uses(room.Def.Sector) && room.Occupancy == OccupancyState.Occupied && room.Business.Valid) staff += room.Business.Staffed;
            }
            return staff * sim.Balance.ComputePerStaff;
        }

        public static long Income(TowerSim sim, float output, float demand)
        {
            BalanceDef b = sim.Balance;
            float inside = Math.Min(output, demand);
            double outside = (output - inside) * (double)b.ComputeOutsidePrice * Math.Max(0.0, 1.0 + b.ComputeCycleGain * sim.State.Economy.Outside.Cycle);
            return SimMath.RoundMoney(inside * (double)b.ComputeInsidePrice + outside);
        }

        /// <summary>A healthy rack standing in a hall counts toward the owner's standing; racks with no place count for nothing.</summary>
        public static int Standing(TowerSim sim)
        {
            EstateState estate = sim.State.Estate;
            if (estate.Racks <= 0) return 0;
            int placed = Math.Min(estate.Racks, Capacity(sim));
            return (int)(placed * (estate.RackHealth / estate.Racks) * sim.Balance.RackPrestige);
        }

        public static long SellPrice(TowerSim sim, int racks)
        {
            EstateState estate = sim.State.Estate;
            if (estate.Racks <= 0 || racks <= 0) return 0;
            racks = Math.Min(racks, estate.Racks);
            return SimMath.RoundMoney(racks * (double)(estate.RackHealth / estate.Racks) * sim.Balance.RackPrice * sim.Balance.RackResaleShare);
        }

        public static long SaleValue(TowerSim sim) { return SellPrice(sim, sim.State.Estate.Racks); }

        public static RejectReason ValidateBuy(TowerSim sim, Command c, out long cost)
        {
            cost = 0;
            if (c.Amount <= 0 || c.Amount > 100000) return RejectReason.InvalidValue;
            if (sim.State.Estate.Racks + c.Amount > Capacity(sim)) return RejectReason.NoRackSpace;
            cost = sim.Balance.RackPrice * c.Amount;
            if (sim.State.Economy.Solvency.Status == SolvencyStatus.Receivership) return RejectReason.Receivership;
            return sim.CanSpend(cost);
        }

        public static RejectReason ValidateSell(TowerSim sim, Command c)
        {
            if (c.Amount <= 0) return RejectReason.InvalidValue;
            return sim.State.Estate.Racks >= c.Amount ? RejectReason.None : RejectReason.UnknownTarget;
        }

        public static void Buy(TowerSim sim, int racks, long cost)
        {
            EstateState estate = sim.State.Estate;
            estate.Racks += racks;
            estate.RackHealth += racks;
            sim.Post(LedgerCategory.Holdings, -cost);
            sim.Events.Raise(new HoldingBought { HoldingId = "racks", Price = cost, Units = racks });
        }

        /// <summary>Sold racks are average racks: the cluster's health a rack stays what it was.</summary>
        public static void Sell(TowerSim sim, int racks)
        {
            EstateState estate = sim.State.Estate;
            racks = Math.Min(racks, estate.Racks);
            if (racks <= 0) return;
            long price = SellPrice(sim, racks);
            estate.RackHealth -= estate.RackHealth * racks / estate.Racks;
            estate.Racks -= racks;
            if (estate.Racks == 0) estate.RackHealth = 0f;
            sim.Post(LedgerCategory.Holdings, price);
            sim.Events.Raise(new HoldingSold { HoldingId = "racks", Price = price, Units = racks });
        }
    }

    /// <summary>Daily, after the businesses' day: the compute is sold, the cover the laboratories get tomorrow is set, and the racks age.</summary>
    internal sealed class ComputeSystem : ISimSystem
    {
        public string Name { get { return "Compute"; } }

        public void Run(TowerSim sim)
        {
            EstateState estate = sim.State.Estate;
            float demand = ComputeModel.Demand(sim);
            if (estate.Racks <= 0)
            {
                estate.ComputeOutput = estate.ComputeInside = estate.ComputeCover = 0f;
                return;
            }
            float output = ComputeModel.Output(sim);
            estate.ComputeOutput = output;
            estate.ComputeInside = Math.Min(output, demand);
            estate.ComputeCover = demand > 0f ? SimMath.Clamp01(estate.ComputeInside / demand) : 0f;
            long income = ComputeModel.Income(sim, output, demand);
            if (income > 0) sim.Post(LedgerCategory.ComputeSales, income);
            // Racks age whether or not they ran.
            estate.RackHealth *= 1f - sim.Balance.RackAgeingPerDay;
        }
    }
}
