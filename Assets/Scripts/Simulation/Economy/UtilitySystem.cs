using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;

namespace Game.Simulation.Economy
{
    /// <summary>
    /// Power and water as tower-wide pools (Formulas.md 39, OD-15 option A). Once an hour supply (the site's mains, plant rooms and
    /// any connection granted to a tower older than utilities) is set against what let rooms and elevator cars draw. A surplus
    /// fills a buffer; a shortfall drains it, and only when it is empty does the share met fall below 1. That share slows
    /// elevators, slows rooms that make goods and enters satisfaction, all in proportion.
    /// </summary>
    internal sealed class UtilitySystem : ISimSystem
    {
        public string Name { get { return "Utility"; } }

        public void Run(TowerSim sim)
        {
            UtilityState u = sim.State.Economy.Utilities;
            Measure(sim, u);
            float hours = sim.Balance.UtilityBufferHours;
            for (int k = 0; k < UtilityState.Count; k++)
            {
                float cap = Math.Max(0f, u.Supply[k] * hours);
                u.Buffer[k] = Math.Max(0f, Math.Min(cap, u.Buffer[k] + u.Supply[k] - u.Demand[k]));
                u.Ratio[k] = u.Buffer[k] > 0f || u.Demand[k] <= u.Supply[k] ? 1f : SimMath.Clamp01(u.Supply[k] / u.Demand[k]);
            }
        }

        /// <summary>Adds up supply and demand as the tower stands.</summary>
        public static void Measure(TowerSim sim, UtilityState u)
        {
            BalanceDef balance = sim.Balance;
            float power = 0f, water = 0f, plantPower = 0f, plantWater = 0f;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                RoomDef def = room.Def;
                plantPower += def.PowerSupply; plantWater += def.WaterSupply;
                if (def.BaseRent > 0 && room.Occupancy != OccupancyState.Occupied) continue;
                power += def.PowerDemand; water += def.WaterDemand;
            }
            List<TransportState> transports = sim.State.Transports;
            for (int i = 0; i < transports.Count; i++) power += transports[i].Def.PowerPerCar * transports[i].Cars.Count;
            u.Demand[0] = power; u.Demand[1] = water;
            u.FromPlants[0] = plantPower; u.FromPlants[1] = plantWater;
            u.Supply[0] = balance.MainsPower + u.Grant[0] + plantPower;
            u.Supply[1] = balance.MainsWater + u.Grant[1] + plantWater;
        }

        /// <summary>
        /// For a tower that stood before utilities existed (an older save, a sample tower): a connection sized to what it draws
        /// now, with a little headroom, so nothing in it goes short. What is built afterwards needs plant rooms like any tower.
        /// </summary>
        public static void GrantForExistingTower(TowerSim sim)
        {
            UtilityState u = sim.State.Economy.Utilities;
            u.Grant[0] = 0f; u.Grant[1] = 0f;
            Measure(sim, u);
            // Every rentable room counts, let or not, so a tower that is still filling is covered when it is full.
            float power = u.Demand[0], water = u.Demand[1];
            foreach (RoomState room in sim.State.Rooms)
                if (room.Def.BaseRent > 0 && room.Occupancy != OccupancyState.Occupied) { power += room.Def.PowerDemand; water += room.Def.WaterDemand; }
            float head = 1f + sim.Balance.UtilityGrantHeadroom;
            u.Grant[0] = (float)Math.Ceiling(Math.Max(0f, power * head - (u.Supply[0])));
            u.Grant[1] = (float)Math.Ceiling(Math.Max(0f, water * head - (u.Supply[1])));
            u.Ratio[0] = 1f; u.Ratio[1] = 1f;
            Measure(sim, u);
        }
    }
}
