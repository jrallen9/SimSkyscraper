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
                    }
                }
                if (!any) continue;
                for (int i = 0; i < layer.Values.Length; i++) layer.Values[i] = SimMath.SoftCap(layer.Values[i]);
            }

            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                RoomDef def = room.Def;
                float weighted = 0f, total = 0f;
                for (int k = 0; k < NuisanceKinds.Count; k++)
                {
                    FieldLayer layer = _layers[k];
                    float sum = 0f;
                    for (int c = 0; c < room.Width; c++) sum += layer.At(room.Column + c, room.Floor);
                    room.Nuisance[k] = room.Width > 0 ? sum / room.Width : 0f;
                    float s = def.Sensitivity[k];
                    weighted += s * room.Nuisance[k];
                    total += s;
                }
                room.NuisanceLoad = total > 0f ? SimMath.Clamp01(weighted / total) : 0f;
            }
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
        /// So a facility can lift a room it reaches and can never lower it. PROVISIONAL, pending the owner's ruling (Formulas section 19).
        /// </summary>
        internal static float Blend(float baseWeight, float baseSum, float wS, float service, float wM, float amenity)
        {
            float best = baseWeight > 0f ? baseSum / baseWeight : 0f;
            bool any = baseWeight > 0f;
            if (wS > 0f) { float v = (baseSum + wS * service) / (baseWeight + wS); if (!any || v > best) best = v; }
            if (wM > 0f) { float v = (baseSum + wM * amenity) / (baseWeight + wM); if (!any || v > best) best = v; }
            if (wS > 0f && wM > 0f) { float v = (baseSum + wS * service + wM * amenity) / (baseWeight + wS + wM); if (v > best) best = v; }
            return best;
        }

        private static float AccessOf(TowerSim sim, RoomState room)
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
}
