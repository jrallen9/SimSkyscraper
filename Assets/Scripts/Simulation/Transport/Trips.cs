using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Unity.Scripting.LifecycleManagement;

namespace Game.Simulation.Transport
{
    /// <summary>
    /// Life cycle of trip batches (ADR002): creation and merging, planning, queueing, arrival,
    /// giving up. Every person stays in a room count or a batch at all times; nothing here
    /// moves anyone between floors, only transports do that.
    /// </summary>
    internal static class Trips
    {
        // Scratch buffer: its contents never carry over between calls.
        [ThreadStatic, NoAutoStaticsCleanup] private static List<RouteLeg> _scratch;

        private static List<RouteLeg> Scratch
        {
            get { return _scratch ?? (_scratch = new List<RouteLeg>()); }
        }

        /// <summary>Porters may use service elevators; people may not (Formulas.md 35).</summary>
        private static TransportGraph GraphFor(TowerSim sim, BatchState b)
        {
            return b.CohortRoomId == VisitorState.FreightCohort ? sim.FreightGraph : sim.Graph;
        }

        public static bool CanGiveUp(BatchState b)
        {
            return !b.Returning && b.Purpose != TripPurpose.Return && b.Purpose != TripPurpose.MoveOut;
        }

        /// <summary>
        /// Starts count people of a cohort on a trip. The caller has already taken them out of
        /// the room or outside count. Joins a batch that set off moments ago when it can.
        /// </summary>
        public static void Spawn(TowerSim sim, RoomState cohort, RoomState origin, RoomState destination, TripPurpose purpose, int count, List<RouteLeg> legs)
        {
            Spawn(sim, cohort.Id, origin, destination, purpose, count, legs);
        }

        /// <summary>As above, for a cohort id. <see cref="VisitorState.OutsideCohort"/> starts outside visitors, who belong to no room.</summary>
        public static void Spawn(TowerSim sim, int cohortId, RoomState origin, RoomState destination, TripPurpose purpose, int count, List<RouteLeg> legs, float insideShare = 0f, bool collecting = false, bool exporting = false, bool forInput = false, int inputSlot = 0)
        {
            BalanceDef balance = sim.Balance;
            long tick = sim.State.Clock.Tick;
            List<BatchState> batches = sim.State.Batches;
            for (int i = batches.Count - 1; i >= 0 && count > 0; i--)
            {
                BatchState b = batches[i];
                if (b.StartedTick < tick - balance.BatchMergeTicks) break;
                if (b.CohortRoomId != cohortId || b.OriginRoomId != origin.Id || b.DestinationRoomId != destination.Id || b.Purpose != purpose || b.Collecting != collecting || b.Exporting != exporting || b.ForInput != forInput || b.InputSlot != inputSlot) continue;
                if (b.Returning || b.NeedsReplan || b.Phase != BatchPhase.Walking || b.LegIndex != 0 || b.Count <= 0 || b.Count >= balance.MaxBatchSize) continue;
                int join = Math.Min(count, balance.MaxBatchSize - b.Count);
                b.InsideShare = (b.InsideShare * b.Count + insideShare * join) / (b.Count + join);
                b.Count += join;
                count -= join;
            }
            while (count > 0)
            {
                int n = Math.Min(count, balance.MaxBatchSize);
                count -= n;
                var batch = new BatchState
                {
                    Id = sim.State.NextBatchId++,
                    Count = n,
                    CohortRoomId = cohortId,
                    OriginRoomId = origin.Id,
                    DestinationRoomId = destination.Id,
                    Purpose = purpose,
                    Collecting = collecting,
                    Exporting = exporting,
                    ForInput = forInput,
                    InputSlot = inputSlot,
                    Column = origin.AccessColumn,
                    Row = origin.AccessRow,
                    Floor = origin.Floor,
                    StartedTick = tick,
                    InsideShare = insideShare,
                };
                batch.Legs.AddRange(legs);
                sim.AddBatch(batch);
                BeginLeg(sim, batch);
            }
        }

        /// <summary>Starts the batch on its current leg; walks of zero length are passed through at once.</summary>
        public static void BeginLeg(TowerSim sim, BatchState b)
        {
            while (true)
            {
                if (b.LegIndex >= b.Legs.Count) { Arrive(sim, b); return; }
                RouteLeg leg = b.Legs[b.LegIndex];
                if (leg.Kind == LegKind.Walk)
                {
                    if (leg.Ticks <= 0)
                    {
                        b.Column = leg.ToColumn; b.Row = leg.ToRow;
                        b.LegIndex++;
                        continue;
                    }
                    b.Phase = BatchPhase.Walking;
                    b.LegProgressTicks = 0;
                    return;
                }
                TransportState t = sim.FindTransport(leg.TransportId);
                if (t == null || t.Closing) { Replan(sim, b); return; }
                Enqueue(sim, b, t, leg);
                return;
            }
        }

        private static void Enqueue(TowerSim sim, BatchState b, TransportState t, RouteLeg leg)
        {
            long tick = sim.State.Clock.Tick;
            QueueState q = t.QueueAt(leg.FromFloor, leg.ToFloor > leg.FromFloor ? 1 : -1);
            q.Entries.Add(new QueueEntry { BatchId = b.Id, EnqueuedTick = tick });
            q.People += b.Count;
            b.Phase = BatchPhase.Queued;
            b.QueueEnterTick = tick;
            b.TriedReroute = false;
            if (!q.Overflowing && q.People > sim.Balance.QueueOverflowPeople)
            {
                q.Overflowing = true;
                sim.Events.Raise(new QueueOverflow { TransportId = t.Id, Floor = leg.FromFloor, QueueLength = q.People });
            }
        }

        public static void RemoveFromQueue(TowerSim sim, BatchState b)
        {
            if (b.Phase != BatchPhase.Queued) return;
            b.Phase = BatchPhase.Walking;
            RouteLeg leg = b.Legs[b.LegIndex];
            TransportState t = sim.FindTransport(leg.TransportId);
            if (t == null) return;
            QueueState q = t.QueueAt(leg.FromFloor, leg.ToFloor > leg.FromFloor ? 1 : -1);
            for (int i = 0; i < q.Entries.Count; i++)
            {
                if (q.Entries[i].BatchId != b.Id) continue;
                q.Entries.RemoveAt(i);
                q.People -= b.Count;
                break;
            }
            if (q.Overflowing && q.People * 2 <= sim.Balance.QueueOverflowPeople) q.Overflowing = false;
        }

        /// <summary>Takes n people out of a batch as a new batch with the same trip and position.</summary>
        public static BatchState Split(TowerSim sim, BatchState b, int n)
        {
            var part = new BatchState
            {
                Id = sim.State.NextBatchId++,
                Count = n,
                CohortRoomId = b.CohortRoomId,
                OriginRoomId = b.OriginRoomId,
                DestinationRoomId = b.DestinationRoomId,
                Purpose = b.Purpose,
                Returning = b.Returning,
                LegIndex = b.LegIndex,
                LegProgressTicks = b.LegProgressTicks,
                Phase = b.Phase,
                Column = b.Column,
                Row = b.Row,
                Floor = b.Floor,
                StartedTick = b.StartedTick,
                QueueEnterTick = b.QueueEnterTick,
                TriedReroute = b.TriedReroute,
                NeedsReplan = b.NeedsReplan,
                // Porters: the part keeps what kind of load it is, and takes its share of any waste on the carts.
                InsideShare = b.InsideShare,
                Collecting = b.Collecting,
                Exporting = b.Exporting,
                ForInput = b.ForInput,
                Waste = b.Count > 0 ? b.Waste * n / b.Count : 0f,
            };
            b.Waste -= part.Waste;
            part.Legs.AddRange(b.Legs);
            b.Count -= n;
            sim.AddBatch(part);
            return part;
        }

        /// <summary>The room the batch is heading for now. Substitutes another entrance when its entrance was demolished.</summary>
        private static RoomState ResolveTarget(TowerSim sim, BatchState b)
        {
            int id = b.Returning ? b.OriginRoomId : b.DestinationRoomId;
            RoomState room = sim.FindRoom(id);
            if (room != null) return room;
            bool wasVisitRoom = (b.Purpose == TripPurpose.ToFood || b.Purpose == TripPurpose.ToLeisure || b.Purpose == TripPurpose.ToShop) && !b.Returning;
            if (wasVisitRoom || (id == b.CohortRoomId && id != VisitorState.OutsideCohort)) return null;
            RoomState best = null;
            float bestCost = float.PositiveInfinity;
            List<RouteLeg> scratch = Scratch;
            for (int i = 0; i < sim.Entrances.Count; i++)
            {
                RoomState e = sim.Entrances[i];
                float cost; bool waits;
                if (!GraphFor(sim, b).Find(b.Column, b.Row, b.Floor, e.AccessColumn, e.AccessRow, e.Floor, scratch, out cost, null, null, out waits)) continue;
                if (cost < bestCost) { bestCost = cost; best = e; }
            }
            if (best == null && sim.Entrances.Count > 0) best = sim.Entrances[0];
            if (best == null) return null;
            if (b.Returning) b.OriginRoomId = best.Id; else b.DestinationRoomId = best.Id;
            return best;
        }

        /// <summary>Plans again from where the batch stands. Keeps its place in a queue if the new route starts with the same ride.</summary>
        public static void Replan(TowerSim sim, BatchState b)
        {
            b.NeedsReplan = false;
            RoomState target = ResolveTarget(sim, b);
            if (target == null)
            {
                RemoveFromQueue(sim, b);
                if (CanGiveUp(b)) GiveUp(sim, b, TripFailReason.DestinationClosed);
                else b.Phase = BatchPhase.Stranded;
                return;
            }
            List<RouteLeg> scratch = Scratch;
            float cost; bool waits;
            bool found = target.HasAccess && GraphFor(sim, b).Find(b.Column, b.Row, b.Floor, target.AccessColumn, target.AccessRow, target.Floor, scratch, out cost, null, null, out waits);
            if (!found)
            {
                RemoveFromQueue(sim, b);
                if (CanGiveUp(b)) GiveUp(sim, b, TripFailReason.NoRoute);
                else b.Phase = BatchPhase.Stranded;
                return;
            }
            if (b.Phase == BatchPhase.Queued && SameFirstRide(b, scratch))
            {
                b.Legs.Clear();
                for (int i = 1; i < scratch.Count; i++) b.Legs.Add(scratch[i]);
                b.LegIndex = 0;
                return;
            }
            RemoveFromQueue(sim, b);
            b.Legs.Clear();
            b.Legs.AddRange(scratch);
            b.LegIndex = 0;
            BeginLeg(sim, b);
        }

        private static bool SameFirstRide(BatchState b, List<RouteLeg> fresh)
        {
            if (fresh.Count < 2 || fresh[0].Ticks != 0 || fresh[1].Kind != LegKind.Ride) return false;
            RouteLeg current = b.Legs[b.LegIndex];
            RouteLeg next = fresh[1];
            return current.TransportId == next.TransportId && current.FromFloor == next.FromFloor &&
                   (current.ToFloor > current.FromFloor) == (next.ToFloor > next.FromFloor);
        }

        /// <summary>Patience ran out (Formulas.md section 2): switch only if another route is cheaper by the margin.</summary>
        public static void TryReroute(TowerSim sim, BatchState b)
        {
            RoomState target = ResolveTarget(sim, b);
            if (target == null || !target.HasAccess) return;
            List<RouteLeg> scratch = Scratch;
            float cost; bool waits;
            if (!GraphFor(sim, b).Find(b.Column, b.Row, b.Floor, target.AccessColumn, target.AccessRow, target.Floor, scratch, out cost, null, null, out waits)) return;
            if (SameFirstRide(b, scratch)) return;
            if (cost >= RemainingCost(sim, b) * (1f - sim.Balance.RouteSwitchMargin)) return;
            RemoveFromQueue(sim, b);
            b.Legs.Clear();
            b.Legs.AddRange(scratch);
            b.LegIndex = 0;
            BeginLeg(sim, b);
        }

        private static float RemainingCost(TowerSim sim, BatchState b)
        {
            float cost = 0f;
            TransportState last = null;
            int walkSince = 0;
            for (int i = b.LegIndex; i < b.Legs.Count; i++)
            {
                RouteLeg leg = b.Legs[i];
                if (leg.Kind == LegKind.Walk) { cost += leg.Ticks; walkSince += leg.Ticks; continue; }
                TransportState t = sim.FindTransport(leg.TransportId);
                if (t == null) return float.PositiveInfinity;
                cost += GraphFor(sim, b).RideCost(t, leg.FromFloor, leg.ToFloor);
                // Same rule as the route search: carrying on up a stairwell is not a change of transport.
                bool stairwell = last != null && walkSince == 0 && last.Def.Kind == TransportKind.Stairs && t.Def.Kind == TransportKind.Stairs;
                if (last != null && !stairwell) cost += sim.Balance.TransferPenalty;
                last = t;
                walkSince = 0;
            }
            return cost;
        }

        /// <summary>The trip is abandoned: it is counted and reported as failed, and the people walk back to where they started.</summary>
        public static void GiveUp(TowerSim sim, BatchState b, TripFailReason reason)
        {
            if (b.CohortRoomId == VisitorState.FreightCohort)
            {
                Game.Simulation.Economy.FreightSystem.TurnBack(sim, b);
                RemoveFromQueue(sim, b);
                b.Returning = true;
                Replan(sim, b);
                return;
            }
            RoomState cohort = sim.CohortRoom(b.CohortRoomId);
            // Outside visitors who turn back are counted on the visitor tally, not as a tenant's failed trip.
            if (cohort == null) sim.State.Visitors.TurnedBackToday += b.Count;
            else
            {
                cohort.TripsFailed += b.Count;
                sim.Events.Raise(new TripFailed { OriginRoomId = b.OriginRoomId, DestinationRoomId = b.DestinationRoomId, Count = b.Count, Reason = reason });
            }
            RemoveFromQueue(sim, b);
            b.Returning = true;
            Replan(sim, b);
        }

        private static void Arrive(TowerSim sim, BatchState b)
        {
            RoomState cohort = sim.CohortRoom(b.CohortRoomId);
            RoomState place = sim.FindRoom(b.Returning ? b.OriginRoomId : b.DestinationRoomId);
            if (place == null) { Replan(sim, b); return; }
            if (b.CohortRoomId == VisitorState.FreightCohort) { Game.Simulation.Economy.FreightSystem.Arrive(sim, b, place); return; }
            long tick = sim.State.Clock.Tick;
            int n = b.Count;
            if (cohort != null && place.Id == cohort.Id)
            {
                cohort.Present += n;
                if (cohort.Present > cohort.PeakPresentToday) cohort.PeakPresentToday = cohort.Present;
            }
            else if (place.Def.Category == RoomCategory.Entrance)
            {
                if (cohort != null) cohort.Outside += n;
                else sim.State.Visitors.Inside -= n; // an outside visitor leaves the tower
            }
            else
            {
                // A visit. People turned away at the door go back; a batch that already gave up is let back in.
                int accepted = n;
                if (!b.Returning)
                {
                    bool open = place.TakesVisitors;
                    accepted = open ? Math.Max(0, Math.Min(n, place.Def.VisitorCapacity - place.Visitors)) : 0;
                    // A shop can serve only as many as it has goods for (Formulas.md 34).
                    if (place.Def.GoodsPerVisit > 0f) accepted = Math.Min(accepted, (int)(place.Stock / place.Def.GoodsPerVisit));
                    if (accepted < n)
                    {
                        if (accepted > 0)
                        {
                            if (cohort != null)
                            {
                                cohort.TripTicksSum += (tick - b.StartedTick) * accepted;
                                cohort.TripsCompleted += accepted;
                            }
                            StartVisit(sim, place, cohort, accepted);
                        }
                        b.Count = n - accepted;
                        GiveUp(sim, b, open ? TripFailReason.DestinationFull : TripFailReason.DestinationClosed);
                        return;
                    }
                }
                StartVisit(sim, place, cohort, accepted);
            }
            if (!b.Returning && cohort != null)
            {
                cohort.TripTicksSum += (tick - b.StartedTick) * n;
                cohort.TripsCompleted += n;
            }
            b.Count = 0; // removed by the transport system's sweep
        }

        private static void StartVisit(TowerSim sim, RoomState place, RoomState cohort, int n)
        {
            int cohortId = cohort == null ? VisitorState.OutsideCohort : cohort.Id;
            sim.State.Visits.Add(new VisitState { RoomId = place.Id, CohortRoomId = cohortId, Count = n, LeaveTick = sim.State.Clock.Tick + sim.Balance.VisitTicks });
            place.Visitors += n;
            place.VisitsToday += n;
            if (place.Def.GoodsPerVisit > 0f)
            {
                // Customers use goods and leave waste (Formulas.md 37).
                float used = Math.Min(place.Stock, n * place.Def.GoodsPerVisit);
                place.TakeStock(used);
                float waste = used * sim.Balance.WastePerUnit * sim.WasteFactor;
                place.Waste += waste;
                sim.State.Economy.Goods.Used += used;
                sim.State.Economy.Goods.WasteMade += waste;
            }
            if (cohort != null) cohort.AtVisit += n;
        }

        /// <summary>The entrance with the cheapest route to or from a room; null if none connects.</summary>
        public static RoomState BestEntrance(TowerSim sim, RoomState room, bool towardEntrance, out RouteEntry route)
        {
            route = null;
            RoomState best = null;
            for (int i = 0; i < sim.Entrances.Count; i++)
            {
                RoomState e = sim.Entrances[i];
                RouteEntry entry = towardEntrance ? sim.Routes.Get(room, e) : sim.Routes.Get(e, room);
                if (!entry.Found) continue;
                if (route == null || entry.Cost < route.Cost) { route = entry; best = e; }
            }
            return best;
        }
    }
}
