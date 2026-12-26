using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Tower;
using Game.Simulation.Transport;

namespace Game.Simulation.Fields
{
    /// <summary>
    /// Nuisance fields (Formulas.md 4) and the layers built from them. The fields depend only on
    /// where rooms stand, so they are rebuilt when the layout changes and are never saved; a loaded
    /// tower gets the same values as one that never stopped.
    /// </summary>
    internal sealed class FieldSet
    {
        private readonly TowerSim _sim;
        private readonly FieldLayer[] _layers;
        /// <summary>The nuisance of each kind as it is by day and as it is at night (Formulas.md 85). The layers shown are everything, at any hour.</summary>
        private readonly FieldLayer[] _day, _night;
        private long _signature = long.MinValue;
        public readonly ServiceCoverage Services = new ServiceCoverage();
        private readonly List<RoomState> _emitters = new List<RoomState>();

        public FieldSet(TowerSim sim)
        {
            _sim = sim;
            TowerGrid grid = sim.Grid;
            int count = Enum.GetValues(typeof(FieldLayerId)).Length;
            _layers = new FieldLayer[count];
            for (int i = 0; i < count; i++)
                _layers[i] = new FieldLayer((FieldLayerId)i, grid.Columns, grid.MinFloor, grid.FloorCount);
            _day = new FieldLayer[NuisanceKinds.Count];
            _night = new FieldLayer[NuisanceKinds.Count];
            for (int k = 0; k < NuisanceKinds.Count; k++)
            {
                _day[k] = new FieldLayer((FieldLayerId)k, grid.Columns, grid.MinFloor, grid.FloorCount);
                _night[k] = new FieldLayer((FieldLayerId)k, grid.Columns, grid.MinFloor, grid.FloorCount);
            }
        }

        public FieldLayer Layer(FieldLayerId id) { return _layers[(int)id]; }

        private int _seenRoomSet = -1;

        private long Signature()
        {
            // Changes whenever a room that emits or is bothered by nuisance appears, goes or moves.
            long sig = 17;
            List<RoomState> rooms = _sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState r = rooms[i];
                if (!Matters(r.Def)) continue;
                sig = sig * 1000003L + r.Id;
                sig = sig * 1000003L + r.Column * 131 + r.Floor + 1000;
                sig = sig * 1000003L + (r.StretchWidth > 0 ? r.StretchWidth : r.Def.Width);
            }
            return sig;
        }

        private static bool Matters(RoomDef def)
        {
            if (def.Emitters.Count > 0) return true;
            for (int k = 0; k < def.Sensitivity.Length; k++) if (def.Sensitivity[k] > 0f) return true;
            return false;
        }

        /// <summary>Rebuilds the nuisance fields and each room's load if the layout changed since the last call.</summary>
        public void EnsureCurrent()
        {
            // Rooms never move or change width once placed, so an unchanged room set means an unchanged signature.
            if (_seenRoomSet == _sim.RoomSetVersion) return;
            _seenRoomSet = _sim.RoomSetVersion;
            long sig = Signature();
            if (sig == _signature) return;
            _signature = sig;
            Rebuild();
        }

        private void Rebuild()
        {
            BalanceDef balance = _sim.Balance;
            List<RoomState> rooms = _sim.State.Rooms;
            _emitters.Clear();
            for (int i = 0; i < rooms.Count; i++) if (rooms[i].Def.Emitters.Count > 0) _emitters.Add(rooms[i]);

            for (int k = 0; k < NuisanceKinds.Count; k++)
            {
                FieldLayer layer = _layers[k];
                Array.Clear(layer.Values, 0, layer.Values.Length);
                Array.Clear(_day[k].Values, 0, layer.Values.Length);
                Array.Clear(_night[k].Values, 0, layer.Values.Length);
                for (int i = 0; i < layer.Valid.Length; i++) layer.Valid[i] = true;
                float floorWeight = balance.FloorDistanceWeight(k);
                bool any = false;
                for (int e = 0; e < _emitters.Count; e++)
                {
                    RoomState room = _emitters[e];
                    int left = room.Column, right = room.Column + room.Width - 1;
                    List<EmitterDef> defs = room.Def.Emitters;
                    for (int d = 0; d < defs.Count; d++)
                    {
                        EmitterDef em = defs[d];
                        if ((int)em.Kind != k || em.Radius <= 0f || em.Strength <= 0f) continue;
                        any = true;
                        AddEmitter(layer, left, right, room.Floor, em, floorWeight);
                        if (em.Hours != NuisanceHours.Night) AddEmitter(_day[k], left, right, room.Floor, em, floorWeight);
                        if (em.Hours != NuisanceHours.Day) AddEmitter(_night[k], left, right, room.Floor, em, floorWeight);
                    }
                }
                if (!any) continue;
                for (int i = 0; i < layer.Values.Length; i++)
                {
                    layer.Values[i] = SimMath.SoftCap(layer.Values[i]);
                    _day[k].Values[i] = SimMath.SoftCap(_day[k].Values[i]);
                    _night[k].Values[i] = SimMath.SoftCap(_night[k].Values[i]);
                }
            }

            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                RoomDef def = room.Def;
                // Formulas.md 41: each kind bothers by its own sensitivity and the kinds stack, so one loud neighbour counts in full
                // and is not thinned by the kinds that are absent. Formulas.md 85: the day and the night are each worked out so, and
                // what counts is the worse of the two, each by how much this kind of tenant minds that part of the day.
                float mindDay = balance.MindDay(def.Category), mindNight = balance.MindNight(def.Category);
                float sparedDay = 1f, sparedNight = 1f;
                for (int k = 0; k < NuisanceKinds.Count; k++)
                {
                    float day = 0f, night = 0f;
                    for (int c = 0; c < room.Width; c++) { day += _day[k].At(room.Column + c, room.Floor); night += _night[k].At(room.Column + c, room.Floor); }
                    if (room.Width > 0) { day /= room.Width; night /= room.Width; }
                    room.Nuisance[k] = Math.Max(mindDay * day, mindNight * night);
                    sparedDay *= 1f - SimMath.Clamp01(def.Sensitivity[k] * day);
                    sparedNight *= 1f - SimMath.Clamp01(def.Sensitivity[k] * night);
                }
                room.NuisanceLoadDay = SimMath.Clamp01(1f - sparedDay);
                room.NuisanceLoadNight = SimMath.Clamp01(1f - sparedNight);
                room.NuisanceLoad = Math.Max(mindDay * room.NuisanceLoadDay, mindNight * room.NuisanceLoadNight);
            }
        }

        /// <summary>
        /// Which rooms the nuisance reaching a room comes from (Formulas.md 41), strongest first: for each emitting room and kind,
        /// what it adds to the room's cells on average, times how much that kind bothers the tenant. Before the soft cap, so the
        /// entries rank the sources; they do not add up to the load. Kinds that do not bother the tenant are left out.
        /// </summary>
        public void Sources(RoomState room, List<NuisanceSource> into)
        {
            into.Clear();
            EnsureCurrent();
            BalanceDef balance = _sim.Balance;
            for (int e = 0; e < _emitters.Count; e++)
            {
                RoomState from = _emitters[e];
                if (from == room) continue;
                int left = from.Column, right = from.Column + from.Width - 1;
                List<EmitterDef> defs = from.Def.Emitters;
                for (int d = 0; d < defs.Count; d++)
                {
                    EmitterDef em = defs[d];
                    float sensitivity = room.Def.Sensitivity[(int)em.Kind];
                    if (sensitivity <= 0f || em.Radius <= 0f || em.Strength <= 0f) continue;
                    float vertical = balance.FloorDistanceWeight((int)em.Kind) * Math.Abs(room.Floor - from.Floor);
                    float sum = 0f;
                    for (int c = room.Column; c < room.Column + room.Width; c++)
                    {
                        int dc = c < left ? left - c : (c > right ? c - right : 0);
                        float t = 1f - (dc + vertical) / em.Radius;
                        if (t > 0f) sum += em.Strength * t * t;
                    }
                    // By how much this tenant minds the part of the day it is made in (Formulas.md 85).
                    float mind = em.Hours == NuisanceHours.Day ? balance.MindDay(room.Def.Category) : em.Hours == NuisanceHours.Night ? balance.MindNight(room.Def.Category)
                               : Math.Max(balance.MindDay(room.Def.Category), balance.MindNight(room.Def.Category));
                    float bother = room.Width > 0 ? mind * sensitivity * sum / room.Width : 0f;
                    if (bother > 0.005f) into.Add(new NuisanceSource { Room = from, Kind = em.Kind, Bother = bother, Hours = em.Hours });
                }
            }
            into.Sort((a, b) => b.Bother != a.Bother ? b.Bother.CompareTo(a.Bother) : a.Room.Id.CompareTo(b.Room.Id));
        }

        private static void AddEmitter(FieldLayer layer, int left, int right, int floor, EmitterDef em, float floorWeight)
        {
            int reach = (int)Math.Ceiling(em.Radius);
            for (int f = layer.FirstFloor; f < layer.FirstFloor + layer.FloorCount; f++)
            {
                float vertical = floorWeight * Math.Abs(f - floor);
                if (vertical >= em.Radius) continue;
                int lo = Math.Max(0, left - reach), hi = Math.Min(layer.Columns - 1, right + reach);
                for (int c = lo; c <= hi; c++)
                {
                    int dc = c < left ? left - c : (c > right ? c - right : 0);
                    float t = 1f - (dc + vertical) / em.Radius;
                    if (t <= 0f) continue;
                    layer.Values[layer.Index(c, f)] += em.Strength * t * t;
                }
            }
        }

        /// <summary>Repaints the room-based layers (desirability, satisfaction) from the rooms' current values.</summary>
        public void PaintRoomLayers()
        {
            PaintDesirability();
            PaintSatisfaction();
        }

        /// <summary>Repaints the power and water layers: on every built cell, the share met on that floor.</summary>
        public void PaintUtilityLayers()
        {
            UtilityState u = _sim.State.Economy.Utilities;
            for (int k = 0; k < UtilityState.Count; k++)
            {
                FieldLayer layer = _layers[(int)FieldLayerId.Power + k];
                Array.Clear(layer.Values, 0, layer.Values.Length);
                Array.Clear(layer.Valid, 0, layer.Valid.Length);
                List<int> cells = _sim.State.FloorCells;
                for (int i = 0; i < cells.Count; i++)
                {
                    int column, row, floor;
                    _sim.Grid.Decompose(cells[i], out column, out row, out floor);
                    if (!layer.InBounds(column, floor)) continue;
                    int idx = layer.Index(column, floor);
                    layer.Values[idx] = u.Met(k, floor, _sim.Balance);
                    layer.Valid[idx] = true;
                }
            }
        }

        /// <summary>Repaints the stock layer: the cells of every room that holds goods, by how full its shelves are.</summary>
        public void PaintStockLayer()
        {
            FieldLayer layer = _layers[(int)FieldLayerId.Stock];
            Array.Clear(layer.Values, 0, layer.Values.Length);
            Array.Clear(layer.Valid, 0, layer.Valid.Length);
            List<RoomState> rooms = _sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                if (room.Def.StockCapacity <= 0f) continue;
                float full = SimMath.Clamp01(room.Stock / room.Def.StockCapacity);
                for (int c = 0; c < room.Width; c++)
                {
                    if (!layer.InBounds(room.Column + c, room.Floor)) continue;
                    int idx = layer.Index(room.Column + c, room.Floor);
                    layer.Values[idx] = full;
                    layer.Valid[idx] = true;
                }
            }
        }

        private void PaintSatisfaction()
        {
            FieldLayer layer = _layers[(int)FieldLayerId.Satisfaction];
            Array.Clear(layer.Values, 0, layer.Values.Length);
            Array.Clear(layer.Valid, 0, layer.Valid.Length);
            List<RoomState> rooms = _sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                if (room.Occupancy != OccupancyState.Occupied || room.Def.BaseRent <= 0) continue;
                for (int c = 0; c < room.Width; c++)
                {
                    if (!layer.InBounds(room.Column + c, room.Floor)) continue;
                    int idx = layer.Index(room.Column + c, room.Floor);
                    layer.Values[idx] = room.Satisfaction;
                    layer.Valid[idx] = true;
                }
            }
        }

        private void PaintDesirability()
        {
            FieldLayer layer = _layers[(int)FieldLayerId.Desirability];
            Array.Clear(layer.Values, 0, layer.Values.Length);
            Array.Clear(layer.Valid, 0, layer.Valid.Length);
            List<RoomState> rooms = _sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                if (room.Def.Category == RoomCategory.Entrance) continue;
                for (int c = 0; c < room.Width; c++)
                {
                    if (!layer.InBounds(room.Column + c, room.Floor)) continue;
                    int idx = layer.Index(room.Column + c, room.Floor);
                    layer.Values[idx] = room.Desirability;
                    layer.Valid[idx] = true;
                }
            }
        }
    }

    /// <summary>
    /// Desirability moves toward the target made from height, access, quiet, services and amenities (Formulas.md 5 and 19).
    /// Every room is stepped once an hour, but not all on the same tick: a room's turn is the tick of the hour that
    /// matches its id, so the route lookups behind the access score are spread across the hour instead of landing
    /// on one tick. Service and amenity scores are worked out for the whole tower at the top of the hour and saved,
    /// so a tower loaded mid-hour steps its remaining rooms with the same scores as one that never stopped.
    /// </summary>
    internal sealed class DesirabilitySystem : ISimSystem
    {
        public string Name { get { return "Desirability"; } }

        public void Run(TowerSim sim)
        {
            int slot = (int)(sim.State.Clock.Tick % GameClock.TicksPerHour);
            if (slot == 0)
            {
                sim.Fields.Services.Compute(sim);
                AmenityScores.Compute(sim);
            }
            sim.Fields.EnsureCurrent();
            BalanceDef balance = sim.Balance;
            float dtDays = (float)GameClock.TicksPerHour / GameClock.TicksPerDay;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                if (room.Id % GameClock.TicksPerHour != slot) continue;
                RoomDef def = room.Def;
                if (def.Category == RoomCategory.Entrance) continue;
                float wH = def.HeightWeight, wA = def.AccessWeight, wQ = def.QuietWeight;
                float wS = room.HasServiceScore ? def.ServiceWeight : 0f;
                float wM = room.HasAmenityScore ? def.AmenityWeight : 0f;
                float total = wH + wA + wQ + wS + wM;
                if (total <= 0f) { room.DesirabilityTarget = room.Desirability; continue; }

                room.HeightScore = room.Floor <= 0 ? 0f : SimMath.Smoothstep(0f, balance.HeightFullFloor, room.Floor);
                room.AccessScore = AccessOf(sim, room);
                room.QuietScore = SimMath.Clamp01(1f - room.NuisanceLoad - balance.WearQuietPenalty * SimMath.Smoothstep(balance.WearNuisanceStart, 1f, room.Wear));
                float target = Blend(wH + wA + wQ, wH * room.HeightScore + wA * room.AccessScore + wQ * room.QuietScore,
                                     wS, room.ServiceScore, wM, room.AmenityScore);
                room.DesirabilityTarget = SimMath.Clamp01(target);
                room.Desirability = SimMath.Clamp01(SimMath.Approach(room.Desirability, room.DesirabilityTarget, balance.DesirabilityTauDays, dtDays));
            }
        }

        /// <summary>
        /// The weighted mean of the room's own scores, with the service and amenity scores joining only where they raise it.
        /// So a facility can lift a room it reaches and can never lower it. Agreed by the owner on 22 December 2026 (Formulas section 19).
        /// </summary>
        internal static float Blend(float baseWeight, float baseSum, float wS, float service, float wM, float amenity)
        {
            bool countService, countAmenity;
            return Blend(baseWeight, baseSum, wS, service, wM, amenity, out countService, out countAmenity);
        }

        /// <summary>As above, also saying which of the two were counted, so the inspector can show it.</summary>
        internal static float Blend(float baseWeight, float baseSum, float wS, float service, float wM, float amenity, out bool countService, out bool countAmenity)
        {
            countService = false; countAmenity = false;
            float best = baseWeight > 0f ? baseSum / baseWeight : 0f;
            bool any = baseWeight > 0f;
            if (wS > 0f) { float v = (baseSum + wS * service) / (baseWeight + wS); if (!any || v > best) { best = v; countService = true; any = true; } }
            if (wM > 0f)
            {
                float v = (baseSum + wM * amenity) / (baseWeight + wM);
                if (!any || v > best) { best = v; countService = false; countAmenity = true; any = true; }
            }
            if (wS > 0f && wM > 0f) { float v = (baseSum + wS * service + wM * amenity) / (baseWeight + wS + wM); if (v > best) { best = v; countService = true; countAmenity = true; } }
            return best;
        }

        internal static float AccessOf(TowerSim sim, RoomState room)
        {
            if (!room.HasAccess) return 0f;
            float best = float.MaxValue;
            for (int e = 0; e < sim.Entrances.Count; e++)
            {
                RouteEntry route = sim.FreeFlowRoutes.Get(room, sim.Entrances[e]);
                if (route.Found && route.Cost < best) best = route.Cost;
            }
            if (best == float.MaxValue) return 0f;
            return 1f - SimMath.Smoothstep(sim.Balance.AccessGoodTicks, sim.Balance.AccessBadTicks, best);
        }
    }

    /// <summary>
    /// What a room's desirability target is made of, for the inspector: each part's score, its share of the weight,
    /// and whether the service and amenity scores are counted (they join only where they raise the result).
    /// Worked out from the room's saved scores with the same code the simulation uses.
    /// </summary>
    public struct DesirabilityParts
    {
        public float HeightWeight, AccessWeight, QuietWeight, ServiceWeight, AmenityWeight;
        /// <summary>The room is scored for services (a facility of a kind it needs exists) or for amenities (one exists).</summary>
        public bool HasService, HasAmenity;
        public bool ServiceCounted, AmenityCounted;
        /// <summary>Sum of the weights that are counted.</summary>
        public float TotalWeight;
        public float Target;

        public static DesirabilityParts Of(RoomState room)
        {
            RoomDef def = room.Def;
            var p = new DesirabilityParts
            {
                HeightWeight = def.HeightWeight, AccessWeight = def.AccessWeight, QuietWeight = def.QuietWeight,
                HasService = room.HasServiceScore && def.ServiceWeight > 0f, HasAmenity = room.HasAmenityScore && def.AmenityWeight > 0f,
            };
            p.ServiceWeight = p.HasService ? def.ServiceWeight : 0f;
            p.AmenityWeight = p.HasAmenity ? def.AmenityWeight : 0f;
            float own = p.HeightWeight + p.AccessWeight + p.QuietWeight;
            p.Target = DesirabilitySystem.Blend(own, p.HeightWeight * room.HeightScore + p.AccessWeight * room.AccessScore + p.QuietWeight * room.QuietScore,
                p.ServiceWeight, room.ServiceScore, p.AmenityWeight, room.AmenityScore, out p.ServiceCounted, out p.AmenityCounted);
            p.TotalWeight = own + (p.ServiceCounted ? p.ServiceWeight : 0f) + (p.AmenityCounted ? p.AmenityWeight : 0f);
            return p;
        }
    }

    /// <summary>One room's part in the nuisance reaching another (see <see cref="FieldSet.Sources"/>).</summary>
    public struct NuisanceSource
    {
        public RoomState Room;
        public NuisanceKind Kind;
        public float Bother;
        /// <summary>The part of the day it is made in (Formulas.md 85).</summary>
        public NuisanceHours Hours;
    }
}
