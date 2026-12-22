using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Tower;

namespace Game.Simulation.Transport
{
    /// <summary>
    /// The passenger transport graph (ADR004). Each transport has, on every floor it serves, a
    /// boarding node (reached on foot) and a landing node (reached by riding). Edges are rides
    /// between a transport's floors and walks between landings and boardings in the same floor
    /// region. Walking distances come from per-floor flood fills, cached until the floor changes.
    /// Derived data: rebuilt on load, never saved.
    /// </summary>
    internal sealed class TransportGraph
    {
        private readonly TowerSim _sim;
        private readonly TowerGrid _grid;

        private readonly List<TransportState> _transports = new List<TransportState>();
        private readonly List<int> _nodeBase = new List<int>();
        private readonly List<int>[] _byFloor;
        private readonly Dictionary<int, int[]>[] _fields;
        private readonly Stack<int[]> _fieldPool = new Stack<int[]>();
        private readonly int[] _queue;
        private int _nodeCount;
        /// <summary>Search states per node: one for each number of stair flights already climbed, 0 up to the limit.</summary>
        private int _levels = 1;
        private readonly List<bool> _groundShut = new List<bool>();
        private bool _anyStairs;
        private bool _limitHit;

        // Search scratch, reused between searches.
        private float[] _cost = new float[0];
        private int[] _prev = new int[0];
        private int[] _stamp = new int[0];
        private bool[] _closed = new bool[0];
        private int _search;
        private float[] _heapCost = new float[64];
        private int[] _heapNode = new int[64];
        private int _heapCount;
        private readonly List<RouteLeg> _reverse = new List<RouteLeg>();

        public readonly HashSet<int> ConnectedRegions = new HashSet<int>();

        public TransportGraph(TowerSim sim)
        {
            _sim = sim;
            _grid = sim.Grid;
            _byFloor = new List<int>[_grid.FloorCount];
            _fields = new Dictionary<int, int[]>[_grid.FloorCount];
            for (int i = 0; i < _grid.FloorCount; i++)
            {
                _byFloor[i] = new List<int>();
                _fields[i] = new Dictionary<int, int[]>();
            }
            _queue = new int[_grid.CellsPerFloor];
        }

        public void InvalidateFloor(int floor)
        {
            Dictionary<int, int[]> fields = _fields[floor - _grid.MinFloor];
            foreach (var pair in fields) _fieldPool.Push(pair.Value);
            fields.Clear();
        }

        /// <summary>Rebuilds the node table from the transports that are open. Cheap: there are few transports.</summary>
        public void RebuildNodes()
        {
            _transports.Clear();
            _nodeBase.Clear();
            for (int i = 0; i < _byFloor.Length; i++) _byFloor[i].Clear();
            _nodeCount = 0;
            _groundShut.Clear();
            _anyStairs = false;
            _levels = Math.Max(0, _sim.Balance.MaxStairFlights) + 1;
            List<TransportState> all = _sim.State.Transports;
            for (int i = 0; i < all.Count; i++)
            {
                TransportState t = all[i];
                if (t.Closing) continue;
                int index = _transports.Count;
                _transports.Add(t);
                _nodeBase.Add(_nodeCount);
                bool shut = !OpensAt(_sim, t, 0);
                _groundShut.Add(shut);
                if (t.Def.Kind == TransportKind.Stairs) _anyStairs = true;
                int floors = t.TopFloor - t.BottomFloor + 1;
                _nodeCount += floors * 2;
                for (int f = t.BottomFloor; f <= t.TopFloor; f++)
                    if ((f != 0 || !shut) && t.Serves(f)) _byFloor[f - _grid.MinFloor].Add(index);
            }
            int states = _nodeCount * _levels;
            if (_cost.Length < states)
            {
                _cost = new float[states];
                _prev = new int[states];
                _stamp = new int[states];
                _closed = new bool[states];
            }
        }

        /// <summary>
        /// Whether a transport lets people on and off at a floor it passes. An elevator opens on the
        /// ground floor only where its shaft stands in an entrance room (a lobby): people from outside
        /// come in through the lobby and board there. Every other stop is open.
        /// </summary>
        public static bool OpensAt(TowerSim sim, TransportState t, int floor)
        {
            if (floor < t.BottomFloor || floor > t.TopFloor || !t.Serves(floor)) return false;
            if (floor != 0 || t.Def.Kind != TransportKind.Elevator) return true;
            TowerGrid grid = sim.Grid;
            int index = grid.Index(t.Column, t.Row, 0);
            if (grid.Kind[index] != CellKind.Room) return false;
            RoomState room;
            return sim.RoomsById.TryGetValue(grid.Owner[index], out room) && room.Def.Category == RoomCategory.Entrance;
        }

        // Node numbering: for transport index ti with k floors, boarding nodes are base .. base+k-1
        // and landing nodes are base+k .. base+2k-1.
        private int BoardNode(int ti, int floor) { return _nodeBase[ti] + floor - _transports[ti].BottomFloor; }
        private int LandNode(int ti, int floor)
        {
            TransportState t = _transports[ti];
            return _nodeBase[ti] + (t.TopFloor - t.BottomFloor + 1) + floor - t.BottomFloor;
        }

        private void Describe(int node, out int ti, out int floor, out bool landing)
        {
            ti = _nodeBase.Count - 1;
            while (_nodeBase[ti] > node) ti--;
            TransportState t = _transports[ti];
            int k = t.TopFloor - t.BottomFloor + 1;
            int local = node - _nodeBase[ti];
            landing = local >= k;
            floor = t.BottomFloor + (landing ? local - k : local);
        }

        /// <summary>Walking distance in cells from one cell to every cell of its floor; -1 where there is no way.</summary>
        public int[] DistanceField(int column, int row, int floor)
        {
            int fi = floor - _grid.MinFloor;
            int local = row * _grid.Columns + column;
            int[] field;
            if (_fields[fi].TryGetValue(local, out field)) return field;
            field = _fieldPool.Count > 0 ? _fieldPool.Pop() : new int[_grid.CellsPerFloor];
            for (int i = 0; i < field.Length; i++) field[i] = -1;
            int start = fi * _grid.CellsPerFloor;
            if (_grid.Plate[start + local])
            {
                int head = 0, tail = 0;
                _queue[tail++] = local;
                field[local] = 0;
                int columns = _grid.Columns, rows = _grid.Rows;
                while (head < tail)
                {
                    int cell = _queue[head++];
                    int c = cell % columns, r = cell / columns, d = field[cell] + 1;
                    if (c > 0 && field[cell - 1] < 0 && _grid.Plate[start + cell - 1]) { field[cell - 1] = d; _queue[tail++] = cell - 1; }
                    if (c < columns - 1 && field[cell + 1] < 0 && _grid.Plate[start + cell + 1]) { field[cell + 1] = d; _queue[tail++] = cell + 1; }
                    if (r > 0 && field[cell - columns] < 0 && _grid.Plate[start + cell - columns]) { field[cell - columns] = d; _queue[tail++] = cell - columns; }
                    if (r < rows - 1 && field[cell + columns] < 0 && _grid.Plate[start + cell + columns]) { field[cell + columns] = d; _queue[tail++] = cell + columns; }
                }
            }
            _fields[fi].Add(local, field);
            return field;
        }

        /// <summary>Routing cost of one ride (Formulas.md section 3), without the transfer penalty.</summary>
        public float RideCost(TransportState t, int fromFloor, int toFloor)
        {
            int n = Math.Abs(toFloor - fromFloor);
            TransportDef def = t.Def;
            if (def.Kind == TransportKind.Stairs)
            {
                float ratio = (float)n / def.ComfortFloors;
                return n * def.TicksPerFloor * (1f + ratio * ratio);
            }
            // A free-flow search prices the ride alone: how far apart two places are, whatever the queues are doing.
            int wait = _freeFlow ? 0 : t.QueueAt(fromFloor, toFloor > fromFloor ? 1 : -1).RoutingWait;
            float expectedStops = 1f + _sim.Balance.ExpectedStopsPerFloor * (n - 1);
            return wait + n / def.FloorsPerTick + def.StopTicks * expectedStops;
        }

        private float WalkCost(int cells) { return cells / _sim.Balance.WalkCellsPerTick; }
        private int WalkTicks(int cells) { return SimMath.CeilToInt(cells / _sim.Balance.WalkCellsPerTick); }

        /// <summary>
        /// Cheapest route between two walkable cells. Fills legs (always starting and ending with a
        /// walk leg, possibly of zero length) and returns false when there is no route.
        /// The two floor sets are what makes cache invalidation exact. walkFloors receives the floors
        /// whose walking edges the search used: a change to the cells of any other floor cannot alter
        /// the result. landFloors receives every floor the search landed on: adding or removing a
        /// transport on any other floor cannot alter the result.
        /// People choose in this order (Formulas.md section 3): a route by stairs alone of no more
        /// than MaxStairFlights flights; otherwise the cheapest route that climbs no more than that
        /// many flights in all; otherwise, so that nobody is stranded in a tower without elevators,
        /// the cheapest route of any kind. A limit of 0 turns the preference off.
        /// </summary>
        public bool FindFreeFlow(int sc, int sr, int sf, int tc, int tr, int tf, List<RouteLeg> legs, out float cost, bool[] walkFloors, bool[] landFloors)
        {
            bool usesWaits;
            _freeFlow = true;
            try { return Find(sc, sr, sf, tc, tr, tf, legs, out cost, walkFloors, landFloors, out usesWaits); }
            finally { _freeFlow = false; }
        }

        private bool _freeFlow;

        public bool Find(int sc, int sr, int sf, int tc, int tr, int tf, List<RouteLeg> legs, out float cost, bool[] walkFloors, bool[] landFloors, out bool usesWaits)
        {
            legs.Clear();
            cost = 0f;
            usesWaits = false;
            int minFloor = _grid.MinFloor;
            if (walkFloors != null)
            {
                Array.Clear(walkFloors, 0, walkFloors.Length);
                Array.Clear(landFloors, 0, landFloors.Length);
                walkFloors[sf - minFloor] = true;
                landFloors[sf - minFloor] = true;
            }
            if (_levels > 1)
            {
                if (_anyStairs && Search(true, true, sc, sr, sf, tc, tr, tf, legs, out cost, walkFloors, landFloors, out usesWaits)) return true;
                if (Search(false, true, sc, sr, sf, tc, tr, tf, legs, out cost, walkFloors, landFloors, out usesWaits)) return true;
                if (!_limitHit) return false; // the limit turned nothing away, so a search without it finds nothing more
            }
            return Search(false, false, sc, sr, sf, tc, tr, tf, legs, out cost, walkFloors, landFloors, out usesWaits);
        }

        /// <summary>
        /// One cheapest-route search. A search state is a node together with the number of stair
        /// flights climbed so far, so the flight limit can be kept. The floor sets are added to, never cleared.
        /// </summary>
        private bool Search(bool stairsOnly, bool limited, int sc, int sr, int sf, int tc, int tr, int tf, List<RouteLeg> legs, out float cost, bool[] walkFloors, bool[] landFloors, out bool usesWaits)
        {
            legs.Clear();
            cost = 0f;
            usesWaits = false;
            _limitHit = false;
            int minFloor = _grid.MinFloor;
            int levels = _levels, maxFlights = _levels - 1;
            float penalty = _sim.Balance.TransferPenalty;
            int columns = _grid.Columns;
            int targetLocal = tr * columns + tc;
            int[] sourceField = DistanceField(sc, sr, sf);

            // Costs inside the search carry one transfer penalty per ride; one is taken off at the end.
            float best = float.PositiveInfinity;
            int bestLand = -1;
            bool direct = false;
            if (sf == tf && sourceField[targetLocal] >= 0)
            {
                best = WalkCost(sourceField[targetLocal]) + penalty;
                direct = true;
            }

            _search++;
            _heapCount = 0;
            List<int> here = _byFloor[sf - minFloor];
            for (int i = 0; i < here.Count; i++)
            {
                TransportState t = _transports[here[i]];
                if (stairsOnly && t.Def.Kind != TransportKind.Stairs) continue;
                int d = sourceField[t.Row * columns + t.Column];
                if (d >= 0) Relax(BoardNode(here[i], sf) * levels, WalkCost(d) + penalty, -1);
            }

            while (_heapCount > 0)
            {
                float nodeCost = _heapCost[0];
                int state = _heapNode[0];
                HeapPop();
                if (_closed[state]) continue;
                if (nodeCost >= best) break;
                _closed[state] = true;
                int node = state / levels, flights = state % levels;
                int ti, floor; bool landing;
                Describe(node, out ti, out floor, out landing);
                TransportState t = _transports[ti];
                if (!landing)
                {
                    bool stairs = t.Def.Kind == TransportKind.Stairs;
                    if (!stairs) usesWaits = true;
                    for (int f = t.BottomFloor; f <= t.TopFloor; f++)
                    {
                        if (f == floor || (f == 0 && _groundShut[ti]) || !t.Serves(f)) continue;
                        int after = flights;
                        if (stairs && limited)
                        {
                            after += Math.Abs(f - floor);
                            if (after > maxFlights) { _limitHit = true; continue; }
                        }
                        Relax(LandNode(ti, f) * levels + after, nodeCost + RideCost(t, floor, f), state);
                    }
                }
                else
                {
                    List<int> others = _byFloor[floor - minFloor];
                    if (walkFloors != null)
                    {
                        landFloors[floor - minFloor] = true;
                        // With no other transport here and the target elsewhere, this landing has no walking edge to use.
                        if (others.Count > 1 || floor == tf) walkFloors[floor - minFloor] = true;
                    }
                    int[] field = DistanceField(t.Column, t.Row, floor);
                    if (floor == tf && field[targetLocal] >= 0)
                    {
                        float total = nodeCost + WalkCost(field[targetLocal]);
                        if (total < best) { best = total; bestLand = state; direct = false; }
                    }
                    bool fromStairs = t.Def.Kind == TransportKind.Stairs;
                    for (int i = 0; i < others.Count; i++)
                    {
                        if (others[i] == ti) continue;
                        TransportState o = _transports[others[i]];
                        bool toStairs = o.Def.Kind == TransportKind.Stairs;
                        if (stairsOnly && !toStairs) continue;
                        int d = field[o.Row * columns + o.Column];
                        if (d < 0) continue;
                        // Flights that meet on one landing are a stairwell: carrying on up is not a change of transport.
                        float change = fromStairs && toStairs && d == 0 ? 0f : penalty;
                        Relax(BoardNode(others[i], floor) * levels + flights, nodeCost + WalkCost(d) + change, state);
                    }
                }
            }

            if (float.IsPositiveInfinity(best)) return false;
            cost = best - penalty;
            if (direct)
            {
                legs.Add(new RouteLeg { Kind = LegKind.Walk, FromFloor = sf, ToFloor = tf, ToColumn = tc, ToRow = tr, Ticks = WalkTicks(sourceField[targetLocal]) });
                return true;
            }

            // Walk back from the last landing to the source, then reverse.
            _reverse.Clear();
            {
                int ti, floor; bool landing;
                Describe(bestLand / levels, out ti, out floor, out landing);
                TransportState t = _transports[ti];
                int d = DistanceField(t.Column, t.Row, floor)[targetLocal];
                _reverse.Add(new RouteLeg { Kind = LegKind.Walk, FromFloor = tf, ToFloor = tf, ToColumn = tc, ToRow = tr, Ticks = WalkTicks(d) });
            }
            int at = bestLand;
            while (at >= 0)
            {
                int ti, floor; bool landing;
                Describe(at / levels, out ti, out floor, out landing);
                TransportState t = _transports[ti];
                int from = _prev[at];
                if (landing)
                {
                    int fti, fromFloor; bool unused;
                    Describe(from / levels, out fti, out fromFloor, out unused);
                    _reverse.Add(new RouteLeg { Kind = LegKind.Ride, TransportId = t.Id, FromFloor = fromFloor, ToFloor = floor, ToColumn = t.Column, ToRow = t.Row });
                }
                else
                {
                    int d;
                    if (from < 0) d = sourceField[t.Row * columns + t.Column];
                    else
                    {
                        int pti, pf; bool unused;
                        Describe(from / levels, out pti, out pf, out unused);
                        TransportState p = _transports[pti];
                        d = DistanceField(p.Column, p.Row, pf)[t.Row * columns + t.Column];
                    }
                    _reverse.Add(new RouteLeg { Kind = LegKind.Walk, FromFloor = floor, ToFloor = floor, ToColumn = t.Column, ToRow = t.Row, Ticks = WalkTicks(d) });
                }
                at = from;
            }
            for (int i = _reverse.Count - 1; i >= 0; i--) legs.Add(_reverse[i]);
            return true;
        }

        private void Relax(int node, float cost, int prev)
        {
            if (_stamp[node] != _search)
            {
                _stamp[node] = _search;
                _closed[node] = false;
                _cost[node] = float.PositiveInfinity;
            }
            if (_closed[node] || cost >= _cost[node]) return;
            _cost[node] = cost;
            _prev[node] = prev;
            HeapPush(cost, node);
        }

        private static bool Less(float costA, int nodeA, float costB, int nodeB)
        {
            return costA < costB || (costA == costB && nodeA < nodeB);
        }

        private void HeapPush(float cost, int node)
        {
            if (_heapCount == _heapCost.Length)
            {
                Array.Resize(ref _heapCost, _heapCount * 2);
                Array.Resize(ref _heapNode, _heapCount * 2);
            }
            int i = _heapCount++;
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (!Less(cost, node, _heapCost[parent], _heapNode[parent])) break;
                _heapCost[i] = _heapCost[parent];
                _heapNode[i] = _heapNode[parent];
                i = parent;
            }
            _heapCost[i] = cost;
            _heapNode[i] = node;
        }

        private void HeapPop()
        {
            _heapCount--;
            if (_heapCount == 0) return;
            float cost = _heapCost[_heapCount];
            int node = _heapNode[_heapCount];
            int i = 0;
            while (true)
            {
                int child = i * 2 + 1;
                if (child >= _heapCount) break;
                if (child + 1 < _heapCount && Less(_heapCost[child + 1], _heapNode[child + 1], _heapCost[child], _heapNode[child])) child++;
                if (!Less(_heapCost[child], _heapNode[child], cost, node)) break;
                _heapCost[i] = _heapCost[child];
                _heapNode[i] = _heapNode[child];
                i = child;
            }
            _heapCost[i] = cost;
            _heapNode[i] = node;
        }
    }

    internal sealed class RouteEntry
    {
        public readonly List<RouteLeg> Legs = new List<RouteLeg>();
        public float Cost;
        public bool Found;
        public bool[] WalkFloors;
        public bool[] LandFloors;
        public bool UsesWaits;
        public int WaitVersion;
        public bool Valid;
    }

    /// <summary>
    /// Room-to-room routes, computed on demand and cached. An entry is dropped only when the cells
    /// of a floor its search walked on change, when a transport is added to or removed from a floor
    /// its search landed on, or when it priced an elevator and the routing wait snapshot has
    /// changed since. Under that rule a cached route always equals a fresh computation, so
    /// the cache does not need saving and a load cannot change behaviour.
    /// </summary>
    internal sealed class RouteCache
    {
        private readonly TowerSim _sim;
        private readonly Dictionary<long, RouteEntry> _entries = new Dictionary<long, RouteEntry>();
        private readonly List<long> _purge = new List<long>();

        public int Computations;
        /// <summary>Bumped whenever any elevator's routing wait snapshot changes.</summary>
        public int WaitVersion;

        private readonly bool _freeFlow;

        /// <summary>freeFlow: routes priced without queue waits. They change only when the tower is rebuilt, never with traffic.</summary>
        public RouteCache(TowerSim sim, bool freeFlow = false) { _sim = sim; _freeFlow = freeFlow; }

        public RouteEntry Get(RoomState from, RoomState to)
        {
            long key = ((long)from.Id << 32) | (uint)to.Id;
            RouteEntry entry;
            if (!_entries.TryGetValue(key, out entry))
            {
                entry = new RouteEntry { WalkFloors = new bool[_sim.Grid.FloorCount], LandFloors = new bool[_sim.Grid.FloorCount] };
                _entries.Add(key, entry);
            }
            if (entry.Valid && (!entry.UsesWaits || entry.WaitVersion == WaitVersion)) return entry;

            Computations++;
            entry.Valid = true;
            entry.WaitVersion = WaitVersion;
            if (!from.HasAccess || !to.HasAccess)
            {
                // Access depends only on the cells around each room, so only those two floors matter.
                Array.Clear(entry.WalkFloors, 0, entry.WalkFloors.Length);
                Array.Clear(entry.LandFloors, 0, entry.LandFloors.Length);
                entry.WalkFloors[from.Floor - _sim.Grid.MinFloor] = true;
                entry.WalkFloors[to.Floor - _sim.Grid.MinFloor] = true;
                entry.Legs.Clear();
                entry.Found = false;
                entry.UsesWaits = false;
                return entry;
            }
            if (_freeFlow)
            {
                entry.Found = _sim.Graph.FindFreeFlow(from.AccessColumn, from.AccessRow, from.Floor, to.AccessColumn, to.AccessRow, to.Floor,
                    entry.Legs, out entry.Cost, entry.WalkFloors, entry.LandFloors);
                entry.UsesWaits = false;
            }
            else
                entry.Found = _sim.Graph.Find(from.AccessColumn, from.AccessRow, from.Floor, to.AccessColumn, to.AccessRow, to.Floor,
                    entry.Legs, out entry.Cost, entry.WalkFloors, entry.LandFloors, out entry.UsesWaits);
            entry.WalkFloors[to.Floor - _sim.Grid.MinFloor] = true;
            return entry;
        }

        public void InvalidateFloors(bool[] cellsChanged, bool[] transportsChanged)
        {
            foreach (var pair in _entries)
            {
                RouteEntry e = pair.Value;
                if (!e.Valid) continue;
                for (int i = 0; i < cellsChanged.Length; i++)
                    if ((cellsChanged[i] && e.WalkFloors[i]) || (transportsChanged[i] && e.LandFloors[i])) { e.Valid = false; break; }
            }
        }

        public void PurgeRoom(int roomId)
        {
            _purge.Clear();
            foreach (var pair in _entries)
                if ((int)(pair.Key >> 32) == roomId || (int)(pair.Key & 0xFFFFFFFF) == roomId) _purge.Add(pair.Key);
            for (int i = 0; i < _purge.Count; i++) _entries.Remove(_purge[i]);
        }
    }
}
