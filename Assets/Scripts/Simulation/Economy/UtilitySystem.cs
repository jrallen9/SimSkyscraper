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
                if (room.Fault <= 0f) { plantPower += def.PowerSupply; plantWater += def.WaterSupply; }
                if (def.BaseRent > 0 && room.Occupancy != OccupancyState.Occupied) continue;
                power += def.PowerDemand; water += def.WaterDemand;
            }
            List<TransportState> transports = sim.State.Transports;
            for (int i = 0; i < transports.Count; i++) power += transports[i].Def.PowerPerCar * transports[i].Cars.Count;
            u.Demand[0] = power; u.Demand[1] = water;
            u.FromPlants[0] = plantPower; u.FromPlants[1] = plantWater;
            u.Supply[0] = balance.MainsPower + u.Grant[0] + plantPower;
            u.Supply[1] = balance.MainsWater + u.Grant[1] + plantWater;
            Reach(sim, u);
        }

        private static float Band(int distance, int reach, int blend)
        {
            return 1f - SimMath.Smoothstep(reach, reach + Math.Max(1, blend), distance);
        }

        /// <summary>
        /// Floor bands (Formulas.md 40): the mains reach up and down from the ground floor, each plant room from its own floor, and
        /// a band's edge fades over a few floors. Floors that stood before bands existed stay fully reached.
        /// </summary>
        private static void Reach(TowerSim sim, UtilityState u)
        {
            BalanceDef balance = sim.Balance;
            int floors = sim.Grid.FloorCount, first = sim.Grid.MinFloor;
            if (u.CoverPower.Length != floors) u.CoverPower = new float[floors];
            if (u.CoverWater.Length != floors) u.CoverWater = new float[floors];
            u.FirstFloor = first;
            for (int i = 0; i < floors; i++)
            {
                int floor = first + i;
                float c = u.HasLegacyFloors && floor >= u.LegacyBottomFloor && floor <= u.LegacyTopFloor ? 1f : Band(Math.Abs(floor), balance.MainsReachFloors, balance.BandBlendFloors);
                u.CoverPower[i] = c; u.CoverWater[i] = c;
            }
            List<RoomState> rooms = sim.State.Rooms;
            for (int r = 0; r < rooms.Count; r++)
            {
                RoomDef def = rooms[r].Def;
                if (def.PowerSupply <= 0f && def.WaterSupply <= 0f) continue;
                for (int i = 0; i < floors; i++)
                {
                    float c = Band(Math.Abs(first + i - rooms[r].Floor), def.UtilityReachFloors, balance.BandBlendFloors);
                    if (def.PowerSupply > 0f && c > u.CoverPower[i]) u.CoverPower[i] = c;
                    if (def.WaterSupply > 0f && c > u.CoverWater[i]) u.CoverWater[i] = c;
                }
            }
        }

        /// <summary>For a tower that stood before floor bands existed: every floor it has stays fully reached. What is built above or below needs bands like any tower.</summary>
        public static void KeepExistingFloorsReached(TowerSim sim)
        {
            UtilityState u = sim.State.Economy.Utilities;
            int low = int.MaxValue, high = int.MinValue;
            List<int> cells = sim.State.FloorCells;
            for (int i = 0; i < cells.Count; i++)
            {
                int column, row, floor;
                sim.Grid.Decompose(cells[i], out column, out row, out floor);
                if (floor < low) low = floor;
                if (floor > high) high = floor;
            }
            u.HasLegacyFloors = low <= high;
            u.LegacyBottomFloor = u.HasLegacyFloors ? low : 0;
            u.LegacyTopFloor = u.HasLegacyFloors ? high : 0;
            Measure(sim, u);
        }

        /// <summary>
        /// For a tower that stood before utilities existed (an older save, a sample tower): a connection sized to what it draws
        /// now, with a little headroom, so nothing in it goes short. What is built afterwards needs plant rooms like any tower.
        /// </summary>
        public static void GrantForExistingTower(TowerSim sim)
        {
            UtilityState u = sim.State.Economy.Utilities;
            u.Grant[0] = 0f; u.Grant[1] = 0f;
            KeepExistingFloorsReached(sim);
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
