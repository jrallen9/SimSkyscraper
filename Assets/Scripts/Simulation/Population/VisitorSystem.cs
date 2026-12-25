using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Transport;

namespace Game.Simulation.Population
{
    /// <summary>
    /// Outside visitors (Formulas.md section 16). Each day the world outside holds a pool of people
    /// who would come in to eat or shop. Its size grows with the people who live and work in the
    /// tower, with the kinds of shop on offer and with the number of entrances. Visitors arrive
    /// through the day on an hourly curve, walk in through an entrance like everyone else, are
    /// limited by its throughput, take the same stairs and elevators, and walk out again.
    /// </summary>
    internal sealed class VisitorSystem : ISimSystem
    {
        /// <summary>Visitors who found no shop with room are not saved up for later: at most this many wait at the door.</summary>
        private const float MaxWaiting = 4f;

        private readonly HashSet<string> _kinds = new HashSet<string>();

        public string Name { get { return "Visitor"; } }

        public void Run(TowerSim sim)
        {
            VisitorState v = sim.State.Visitors;
            long tick = sim.State.Clock.Tick;
            int day = sim.CurrentDay;
            if (day != v.Day)
            {
                v.Day = day;
                v.EnteredYesterday = v.EnteredToday;
                v.TurnedBackYesterday = v.TurnedBackToday;
                v.EnteredToday = 0;
                v.TurnedBackToday = 0;
            }
            if (tick % GameClock.TicksPerHour == 0) v.PoolToday = Pool(sim, v);
            if (v.PoolToday <= 0f) { v.Accumulator = 0f; return; }

            float share = sim.Balance.VisitorHourlyShare[GameClock.Hour(tick)];
            if (share <= 0f) return;
            v.Accumulator += v.PoolToday * share / GameClock.TicksPerHour;
            int want = (int)v.Accumulator;
            if (want <= 0) return;

            // The best pairing of an entrance that still has throughput this tick and a shop with room.
            RoomState door = null, shop = null;
            RouteEntry route = null;
            float best = 0f;
            for (int i = 0; i < sim.Entrances.Count; i++)
            {
                RoomState e = sim.Entrances[i];
                if (e.ThroughputLeft <= 0) continue;
                RouteEntry r; float attract;
                RoomState s = TripGenerationSystem.ChooseVisitRoom(sim, e, TripPurpose.ToFood, true, out r, out attract);
                if (s != null && attract > best) { best = attract; door = e; shop = s; route = r; }
            }
            if (shop != null)
            {
                int go = Math.Min(want, Math.Min(door.ThroughputLeft, shop.Def.VisitorCapacity - shop.Visitors));
                if (go > 0)
                {
                    door.ThroughputLeft -= go;
                    door.PassedToday += go;
                    v.Accumulator -= go;
                    v.Inside += go;
                    v.EnteredToday += go;
                    Trips.Spawn(sim, VisitorState.OutsideCohort, door, shop, shop.Def.VisitPurpose, go, route.Legs);
                }
            }
            if (v.Accumulator > MaxWaiting) v.Accumulator = MaxWaiting;
        }

        /// <summary>Today's pool and the parts it is made from, stored so the player can be shown why.</summary>
        private float Pool(TowerSim sim, VisitorState v)
        {
            BalanceDef b = sim.Balance;
            int residents = 0, workers = 0;
            _kinds.Clear();
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                if (room.Occupancy != OccupancyState.Occupied) continue;
                RoomDef def = room.Def;
                if (def.Category == RoomCategory.Residential) residents += room.OccupantCount;
                else if (def.Category == RoomCategory.Workplace) workers += room.OccupantCount;
                if (def.VisitorCapacity > 0 && room.Reachable) _kinds.Add(def.Id);
            }
            v.Residents = residents;
            v.Workers = workers;
            v.ShopKinds = _kinds.Count;
            v.Connections = sim.Entrances.Count;
            if (v.ShopKinds == 0 || v.Connections == 0) return 0f;

            bool workDay = sim.CurrentDayType == DayType.WorkDay;
            float people = b.VisitorBasePerDay +
                           residents * (workDay ? b.VisitorsPerResidentWorkDay : b.VisitorsPerResidentRestDay) +
                           workers * (workDay ? b.VisitorsPerWorkerWorkDay : b.VisitorsPerWorkerRestDay);
            float variety = (1f + b.VisitorVarietyBonus * (v.ShopKinds - 1)) * Math.Max(0f, 1f + b.SpendCycleGain * Game.Simulation.Economy.OutsideCycleModel.Today(sim));
            // A garage that charges a parking fee pulls in fewer visitors (Formulas.md 49).
            float welcome = 0f;
            // A skybridge counts as several doors: a neighbouring tower's shoppers are a walk away (Formulas.md 65).
            for (int i = 0; i < sim.Entrances.Count; i++) welcome += Game.Simulation.Economy.FeeSystem.Welcome(sim, sim.Entrances[i].Def) * Game.Simulation.Economy.FeeSystem.TransitReach(sim, sim.Entrances[i].Def) * sim.Entrances[i].Def.VisitorDoors;
            float connections = Math.Max(0f, 1f + b.VisitorConnectionBonus * (welcome - 1f));
            return Math.Max(0f, people * variety * connections);
        }
    }
}
