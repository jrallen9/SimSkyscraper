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
    /// Goods are made, spoil, are paid for and leave waste as in Formulas.md 37, and every unit is counted in the goods ledger.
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
            MakeAndSpoil(sim);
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
                    if (def.IsProducer) continue;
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
                        if (_docks[d].Def.StockCapacity > 0f)
                        {
                            if (store && _docks[d].Def.IsStorage) continue;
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
                    RoomState from = _docks[best];
                    float load = carts * balance.CartLoad, insideShare = 0f;
                    if (from.Def.StockCapacity > 0f)
                    {
                        insideShare = from.Stock > 0f ? SimMath.Clamp01(from.StockInside / from.Stock) : 0f;
                        from.TakeStock(load);
                    }
                    else sim.State.Economy.Goods.Bought += load;
                    shop.OnOrder += load;
                    Trips.Spawn(sim, VisitorState.FreightCohort, from, shop, TripPurpose.ToDeliver, carts, bestRoute.Legs, insideShare);
                }
            }
        }

        /// <summary>Each hour: rooms that make goods add to their stock, and a share of every shelf spoils into waste (Formulas.md 37).</summary>
        private static void MakeAndSpoil(TowerSim sim)
        {
            List<RoomState> rooms = sim.State.Rooms;
            GoodsLedger books = sim.State.Economy.Goods;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                RoomDef def = room.Def;
                if (def.StockCapacity <= 0f) continue;
                if (def.SpoilPerDay > 0f && room.Stock > 0f)
                {
                    float spoiled = room.Stock * def.SpoilPerDay / GameClock.HoursPerDay;
                    room.TakeStock(spoiled);
                    WriteOff(sim, room, spoiled);
                }
                if (def.IsProducer && room.HasAccess)
                {
                    // Short of power or water it makes less in proportion (Formulas.md 39).
                    float made = Math.Min(def.ProducePerHour * sim.State.Economy.Utilities.RatioFor(def, room.Floor, sim.Balance), def.StockCapacity - room.Stock);
                    if (made > 0f) { room.Stock += made; room.StockInside += made; books.Made += made; }
                }
            }
        }

        /// <summary>Goods that spoiled or did not fit become waste in the room.</summary>
        private static void WriteOff(TowerSim sim, RoomState room, float units)
        {
            if (units <= 0f) return;
            GoodsLedger books = sim.State.Economy.Goods;
            books.Spoiled += units;
            books.WasteMade += units;
            // A room that makes goods composts its own spoilage; anywhere else it waits for the carts.
            if (room.Def.IsProducer) books.WasteHauled += units; else room.Waste += units;
        }

        /// <summary>Puts a load on a room's shelves; what does not fit is written off.</summary>
        private static void Shelve(TowerSim sim, RoomState room, float load, float insideShare)
        {
            float fits = Math.Min(load, Math.Max(0f, room.Def.StockCapacity - room.Stock));
            room.Stock += fits;
            room.StockInside = Math.Min(room.Stock, room.StockInside + fits * insideShare);
            WriteOff(sim, room, load - fits);
        }

        /// <summary>A room is removed: its goods are lost and its waste goes out with the rubble.</summary>
        public static void RoomRemoved(TowerSim sim, RoomState room)
        {
            GoodsLedger books = sim.State.Economy.Goods;
            books.Spoiled += room.Stock;
            books.WasteMade += room.Stock;
            books.WasteHauled += room.Stock + room.Waste;
            room.Stock = 0f; room.StockInside = 0f; room.Waste = 0f;
        }

        /// <summary>The nearest dock or lobby by freight route from a room, or null.</summary>
        private static RoomState NearestDock(TowerSim sim, RoomState from)
        {
            List<RoomState> rooms = sim.State.Rooms;
            RoomState best = null;
            float bestCost = 0f;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState r = rooms[i];
                if (r.Def.FreightPerHour <= 0 || r.Def.StockCapacity > 0f || !r.HasAccess) continue;
                RouteEntry route = sim.FreightRoutes.Get(from, r);
                if (!route.Found) continue;
                if (best == null || route.Cost < bestCost) { best = r; bestCost = route.Cost; }
            }
            return best;
        }

        /// <summary>Porters reached a room: the shop or storage room (the goods go on the shelves, the waste goes on the carts and they head for a dock) or, on the way back, where they were going (they leave, or put the waste down in a storage room).</summary>
        public static void Arrive(TowerSim sim, BatchState b, RoomState place)
        {
            BalanceDef balance = sim.Balance;
            GoodsLedger books = sim.State.Economy.Goods;
            float load = b.Count * balance.CartLoad;
            if (!b.Returning && place.Id == b.DestinationRoomId && place.Def.StockCapacity > 0f)
            {
                place.OnOrder = Math.Max(0f, place.OnOrder - load);
                Shelve(sim, place, load, b.InsideShare);
                if (place.Def.GoodsPerVisit > 0f)
                {
                    // The shop pays for what arrived: the tower for goods made here, the outside for the rest at today's outside price.
                    double outsidePrice = balance.GoodsOutsidePrice * Math.Max(0.0, 1.0 + balance.OutsidePriceCycleGain * OutsideCycleModel.Today(sim));
                    long toTower = SimMath.RoundMoney(load * (double)b.InsideShare * balance.GoodsInsidePrice);
                    place.GoodsCostToday += toTower + SimMath.RoundMoney(load * (1.0 - b.InsideShare) * outsidePrice);
                    sim.Post(LedgerCategory.GoodsSales, toTower);
                }
                // Waste goes out on the empty carts, to the nearest dock or lobby.
                float take = Math.Min(place.Waste, load);
                if (take > 0f)
                {
                    RoomState dock = NearestDock(sim, place);
                    if (dock != null)
                    {
                        place.Waste -= take;
                        b.Waste = take;
                        b.OriginRoomId = dock.Id;
                    }
                }
                b.Returning = true;
                Trips.Replan(sim, b);
                return;
            }
            if (!b.Returning) Undeliver(sim, b);
            if (b.Waste > 0f)
            {
                // Put down in a room that holds goods, the waste waits there for the next carts; anywhere else it has left the tower.
                if (place.Def.StockCapacity > 0f && !place.Def.IsProducer) place.Waste += b.Waste; else books.WasteHauled += b.Waste;
                b.Waste = 0f;
            }
            b.Count = 0; // removed by the transport system's sweep
        }

        /// <summary>A load that will not reach its shop: back onto the shelves it came from, or back outside.</summary>
        private static void Undeliver(TowerSim sim, BatchState b)
        {
            float load = b.Count * sim.Balance.CartLoad;
            RoomState shop = sim.FindRoom(b.DestinationRoomId);
            if (shop != null) shop.OnOrder = Math.Max(0f, shop.OnOrder - load);
            RoomState from = sim.FindRoom(b.OriginRoomId);
            if (from != null && from.Def.StockCapacity > 0f) Shelve(sim, from, load, b.InsideShare);
            else if (b.InsideShare > 0f)
            {
                // Made in the tower and with nowhere to go back to: lost.
                sim.State.Economy.Goods.Spoiled += load;
                sim.State.Economy.Goods.WasteMade += load;
                sim.State.Economy.Goods.WasteHauled += load;
            }
            else sim.State.Economy.Goods.Bought -= load;
        }

        /// <summary>Porters gave up. On the way out, the goods go back with them, so the shop can order again; on the way back nothing changes.</summary>
        public static void TurnBack(TowerSim sim, BatchState b)
        {
            if (b.Returning) return;
            Undeliver(sim, b);
        }
    }
}
