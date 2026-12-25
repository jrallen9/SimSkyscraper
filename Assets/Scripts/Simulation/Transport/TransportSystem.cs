using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Tower;

namespace Game.Simulation.Transport
{
    /// <summary>
    /// Moves batches along their routes every tick (Formulas.md section 2): walking, stairs with a
    /// flow limit, and elevator cars simulated one by one with queues and automatic dispatch (OD-18).
    /// </summary>
    internal sealed class TransportSystem : ISimSystem
    {
        private const float AtFloorEpsilon = 0.0001f;
        /// <summary>Larger than any shaft is tall: puts a peak mode's own calls ahead of every other call when cars choose.</summary>
        private const int PeakBias = 100000;

        public string Name { get { return "Transport"; } }

        public void Run(TowerSim sim)
        {
            List<BatchState> batches = sim.State.Batches;
            List<TransportState> transports = sim.State.Transports;
            if (batches.Count == 0 && sim.ClosingTransports == 0 && !AnyCarOffItsWaitingFloor(sim, transports))
            {
                // Idle cars with nobody waiting have nothing to do.
                return;
            }

            long tick = sim.State.Clock.Tick;
            float giveUpFactor = sim.Balance.GiveUpFactor;
            // New batches (splits) are appended while this runs; they are stepped from the next tick.
            int count = batches.Count;
            for (int i = 0; i < count; i++)
            {
                BatchState b = batches[i];
                if (b.Count <= 0 || b.Phase == BatchPhase.Riding) continue;
                if (b.NeedsReplan) { Trips.Replan(sim, b); continue; }
                if (b.Phase == BatchPhase.Walking)
                {
                    RouteLeg leg = b.Legs[b.LegIndex];
                    if (++b.LegProgressTicks < leg.Ticks) continue;
                    b.Column = leg.ToColumn; b.Row = leg.ToRow;
                    b.LegIndex++;
                    Trips.BeginLeg(sim, b);
                }
                else if (b.Phase == BatchPhase.Queued)
                {
                    int patience = sim.PatienceOf(b);
                    long waited = tick - b.QueueEnterTick;
                    if (!b.TriedReroute && waited >= patience)
                    {
                        b.TriedReroute = true;
                        Trips.TryReroute(sim, b);
                    }
                    else if (waited >= giveUpFactor * patience && Trips.CanGiveUp(b))
                    {
                        Trips.GiveUp(sim, b, TripFailReason.QueueTimeout);
                    }
                }
            }

            for (int i = 0; i < transports.Count; i++)
            {
                TransportState t = transports[i];
                if (t.Def.Kind == TransportKind.Stairs) StepStairs(sim, t);
                else for (int c = 0; c < t.Cars.Count; c++) StepCar(sim, t, t.Cars[c], c);
            }

            if (sim.ClosingTransports > 0) FinishClosing(sim);

            // Sweep finished batches, keeping ID order.
            int write = 0;
            for (int i = 0; i < batches.Count; i++)
            {
                BatchState b = batches[i];
                if (b.Count <= 0) { sim.BatchesById.Remove(b.Id); continue; }
                batches[write++] = b;
            }
            if (write < batches.Count) batches.RemoveRange(write, batches.Count - write);
        }

        /// <summary>
        /// The floor a car with no call should go to wait at, or null to stay put. Up-peak cars
        /// wait at the entry floor; cars on random each take their own stretch of the shaft; the
        /// rest use their waiting floor. A waiting floor the shaft no longer reaches is ignored.
        /// </summary>
        private static int? IdleFloorOf(TowerSim sim, TransportState t, CarState car, int carIndex)
        {
            if (!car.Scheduled || t.Closing) return null;
            TrafficMode mode = sim.CarMode(car);
            if (mode == TrafficMode.UpPeak) return t.EntryFloor;
            if (mode == TrafficMode.Random)
            {
                int group = 0, place = 0;
                for (int i = 0; i < t.Cars.Count; i++)
                {
                    CarState other = t.Cars[i];
                    if (!other.Scheduled || sim.CarMode(other) != TrafficMode.Random) continue;
                    if (i < carIndex) place++;
                    group++;
                }
                return t.BottomFloor + (t.TopFloor - t.BottomFloor) * (2 * place + 1) / (2 * group);
            }
            if (!car.HasWaitingFloor || car.WaitingFloor < t.BottomFloor || car.WaitingFloor > t.TopFloor) return null;
            return car.WaitingFloor;
        }

        private static bool AnyCarOffItsWaitingFloor(TowerSim sim, List<TransportState> transports)
        {
            for (int i = 0; i < transports.Count; i++)
            {
                TransportState t = transports[i];
                for (int c = 0; c < t.Cars.Count; c++)
                {
                    int? wait = IdleFloorOf(sim, t, t.Cars[c], c);
                    if (wait.HasValue && Math.Abs(t.Cars[c].Position - wait.Value) > AtFloorEpsilon) return true;
                }
            }
            return false;
        }

        /// <summary>A call the mode does not favour: for up-peak any call away from the entry floor, for down-peak any call that does not head for it.</summary>
        private static bool IsSideCall(TrafficMode mode, TransportState t, int floor, int direction)
        {
            int entry = t.EntryFloor;
            if (mode == TrafficMode.UpPeak) return floor != entry;
            if (mode == TrafficMode.DownPeak) return floor == entry || direction != (floor > entry ? -1 : 1);
            return false;
        }

        /// <summary>Whether another car of this shaft in the same mode is already on its way to a side call. Each group spares one car for those.</summary>
        private static bool GroupHasCarOnSideCall(TowerSim sim, TransportState t, int carIndex, TrafficMode mode)
        {
            for (int i = 0; i < t.Cars.Count; i++)
            {
                CarState other = t.Cars[i];
                if (i == carIndex || !other.Scheduled || !other.HasTarget || sim.CarMode(other) != mode) continue;
                if (IsSideCall(mode, t, other.TargetFloor, other.TargetDirection)) return true;
            }
            return false;
        }

        /// <summary>People at the head of this queue have waited half as long as it takes them to give up: every mode answers such a call first.</summary>
        private static bool Overdue(TowerSim sim, QueueState q)
        {
            if (q.Entries.Count == 0) return false;
            QueueEntry head = q.Entries[0];
            return sim.State.Clock.Tick - head.EnqueuedTick >= sim.Balance.GiveUpFactor * sim.PatienceOf(sim.BatchesById[head.BatchId]) / 2f;
        }

        private static void CountRiders(TowerSim sim, TransportState t, int fromFloor, int toFloor, int people)
        {
            int day = sim.CurrentDay;
            if (t.StatsDay != day)
            {
                bool next = t.StatsDay == day - 1;
                for (int h = 0; h < 24; h++)
                {
                    t.RidersFromEntryYesterday[h] = next ? t.RidersFromEntry[h] : 0;
                    t.RidersToEntryYesterday[h] = next ? t.RidersToEntry[h] : 0;
                    t.RidersBetweenYesterday[h] = next ? t.RidersBetween[h] : 0;
                    t.RidersFromEntry[h] = 0; t.RidersToEntry[h] = 0; t.RidersBetween[h] = 0;
                }
                t.StatsDay = day;
            }
            int hour = GameClock.Hour(sim.State.Clock.Tick), entry = t.EntryFloor;
            if (fromFloor == entry) t.RidersFromEntry[hour] += people;
            else if (toFloor == entry) t.RidersToEntry[hour] += people;
            else t.RidersBetween[hour] += people;
        }

        private static void RecordBoarding(TowerSim sim, QueueState q, long enqueuedTick)
        {
            long tick = sim.State.Clock.Tick;
            float dt = Math.Max(1, tick - q.LastEmaTick);
            q.WaitEma = SimMath.Approach(q.WaitEma, tick - enqueuedTick, sim.Balance.WaitEmaTau, dt);
            q.LastEmaTick = tick;
            q.LastBoardTick = tick;
            if (q.Overflowing && q.People * 2 <= sim.Balance.QueueOverflowPeople) q.Overflowing = false;
        }

        /// <summary>A batch steps off a transport onto the landing cell and carries on.</summary>
        private static void Land(TowerSim sim, BatchState b)
        {
            RouteLeg leg = b.Legs[b.LegIndex];
            b.Floor = leg.ToFloor;
            b.Column = leg.ToColumn;
            b.Row = leg.ToRow;
            b.LegIndex++;
            b.Phase = BatchPhase.Walking;
            if (b.NeedsReplan) Trips.Replan(sim, b);
            else Trips.BeginLeg(sim, b);
        }

        // ---- Stairs ----

        private static void StepStairs(TowerSim sim, TransportState t)
        {
            List<ClimbState> climbers = t.Climbers;
            if (climbers.Count > 0)
            {
                int write = 0;
                for (int i = 0; i < climbers.Count; i++)
                {
                    ClimbState c = climbers[i];
                    c.TicksLeft -= 1f;
                    if (c.TicksLeft <= 0f) { Land(sim, sim.BatchesById[c.BatchId]); continue; }
                    climbers[write++] = c;
                }
                if (write < climbers.Count) climbers.RemoveRange(write, climbers.Count - write);
            }
            if (t.Closing) return;
            for (int qi = 0; qi < 2; qi++)
            {
                QueueState q = t.Queues[qi];
                int flow = t.Def.FlowPerTick;
                while (flow > 0 && q.Entries.Count > 0)
                {
                    QueueEntry entry = q.Entries[0];
                    BatchState b = sim.BatchesById[entry.BatchId];
                    int take = Math.Min(b.Count, flow);
                    BatchState rider = b;
                    if (take < b.Count) rider = Trips.Split(sim, b, take);
                    else q.Entries.RemoveAt(0);
                    q.People -= take;
                    flow -= take;
                    rider.Phase = BatchPhase.Riding;
                    RouteLeg leg = rider.Legs[rider.LegIndex];
                    climbers.Add(new ClimbState { BatchId = rider.Id, TicksLeft = Math.Abs(leg.ToFloor - leg.FromFloor) * t.Def.TicksPerFloor });
                    RecordBoarding(sim, q, entry.EnqueuedTick);
                }
            }
        }

        // ---- Elevators ----

        private static int RidersStaying(TowerSim sim, CarState car, int floor)
        {
            int staying = 0;
            for (int i = 0; i < car.Riders.Count; i++)
            {
                BatchState b = sim.BatchesById[car.Riders[i]];
                if (b.Legs[b.LegIndex].ToFloor != floor) staying += b.Count;
            }
            return staying;
        }

        private static bool Callable(TransportState t, int floor, int direction, int carIndex)
        {
            if (direction == 0) return false;
            if (direction > 0 ? floor >= t.TopFloor : floor <= t.BottomFloor) return false;
            QueueState q = t.QueueAt(floor, direction);
            return q.People > 0 && (q.ClaimCar < 0 || q.ClaimCar == carIndex);
        }

        /// <summary>Collective keeps calls in the order they were made: on the way a car takes only a call made no later than the one it serves.</summary>
        private static bool InOrder(TransportState t, CarState car, int floor, int direction, DispatchType dispatch)
        {
            if (dispatch != DispatchType.Collective) return true;
            QueueState q = t.QueueAt(floor, direction);
            return q.Entries.Count > 0 && q.Entries[0].EnqueuedTick <= car.ServedCallTick;
        }

        /// <summary>Which queue the car would board at this floor right now; 0 for none.</summary>
        private static int BoardDirection(TowerSim sim, TransportState t, CarState car, int carIndex, int floor)
        {
            if (t.Closing) return 0;
            DispatchType dispatch = sim.CarDispatch(car);
            // Push-button: one call at a time. A loaded car passes everyone, and so does an empty one on its way to its call.
            if (dispatch == DispatchType.PushButton)
            {
                if (car.RiderCount > 0) return 0;
                if (car.HasTarget) return car.TargetFloor == floor ? car.TargetDirection : 0;
            }
            int staying = RidersStaying(sim, car, floor);
            if (staying > 0)
                return staying < t.Def.CarCapacity && Callable(t, floor, car.Direction, carIndex) && InOrder(t, car, floor, car.Direction, dispatch) ? car.Direction : 0;
            if (car.HasTarget)
            {
                if (car.TargetFloor == floor) return car.TargetDirection;
                int toward = car.TargetFloor > floor ? 1 : -1;
                return Callable(t, floor, toward, carIndex) && InOrder(t, car, floor, toward, dispatch) ? toward : 0;
            }
            if (car.Direction != 0 && Callable(t, floor, car.Direction, carIndex)) return car.Direction;
            if (Callable(t, floor, 1, carIndex)) return 1;
            if (Callable(t, floor, -1, carIndex)) return -1;
            return 0;
        }

        private static void StepCar(TowerSim sim, TransportState t, CarState car, int carIndex)
        {
            if (car.StopTicksLeft > 0f)
            {
                car.StopTicksLeft -= 1f;
                if (car.StopTicksLeft > 0f) return;
                car.StopTicksLeft = 0f;
            }
            // Short of power the cars slow in proportion; they never stop (Formulas.md 39).
            float move = t.Def.FloorsPerTick * (t.Def.PowerPerCar > 0f ? SimMath.Lerp(sim.Balance.PowerMinSpeedShare, 1f, sim.State.Economy.Utilities.Ratio[(int)UtilityKind.Power]) : 1f);
            // A broken car crawls; it never stops, so a tower with one shaft is slowed, not stranded (Formulas.md 48).
            if (car.Fault > 0f) move *= sim.Balance.FaultSpeedShare;
            // A car passes at most FloorsPerTick floors a tick; the guard is that many decisions plus the start.
            for (int guard = 0; guard < 64; guard++)
            {
                int floor = (int)Math.Round(car.Position);
                if (Math.Abs(car.Position - floor) < AtFloorEpsilon)
                {
                    car.Position = floor;
                    bool riderGetsOff = car.RiderCount > 0 && RidersStaying(sim, car, floor) < car.RiderCount;
                    if (riderGetsOff || BoardDirection(sim, t, car, carIndex, floor) != 0)
                    {
                        Stop(sim, t, car, carIndex, floor);
                        return;
                    }
                    ChooseDirection(sim, t, car, carIndex, floor);
                    if (car.Direction == 0) return;
                }
                if (move <= 0f) return;
                float next = car.Direction > 0 ? (float)Math.Floor(car.Position + AtFloorEpsilon) + 1f : (float)Math.Ceiling(car.Position - AtFloorEpsilon) - 1f;
                float distance = Math.Abs(next - car.Position);
                if (distance <= move + AtFloorEpsilon)
                {
                    car.Position = next;
                    move -= distance;
                    continue;
                }
                car.Position += car.Direction * move;
                return;
            }
        }

        /// <summary>
        /// Destination control, choosing who boards next: the people whose floor is nearest the floor the
        /// car is already going to (the first rider's, or the oldest waiter's when it is empty). The oldest
        /// call always goes first once it is overdue, so nobody is passed over for ever.
        /// </summary>
        private static int NextWithNearDestination(TowerSim sim, QueueState q, CarState car)
        {
            if (Overdue(sim, q)) return 0;
            BatchState anchorBatch = car.RiderCount > 0 ? sim.BatchesById[car.Riders[0]] : sim.BatchesById[q.Entries[0].BatchId];
            int anchor = anchorBatch.Legs[anchorBatch.LegIndex].ToFloor;
            int best = 0, bestGap = int.MaxValue;
            for (int i = 0; i < q.Entries.Count; i++)
            {
                BatchState b = sim.BatchesById[q.Entries[i].BatchId];
                int gap = Math.Abs(b.Legs[b.LegIndex].ToFloor - anchor);
                if (gap < bestGap) { bestGap = gap; best = i; }
            }
            return best;
        }

        private static void Stop(TowerSim sim, TransportState t, CarState car, int carIndex, int floor)
        {
            // Unload.
            if (car.RiderCount > 0)
            {
                int write = 0;
                for (int i = 0; i < car.Riders.Count; i++)
                {
                    BatchState b = sim.BatchesById[car.Riders[i]];
                    if (b.Legs[b.LegIndex].ToFloor == floor)
                    {
                        car.RiderCount -= b.Count;
                        Land(sim, b);
                        continue;
                    }
                    car.Riders[write++] = car.Riders[i];
                }
                if (write < car.Riders.Count) car.Riders.RemoveRange(write, car.Riders.Count - write);
            }

            // Board.
            bool arrivedEmpty = car.RiderCount == 0;
            int boarders = 0;
            int direction = BoardDirection(sim, t, car, carIndex, floor);
            bool atEnd = direction > 0 ? floor >= t.TopFloor : floor <= t.BottomFloor;
            if (direction != 0 && !atEnd)
            {
                QueueState q = t.QueueAt(floor, direction);
                if (car.RiderCount == 0 && q.Entries.Count > 0) car.ServedCallTick = q.Entries[0].EnqueuedTick;
                int space = t.Def.CarCapacity - car.RiderCount;
                bool grouping = sim.CarDispatch(car) == DispatchType.Destination;
                while (space > 0 && q.Entries.Count > 0)
                {
                    // Destination control: riders for the same or neighbouring floors go in one car, so it makes few stops.
                    int at = grouping ? NextWithNearDestination(sim, q, car) : 0;
                    QueueEntry entry = q.Entries[at];
                    BatchState b = sim.BatchesById[entry.BatchId];
                    int take = Math.Min(b.Count, space);
                    BatchState rider = b;
                    if (take < b.Count) rider = Trips.Split(sim, b, take);
                    else q.Entries.RemoveAt(at);
                    q.People -= take;
                    space -= take;
                    boarders += take;
                    rider.Phase = BatchPhase.Riding;
                    car.Riders.Add(rider.Id);
                    car.RiderCount += take;
                    CountRiders(sim, t, floor, rider.Legs[rider.LegIndex].ToFloor, take);
                    RecordBoarding(sim, q, entry.EnqueuedTick);
                }
                if (q.ClaimCar == carIndex) q.ClaimCar = -1;
                car.Direction = direction;
            }
            if (car.HasTarget && car.TargetFloor == floor && (direction == 0 || direction == car.TargetDirection))
            {
                if (!(car.TargetDirection > 0 ? floor >= t.TopFloor : floor <= t.BottomFloor))
                {
                    QueueState claimed = t.QueueAt(floor, car.TargetDirection);
                    if (claimed.ClaimCar == carIndex) claimed.ClaimCar = -1;
                }
                car.HasTarget = false;
            }
            if (car.RiderCount == 0 && !car.HasTarget) car.Direction = 0;
            car.StopTicksLeft = t.Def.StopTicks + boarders * sim.Balance.BoardTicksPerPerson;
            // Up-peak: a car that is not yet well filled holds its doors a little at the entry floor.
            if (boarders > 0 && floor == t.EntryFloor && car.Scheduled && sim.CarMode(car) == TrafficMode.UpPeak)
            {
                long tick = sim.State.Clock.Tick;
                if (arrivedEmpty) car.DwellUntilTick = tick + sim.Balance.UpPeakDwellTicks;
                if (car.RiderCount < sim.Balance.UpPeakLoadShare * t.Def.CarCapacity && tick < car.DwellUntilTick)
                    car.StopTicksLeft = Math.Max(car.StopTicksLeft, car.DwellUntilTick - tick);
            }
        }

        /// <summary>
        /// Dispatch (Formulas.md section 2): a car with riders keeps its direction; an empty car goes
        /// to the call it has taken; an idle car takes the nearest call no other car has taken.
        /// </summary>
        private static void ChooseDirection(TowerSim sim, TransportState t, CarState car, int carIndex, int floor)
        {
            if (car.RiderCount > 0)
            {
                BatchState first = sim.BatchesById[car.Riders[0]];
                car.Direction = first.Legs[first.LegIndex].ToFloor > floor ? 1 : -1;
                return;
            }
            if (!car.HasTarget && !t.Closing)
            {
                QueueState best = null;
                int bestDistance = int.MaxValue;
                bool oldestFirst = sim.CarDispatch(car) == DispatchType.Collective;
                long now = sim.State.Clock.Tick;
                // Automatic and two-way: the nearest call. A peak mode favours its own calls and
                // spares one car of its group for the others, unless a call is overdue.
                TrafficMode mode = sim.CarMode(car);
                bool peak = mode == TrafficMode.UpPeak || mode == TrafficMode.DownPeak;
                bool sideTaken = peak && GroupHasCarOnSideCall(sim, t, carIndex, mode);
                int entryFloor = t.EntryFloor;
                for (int i = 0; i < t.Queues.Count; i++)
                {
                    QueueState q = t.Queues[i];
                    if (q.People <= 0 || q.ClaimCar >= 0) continue;
                    int distance = Math.Abs(q.Floor - floor);
                    // Collective: the oldest call comes first, however far away it is.
                    if (oldestFirst && q.Entries.Count > 0) distance = -(int)Math.Min(now - q.Entries[0].EnqueuedTick, 50000L);
                    if (peak)
                    {
                        bool overdue = Overdue(sim, q);
                        if (IsSideCall(mode, t, q.Floor, q.Direction))
                        {
                            if (sideTaken && !overdue) continue;
                            if (overdue) distance -= 2 * PeakBias;
                        }
                        else distance = mode == TrafficMode.DownPeak ? -PeakBias - Math.Abs(q.Floor - entryFloor) : -PeakBias + distance;
                    }
                    if (distance < bestDistance) { bestDistance = distance; best = q; }
                }
                if (best != null)
                {
                    best.ClaimCar = carIndex;
                    car.HasTarget = true;
                    car.TargetFloor = best.Floor;
                    car.TargetDirection = best.Direction;
                    if (best.Entries.Count > 0) car.ServedCallTick = best.Entries[0].EnqueuedTick;
                }
            }
            if (!car.HasTarget)
            {
                // No call: a scheduled car heads for its waiting floor and answers calls it meets on the way.
                int? wait = IdleFloorOf(sim, t, car, carIndex);
                car.Direction = !wait.HasValue || wait.Value == floor ? 0 : (wait.Value > floor ? 1 : -1);
                return;
            }
            car.Direction = car.TargetFloor > floor ? 1 : (car.TargetFloor < floor ? -1 : 0);
        }

        // ---- Closing ----

        /// <summary>The transport stops taking passengers. People waiting for it re-plan; riders finish their ride; it is removed when empty.</summary>
        public static void BeginClose(TowerSim sim, TransportState t)
        {
            t.Closing = true;
            sim.ClosingTransports++;
            for (int i = 0; i < t.Queues.Count; i++)
            {
                QueueState q = t.Queues[i];
                for (int e = 0; e < q.Entries.Count; e++)
                {
                    BatchState b = sim.BatchesById[q.Entries[e].BatchId];
                    b.Phase = BatchPhase.Walking;
                    b.NeedsReplan = true;
                }
                q.Entries.Clear();
                q.People = 0;
                q.ClaimCar = -1;
                q.Overflowing = false;
            }
            for (int i = 0; i < t.Cars.Count; i++) t.Cars[i].HasTarget = false;
            sim.MarkTransportDirty(t);
            sim.Events.Raise(new TransportClosing { TransportId = t.Id });
        }

        private static void FinishClosing(TowerSim sim)
        {
            List<TransportState> transports = sim.State.Transports;
            for (int i = transports.Count - 1; i >= 0; i--)
            {
                TransportState t = transports[i];
                if (!t.Closing || t.Climbers.Count > 0) continue;
                bool busy = false;
                for (int c = 0; c < t.Cars.Count; c++) if (t.Cars[c].RiderCount > 0) busy = true;
                if (busy) continue;
                List<BatchState> batches = sim.State.Batches;
                for (int b = 0; b < batches.Count && !busy; b++)
                {
                    BatchState batch = batches[b];
                    if (batch.Count <= 0 || batch.Row != t.Row || batch.Floor < t.BottomFloor || batch.Floor > t.TopFloor) continue;
                    if (batch.Column >= t.Column && batch.Column < t.Column + t.Def.Width) busy = true;
                }
                if (busy) continue;
                sim.ClosingTransports--;
                BuildRules.RemoveTransport(sim, t);
            }
        }
    }

    /// <summary>
    /// Every RouteRefreshTicks: copies each elevator queue's smoothed wait into the whole-tick
    /// snapshot routing prices with, and lets stranded batches try again. Routes that priced an
    /// elevator are recomputed on next use when any snapshot changed.
    /// </summary>
    internal sealed class RoutingSystem : ISimSystem
    {
        public string Name { get { return "Routing"; } }

        public void Run(TowerSim sim)
        {
            long tick = sim.State.Clock.Tick;
            List<TransportState> transports = sim.State.Transports;
            bool changed = false;
            for (int i = 0; i < transports.Count; i++)
            {
                TransportState t = transports[i];
                if (t.Def.Kind != TransportKind.Elevator) continue;
                for (int qi = 0; qi < t.Queues.Count; qi++)
                {
                    QueueState q = t.Queues[qi];
                    float wait = q.WaitEma;
                    // A dead elevator must not keep a good average: use the oldest waiter's wait.
                    if (q.Entries.Count > 0 && tick - q.LastBoardTick >= sim.Balance.WaitStaleTicks)
                        wait = Math.Max(wait, tick - q.Entries[0].EnqueuedTick);
                    int snapshot = (int)(wait + 0.5f);
                    if (snapshot == q.RoutingWait) continue;
                    q.RoutingWait = snapshot;
                    changed = true;
                }
            }
            if (changed) { sim.Routes.WaitVersion++; sim.FreightRoutes.WaitVersion++; }

            List<BatchState> batches = sim.State.Batches;
            for (int i = 0; i < batches.Count; i++)
                if (batches[i].Phase == BatchPhase.Stranded) batches[i].NeedsReplan = true;
        }
    }
}
