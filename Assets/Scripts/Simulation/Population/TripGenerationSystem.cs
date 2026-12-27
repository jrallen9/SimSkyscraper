using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Economy;
using Game.Simulation.Tower;
using Game.Simulation.Transport;

namespace Game.Simulation.Population
{
    /// <summary>
    /// How the nuisance a tenant hears counts in satisfaction (Formulas.md 41 and 86). The weight grows with what is heard, so a quiet
    /// room is scored as if the factor were not there, and a tenant of a higher tier hears the same load as more. Past NoiseBearable
    /// the load itself, the same for every tenant, makes the factor weigh up to 1 + NoiseWorstGain times as much and takes its score
    /// to nothing at NoiseUnbearable: there the noise alone takes satisfaction under the move-out line, and the usual warning and grace days follow.
    /// </summary>
    public static class QuietModel
    {
        public static float Weight(BalanceDef balance, float heard, float load)
        {
            return balance.SatWeightQuiet * heard * (1f + balance.NoiseWorstGain * Unbearable(balance, load));
        }

        /// <summary>The score of the quiet factor: what is not heard, falling to nothing where the noise cannot be lived with.</summary>
        public static float Value(BalanceDef balance, float heard, float load)
        {
            return (1f - heard) * (1f - Unbearable(balance, load));
        }

        /// <summary>0 while the load can be lived with, rising smoothly to 1 where it cannot.</summary>
        public static float Unbearable(BalanceDef balance, float load)
        {
            if (balance.NoiseWorstGain <= 0f || balance.NoiseUnbearable <= balance.NoiseBearable) return 0f;
            return SimMath.Smoothstep(balance.NoiseBearable, balance.NoiseUnbearable, load);
        }
    }

    /// <summary>
    /// Cohorts emit trip batches from their schedule curves through a fractional accumulator
    /// (Formulas.md section 1). People who come from outside enter through an entrance and are
    /// limited by its throughput. Also completes move-outs once a room's people have all left.
    /// </summary>
    internal sealed class TripGenerationSystem : ISimSystem
    {
        public string Name { get { return "TripGeneration"; } }

        public void Run(TowerSim sim)
        {
            List<RoomState> rooms = sim.State.Rooms;
            if (rooms.Count == 0) return;

            for (int i = rooms.Count - 1; i >= 0; i--)
            {
                RoomState room = rooms[i];
                if (room.Occupancy == OccupancyState.MovingOut && room.Outside == room.OccupantCount && room.Visitors == 0)
                    OccupancySystem.FinishMoveOut(sim, room);
            }
            for (int i = 0; i < sim.Entrances.Count; i++)
            {
                // A station lets a whole train through when one pulls in and nobody between trains (Formulas.md 57); the hourly total is the same.
                RoomDef entrance = sim.Entrances[i].Def;
                int every = entrance.ArrivalEveryTicks;
                int batch = entrance.ArrivalBatch;
                // An entrance that runs on vehicles of its own (Formulas.md 84) lets fewer through as its fleet runs down, never fewer than one.
                if (entrance.UsesGoods) batch = Math.Max(1, (int)Math.Round(batch * SimMath.Lerp(sim.Balance.FleetShortShare, 1f, sim.Entrances[i].StockFactor(sim.Balance))));
                sim.Entrances[i].ThroughputLeft = every <= 1 || sim.State.Clock.Tick % every == 0 ? batch : 0;
            }

            DayType dayType = sim.CurrentDayType;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                CohortArchetypeDef cohort = room.Cohort;
                if (cohort == null || room.Occupancy == OccupancyState.Vacant) continue;
                // Each tenant keeps its own hours: its curves are read a little earlier or later than the clock.
                int hour = sim.RoomHour(room);
                if (room.Occupancy == OccupancyState.MovingOut)
                {
                    if (room.Present > 0) Emit(sim, room, TripPurpose.MoveOut, room.Present);
                    continue;
                }
                List<ScheduleCurveDef> curves = cohort.Schedules;
                for (int s = 0; s < curves.Count; s++)
                {
                    ScheduleCurveDef curve = curves[s];
                    if (curve.DayType != dayType) continue;
                    float rate = curve.HourlyRate[hour];
                    if (rate <= 0f) continue;
                    int available = StartsInRoom(cohort.Role, curve.Purpose) ? room.Present : room.Outside;
                    if (available <= 0) continue;
                    float acc = room.TripAccumulators[s] + available * rate / GameClock.TicksPerHour;
                    int emit = Math.Min((int)acc, available);
                    acc -= emit;
                    if (emit > 0) acc += Emit(sim, room, curve.Purpose, emit);
                    room.TripAccumulators[s] = Math.Min(acc, available);
                }
            }
        }

        /// <summary>Residents live in the room and work outside; workers live outside and work in the room.</summary>
        private static bool StartsInRoom(CohortRole role, TripPurpose purpose)
        {
            if (purpose == TripPurpose.ToWork) return role == CohortRole.Resident;
            if (purpose == TripPurpose.ToHome) return role == CohortRole.Worker;
            return true;
        }

        /// <summary>Starts a trip for count people. Returns how many could not start yet because the entrance is at its throughput limit.</summary>
        private static int Emit(TowerSim sim, RoomState room, TripPurpose purpose, int count)
        {
            if (purpose == TripPurpose.ToFood || purpose == TripPurpose.ToLeisure || purpose == TripPurpose.ToShop)
            {
                RouteEntry route;
                RoomState shop = ChooseVisitRoom(sim, room, purpose, out route);
                if (shop == null) return 0; // nowhere to go; not a failed trip
                room.Present -= count;
                Trips.Spawn(sim, room, room, shop, purpose, count, route.Legs);
                return 0;
            }

            bool fromRoom = purpose == TripPurpose.MoveOut || StartsInRoom(room.Cohort.Role, purpose);
            RouteEntry path;
            RoomState entrance = Trips.BestEntrance(sim, room, fromRoom, out path);
            if (entrance == null)
            {
                room.TripsFailed += count;
                RoomState any = sim.Entrances.Count > 0 ? sim.Entrances[0] : null;
                int anyId = any == null ? 0 : any.Id;
                sim.Events.Raise(new TripFailed { OriginRoomId = fromRoom ? room.Id : anyId, DestinationRoomId = fromRoom ? anyId : room.Id, Count = count, Reason = TripFailReason.NoRoute });
                return 0;
            }
            if (fromRoom)
            {
                room.Present -= count;
                Trips.Spawn(sim, room, room, entrance, purpose, count, path.Legs);
                return 0;
            }
            int pass = Math.Min(count, entrance.ThroughputLeft);
            if (pass > 0)
            {
                entrance.ThroughputLeft -= pass;
                entrance.PassedToday += pass;
                room.Outside -= pass;
                Trips.Spawn(sim, room, entrance, room, purpose, pass, path.Legs);
            }
            return count - pass;
        }

        /// <summary>Destination choice of Formulas.md section 1, with tier match and stock fulfilment at 1 until those systems exist.</summary>
        internal static RoomState ChooseVisitRoom(TowerSim sim, RoomState from, TripPurpose purpose, out RouteEntry bestRoute)
        {
            float attract;
            return ChooseVisitRoom(sim, from, purpose, false, out bestRoute, out attract);
        }

        /// <summary>
        /// anyPurpose: every kind of visit room counts, as it does for outside visitors.
        /// The choice is the room with the highest attraction, the earliest in the room list among equals.
        /// A route search is the costly part, so candidates are tried nearest first and one is skipped without
        /// a search when even its best case cannot win: a route can never cost less than walking the columns
        /// between the two doors plus riding the floors between them on the fastest transport there is.
        /// The result is the same as searching every candidate.
        /// </summary>
        internal static RoomState ChooseVisitRoom(TowerSim sim, RoomState from, TripPurpose purpose, bool anyPurpose, out RouteEntry bestRoute, out float bestAttract)
        {
            bestRoute = null;
            bestAttract = 0f;
            VisitChoiceScratch scratch = sim.VisitChoice;
            List<RoomState> rooms = sim.State.Rooms;
            // Residents of some homes will go further for a shop (Formulas.md 59).
            float scale = sim.Balance.ShopTripScale * from.Def.Patience;
            float walk = sim.Balance.WalkCellsPerTick;
            float perFloor = scratch.FastestTicksPerFloor(sim);
            int count = 0;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState r = rooms[i];
                if (!r.TakesVisitors || (!anyPurpose && r.Def.VisitPurpose != purpose) || (anyPurpose && r.Def.VisitPurpose == TripPurpose.ToLeisure) || !r.Reachable) continue;
                // Nobody sets out for a room that is closed (Formulas.md 87). People already on their way are still served.
                if (!sim.IsOpen(r)) continue;
                // Thin shelves draw fewer people and empty ones nobody (Formulas.md 34).
                float free = SimMath.Clamp01(1f - (float)r.Visitors / r.Def.VisitorCapacity) * r.StockFactor(sim.Balance) * r.CleanFactor(sim.Balance);
                if (free <= 0f) continue; // a full room attracts nobody
                // Kept a little under the true floor of the cost so rounding inside the search cannot lift it above a real route.
                float least = 0.99f * (Math.Abs(from.AccessColumn - r.AccessColumn) / walk + Math.Abs(from.Floor - r.Floor) * perFloor);
                scratch.Add(count++, i, free, free / (1f + least / scale));
            }

            int bestIndex = -1;
            for (int done = 0; done < count; done++)
            {
                // The untried candidate with the highest ceiling, the earliest among equals.
                int pick = -1;
                for (int k = 0; k < count; k++)
                {
                    if (scratch.Tried[k]) continue;
                    if (pick < 0 || scratch.Ceiling[k] > scratch.Ceiling[pick]) pick = k;
                }
                float ceiling = scratch.Ceiling[pick];
                if (ceiling < bestAttract) break; // nothing left can beat the best
                scratch.Tried[pick] = true;
                int index = scratch.Index[pick];
                if (ceiling == bestAttract && index > bestIndex) continue; // at most a tie, and a later room loses ties
                RoomState r = rooms[index];
                RouteEntry route = sim.Routes.Get(from, r);
                if (!route.Found) continue;
                float attract = scratch.Free[pick] / (1f + route.Cost / scale);
                if (attract > bestAttract || (attract == bestAttract && attract > 0f && index < bestIndex))
                {
                    bestAttract = attract;
                    bestIndex = index;
                    bestRoute = route;
                }
            }
            return bestIndex < 0 ? null : rooms[bestIndex];
        }
    }

    /// <summary>Reused lists for <see cref="TripGenerationSystem.ChooseVisitRoom(TowerSim, RoomState, TripPurpose, bool, out RouteEntry, out float)"/>, so choosing allocates nothing.</summary>
    internal sealed class VisitChoiceScratch
    {
        public int[] Index = new int[32];
        public float[] Free = new float[32];
        public float[] Ceiling = new float[32];
        public bool[] Tried = new bool[32];

        public void Add(int slot, int roomIndex, float free, float ceiling)
        {
            if (slot >= Index.Length)
            {
                int size = Index.Length * 2;
                Array.Resize(ref Index, size);
                Array.Resize(ref Free, size);
                Array.Resize(ref Ceiling, size);
                Array.Resize(ref Tried, size);
            }
            Index[slot] = roomIndex;
            Free[slot] = free;
            Ceiling[slot] = ceiling;
            Tried[slot] = false;
        }

        /// <summary>The least any transport in the game takes to cover one floor, in ticks, with no wait and no stop.</summary>
        public float FastestTicksPerFloor(TowerSim sim)
        {
            float best = float.PositiveInfinity;
            IReadOnlyList<TransportDef> defs = sim.Blueprints.Transports;
            for (int i = 0; i < defs.Count; i++)
            {
                TransportDef def = defs[i];
                float ticks = def.Kind == TransportKind.Stairs ? def.TicksPerFloor : (def.FloorsPerTick > 0f ? 1f / def.FloorsPerTick : float.PositiveInfinity);
                if (ticks < best) best = ticks;
            }
            return float.IsPositiveInfinity(best) || best < 0f ? 0f : best;
        }
    }

    /// <summary>Ends visits when their time is up: the visitors set off back to their own room.</summary>
    internal sealed class VisitSystem : ISimSystem
    {
        public string Name { get { return "Visit"; } }

        public void Run(TowerSim sim)
        {
            List<VisitState> visits = sim.State.Visits;
            if (visits.Count == 0) return;
            long tick = sim.State.Clock.Tick;
            int write = 0;
            int count = visits.Count;
            for (int i = 0; i < count; i++)
            {
                VisitState v = visits[i];
                if (v.LeaveTick > tick) { visits[write++] = v; continue; }
                RoomState place = sim.RoomsById[v.RoomId];
                RoomState cohort = sim.CohortRoom(v.CohortRoomId);
                if (cohort == null)
                {
                    // Outside visitors walk back out through the nearest entrance.
                    RouteEntry way;
                    RoomState exit = Trips.BestEntrance(sim, place, true, out way);
                    if (exit == null)
                    {
                        v.LeaveTick = tick + sim.Balance.RouteRefreshTicks;
                        visits[write++] = v;
                        continue;
                    }
                    place.Visitors -= v.Count;
                    // Origin is the exit: a returning trip heads for its origin, like every other trip home.
                    Trips.Spawn(sim, VisitorState.OutsideCohort, place, exit, TripPurpose.Return, v.Count, way.Legs);
                    continue;
                }
                RouteEntry route = sim.Routes.Get(place, cohort);
                if (!route.Found)
                {
                    // No way home right now. They stay put and try again; nobody vanishes.
                    v.LeaveTick = tick + sim.Balance.RouteRefreshTicks;
                    visits[write++] = v;
                    continue;
                }
                place.Visitors -= v.Count;
                cohort.AtVisit -= v.Count;
                Trips.Spawn(sim, cohort, place, cohort, TripPurpose.Return, v.Count, route.Legs);
            }
            // Spawn can append new visits (a return trip of zero length cannot, but keep them if it ever does).
            for (int i = count; i < visits.Count; i++) visits[write++] = visits[i];
            if (write < visits.Count) visits.RemoveRange(write, visits.Count - write);
        }
    }

    /// <summary>Per-room satisfaction and its stored breakdown (Formulas.md 7.1 and 7.2, reduced to the factors milestone 1 has).</summary>
    internal sealed class SatisfactionSystem : ISimSystem
    {
        public string Name { get { return "Satisfaction"; } }

        public void Run(TowerSim sim)
        {
            BalanceDef balance = sim.Balance;
            float dtDays = (float)balance.SatisfactionCadenceTicks / GameClock.TicksPerDay;
            List<RoomState> rooms = sim.State.Rooms;
            sim.Fields.EnsureCurrent();
            // Variety (Formulas.md 32): the share of everyday spending that has a shop of its kind in the tower.
            // It counts only once the tower has a shop, so an empty tower is not marked down for it.
            float variety = 0f;
            bool anyShop = false;
            for (int k = 1; k < ShopKinds.Count; k++)
            {
                bool has = false;
                for (int i = 0; i < rooms.Count && !has; i++)
                    has = (int)rooms[i].Def.ShopKind == k && rooms[i].Occupancy == OccupancyState.Occupied && rooms[i].Reachable;
                if (has) { variety += balance.SpendShare((ShopKind)k); anyShop = true; }
            }
            variety = SimMath.Clamp01(variety);
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                if (room.Occupancy != OccupancyState.Occupied) continue;
                FoldTripStats(room, balance, dtDays);

                RoomDef def = room.Def;
                room.LastBreakdown.Clear();
                if (room.Cohort != null)
                {
                    float trip = 1f;
                    if (room.HasTripStats)
                        trip = (1f - SimMath.Smoothstep(room.Cohort.ComfortTripTicks * def.Patience, room.Cohort.MaxTripTicks * def.Patience, room.AvgTripTicks)) *
                               SimMath.Clamp01(1f - balance.TripFailWeight * room.FailedTripShare);
                    room.LastBreakdown.Add(new FactorEntry { Factor = FactorId.Trip, Weight = balance.SatWeightTrip * balance.TierExpectationMult(room.Tier), Value = trip });
                }
                float tierRent = balance.TierRentMult(room.Tier);
                float fairRent = def.BaseRent * tierRent * SimMath.Lerp(balance.FairRentFloor, balance.FairRentCeiling, room.Desirability);
                float charged = def.BaseRent * tierRent * sim.RentFactor(def.Category);
                float rent = fairRent > 0f ? 1f - SimMath.Smoothstep(1f, balance.RentToleranceMax, charged / fairRent) : 1f;
                room.LastBreakdown.Add(new FactorEntry { Factor = FactorId.Rent, Weight = balance.SatWeightRent, Value = rent });
                if (def.Category == RoomCategory.Workplace && room.Cohort != null)
                    room.LastBreakdown.Add(new FactorEntry { Factor = FactorId.Staff, Weight = balance.SatWeightStaff, Value = SimMath.Clamp01(room.Attendance) });
                if (def.Category == RoomCategory.Commercial && def.ExpectedVisitsPerDay > 0)
                {
                    float customer = room.HasVisitStats ? SimMath.Clamp01((float)room.VisitsYesterday / def.ExpectedVisitsPerDay) : 1f;
                    room.LastBreakdown.Add(new FactorEntry { Factor = FactorId.Customer, Weight = balance.SatWeightCustomer, Value = customer });
                }

                if (anyShop && balance.SatWeightVariety > 0f && room.Cohort != null && (def.Category == RoomCategory.Residential || def.Category == RoomCategory.Workplace))
                    room.LastBreakdown.Add(new FactorEntry { Factor = FactorId.Variety, Weight = balance.SatWeightVariety, Value = variety });

                // The weight grows with the load, so a quiet room is scored exactly as before and the
                // factor fades in smoothly rather than switching on.
                // A tenant of a higher tier hears the same nuisance as more (Formulas.md 41).
                if (room.NuisanceLoad > 0f)
                {
                    float heard = SimMath.Clamp01(room.NuisanceLoad * balance.TierExpectationMult(room.Tier));
                    room.LastBreakdown.Add(new FactorEntry { Factor = FactorId.Quiet, Weight = QuietModel.Weight(balance, heard, room.NuisanceLoad), Value = QuietModel.Value(balance, heard, room.NuisanceLoad) });
                }

                // Power and water (Formulas.md 39): like quiet, the weight grows with the shortfall, so a supplied room is scored exactly as before.
                float utilityShort = 1f - sim.State.Economy.Utilities.RatioFor(def, room.Floor, balance);
                if (utilityShort > 0f)
                    room.LastBreakdown.Add(new FactorEntry { Factor = FactorId.Utility, Weight = balance.SatWeightUtility * utilityShort, Value = 1f - utilityShort });

                // Service fees (Formulas.md 45): like quiet, the weight grows with the load, so a room that pays nothing is scored exactly as before.
                float feeLoad = FeeSystem.Load(sim, room);
                if (feeLoad > 0f)
                    room.LastBreakdown.Add(new FactorEntry { Factor = FactorId.Fee, Weight = balance.SatWeightFee * SimMath.Clamp01(feeLoad / balance.FeeLoadFull), Value = 1f - balance.FeeDispleasure });

                // A room out of order is a plain fault the tenant sees every day it lasts (Formulas.md 46).
                if (room.Fault > 0f && balance.SatWeightFault > 0f)
                    room.LastBreakdown.Add(new FactorEntry { Factor = FactorId.Fault, Weight = balance.SatWeightFault, Value = 0f });

                // A badly answered incident (Formulas.md 83): like quiet, the weight grows with how shaken the tenant is, and it fades in days.
                if (room.IncidentHurt > 0f && balance.SatWeightIncident > 0f)
                    room.LastBreakdown.Add(new FactorEntry { Factor = FactorId.Incident, Weight = balance.SatWeightIncident * room.IncidentHurt, Value = 1f - room.IncidentHurt });

                float sum = 0f, weights = 0f, worst = 0f;
                FactorId top = FactorId.None;
                for (int f = 0; f < room.LastBreakdown.Count; f++)
                {
                    FactorEntry e = room.LastBreakdown[f];
                    sum += e.Weight * e.Value;
                    weights += e.Weight;
                    float loss = e.Weight * (1f - e.Value);
                    if (loss > worst) { worst = loss; top = e.Factor; }
                }
                room.TopFactor = top;
                float target = weights > 0f ? sum / weights : 1f;
                float tau = target < room.Satisfaction ? balance.SatTauDown : balance.SatTauUp;
                room.Satisfaction = SimMath.Clamp01(SimMath.Approach(room.Satisfaction, target, tau, dtDays));
            }
        }

        private static void FoldTripStats(RoomState room, BalanceDef balance, float dtDays)
        {
            int trips = room.TripsCompleted + room.TripsFailed;
            if (trips == 0) return;
            float failShare = (float)room.TripsFailed / trips;
            if (!room.HasTripStats)
            {
                room.HasTripStats = true;
                room.FailedTripShare = failShare;
                room.AvgTripTicks = room.TripsCompleted > 0 ? (float)room.TripTicksSum / room.TripsCompleted : 0f;
            }
            else
            {
                room.FailedTripShare = SimMath.Approach(room.FailedTripShare, failShare, balance.TripStatsTauDays, dtDays);
                if (room.TripsCompleted > 0)
                    room.AvgTripTicks = SimMath.Approach(room.AvgTripTicks, (float)room.TripTicksSum / room.TripsCompleted, balance.TripStatsTauDays, dtDays);
            }
            room.TripTicksSum = 0;
            room.TripsCompleted = 0;
            room.TripsFailed = 0;
        }
    }

    /// <summary>
    /// Daily: grievance with a grace period and hysteresis, warnings, move-out and move-in
    /// (Formulas.md 7.3 and 7.4; anti-pattern D1). A tenant never leaves in one step: the cohort
    /// walks out through an entrance, and the room is vacant when the last person has gone.
    /// </summary>
    /// <summary>
    /// Hourly move-ins (Formulas.md 7.4). A vacant room can take a tenant from the first hour after
    /// it is built and reachable; it does not wait for the daily settlement. Each hour a room fills
    /// with a chance set by demand and desirability, drawn from the seeded generator, so identical
    /// rooms fill at different times.
    /// </summary>
    internal sealed class MoveInSystem : ISimSystem
    {
        public string Name { get { return "MoveIn"; } }

        public void Run(TowerSim sim)
        {
            BalanceDef balance = sim.Balance;
            int day = sim.CurrentDay;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                float chance = ChancePerHour(sim, room, day);
                if (chance <= 0f) continue;
                if (SimRandom.NextFloat(ref sim.State.Rng.State) < chance) OccupancySystem.MoveIn(sim, room, EntryTier(sim, room));
            }
        }

        /// <summary>Chance that a tenant takes this room in the coming hour; zero when the room cannot be let.</summary>
        internal static float ChancePerHour(TowerSim sim, RoomState room, int day)
        {
            BalanceDef balance = sim.Balance;
            RoomDef def = room.Def;
            if (room.Occupancy != OccupancyState.Vacant || !room.Reachable || def.BaseRent <= 0 || room.DemolishWhenVacant) return 0f;
            float perDay = balance.MoveInRatePerDay * Math.Max(0f, DemandFor(sim.State.Demand, def.Category)) *
                           SimMath.Lerp(balance.MoveInDesirabilityFloor, 1f, room.Desirability);
            if (room.VacatedOnDay >= 0 && day - room.VacatedOnDay < balance.RelistDays) perDay *= balance.RelistRateFactor;
            perDay *= TenantProspect.LetFactor(sim, room);
            return SimMath.Clamp01(perDay / GameClock.HoursPerDay);
        }

        /// <summary>
        /// The tier of the tenant who takes this room. The room's desirability sets the highest tier it can attract,
        /// by the same thresholds a sitting tenant rises on; of the prospects for a tier only a share are of that tier
        /// (<see cref="TierDemand"/>: more when the tower holds fewer such tenants than the market has, fewer when it holds more),
        /// and the rest are of the one below. A room that can only attract tier 1 draws no random number.
        /// </summary>
        internal static int EntryTier(TowerSim sim, RoomState room)
        {
            BalanceDef balance = sim.Balance;
            int max = room.Def.MaxTenantTier, tier = 1;
            while (tier < max && room.Desirability > balance.TierUp(tier)) tier++;
            while (tier > 1 && SimRandom.NextFloat(ref sim.State.Rng.State) >= TierDemand.For(sim, room.Def.Category, tier).EntryShare) tier--;
            return tier;
        }

        private static float DemandFor(DemandState demand, RoomCategory category)
        {
            switch (category)
            {
                case RoomCategory.Residential: return demand.Residential;
                case RoomCategory.Commercial: return demand.Commercial;
                case RoomCategory.Workplace: return demand.Workplace;
                default: return 0f;
            }
        }
    }

    /// <summary>
    /// How a room that a tenant gave up looks to the next one. A tenant who left unhappy leaves the room marked:
    /// nobody takes it while the things that can be judged from outside are still bad, and it lets again as they are put right.
    /// What can be judged without a tenant: the trip to the nearest entrance as it is now, queues included; the rent
    /// against the fair rent; and the nuisance reaching the room. Staff and customers cannot be judged and are left out.
    /// </summary>
    public static class TenantProspect
    {
        /// <summary>The last tenant left because they were unhappy (not evicted, and not a room that has never been let).</summary>
        public static bool Abandoned(RoomState room)
        {
            return room.Occupancy == OccupancyState.Vacant && room.VacatedOnDay >= 0 && room.TopFactor != FactorId.None && room.TopFactor != FactorId.Evicted;
        }

        /// <summary>The satisfaction a new tier 1 tenant could expect here today, 0 to 1, by the weights of Formulas.md 6.</summary>
        public static float Satisfaction(TowerSim sim, RoomState room)
        {
            BalanceDef balance = sim.Balance;
            RoomDef def = room.Def;
            float sum = 0f, weights = 0f;
            if (room.Cohort != null)
            {
                RouteEntry route;
                float trip = 0f;
                if (Trips.BestEntrance(sim, room, true, out route) != null)
                    trip = 1f - SimMath.Smoothstep(room.Cohort.ComfortTripTicks, room.Cohort.MaxTripTicks, route.Cost);
                float w = balance.SatWeightTrip * balance.TierExpectationMult(1);
                sum += w * trip; weights += w;
            }
            float fairRent = def.BaseRent * SimMath.Lerp(balance.FairRentFloor, balance.FairRentCeiling, room.Desirability);
            float charged = def.BaseRent * sim.RentFactor(def.Category);
            float rent = fairRent > 0f ? 1f - SimMath.Smoothstep(1f, balance.RentToleranceMax, charged / fairRent) : 1f;
            sum += balance.SatWeightRent * rent; weights += balance.SatWeightRent;
            sim.Fields.EnsureCurrent();
            if (room.NuisanceLoad > 0f)
            {
                float w = QuietModel.Weight(balance, room.NuisanceLoad, room.NuisanceLoad);
                sum += w * QuietModel.Value(balance, room.NuisanceLoad, room.NuisanceLoad); weights += w;
            }
            return weights > 0f ? SimMath.Clamp01(sum / weights) : 1f;
        }

        /// <summary>
        /// What the room's chance of letting is multiplied by: 1 for a room nobody gave up; for an abandoned one, 0 while
        /// the prospect is at or below the level tenants leave at, rising smoothly to 1 at the level they are content at.
        /// </summary>
        public static float LetFactor(TowerSim sim, RoomState room)
        {
            if (!Abandoned(room)) return 1f;
            // A room a business failed in stands empty for a while, whatever else is true of it (Formulas.md 82).
            if (room.TopFactor == FactorId.Losses) return Game.Simulation.Economy.LossModel.LetFactor(sim, room);
            return SimMath.Smoothstep(sim.Balance.MoveOutThreshold, sim.Balance.RecoverThreshold, Satisfaction(sim, room));
        }
    }

    /// <summary>
    /// Demand for one tenant tier in one category (Formulas.md 20). The market has a fixed mix of tenants: the share
    /// who are of tier 2 or better, and of those the share who are tier 3. The tower holds its own mix. Where it holds
    /// fewer of a tier than the market's mix, demand for that tier is unmet and more of the prospects for a good room
    /// are of that tier; where it holds more, fewer are. Worked out from the rooms as they stand, so nothing is saved.
    /// </summary>
    public struct TierDemand
    {
        /// <summary>Share of the market's tenants in this category who are of this tier or better.</summary>
        public float MarketShare;
        /// <summary>Share of the tower's tenants in this category who are of this tier or better.</summary>
        public float HeldShare;
        /// <summary>-1 (the tower holds twice the market's share or more) through 0 (it matches) to 1 (it holds none).</summary>
        public float Unmet;
        /// <summary>Of the prospects for a room good enough for this tier, the share who are of this tier today.</summary>
        public float EntryShare;

        public static TierDemand For(TowerSim sim, RoomCategory category, int tier)
        {
            BalanceDef balance = sim.Balance;
            var d = new TierDemand { MarketShare = 1f, HeldShare = 1f, EntryShare = 1f };
            if (tier <= 1) return d;
            for (int t = 2; t <= tier; t++) d.MarketShare *= balance.TierEntryShare(t);
            int tenants = 0, held = 0;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState r = rooms[i];
                if (r.Def.Category != category || r.Occupancy != OccupancyState.Occupied || r.Def.BaseRent <= 0) continue;
                tenants++;
                if (r.Tier >= tier) held++;
            }
            d.HeldShare = tenants > 0 ? (float)held / tenants : 0f;
            d.Unmet = d.MarketShare > 0f ? Math.Max(-1f, Math.Min(1f, (d.MarketShare - d.HeldShare) / d.MarketShare)) : -1f;
            d.EntryShare = SimMath.Clamp01(balance.TierEntryShare(tier) * (1f + balance.TierDemandGain * d.Unmet));
            return d;
        }
    }

    internal sealed class OccupancySystem : ISimSystem
    {
        public string Name { get { return "Occupancy"; } }

        public void Run(TowerSim sim)
        {
            BalanceDef balance = sim.Balance;
            int day = sim.CurrentDay;
            // The period that just ended is mostly the previous calendar day.
            bool wasWorkDay = GameClock.DayTypeOf(Math.Max(0, day - 1), balance.DaysPerWeek, balance.WorkDaysPerWeek) == DayType.WorkDay;
            List<RoomState> rooms = sim.State.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                RoomState room = rooms[i];
                RoomDef def = room.Def;
                if (room.Occupancy == OccupancyState.Occupied)
                {
                    room.VisitsYesterday = room.VisitsToday;
                    room.GoodsCostYesterday = room.GoodsCostToday;
                    room.GoodsCostToday = 0;
                    room.ExportedYesterday = room.ExportedToday;
                    room.ExportedToday = 0f;
                    room.MadeYesterday = room.MadeToday; room.MadeToday = 0f;
                    room.CouldMakeYesterday = room.CouldMakeToday; room.CouldMakeToday = 0f;
                    room.VisitsToday = 0;
                    room.HasVisitStats = true;
                    if (room.Cohort != null && room.Cohort.Role == CohortRole.Worker && wasWorkDay && room.OccupantCount > 0)
                        room.Attendance = (float)room.PeakPresentToday / room.OccupantCount;
                    room.PeakPresentToday = room.Present;

                    float grace = def.MoveOutGraceDays > 0f ? def.MoveOutGraceDays : balance.MoveOutGraceDays;
                    if (room.Satisfaction < balance.MoveOutThreshold)
                        room.Grievance += (balance.MoveOutThreshold - room.Satisfaction) / balance.MoveOutThreshold;
                    else if (room.Satisfaction > balance.RecoverThreshold)
                        room.Grievance = Math.Max(0f, room.Grievance - balance.GrievanceRecoveryPerDay);

                    // A business deep in losses is warned about like an unhappy tenant, and leaves the same way (Formulas.md 82).
                    bool warn = room.Grievance >= balance.WarningShare * grace || Game.Simulation.Economy.LossModel.Warned(balance, room);
                    if (warn && !room.WarningActive)
                    {
                        room.WarningActive = true;
                        sim.Events.Raise(new RoomWarningRaised { RoomId = room.Id, TopFactor = room.TopFactor });
                    }
                    else if (!warn && room.WarningActive)
                    {
                        room.WarningActive = false;
                        sim.Events.Raise(new RoomWarningCleared { RoomId = room.Id });
                    }
                    if (room.Grievance >= grace) BeginMoveOut(sim, room, room.TopFactor);
                    else if (Game.Simulation.Economy.LossModel.Leaves(balance, room)) BeginMoveOut(sim, room, FactorId.Losses);
                    else UpdateTier(sim, room);
                }
            }
        }

        /// <summary>Daily tier step (Formulas.md 7.5): sustained high desirability and a content tenant move the room up, sustained low desirability down.</summary>
        private static void UpdateTier(TowerSim sim, RoomState room)
        {
            BalanceDef balance = sim.Balance;
            int max = room.Def.MaxTenantTier;
            if (max <= 1) return;
            int tier = room.Tier;
            if (tier < max && room.Desirability > balance.TierUp(tier) && room.Satisfaction > balance.RecoverThreshold)
                room.TierProgressDays++;
            else if (tier > 1 && room.Desirability < balance.TierDown(tier))
                room.TierProgressDays--;
            else if (room.TierProgressDays > 0) room.TierProgressDays--;
            else if (room.TierProgressDays < 0) room.TierProgressDays++;

            int step = 0;
            if (room.TierProgressDays >= balance.TierDwellDays) step = 1;
            else if (room.TierProgressDays <= -balance.TierDwellDays) step = -1;
            if (step == 0) return;
            room.TierProgressDays = 0;
            room.TierIndex += step;
            sim.Events.Raise(new RoomTierChanged { RoomId = room.Id, OldTier = tier, NewTier = room.Tier });
        }

        /// <summary>New tenants start outside the tower and arrive through an entrance on their own schedule.</summary>
        /// <summary>
        /// Each tenant brings its own interior. The pick is a fixed scramble of the room and the
        /// moment of moving in, so it is repeatable and does not disturb the seeded generator,
        /// and a new tenant never repeats the look of the one before.
        /// </summary>
        private static int PickInterior(TowerSim sim, RoomState room)
        {
            int styles = room.Def.InteriorStyles;
            if (styles <= 1) return styles;
            ulong x = (ulong)room.Id * 0x9E3779B97F4A7C15UL ^ (ulong)sim.State.Clock.Tick * 0xC2B2AE3D27D4EB4FUL;
            x ^= x >> 31; x *= 0xD6E8FEB86659FD93UL; x ^= x >> 32;
            int pick = 1 + (int)(x % (ulong)styles);
            if (pick == room.Interior) pick = pick % styles + 1;
            return pick;
        }

        /// <summary>Evenly spread over minus to plus ScheduleScatterTicks, by the same kind of fixed scramble as the interior.</summary>
        private static int PickScheduleOffset(TowerSim sim, RoomState room)
        {
            int scatter = sim.Balance.ScheduleScatterTicks;
            if (scatter <= 0) return 0;
            ulong x = (ulong)room.Id * 0xD6E8FEB86659FD93UL ^ ((ulong)sim.State.Clock.Tick + 0x51UL) * 0x9E3779B97F4A7C15UL;
            x ^= x >> 29; x *= 0xC2B2AE3D27D4EB4FUL; x ^= x >> 32;
            return (int)(x % (ulong)(2 * scatter + 1)) - scatter;
        }

        internal static void MoveIn(TowerSim sim, RoomState room) { MoveIn(sim, room, 1); }

        internal static void MoveIn(TowerSim sim, RoomState room, int tier)
        {
            room.MoveInProgress = 0f;
            room.Occupancy = OccupancyState.Occupied;
            room.Interior = PickInterior(sim, room);
            room.ScheduleOffset = PickScheduleOffset(sim, room);
            room.OccupantCount = room.Cohort != null ? room.Def.OccupantCapacity : 0;
            room.Outside = room.OccupantCount;
            room.Present = 0;
            room.Satisfaction = sim.Balance.NewTenantSatisfaction;
            room.TierIndex = tier - 1;
            room.Unhired = 0f;
            // A maker's new tenant arrives with its input shelf full (Formulas.md 44).
            for (int slot = 0; slot < room.Def.InputCount; slot++)
            {
                float room_for = room.Def.InputCapacityOf(slot) - room.InputStockOf(slot);
                if (room_for <= 0f) continue;
                sim.State.Economy.Goods.Bought += room_for;
                room.AddInputStock(slot, room_for);
            }
            // A new tenant arrives with full shelves (Formulas.md 34).
            if (room.Def.GoodsPerVisit > 0f && room.Def.StockCapacity > room.Stock)
            {
                sim.State.Economy.Goods.Bought += room.Def.StockCapacity - room.Stock;
                room.Stock = room.Def.StockCapacity;
            }
            room.TierProgressDays = 0;
            room.Grievance = 0f;
            room.WarningActive = false;
            room.HasTripStats = false;
            room.HasVisitStats = false;
            room.TripTicksSum = 0;
            room.TripsCompleted = 0;
            room.TripsFailed = 0;
            room.Attendance = 1f;
            room.PeakPresentToday = 0;
            room.VisitsToday = 0;
            room.TopFactor = FactorId.None;
            for (int i = 0; i < room.TripAccumulators.Length; i++) room.TripAccumulators[i] = 0f;
            sim.Events.Raise(new RoomOccupancyChanged { RoomId = room.Id, Old = OccupancyState.Vacant, New = OccupancyState.Occupied, Reason = FactorId.None });
        }

        internal static void BeginMoveOut(TowerSim sim, RoomState room, FactorId reason)
        {
            room.Occupancy = OccupancyState.MovingOut;
            room.TopFactor = reason;
            sim.Events.Raise(new RoomOccupancyChanged { RoomId = room.Id, Old = OccupancyState.Occupied, New = OccupancyState.MovingOut, Reason = reason });
        }

        internal static void FinishMoveOut(TowerSim sim, RoomState room)
        {
            room.Occupancy = OccupancyState.Vacant;
            room.OccupantCount = 0;
            room.Unhired = 0f;
            room.Outside = 0;
            room.MoveInProgress = 0f;
            room.Grievance = 0f;
            room.Losses = 0f;
            room.IncidentHurt = 0f;
            room.ProfitTrend = 0f;
            room.VacatedOnDay = sim.CurrentDay;
            if (room.WarningActive)
            {
                room.WarningActive = false;
                sim.Events.Raise(new RoomWarningCleared { RoomId = room.Id });
            }
            // LastBreakdown and TopFactor are kept so the vacant room still shows why the tenant left.
            sim.Events.Raise(new RoomOccupancyChanged { RoomId = room.Id, Old = OccupancyState.MovingOut, New = OccupancyState.Vacant, Reason = room.TopFactor });
            if (!room.DemolishWhenVacant) return;
            room.DemolishWhenVacant = false;
            // The floor plate under the room stays, so nothing above loses its support.
            BuildRules.RemoveRoom(sim, room);
        }
    }
}
