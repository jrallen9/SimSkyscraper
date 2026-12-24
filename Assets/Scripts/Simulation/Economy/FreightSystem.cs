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
    /// A storage room (Formulas.md 36) holds goods inside the tower: it fills from the docks and shops order from it when it is nearer.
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

            // Shops first, then storage rooms: a storage room fills up with whatever carts the docks have left that hour.
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < rooms.Count; i++)
                {
                    RoomState shop = rooms[i];
                    RoomDef def = shop.Def;
                    if (def.StockCapacity <= 0f || !shop.HasAccess) continue;
                    bool store = def.IsStorage;
                    if (store != (pass == 1)) continue;
                    if (!store && (def.GoodsPerVisit <= 0f || shop.Occupancy != OccupancyState.Occupied)) continue;
                    float held = shop.Stock + shop.OnOrder;
                    if (held >= balance.ReorderShare * def.StockCapacity) continue;
                    int carts = (int)((def.StockCapacity - held) / balance.CartLoad);
                    if (carts <= 0) continue;

                    // The source with carts left that is nearest by route. A storage room is a source only for shops, and only for what it holds.
                    int best = -1, bestCarts = 0;
                    RouteEntry bestRoute = null;
                    for (int d = 0; d < _docks.Count; d++)
                    {
                        if (_left[d] <= 0 || _docks[d] == shop) continue;
                        int can = _left[d];
                        if (_docks[d].Def.IsStorage)
                        {
                            if (store) continue;
                            can = Math.Min(can, (int)(_docks[d].Stock / balance.CartLoad));
                            if (can <= 0) continue;
                        }
                        RouteEntry route = sim.FreightRoutes.Get(_docks[d], shop);
                        if (!route.Found) continue;
                        if (bestRoute == null || route.Cost < bestRoute.Cost) { best = d; bestRoute = route; bestCarts = can; }
                    }
                    if (best < 0) continue;
                    carts = Math.Min(carts, bestCarts);
                    _left[best] -= carts;
                    if (_docks[best].Def.IsStorage) _docks[best].Stock = Math.Max(0f, _docks[best].Stock - carts * balance.CartLoad);
                    shop.OnOrder += carts * balance.CartLoad;
                    Trips.Spawn(sim, VisitorState.FreightCohort, _docks[best], shop, TripPurpose.ToDeliver, carts, bestRoute.Legs);
                }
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
            float load = b.Count * sim.Balance.CartLoad;
            RoomState shop = sim.FindRoom(b.DestinationRoomId);
            if (shop != null) shop.OnOrder = Math.Max(0f, shop.OnOrder - load);
            // Goods taken out of a storage room go back onto its shelves. Goods from a dock go back outside.
            RoomState from = sim.FindRoom(b.OriginRoomId);
            if (from != null && from.Def.IsStorage) from.Stock = Math.Min(from.Def.StockCapacity, from.Stock + load);
        }
    }
}
