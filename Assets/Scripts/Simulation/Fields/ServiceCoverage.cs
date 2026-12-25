using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Transport;

namespace Game.Simulation.Fields
{
    /// <summary>
    /// Service coverage (Formulas.md 6): each room that needs a service is assigned to the facility
    /// that reaches it best, and an overloaded facility serves all of its rooms proportionally worse.
    /// Runs hourly with desirability; the result is derived, never saved.
    /// </summary>
    internal sealed class ServiceCoverage
    {
        private readonly List<RoomState> Facilities = new List<RoomState>();
        private float[] _load = new float[0];
        private float[] _best = new float[0];
        private int[] _bestFacility = new int[0];

        public void Compute(TowerSim sim)
        {
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState r = rooms[i];
                Array.Clear(r.Coverage, 0, r.Coverage.Length);
                Array.Clear(r.CoverageCounts, 0, r.CoverageCounts.Length);
                r.ServiceScore = 0f;
                r.HasServiceScore = false;
            }

            for (int k = 0; k < ServiceKinds.Count; k++)
            {
                Facilities.Clear();
                for (int i = 0; i < rooms.Count; i++)
                    if (rooms[i].Def.ProvidesService && (int)rooms[i].Def.Service == k) Facilities.Add(rooms[i]);
                // Until a facility of this kind exists the service is not on offer: rooms are not
                // marked down for lacking something the player cannot yet have (Formulas.md 21).
                if (Facilities.Count == 0) continue;

                if (_load.Length < Facilities.Count) _load = new float[Facilities.Count];
                Array.Clear(_load, 0, Facilities.Count);
                if (_best.Length < rooms.Count) { _best = new float[rooms.Count]; _bestFacility = new int[rooms.Count]; }
                float[] best = _best;
                int[] bestFacility = _bestFacility;
                Array.Clear(best, 0, rooms.Count);
                for (int i = 0; i < rooms.Count; i++)
                {
                    RoomState room = rooms[i];
                    bestFacility[i] = -1;
                    float need = room.Def.ServiceNeed[k];
                    if (need <= 0f) continue;
                    room.CoverageCounts[k] = true;
                    for (int f = 0; f < Facilities.Count; f++)
                    {
                        float reach = Reach(sim, Facilities[f], room);
                        if (reach > best[i]) { best[i] = reach; bestFacility[i] = f; }
                    }
                    if (bestFacility[i] >= 0) _load[bestFacility[i]] += need;
                }
                for (int i = 0; i < rooms.Count; i++)
                {
                    if (bestFacility[i] < 0) continue;
                    RoomDef fd = Facilities[bestFacility[i]].Def;
                    // A facility short of the goods it uses serves fewer people (Formulas.md 43): a clinic without devices.
                    RoomState facility = Facilities[bestFacility[i]];
                    float supplied = fd.UsesGoods ? SimMath.Lerp(sim.Balance.ClinicNoDevicesShare, 1f, facility.StockFactor(sim.Balance)) : 1f;
                    float fulfil = Math.Min(1f, fd.ServiceCapacity * supplied / Math.Max(_load[bestFacility[i]], 1e-6f));
                    rooms[i].Coverage[k] = best[i] * fulfil;
                }
            }

            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState r = rooms[i];
                float sum = 0f, weights = 0f;
                for (int k = 0; k < ServiceKinds.Count; k++)
                {
                    if (!r.CoverageCounts[k]) continue;
                    float need = r.Def.ServiceNeed[k];
                    sum += need * r.Coverage[k];
                    weights += need;
                }
                if (weights > 0f) { r.ServiceScore = sum / weights; r.HasServiceScore = true; }
            }
        }

        private float Reach(TowerSim sim, RoomState facility, RoomState room)
        {
            if (!facility.HasAccess || !room.HasAccess || facility.Def.ReachTicks <= 0f || facility.Fault > 0f) return 0f;
            RouteEntry route = sim.Routes.Get(facility, room);
            if (!route.Found) return 0f;
            float reachTicks = facility.Def.ReachTicks;
            return 1f - SimMath.Smoothstep(sim.Balance.ReachSoftStart * reachTicks, reachTicks, route.Cost);
        }
    }

    /// <summary>
    /// Amenity score of Formulas.md 5: SoftCap of the sum over amenity rooms of their value times how
    /// near they are by route cost. Like services, it counts only once the tower has an amenity room.
    /// </summary>
    internal static class AmenityScores
    {
        public static void Compute(TowerSim sim)
        {
            List<RoomState> rooms = sim.State.Rooms;
            bool any = false;
            for (int i = 0; i < rooms.Count; i++)
            {
                rooms[i].AmenityScore = 0f;
                rooms[i].HasAmenityScore = false;
                if (rooms[i].Def.AmenityValue > 0f) any = true;
            }
            if (!any) return;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                if (room.Def.AmenityWeight <= 0f) continue;
                float sum = 0f;
                for (int a = 0; a < rooms.Count; a++)
                {
                    RoomState amenity = rooms[a];
                    float value = amenity.Def.AmenityValue;
                    if (value <= 0f || amenity.Id == room.Id || !amenity.HasAccess || !room.HasAccess || amenity.Def.AmenityRadius <= 0f) continue;
                    RouteEntry route = sim.Routes.Get(amenity, room);
                    if (!route.Found) continue;
                    sum += value * Math.Max(0f, 1f - route.Cost / amenity.Def.AmenityRadius);
                }
                room.AmenityScore = SimMath.SoftCap(sum);
                room.HasAmenityScore = true;
            }
        }
    }
}
