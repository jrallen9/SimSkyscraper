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
            Collect(sim);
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
                    if (!store && !def.UsesGoods) continue;
                    if (!store && def.GoodsPerVisit > 0f && shop.Occupancy != OccupancyState.Occupied) continue;
                    float held = shop.Stock + shop.OnOrder;
                    if (held >= balance.ReorderShare * def.StockCapacity) continue;
                    int carts = (int)((def.StockCapacity - held) / balance.CartLoad);
                    if (carts <= 0) continue;

                    // A shelf in the tower with carts and goods to spare comes first, because its goods are cheaper than those from outside
                    // (Formulas.md 47); among shelves, and among docks and lobbies, the nearest by route. A storage room is a source only for shops.
                    int best = -1, bestCarts = 0;
                    bool bestInside = false;
                    RouteEntry bestRoute = null;
                    for (int d = 0; d < _docks.Count; d++)
                    {
                        if (_left[d] <= 0 || _docks[d] == shop) continue;
                        int can = _left[d];
                        bool inside = _docks[d].Def.StockCapacity > 0f;
                        if (bestInside && !inside) continue;
                        if (inside)
                        {
                            // A shelf only supplies a shelf of the same kind of goods (Formulas.md 43); a dock or lobby brings any kind in from outside.
                            if (_docks[d].Def.StockKind != def.StockKind || _docks[d].Def.UsesGoods) continue;
                            if (store && _docks[d].Def.IsStorage) continue;
                            can = Math.Min(can, (int)(_docks[d].Stock / balance.CartLoad));
                            if (can <= 0) continue;
                        }
                        RouteEntry route = sim.FreightRoutes.Get(_docks[d], shop);
                        if (!route.Found) continue;
                        if (bestRoute == null || (inside && !bestInside) || route.Cost < bestRoute.Cost) { best = d; bestRoute = route; bestCarts = can; bestInside = inside; }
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
            OrderInputs(sim);
            Export(sim);
        }

        /// <summary>
        /// Makers order their inputs (Formulas.md 44 and 84), after the shops and storage rooms. A shelf of that kind in the tower with
        /// goods and carts to spare comes first (the fabricator bay's parts), the nearest by freight route; otherwise the goods come from
        /// outside through the dock or lobby nearest by freight route with carts left this hour.
        /// </summary>
        private void OrderInputs(TowerSim sim)
        {
            BalanceDef balance = sim.Balance;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState maker = rooms[i];
                RoomDef def = maker.Def;
                if (!def.NeedsInput || !maker.HasAccess || maker.Occupancy != OccupancyState.Occupied) continue;
                for (int slot = 0; slot < def.InputCount; slot++)
                {
                    float capacity = def.InputCapacityOf(slot);
                    GoodsKind kind = def.InputKindOf(slot);
                    float held = maker.InputStockOf(slot) + maker.InputOnOrderOf(slot);
                    if (held >= balance.ReorderShare * capacity) continue;
                    int carts = (int)((capacity - held) / balance.CartLoad);
                    if (carts <= 0) continue;
                    int best = -1, bestCarts = 0;
                    bool bestInside = false;
                    RouteEntry bestRoute = null;
                    for (int d = 0; d < _docks.Count; d++)
                    {
                        if (_left[d] <= 0 || _docks[d] == maker) continue;
                        int can = _left[d];
                        bool inside = _docks[d].Def.StockCapacity > 0f;
                        if (bestInside && !inside) continue;
                        if (inside)
                        {
                            if (_docks[d].Def.StockKind != kind || _docks[d].Def.UsesGoods || !_docks[d].Def.IsProducer) continue;
                            can = Math.Min(can, (int)(_docks[d].Stock / balance.CartLoad));
                            if (can <= 0) continue;
                        }
                        RouteEntry route = sim.FreightRoutes.Get(_docks[d], maker);
                        if (!route.Found) continue;
                        if (bestRoute == null || (inside && !bestInside) || route.Cost < bestRoute.Cost) { best = d; bestRoute = route; bestCarts = can; bestInside = inside; }
                    }
                    if (best < 0) continue;
                    carts = Math.Min(carts, bestCarts);
                    _left[best] -= carts;
                    RoomState from = _docks[best];
                    float load = carts * balance.CartLoad, insideShare = 0f;
                    if (bestInside)
                    {
                        insideShare = from.Stock > 0f ? SimMath.Clamp01(from.StockInside / from.Stock) : 0f;
                        from.TakeStock(load);
                    }
                    else sim.State.Economy.Goods.Bought += load;
                    maker.AddInputOnOrder(slot, load);
                    Trips.Spawn(sim, VisitorState.FreightCohort, from, maker, TripPurpose.ToDeliver, carts, bestRoute.Legs, insideShare, false, false, true, slot);
                }
            }
        }

        /// <summary>
        /// A maker sends out what the tower did not take (Formulas.md 43): whole carts of what is on its shelf above ExportAboveShare,
        /// with the carts it has left this hour, to the nearest dock or lobby by freight route. No route, no export.
        /// </summary>
        private void Export(TowerSim sim)
        {
            BalanceDef balance = sim.Balance;
            for (int d = 0; d < _docks.Count; d++)
            {
                RoomState maker = _docks[d];
                if (!maker.Def.ExportsSurplus || !maker.Def.IsProducer || _left[d] <= 0) continue;
                int carts = Math.Min(_left[d], (int)((maker.Stock - balance.ExportAboveShare * maker.Def.StockCapacity) / balance.CartLoad));
                if (carts <= 0) continue;
                RoomState dock = NearestDock(sim, maker);
                if (dock == null) continue;
                RouteEntry route = sim.FreightRoutes.Get(maker, dock);
                if (!route.Found) continue;
                _left[d] -= carts;
                float load = carts * balance.CartLoad;
                float insideShare = maker.Stock > 0f ? SimMath.Clamp01(maker.StockInside / maker.Stock) : 0f;
                maker.TakeStock(load);
                Trips.Spawn(sim, VisitorState.FreightCohort, maker, dock, TripPurpose.ToDeliver, carts, route.Legs, insideShare, false, true);
            }
        }

        private readonly List<RoomState> _sanitation = new List<RoomState>();
        private int[] _cartsLeft = new int[0];

        /// <summary>
        /// Sanitation rooms send carts for waste (Formulas.md 42). Each hour every shop or storage room with at least half a cart of
        /// waste not yet called for gets carts from the sanitation room nearest by freight route that has any left. The porters walk
        /// and ride there and back like any others; what they bring back is dealt with in the tower.
        /// </summary>
        private void Collect(TowerSim sim)
        {
            BalanceDef balance = sim.Balance;
            List<RoomState> rooms = sim.State.Rooms;
            _sanitation.Clear();
            for (int i = 0; i < rooms.Count; i++)
                if (rooms[i].Def.IsSanitation && rooms[i].HasAccess) _sanitation.Add(rooms[i]);
            if (_sanitation.Count == 0) return;
            if (_cartsLeft.Length < _sanitation.Count) _cartsLeft = new int[_sanitation.Count];
            // Short of power it sends fewer carts in proportion, and always at least one.
            for (int s = 0; s < _sanitation.Count; s++)
                _cartsLeft[s] = Math.Max(1, (int)(_sanitation[s].Def.WasteCartsPerHour * sim.State.Economy.Utilities.RatioFor(_sanitation[s].Def, _sanitation[s].Floor, balance)));
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                if (room.Def.StockCapacity <= 0f || room.Def.IsProducer || !room.HasAccess) continue;
                float waiting = room.Waste - room.WasteOnCall;
                if (waiting < 0.5f * balance.CartLoad) continue;
                int carts = (int)Math.Ceiling(waiting / balance.CartLoad);
                int best = -1;
                RouteEntry bestRoute = null;
                for (int s = 0; s < _sanitation.Count; s++)
                {
                    if (_cartsLeft[s] <= 0) continue;
                    RouteEntry route = sim.FreightRoutes.Get(_sanitation[s], room);
                    if (!route.Found) continue;
                    if (bestRoute == null || route.Cost < bestRoute.Cost) { best = s; bestRoute = route; }
                }
                if (best < 0) continue;
                carts = Math.Min(carts, _cartsLeft[best]);
                _cartsLeft[best] -= carts;
                room.WasteOnCall += carts * balance.CartLoad;
                Trips.Spawn(sim, VisitorState.FreightCohort, _sanitation[best], room, TripPurpose.ToDeliver, carts, bestRoute.Legs, 0f, true);
            }
        }

        /// <summary>Waste leaves the tower's rooms for good: through a sanitation room free, through a dock or the lobby at the disposal fee.</summary>
        private static void Dispose(TowerSim sim, RoomState place, float units)
        {
            if (units <= 0f) return;
            sim.State.Economy.Goods.WasteHauled += units;
            if (place == null || !place.Def.IsSanitation)
                sim.Post(LedgerCategory.WasteDisposal, -SimMath.RoundMoney(units * (double)sim.Balance.WasteDisposalFee));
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
                if (def.GoodsPerHour > 0f && room.HasAccess && room.Stock > 0f)
                {
                    // A facility uses goods by the hour (a clinic's devices), and what it uses leaves waste like any other.
                    // A kitchen uses food in step with the meals it cooks (Formulas.md 51): GoodsPerHour is its use at full capacity.
                    float rate = def.IsKitchen ? def.GoodsPerHour * SimMath.Clamp01(room.MealsYesterday / def.MealsPerDay) : def.GoodsPerHour;
                    float used = Math.Min(room.Stock, rate);
                    room.TakeStock(used);
                    float waste = used * sim.Balance.WastePerUnit * sim.WasteFactor;
                    room.Waste += waste;
                    books.Used += used;
                    books.WasteMade += waste;
                }
                if (def.IsProducer && room.HasAccess)
                {
                    // Short of power or water it makes less in proportion (Formulas.md 39). A tenant maker makes in proportion to its staff (Formulas.md 43).
                    bool tenant = def.RevenuePerStaff > 0;
                    float staff = tenant ? (room.Occupancy == OccupancyState.Occupied && def.JobSlots > 0 ? SimMath.Clamp01(room.Headcount / (float)def.JobSlots) : 0f) : 1f;
                    float could = def.ProducePerHour * staff * sim.State.Economy.Utilities.RatioFor(def, room.Floor, sim.Balance);
                    // A tenant maker slows as unsold goods fill its shelf and halts when it is full (the owner's ruling of 25 December 2026).
                    float made = Math.Min(could * (tenant ? room.ShelfRoomFactor(sim.Balance) : 1f), def.StockCapacity - room.Stock);
                    // A maker that needs an input makes only what its input shelf allows, and uses the input up (Formulas.md 44).
                    // Two inputs (Formulas.md 84): the scarcer one sets the pace, and both are used in step.
                    if (def.NeedsInput)
                    {
                        for (int slot = 0; slot < def.InputCount; slot++) made = Math.Min(made, room.InputStockOf(slot) / def.InputPerUnitOf(slot));
                        if (made > 0f)
                            for (int slot = 0; slot < def.InputCount; slot++)
                            {
                                float input = Math.Min(room.InputStockOf(slot), made * def.InputPerUnitOf(slot));
                                room.AddInputStock(slot, -input);
                                books.Used += input;
                            }
                    }
                    if (tenant) { room.CouldMakeToday += could; room.MadeToday += Math.Max(0f, made); }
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
            float inputs = room.InputStock + room.InputStock2;
            books.Spoiled += inputs;
            books.WasteMade += inputs;
            books.WasteHauled += room.Stock + room.Waste + inputs;
            room.InputStock = 0f; room.InputOnOrder = 0f;
            room.InputStock2 = 0f; room.InputOnOrder2 = 0f;
            room.Stock = 0f; room.StockInside = 0f; room.Waste = 0f; room.WasteOnCall = 0f;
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
            if (b.Collecting && !b.Returning && place.Id == b.DestinationRoomId)
            {
                // Collection carts: load what waste is there and take it back to the sanitation room.
                place.WasteOnCall = Math.Max(0f, place.WasteOnCall - load);
                float fetched = Math.Min(place.Waste, load);
                place.Waste -= fetched;
                b.Waste = fetched;
                b.Returning = true;
                Trips.Replan(sim, b);
                return;
            }
            if (b.ForInput && !b.Returning && place.Id == b.DestinationRoomId && place.Def.NeedsInput)
            {
                // An input for a maker: onto the input shelf it was ordered for. The maker pays the tower's price for the part made in the
                // tower and today's outside price for the rest; what the tower's own bay made comes to the tower (Formulas.md 84).
                int slot = b.InputSlot == 1 && place.Def.NeedsInput2 ? 1 : 0;
                GoodsKind inputKind = place.Def.InputKindOf(slot);
                place.AddInputOnOrder(slot, -load);
                float fits = Math.Min(load, Math.Max(0f, place.Def.InputCapacityOf(slot) - place.InputStockOf(slot)));
                place.AddInputStock(slot, fits);
                WriteOff(sim, place, load - fits);
                long insidePaid = SimMath.RoundMoney(load * (double)b.InsideShare * balance.InsidePrice(inputKind));
                long outsidePaid = SimMath.RoundMoney(load * (1.0 - b.InsideShare) * balance.OutsidePrice(inputKind) * Math.Max(0.0, 1.0 + balance.OutsidePriceCycleGain * OutsideCycleModel.Today(sim)));
                place.GoodsCostToday += insidePaid + outsidePaid;
                if (insidePaid != 0 && GoodsKinds.TowerOwned(inputKind)) sim.Post(LedgerCategory.GoodsSales, insidePaid);
                b.Returning = true;
                Trips.Replan(sim, b);
                return;
            }
            if (b.Exporting && !b.Returning && place.Def.FreightPerHour > 0 && place.Def.StockCapacity <= 0f)
            {
                // At a dock or the lobby the goods leave the tower, and the tower earns its handling fee at today's outside price.
                books.Exported += load;
                RoomState maker = sim.FindRoom(b.OriginRoomId);
                if (maker != null) maker.ExportedToday += load;
                float feeMult = maker != null && maker.Def.ExportFeeMult > 0f ? maker.Def.ExportFeeMult : 1f;
                sim.Post(LedgerCategory.ExportFees, SimMath.RoundMoney(load * (double)balance.ExportFeePerUnit * feeMult * (1.0 + place.Def.ExportFeeBonus) * Math.Max(0.0, 1.0 + balance.ExportCycleGain * OutsideCycleModel.Today(sim))));
                b.Count = 0;
                return;
            }
            if (!b.Returning && place.Id == b.DestinationRoomId && place.Def.StockCapacity > 0f)
            {
                place.OnOrder = Math.Max(0f, place.OnOrder - load);
                Shelve(sim, place, load, b.InsideShare);
                if (place.Def.UsesGoods)
                {
                    // Whoever uses the goods pays for what arrived: the cheaper inside price for the part made in the tower, today's outside price for the rest.
                    GoodsKind kind = place.Def.StockKind;
                    double cycle = Math.Max(0.0, 1.0 + balance.OutsidePriceCycleGain * OutsideCycleModel.Today(sim));
                    long inside = SimMath.RoundMoney(load * (double)b.InsideShare * balance.InsidePrice(kind));
                    long outside = SimMath.RoundMoney(load * (1.0 - b.InsideShare) * balance.OutsidePrice(kind) * cycle);
                    place.GoodsCostToday += inside + outside;
                    // Food and general goods made in the tower are the tower's own (the growing bay), so that money comes to the tower. Devices are a tenant's, so it does not.
                    if (GoodsKinds.TowerOwned(kind)) sim.Post(LedgerCategory.GoodsSales, inside);
                    // A facility is the tower's own room: the tower pays its supplies.
                    if (place.Def.GoodsPerVisit <= 0f) sim.Post(LedgerCategory.FacilitySupplies, -(inside + outside));
                }
                // Waste goes out on the empty carts, to the nearest dock or lobby.
                float take = Math.Min(Math.Max(0f, place.Waste - place.WasteOnCall), load);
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
                if (place.Def.StockCapacity > 0f && !place.Def.IsProducer) place.Waste += b.Waste; else Dispose(sim, place, b.Waste);
                b.Waste = 0f;
            }
            b.Count = 0; // removed by the transport system's sweep
        }

        /// <summary>A load that will not reach its shop: back onto the shelves it came from, or back outside.</summary>
        private static void Undeliver(TowerSim sim, BatchState b)
        {
            float load = b.Count * sim.Balance.CartLoad;
            if (b.Collecting)
            {
                // Collection carts that will not get there: the waste they were sent for is free to be called for again.
                RoomState dirty = sim.FindRoom(b.DestinationRoomId);
                if (dirty != null) dirty.WasteOnCall = Math.Max(0f, dirty.WasteOnCall - load);
                return;
            }
            if (b.ForInput)
            {
                // An input that will not arrive goes back to the shelf it came from, or back outside, and the maker can order again.
                RoomState maker = sim.FindRoom(b.DestinationRoomId);
                if (maker != null) maker.AddInputOnOrder(b.InputSlot, -load);
                RoomState source = sim.FindRoom(b.OriginRoomId);
                if (source != null && source.Def.StockCapacity > 0f) Shelve(sim, source, load, b.InsideShare);
                else if (b.InsideShare > 0f)
                {
                    sim.State.Economy.Goods.Spoiled += load;
                    sim.State.Economy.Goods.WasteMade += load;
                    sim.State.Economy.Goods.WasteHauled += load;
                }
                else sim.State.Economy.Goods.Bought -= load;
                return;
            }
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
