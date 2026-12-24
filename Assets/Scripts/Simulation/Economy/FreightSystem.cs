using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Transport;

namespace Game.Simulation.Economy
{
    /// <summary>
    /// Goods and freight (Formulas.md 34). Once an hour every shop that is running low orders up to its capacity, and porters
    /// set off with carts from the dock that reaches it best. They walk and ride like anyone else, so a crowded elevator delays
    /// the goods, and porters who wait too long turn back with them. A lobby works as a poor dock; a loading dock sends far more.
    /// </summary>
    internal sealed class FreightSystem : ISimSystem
    {
        public string Name { get { return "Freight"; } }

        private readonly List<RoomState> _docks = new List<RoomState>();
        private int[] _left = new int[0];

        public void Run(TowerSim sim)
        {
            BalanceDef balance = sim.Balance;
            if (balance.CartLoad <= 0f) return;
            List<RoomState> rooms = sim.State.Rooms;
            _docks.Clear();
            for (int i = 0; i < rooms.Count; i++)
                if (rooms[i].Def.FreightPerHour > 0 && rooms[i].HasAccess) _docks.Add(rooms[i]);
            if (_docks.Count == 0) return;
            if (_left.Length < _docks.Count) _left = new int[_docks.Count];
            for (int d = 0; d < _docks.Count; d++) _left[d] = _docks[d].Def.FreightPerHour;

            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState shop = rooms[i];
                RoomDef def = shop.Def;
                if (def.GoodsPerVisit <= 0f || def.StockCapacity <= 0f || shop.Occupancy != OccupancyState.Occupied || !shop.HasAccess) continue;
                float held = shop.Stock + shop.OnOrder;
                if (held >= balance.ReorderShare * def.StockCapacity) continue;
                int carts = (int)((def.StockCapacity - held) / balance.CartLoad);
                if (carts <= 0) continue;

                // The dock with carts left that is nearest by route.
                int best = -1;
                RouteEntry bestRoute = null;
                for (int d = 0; d < _docks.Count; d++)
                {
                    if (_left[d] <= 0) continue;
                    RouteEntry route = sim.FreightRoutes.Get(_docks[d], shop);
                    if (!route.Found) continue;
                    if (bestRoute == null || route.Cost < bestRoute.Cost) { best = d; bestRoute = route; }
                }
                if (best < 0) continue;
                carts = Math.Min(carts, _left[best]);
                _left[best] -= carts;
                shop.OnOrder += carts * balance.CartLoad;
                Trips.Spawn(sim, VisitorState.FreightCohort, _docks[best], shop, TripPurpose.ToDeliver, carts, bestRoute.Legs);
            }
        }

        /// <summary>Porters reached a room: the shop (the goods go on the shelves and they head back) or, on the way back, the dock or any entrance (they leave).</summary>
        public static void Arrive(TowerSim sim, BatchState b, RoomState place)
        {
            if (!b.Returning && place.Id == b.DestinationRoomId && place.Def.StockCapacity > 0f)
            {
                float load = b.Count * sim.Balance.CartLoad;
                place.OnOrder = Math.Max(0f, place.OnOrder - load);
                place.Stock = Math.Min(place.Def.StockCapacity, place.Stock + load);
                b.Returning = true;
                Trips.Replan(sim, b);
                return;
            }
            b.Count = 0; // removed by the transport system's sweep
        }

        /// <summary>Porters gave up on the way out: the goods go back with them, so the shop can order again.</summary>
        public static void TurnBack(TowerSim sim, BatchState b)
        {
            RoomState shop = sim.FindRoom(b.DestinationRoomId);
            if (shop != null) shop.OnOrder = Math.Max(0f, shop.OnOrder - b.Count * sim.Balance.CartLoad);
        }
    }
}
