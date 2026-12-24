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

        private readonly bool _freight;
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

        // Searches in progress, one per starting cell and kind of search, kept so that the next
        // destination from the same start carries on where the last one stopped (see Search).
        private const int ContextCount = 128;
        private readonly SearchContext[] _contexts = new SearchContext[ContextCount];
        private int _states;
        private int _graphVersion;
        private long _useClock;
        private readonly List<RouteLeg> _reverse = new List<RouteLeg>();

        public readonly HashSet<int> ConnectedRegions = new HashSet<int>();

        /// <summary>freight: the graph porters use, which also holds service elevators. People's graph leaves those out (Formulas.md 35).</summary>
        public TransportGraph(TowerSim sim, bool freight = false)
        {
            _freight = freight;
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
            _graphVersion++; // searches in progress hold distance fields of this floor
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
                if (t.Def.ServiceOnly && !_freight) continue; // people may not ride a service elevator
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
            _states = _nodeCount * _levels;
            _graphVersion++;
        }

        /// <summary>
        /// Whether a transport lets people on and off at a floor it passes. An elevator opens on the
        /// ground floor only where its shaft stands in an entrance room (a lobby): people from outside
        /// come in through the lobby and board there. Every other stop is open.
        /// </summary>
        public static bool OpensAt(TowerSim sim, TransportState t, int floor)
        {
            if (floor < t.BottomFloor || floor > t.TopFloor || !t.Serves(floor)) return false;
            // A service elevator opens onto the back corridor on every floor, the ground included.
            if (floor != 0 || t.Def.Kind != TransportKind.Elevator || t.Def.ServiceOnly) return true;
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
            // Porters would rather not take carts into a passenger car: they do when there is no service elevator (Formulas.md 35).
            float reluctance = _freight && !def.ServiceOnly ? _sim.Balance.FreightPassengerCarPenaltyTicks : 0f;
            return wait + n / def.FloorsPerTick + def.StopTicks * expectedStops + reluctance;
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
            // A search expands states in an order that does not depend on the destination; the destination
            // only decides where it stops and which landing it picks. So the search from one starting cell is
            // kept, with the list of states it has expanded so far. A new destination first replays that list,
            // doing only its own bookkeeping, and carries the search further only if it needs to. The route,
            // the cost and the floor sets come out exactly as they would from a search run for it alone.
            legs.Clear();
            cost = 0f;
            usesWaits = false;
            _limitHit = false;
            int minFloor = _grid.MinFloor;
            int levels = _levels;
            float penalty = _sim.Balance.TransferPenalty;
            int columns = _grid.Columns;
            int targetLocal = tr * columns + tc;
            SearchContext ctx = ContextFor(stairsOnly, limited, sc, sr, sf);
            int[] sourceField = ctx.SourceField;

            // Costs inside the search carry one transfer penalty per ride; one is taken off at the end.
            float best = float.PositiveInfinity;
            int bestLand = -1;
            bool direct = false;
            if (sf == tf && sourceField[targetLocal] >= 0)
            {
                best = WalkCost(sourceField[targetLocal]) + penalty;
                direct = true;
            }

            // The kept search is read through its index: only the landings on the destination's floor can improve
            // the route, and everything else a destination needs (which floors were touched, whether a queue was
            // priced) depends only on how far along the list it got. That point is the first entry that costs
            // at least as much as the best route found by then, exactly where reading entry by entry would stop.
            int tfIndex = tf - minFloor;
            int nextLanding = ctx.HeadByFloor[tfIndex];
            int done = 0; // entries before this have been accounted for
            int cutoff;
            while (true)
            {
                int count = ctx.Log.Count;
                int cut = ctx.FirstAtLeast(best, done, count);
                if (nextLanding >= 0 && nextLanding < cut)
                {
                    Expansion e = ctx.Log[nextLanding];
                    done = nextLanding + 1;
                    nextLanding = ctx.NextOnFloor[nextLanding];
                    TransportState landed = _transports[e.Transport];
                    int[] field = DistanceField(landed.Column, landed.Row, e.Floor);
                    if (field[targetLocal] < 0) continue;
                    float total = e.Cost + WalkCost(field[targetLocal]);
                    if (total < best) { best = total; bestLand = e.State; direct = false; }
                    continue;
                }
                if (cut < count) { cutoff = cut; break; }
                // The list is used up and still cheaper than the best route: carry the search on by one state.
                while (ctx.HeapCount > 0 && ctx.Closed[ctx.HeapNode[0]]) ctx.HeapPop();
                if (ctx.HeapCount == 0 || ctx.HeapCost[0] >= best) { cutoff = count; break; }
                Expand(ctx);
                done = count;
                if (nextLanding < 0 && ctx.TailByFloor[tfIndex] == count) nextLanding = count;
            }
            if (ctx.FirstBoard < cutoff) usesWaits = true;
            if (ctx.FirstLimit < cutoff) _limitHit = true;
            if (walkFloors != null)
            {
                int[] firstLand = ctx.FirstLand, firstWalk = ctx.FirstWalk;
                for (int f = 0; f < firstLand.Length; f++)
                {
                    if (firstLand[f] >= cutoff) continue;
                    landFloors[f] = true;
                    // With no other transport here and the target elsewhere, this landing has no walking edge to use.
                    if (firstWalk[f] < cutoff || f == tfIndex) walkFloors[f] = true;
                }
            }
            int[] prev = ctx.Prev;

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
                int from = prev[at];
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

        /// <summary>Drops every search in progress, so the next lookup starts from nothing. For tests that compare the two.</summary>
        internal void ForgetSearches() { _graphVersion++; }

        /// <summary>Takes the cheapest open state of a search, closes it, prices its edges, and records it.</summary>
        private Expansion Expand(SearchContext ctx)
        {
            float nodeCost = ctx.HeapCost[0];
            int state = ctx.HeapNode[0];
            ctx.HeapPop();
            ctx.Closed[state] = true;
            int levels = _levels, maxFlights = _levels - 1;
            float penalty = _sim.Balance.TransferPenalty;
            int columns = _grid.Columns;
            int node = state / levels, flights = state % levels;
            int ti, floor; bool landing;
            Describe(node, out ti, out floor, out landing);
            TransportState t = _transports[ti];
            var e = new Expansion { State = state, Cost = nodeCost, Transport = ti, Floor = floor };
            if (!landing)
            {
                bool stairs = t.Def.Kind == TransportKind.Stairs;
                if (!stairs)
                {
                    e.Flags |= Expansion.ElevatorBoard;
                    if (!ctx.FreeFlow)
                        ctx.Waits.Add(new WaitRead { Transport = t, Floor = floor, Up = t.QueueAt(floor, 1).RoutingWait, Down = t.QueueAt(floor, -1).RoutingWait });
                }
                bool wasFreeFlow = _freeFlow;
                _freeFlow = ctx.FreeFlow;
                for (int f = t.BottomFloor; f <= t.TopFloor; f++)
                {
                    if (f == floor || (f == 0 && _groundShut[ti]) || !t.Serves(f)) continue;
                    int after = flights;
                    if (stairs && ctx.Limited)
                    {
                        after += Math.Abs(f - floor);
                        if (after > maxFlights) { e.Flags |= Expansion.LimitHit; continue; }
                    }
                    ctx.Relax(LandNode(ti, f) * levels + after, nodeCost + RideCost(t, floor, f), state);
                }
                _freeFlow = wasFreeFlow;
            }
            else
            {
                e.Flags |= Expansion.Landing;
                List<int> others = _byFloor[floor - _grid.MinFloor];
                if (others.Count > 1) e.Flags |= Expansion.OthersHere;
                int[] field = DistanceField(t.Column, t.Row, floor);
                bool fromStairs = t.Def.Kind == TransportKind.Stairs;
                for (int i = 0; i < others.Count; i++)
                {
                    if (others[i] == ti) continue;
                    TransportState o = _transports[others[i]];
                    bool toStairs = o.Def.Kind == TransportKind.Stairs;
                    if (ctx.StairsOnly && !toStairs) continue;
                    int d = field[o.Row * columns + o.Column];
                    if (d < 0) continue;
                    // Flights that meet on one landing are a stairwell: carrying on up is not a change of transport.
                    float change = fromStairs && toStairs && d == 0 ? 0f : penalty;
                    ctx.Relax(BoardNode(others[i], floor) * levels + flights, nodeCost + WalkCost(d) + change, state);
                }
            }
            ctx.Append(e, floor - _grid.MinFloor);
            return e;
        }

        /// <summary>
        /// The search in progress from this starting cell, or a fresh one. One is reused only while nothing it
        /// has read has changed: the layout (any rebuild drops them all) and the queue waits it priced.
        /// </summary>
        private SearchContext ContextFor(bool stairsOnly, bool limited, int sc, int sr, int sf)
        {
            int waitVersion = _sim.Routes != null ? _sim.Routes.WaitVersion : 0;
            SearchContext free = null;
            for (int i = 0; i < ContextCount; i++)
            {
                SearchContext c = _contexts[i];
                if (c == null) c = _contexts[i] = new SearchContext();
                bool live = c.InUse && c.GraphVersion == _graphVersion;
                if (live && c.Column == sc && c.Row == sr && c.Floor == sf &&
                    c.StairsOnly == stairsOnly && c.Limited == limited && c.FreeFlow == _freeFlow)
                {
                    bool holds = true;
                    if (c.WaitVersion != waitVersion)
                        for (int w = 0; w < c.Waits.Count; w++)
                            if (!c.Waits[w].StillHolds()) { holds = false; break; }
                    if (holds)
                    {
                        c.WaitVersion = waitVersion;
                        c.LastUsed = ++_useClock;
                        return c;
                    }
                    free = c; // a wait it priced has moved: start it again in the same slot
                    break;
                }
                // Otherwise remember the best slot to take over: a dead one, else the one used longest ago.
                if (!live) c.LastUsed = 0;
                if (free == null || c.LastUsed < free.LastUsed) free = c;
            }

            free.Begin(_states, _grid.FloorCount, _graphVersion, waitVersion, sc, sr, sf, stairsOnly, limited, _freeFlow);
            free.LastUsed = ++_useClock;
            free.SourceField = DistanceField(sc, sr, sf);
            float penalty = _sim.Balance.TransferPenalty;
            int columns = _grid.Columns;
            List<int> here = _byFloor[sf - _grid.MinFloor];
            for (int i = 0; i < here.Count; i++)
            {
                TransportState t = _transports[here[i]];
                if (stairsOnly && t.Def.Kind != TransportKind.Stairs) continue;
                int d = free.SourceField[t.Row * columns + t.Column];
                if (d >= 0) free.Relax(BoardNode(here[i], sf) * _levels, WalkCost(d) + penalty, -1);
            }
            return free;
        }
    }

    /// <summary>One state a route search expanded, with what a destination needs to know about it.</summary>
    internal struct Expansion
    {
        public const int Landing = 1, ElevatorBoard = 2, LimitHit = 4, OthersHere = 8;
        public int State;
        public float Cost;
        public int Transport;
        public int Floor;
        public int Flags;
    }

    /// <summary>An elevator boarding point a route search priced, with the queue waits it saw there.</summary>
    internal struct WaitRead
    {
        public TransportState Transport;
        public int Floor;
        public int Up;
        public int Down;

        public bool StillHolds()
        {
            TransportState t = Transport;
            if (Floor < t.BottomFloor || Floor > t.TopFloor) return false;
            int index = (Floor - t.BottomFloor) * 2;
            if (index + 1 >= t.Queues.Count) return false;
            return t.Queues[index].RoutingWait == Down && t.Queues[index + 1].RoutingWait == Up;
        }
    }

    /// <summary>A route search from one starting cell, kept so later destinations can carry it on.</summary>
    internal sealed class SearchContext
    {
        public bool InUse;
        public int GraphVersion, WaitVersion;
        public int Column, Row, Floor;
        public bool StairsOnly, Limited, FreeFlow;
        public long LastUsed;
        public int[] SourceField;
        public float[] Cost = new float[0];
        public int[] Prev = new int[0];
        public bool[] Closed = new bool[0];
        public float[] HeapCost = new float[64];
        public int[] HeapNode = new int[64];
        public int HeapCount;
        public readonly List<Expansion> Log = new List<Expansion>();
        public readonly List<WaitRead> Waits = new List<WaitRead>();
        // An index over the log, so a destination does not have to read it entry by entry.
        /// <summary>For a landing in the log, the next landing on the same floor, or -1. Same length as the log.</summary>
        public readonly List<int> NextOnFloor = new List<int>();
        /// <summary>By floor: the first and the latest landing in the log, or -1.</summary>
        public int[] HeadByFloor = new int[0], TailByFloor = new int[0];
        /// <summary>By floor: where the first landing is, and the first landing that has another transport to walk to. int.MaxValue if none.</summary>
        public int[] FirstLand = new int[0], FirstWalk = new int[0];
        /// <summary>Where the first elevator boarding is, and the first state stopped by the flight limit.</summary>
        public int FirstBoard, FirstLimit;

        public void Append(Expansion e, int floorIndex)
        {
            int at = Log.Count;
            Log.Add(e);
            NextOnFloor.Add(-1);
            if ((e.Flags & Expansion.ElevatorBoard) != 0 && FirstBoard == int.MaxValue) FirstBoard = at;
            if ((e.Flags & Expansion.LimitHit) != 0 && FirstLimit == int.MaxValue) FirstLimit = at;
            if ((e.Flags & Expansion.Landing) == 0) return;
            if (HeadByFloor[floorIndex] < 0) { HeadByFloor[floorIndex] = at; FirstLand[floorIndex] = at; }
            else NextOnFloor[TailByFloor[floorIndex]] = at;
            TailByFloor[floorIndex] = at;
            if ((e.Flags & Expansion.OthersHere) != 0 && FirstWalk[floorIndex] == int.MaxValue) FirstWalk[floorIndex] = at;
        }

        /// <summary>The first log entry in [from, to) that costs at least this much, or to. Costs never fall along the log.</summary>
        public int FirstAtLeast(float cost, int from, int to)
        {
            int lo = from, hi = to;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (Log[mid].Cost >= cost) hi = mid; else lo = mid + 1;
            }
            return lo;
        }

        public void Begin(int states, int floors, int graphVersion, int waitVersion, int column, int row, int floor, bool stairsOnly, bool limited, bool freeFlow)
        {
            if (Cost.Length < states)
            {
                Cost = new float[states];
                Prev = new int[states];
                Closed = new bool[states];
            }
            for (int i = 0; i < states; i++) Cost[i] = float.PositiveInfinity;
            Array.Clear(Closed, 0, states);
            HeapCount = 0;
            Log.Clear();
            Waits.Clear();
            NextOnFloor.Clear();
            if (HeadByFloor.Length != floors)
            {
                HeadByFloor = new int[floors]; TailByFloor = new int[floors];
                FirstLand = new int[floors]; FirstWalk = new int[floors];
            }
            for (int i = 0; i < floors; i++) { HeadByFloor[i] = -1; TailByFloor[i] = -1; FirstLand[i] = int.MaxValue; FirstWalk[i] = int.MaxValue; }
            FirstBoard = int.MaxValue; FirstLimit = int.MaxValue;
            InUse = true;
            GraphVersion = graphVersion;
            WaitVersion = waitVersion;
            Column = column; Row = row; Floor = floor;
            StairsOnly = stairsOnly; Limited = limited; FreeFlow = freeFlow;
        }

        public void Relax(int state, float cost, int prev)
        {
            if (Closed[state] || cost >= Cost[state]) return;
            Cost[state] = cost;
            Prev[state] = prev;
            HeapPush(cost, state);
        }

        private static bool Less(float costA, int nodeA, float costB, int nodeB)
        {
            return costA < costB || (costA == costB && nodeA < nodeB);
        }

        private void HeapPush(float cost, int node)
        {
            if (HeapCount == HeapCost.Length)
            {
                Array.Resize(ref HeapCost, HeapCount * 2);
                Array.Resize(ref HeapNode, HeapCount * 2);
            }
            int i = HeapCount++;
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (!Less(cost, node, HeapCost[parent], HeapNode[parent])) break;
                HeapCost[i] = HeapCost[parent];
                HeapNode[i] = HeapNode[parent];
                i = parent;
            }
            HeapCost[i] = cost;
            HeapNode[i] = node;
        }

        public void HeapPop()
        {
            HeapCount--;
            if (HeapCount == 0) return;
            float cost = HeapCost[HeapCount];
            int node = HeapNode[HeapCount];
            int i = 0;
            while (true)
            {
                int child = i * 2 + 1;
                if (child >= HeapCount) break;
                if (child + 1 < HeapCount && Less(HeapCost[child + 1], HeapNode[child + 1], HeapCost[child], HeapNode[child])) child++;
                if (!Less(HeapCost[child], HeapNode[child], cost, node)) break;
                HeapCost[i] = HeapCost[child];
                HeapNode[i] = HeapNode[child];
                i = child;
            }
            HeapCost[i] = cost;
            HeapNode[i] = node;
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

        private readonly TransportGraph _graph;

        /// <summary>freeFlow: routes priced without queue waits. They change only when the tower is rebuilt, never with traffic.</summary>
        public RouteCache(TowerSim sim, TransportGraph graph, bool freeFlow = false) { _sim = sim; _graph = graph; _freeFlow = freeFlow; }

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
                entry.Found = _graph.FindFreeFlow(from.AccessColumn, from.AccessRow, from.Floor, to.AccessColumn, to.AccessRow, to.Floor,
                    entry.Legs, out entry.Cost, entry.WalkFloors, entry.LandFloors);
                entry.UsesWaits = false;
            }
            else
                entry.Found = _graph.Find(from.AccessColumn, from.AccessRow, from.Floor, to.AccessColumn, to.AccessRow, to.Floor,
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
