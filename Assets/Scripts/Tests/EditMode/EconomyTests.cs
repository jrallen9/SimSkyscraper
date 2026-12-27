using System;
using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>S1-08: economy and occupancy, reduced.</summary>
    public class EconomyTests
    {
        /// <summary>Residents who never travel, so a test controls their trip statistics directly.</summary>
        private static TowerSim StillTower(out RoomState apartment)
        {
            var cohorts = TestBlueprints.Cohorts();
            foreach (CohortArchetypeDef c in cohorts) c.Schedules.Clear();
            BalanceDef balance = TestBlueprints.Balance();
            balance.StartingBalance = 100000000000L;
            var sim = new TowerSim(new BlueprintDatabase(TestBlueprints.Rooms(), TestBlueprints.Transports(), cohorts, balance), SimSettings.Default(1));
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Apartment, 8, 0, 0));
            apartment = TestTower.LastRoom(sim);
            TestTower.Occupy(sim, apartment);
            return sim;
        }

        private static void SetTripScoreToZero(RoomState room)
        {
            room.HasTripStats = true;
            room.AvgTripTicks = 10000f;
            room.FailedTripShare = 1f;
        }

        private static long Sum(LedgerDay day)
        {
            long sum = 0;
            foreach (long amount in day.Amounts) sum += amount;
            return sum;
        }

        [Test]
        public void BalanceChangeEachDayEqualsTheSumOfThatDaysLedgerEntries()
        {
            TowerSim sim = TestTower.NewSim(9);
            long start = sim.State.Economy.Balance;
            TestTower.BuildScripted(sim, 5, 1);
            TestTower.OccupyAll(sim);
            var settled = TestTower.Record<DaySettled>(sim);
            for (int i = 0; i < 6 * GameClock.TicksPerDay; i++)
            {
                if (i == 2000) TestTower.Queue(sim, Command.PlaceFloor(30, 0, 0, 5, 1)); // a mid-day purchase
                sim.Tick();
            }
            List<LedgerDay> days = sim.State.Economy.LedgerDays;
            Assert.GreaterOrEqual(days.Count, 6);
            Assert.AreEqual(start, days[0].StartBalance);
            for (int i = 0; i < days.Count; i++)
            {
                long end = i + 1 < days.Count ? days[i + 1].StartBalance : sim.State.Economy.Balance;
                Assert.AreEqual(Sum(days[i]), end - days[i].StartBalance, "Day " + days[i].Day);
            }
            Assert.AreEqual(6, settled.Count);
            Assert.Greater(settled[0].Income, 0);
            Assert.Greater(settled[0].Expense, 0);
            LedgerDay last = days[days.Count - 1];
            Assert.Greater(last.Amounts[(int)LedgerCategory.Rent], 0);
            Assert.Less(last.Amounts[(int)LedgerCategory.Upkeep], 0);
            Assert.Less(last.Amounts[(int)LedgerCategory.TransportUpkeep], 0);
            Assert.Less(last.Amounts[(int)LedgerCategory.StructuralUpkeep], 0);
            Assert.Less(last.Amounts[(int)LedgerCategory.CharterFee], 0);
        }

        [Test]
        public void RentFollowsTheSlider()
        {
            RoomState apartment;
            TowerSim sim = StillTower(out apartment);
            TestTower.Run(sim, GameClock.TicksPerDay);
            List<LedgerDay> days = sim.State.Economy.LedgerDays;
            long rentAtOne = days[days.Count - 1].Amounts[(int)LedgerCategory.Rent];
            Assert.AreEqual(apartment.Def.BaseRent, rentAtOne);
            TestTower.Do(sim, Command.SetRentSlider(RoomCategory.Residential, 1.5f));
            TestTower.Run(sim, GameClock.TicksPerDay);
            Assert.AreEqual(apartment.Def.BaseRent * 3 / 2, days[days.Count - 1].Amounts[(int)LedgerCategory.Rent]);
        }

        [Test]
        public void ZeroTripScoreWarnsFirstAndTheMoveOutIsNoSoonerThanTheGracePeriod()
        {
            RoomState apartment;
            TowerSim sim = StillTower(out apartment);
            SetTripScoreToZero(apartment);
            apartment.Satisfaction = 0f; // the worst case from the first day
            long started = sim.State.Clock.Tick;
            long warnedAt = -1, leftAt = -1;
            FactorId reason = FactorId.None, warnedFactor = FactorId.None;
            sim.Events.Subscribe<RoomWarningRaised>(e => { if (warnedAt < 0) { warnedAt = sim.State.Clock.Tick; warnedFactor = e.TopFactor; } });
            sim.Events.Subscribe<RoomOccupancyChanged>(e =>
            {
                if (e.Old == OccupancyState.Occupied && e.New == OccupancyState.MovingOut && leftAt < 0) { leftAt = sim.State.Clock.Tick; reason = e.Reason; }
            });
            for (int i = 0; i < 40 * GameClock.TicksPerDay && leftAt < 0; i++) sim.Tick();

            Assert.Greater(warnedAt, 0, "A warning was raised.");
            Assert.Greater(leftAt, 0, "The tenant eventually left.");
            Assert.Less(warnedAt, leftAt, "The warning comes before the move-out.");
            Assert.AreEqual(FactorId.Trip, warnedFactor);
            Assert.AreEqual(FactorId.Trip, reason);
            float graceTicks = sim.Balance.MoveOutGraceDays * GameClock.TicksPerDay;
            Assert.GreaterOrEqual(leftAt - started, (long)graceTicks - GameClock.TicksPerDay,
                "Grievance is counted once a day, so the move-out takes at least MoveOutGraceDays daily steps.");
            Assert.GreaterOrEqual(apartment.Grievance, sim.Balance.MoveOutGraceDays);
        }

        [Test]
        public void GrievanceNeverRisesByMoreThanOneADay()
        {
            RoomState apartment;
            TowerSim sim = StillTower(out apartment);
            SetTripScoreToZero(apartment);
            apartment.Satisfaction = 0f;
            float last = 0f;
            int days = 0;
            sim.Events.Subscribe<DaySettled>(e =>
            {
                Assert.LessOrEqual(apartment.Grievance - last, 1f + 1e-5f);
                last = apartment.Grievance;
                days++;
            });
            while (apartment.Occupancy == OccupancyState.Occupied && days < 60) sim.Tick();
            Assert.GreaterOrEqual(days, (int)sim.Balance.MoveOutGraceDays, "At the worst possible satisfaction a tenant still takes MoveOutGraceDays days to leave.");
        }

        [Test]
        public void RestoringServiceBeforeTheGracePeriodEndsPreventsTheMoveOut()
        {
            RoomState apartment;
            TowerSim sim = StillTower(out apartment);
            SetTripScoreToZero(apartment);
            apartment.Satisfaction = 0f;
            bool warned = false, cleared = false, left = false;
            sim.Events.Subscribe<RoomWarningRaised>(e => warned = true);
            sim.Events.Subscribe<RoomWarningCleared>(e => cleared = true);
            sim.Events.Subscribe<RoomOccupancyChanged>(e => { if (e.New != OccupancyState.Occupied) left = true; });
            for (int i = 0; i < 40 * GameClock.TicksPerDay && !warned; i++) sim.Tick();
            Assert.IsTrue(warned);
            float atWarning = apartment.Grievance;
            Assert.Less(atWarning, sim.Balance.MoveOutGraceDays);

            // Service is restored: trips are quick and none fail.
            apartment.AvgTripTicks = 0f;
            apartment.FailedTripShare = 0f;
            TestTower.Run(sim, 30 * GameClock.TicksPerDay);
            Assert.IsFalse(left, "The tenant stayed.");
            Assert.IsTrue(cleared, "The warning was withdrawn.");
            Assert.AreEqual(OccupancyState.Occupied, apartment.Occupancy);
            Assert.AreEqual(0f, apartment.Grievance, "Grievance decayed away.");
            Assert.Greater(apartment.Satisfaction, sim.Balance.RecoverThreshold);
        }

        [Test]
        public void AVacatedRoomKeepsItsLastBreakdownWithTheTopFactor()
        {
            RoomState apartment;
            TowerSim sim = StillTower(out apartment);
            SetTripScoreToZero(apartment);
            apartment.Satisfaction = 0f;
            var changes = TestTower.Record<RoomOccupancyChanged>(sim);
            for (int i = 0; i < 40 * GameClock.TicksPerDay && apartment.Occupancy != OccupancyState.Vacant; i++) sim.Tick();
            Assert.AreEqual(OccupancyState.Vacant, apartment.Occupancy);
            Assert.AreEqual(0, apartment.OccupantCount);
            Assert.AreEqual(FactorId.Trip, apartment.TopFactor);
            Assert.AreEqual(2, apartment.LastBreakdown.Count);
            FactorEntry trip = apartment.LastBreakdown.Find(e => e.Factor == FactorId.Trip);
            Assert.AreEqual(0f, trip.Value, 1e-6f);
            Assert.AreEqual(sim.Balance.SatWeightTrip, trip.Weight);
            RoomOccupancyChanged vacated = changes[changes.Count - 1];
            Assert.AreEqual(OccupancyState.Vacant, vacated.New);
            Assert.AreEqual(FactorId.Trip, vacated.Reason);
            // The breakdown survives while the room stands empty.
            TestTower.Run(sim, 2 * GameClock.TicksPerDay);
            if (apartment.Occupancy == OccupancyState.Vacant) Assert.AreEqual(2, apartment.LastBreakdown.Count);
        }

        [Test]
        public void TenantsMoveIntoANewTowerOnTheFirstDayButNotAllAtOnce()
        {
            TowerSim sim = TestTower.NewSim(4);
            TestTower.BuildScripted(sim, 3, 1);
            int lettable = 0;
            foreach (RoomState r in sim.State.Rooms) if (r.Def.BaseRent > 0) lettable++;
            var changes = TestTower.Record<RoomOccupancyChanged>(sim);

            TestTower.Run(sim, 2 * GameClock.TicksPerHour);
            Assert.Less(changes.Count, lettable, "Rooms fill one by one, not all in the first hours.");

            TestTower.Run(sim, GameClock.TicksPerDay - 2 * GameClock.TicksPerHour);
            Assert.Greater(changes.Count, 0, "A finished, connected room can be let on the day it is built.");
            Assert.AreEqual(OccupancyState.Occupied, changes[0].New);
            string problem;
            Assert.IsTrue(sim.CheckPeopleConservation(out problem), problem);
        }

        [Test]
        public void EachTenantBringsOneOfTheOfficeInteriorsAndTheNextTenantBringsAnother()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            var seen = new HashSet<int>();
            for (int c = 0; c < 20; c += 4)
            {
                TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, c, 0, 0));
                RoomState office = TestTower.LastRoom(sim);
                Assert.AreEqual(0, office.Interior, "A room that was never let has no interior.");
                for (int tenant = 0; tenant < 6; tenant++)
                {
                    int before = office.Interior;
                    TestTower.Occupy(sim, office);
                    Assert.IsTrue(office.Interior >= 1 && office.Interior <= office.Def.InteriorStyles);
                    Assert.AreNotEqual(before, office.Interior, "A new tenant does not repeat the last look.");
                    seen.Add(office.Interior);
                    sim.Tick();
                }
            }
            Assert.AreEqual(6, seen.Count, "All six interiors turn up.");
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.FoodCounter, 20, 0, 0));
            TestTower.Occupy(sim, TestTower.LastRoom(sim));
            Assert.IsTrue(TestTower.LastRoom(sim).Interior >= 1 && TestTower.LastRoom(sim).Interior <= 4, "A food counter has four.");
            Assert.AreEqual(0, sim.State.Rooms[0].Interior, "The lobby has no tenant and no styles.");
        }

        [Test]
        public void TenantsKeepTheirOwnHoursSoLightsGoOnAndOffAtScatteredTimes()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildScripted(sim, 8, 3);
            TestTower.OccupyAll(sim);
            int scatter = sim.Balance.ScheduleScatterTicks;
            var offsets = new HashSet<int>();
            foreach (RoomState r in sim.State.Rooms)
            {
                if (r.Occupancy != OccupancyState.Occupied) continue;
                Assert.IsTrue(r.ScheduleOffset >= -scatter && r.ScheduleOffset <= scatter, "Offset " + r.ScheduleOffset);
                offsets.Add(r.ScheduleOffset);
            }
            Assert.Greater(offsets.Count, 20, "The offsets are spread, not a few values.");

            // Watch one work day: when does each office go dark for the evening, each home for the night, each shop shut?
            var officeDark = new Dictionary<int, long>();
            var homeDark = new Dictionary<int, long>();
            var shopDark = new Dictionary<int, long>();
            var wasLit = new Dictionary<int, bool>();
            bool anyOfficeLit = false, anyHomeLit = false, anyShopLit = false;
            for (int i = 0; i < GameClock.TicksPerDay + 4 * GameClock.TicksPerHour; i++)
            {
                sim.Tick();
                long tick = sim.State.Clock.Tick;
                bool evening = GameClock.Hour(tick) >= 15 || GameClock.Day(tick) > 0;
                foreach (RoomState r in sim.State.Rooms)
                {
                    bool lit = sim.IsLit(r), before;
                    wasLit.TryGetValue(r.Id, out before);
                    wasLit[r.Id] = lit;
                    if (lit)
                    {
                        if (r.Def.Category == RoomCategory.Workplace) anyOfficeLit = true;
                        else if (r.Def.Category == RoomCategory.Residential) anyHomeLit = true;
                        else if (r.Def.VisitorCapacity > 0) anyShopLit = true;
                    }
                    if (!evening || !before || lit) continue;
                    if (r.Def.Category == RoomCategory.Workplace) officeDark[r.Id] = tick;
                    else if (r.Def.Category == RoomCategory.Residential) homeDark[r.Id] = tick;
                    else if (r.Def.VisitorCapacity > 0) shopDark[r.Id] = tick;
                }
            }
            Assert.IsTrue(anyOfficeLit && anyHomeLit && anyShopLit);
            Assert.Greater(Spread(officeDark), 45, "Offices close over a stretch of the evening, not in the same few minutes.");
            Assert.LessOrEqual(Spread(officeDark), 4 * GameClock.TicksPerHour);
            Assert.Greater(Spread(homeDark), 45, "Homes go dark at different bedtimes.");
            Assert.Greater(Median(shopDark), Median(officeDark), "Shops close later than offices.");
            Assert.Greater(Median(homeDark), Median(officeDark), "Homes go dark later than offices.");
        }

        private static long Spread(Dictionary<int, long> ticks)
        {
            Assert.Greater(ticks.Count, 1);
            long min = long.MaxValue, max = long.MinValue;
            foreach (long t in ticks.Values) { if (t < min) min = t; if (t > max) max = t; }
            return max - min;
        }

        private static long Median(Dictionary<int, long> ticks)
        {
            Assert.Greater(ticks.Count, 0);
            var list = new List<long>(ticks.Values);
            list.Sort();
            return list[list.Count / 2];
        }

        [Test]
        public void ARoomWithNoRouteToAnEntranceIsNeverLet()
        {
            TowerSim sim = TestTower.NewSim(4);
            TestTower.BuildGround(sim);
            // An office on its own run of floor, past a gap: built, but nobody can walk to it.
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Office, TestTower.GroundWidth + 6, 0, 0));
            RoomState office = TestTower.LastRoom(sim);
            Assert.IsFalse(office.Reachable);
            TestTower.Run(sim, 5 * GameClock.TicksPerDay);
            Assert.AreEqual(OccupancyState.Vacant, office.Occupancy);
        }

        [Test]
        public void EvictedTenantsWalkOutBeforeTheRoomIsDemolished()
        {
            TowerSim sim = TestTower.NewSim(6);
            TestTower.BuildScripted(sim, 2, 1);
            TestTower.OccupyAll(sim);
            TestTower.Run(sim, 5 * 60); // 11:00 on a work day: staff are at their desks
            RoomState office = null;
            foreach (RoomState r in sim.State.Rooms) if (r.Floor == 2 && r.Def.Id == TestBlueprints.Office && r.Present > 0) { office = r; break; }
            Assert.IsNotNull(office, "Some office on floor 2 has staff in it.");
            var removed = TestTower.Record<RoomRemoved>(sim);
            var changes = TestTower.Record<RoomOccupancyChanged>(sim);
            TestTower.Do(sim, Command.Demolish(office.Column, office.Row, office.Floor));
            Assert.AreEqual(0, removed.Count, "The room stands until its people have left.");
            Assert.AreEqual(FactorId.Evicted, changes[0].Reason);
            string problem;
            for (int i = 0; i < 400 && removed.Count == 0; i++)
            {
                sim.Tick();
                Assert.IsTrue(sim.CheckPeopleConservation(out problem), problem);
            }
            Assert.AreEqual(1, removed.Count);
            Assert.AreEqual(office.Id, removed[0].RoomId);
            Assert.IsNull(sim.FindRoom(office.Id));
        }

        [Test]
        public void AScriptedTwentyFloorTowerLeftAloneStaysSaneForTenThousandTicks()
        {
            TowerSim sim = TestTower.NewSim(11);
            TestTower.BuildScripted(sim, 19, 2);
            // Half the rooms start let; the rest fill, or not, on their own.
            for (int i = 0; i < sim.State.Rooms.Count; i += 2)
                if (sim.State.Rooms[i].Def.BaseRent > 0) TestTower.Occupy(sim, sim.State.Rooms[i]);
            int occupiedAtStart = Count(sim, OccupancyState.Occupied);
            bool anyTrips = false;
            for (int i = 0; i < 10000; i++)
            {
                sim.Tick();
                if (i % 50 != 0) continue;
                string problem;
                Assert.IsTrue(sim.CheckPeopleConservation(out problem), problem);
                foreach (RoomState r in sim.State.Rooms)
                {
                    Assert.GreaterOrEqual(r.OccupantCount, 0);
                    Assert.LessOrEqual(r.OccupantCount, Math.Max(r.Def.OccupantCapacity, 0));
                    AssertScore(r.Satisfaction, "Satisfaction", r);
                    AssertScore(r.Desirability, "Desirability", r);
                    AssertScore(r.FailedTripShare, "FailedTripShare", r);
                    AssertScore(r.MoveInProgress, "MoveInProgress", r);
                    Assert.IsTrue(IsFinite(r.Grievance) && r.Grievance >= 0f, "Grievance");
                    Assert.IsTrue(IsFinite(r.AvgTripTicks) && r.AvgTripTicks >= 0f, "AvgTripTicks");
                    foreach (FactorEntry e in r.LastBreakdown) AssertScore(e.Value, "Factor " + e.Factor, r);
                    foreach (float acc in r.TripAccumulators) Assert.IsTrue(IsFinite(acc) && acc >= 0f, "Accumulator");
                    if (r.HasTripStats) anyTrips = true;
                }
                foreach (TransportState t in sim.State.Transports)
                {
                    foreach (QueueState q in t.Queues) Assert.IsTrue(IsFinite(q.WaitEma) && q.WaitEma >= 0f && q.People >= 0, "Queue");
                    foreach (CarState c in t.Cars) Assert.IsTrue(c.Position >= t.BottomFloor && c.Position <= t.TopFloor, "Car position " + c.Position);
                }
                DemandState d = sim.State.Demand;
                Assert.IsTrue(d.Residential >= -1f && d.Residential <= 1f && d.Workplace >= -1f && d.Workplace <= 1f && d.Commercial >= -1f && d.Commercial <= 1f, "Demand");
            }
            Assert.IsTrue(anyTrips);
            Assert.Greater(occupiedAtStart, 0);
            foreach (BatchState b in sim.State.Batches)
                Assert.Less(sim.State.Clock.Tick - b.StartedTick, 5 * GameClock.TicksPerDay, "A batch has been travelling for days.");
        }

        /// <summary>
        /// The elevator lesson (milestone 1): an undersized elevator shows up as crowded landings,
        /// then warnings, then tenants leaving the upper floors, in that order and not at once.
        /// The same tower with enough elevators keeps everyone.
        /// </summary>
        [Test]
        public void AnUndersizedElevatorCrowdsThenWarnsThenEmptiesTheUpperFloors()
        {
            TowerSim sim = new TowerSim(TestBlueprints.BuildRich(), SimSettings.Default(9));
            // 20 floors above the ground on two cars. At 19 a tower loses from none to five tenants in the month, and the two runtimes
            // (.NET and Unity's) differ by enough that this one can lose none. One more floor loses three to ten (Formulas.md 87).
            TestTower.BuildScripted(sim, 20, 2);
            int firstOverflowDay = -1, firstWarningDay = -1, firstMoveOutDay = -1, moveOuts = 0, upperMoveOuts = 0, tripWarnings = 0, warnings = 0;
            sim.Events.Subscribe<QueueOverflow>(e => { if (firstOverflowDay < 0) firstOverflowDay = sim.CurrentDay; });
            sim.Events.Subscribe<RoomWarningRaised>(e =>
            {
                warnings++;
                if (e.TopFactor == FactorId.Trip) tripWarnings++;
                if (firstWarningDay < 0) firstWarningDay = sim.CurrentDay;
            });
            sim.Events.Subscribe<RoomOccupancyChanged>(e =>
            {
                if (e.New != OccupancyState.MovingOut || e.Reason == FactorId.Evicted) return;
                moveOuts++;
                if (sim.FindRoom(e.RoomId).Floor >= 10) upperMoveOuts++;
                if (firstMoveOutDay < 0) firstMoveOutDay = sim.CurrentDay;
            });
            TestTower.Run(sim, 30 * GameClock.TicksPerDay);

            Assert.GreaterOrEqual(firstOverflowDay, 0, "A landing overflows.");
            Assert.Greater(warnings, 0, "Tenants warn before they leave.");
            Assert.Greater(tripWarnings * 2, warnings, "Most warnings name getting around as the cause.");
            Assert.Greater(moveOuts, 0, "Some tenants leave in the end.");
            // One tower loses only a handful of tenants in 30 days, so where they leave from is counted over several towers.
            int allMoveOuts = moveOuts, allUpper = upperMoveOuts;
            foreach (ulong seed in new ulong[] { 7, 10, 11 })
            {
                TowerSim other = new TowerSim(TestBlueprints.BuildRich(), SimSettings.Default(seed));
                TestTower.BuildScripted(other, 20, 2);
                other.Events.Subscribe<RoomOccupancyChanged>(e =>
                {
                    if (e.New != OccupancyState.MovingOut || e.Reason == FactorId.Evicted) return;
                    allMoveOuts++;
                    if (other.FindRoom(e.RoomId).Floor >= 10) allUpper++;
                });
                TestTower.Run(other, 30 * GameClock.TicksPerDay);
            }
            Assert.GreaterOrEqual(allMoveOuts, 6, "Enough move-outs across the towers to judge where they come from.");
            Assert.Greater(allUpper * 2, allMoveOuts, "Mostly from the upper half of the tower.");
            Assert.LessOrEqual(firstOverflowDay, firstWarningDay, "Crowding comes first.");
            Assert.Less(firstWarningDay, firstMoveOutDay, "The warning comes before the move-out.");
            Assert.GreaterOrEqual(firstMoveOutDay - firstWarningDay, 2, "The player gets days, not hours, to react.");
            Assert.Greater(Count(sim, OccupancyState.Occupied), sim.State.Rooms.Count / 2, "It degrades; it does not collapse.");

            // The same tower with two four-car shafts.
            TowerSim sized = new TowerSim(TestBlueprints.BuildRich(), SimSettings.Default(7));
            TestTower.BuildScripted(sized, 19, 4);
            TestTower.Do(sized, Command.PlaceTransport(TestBlueprints.Elevator, TestTower.ElevatorColumn - 1, 0, 0, 19, 4));
            int sizedMoveOuts = 0;
            sized.Events.Subscribe<RoomOccupancyChanged>(e => { if (e.New == OccupancyState.MovingOut && e.Reason != FactorId.Evicted) sizedMoveOuts++; });
            TestTower.Run(sized, 30 * GameClock.TicksPerDay);
            Assert.AreEqual(0, sizedMoveOuts, "Enough elevators: nobody leaves.");
        }

        private static int Count(TowerSim sim, OccupancyState state)
        {
            int n = 0;
            foreach (RoomState r in sim.State.Rooms) if (r.Occupancy == state) n++;
            return n;
        }

        private static bool IsFinite(float f) { return !float.IsNaN(f) && !float.IsInfinity(f); }

        private static void AssertScore(float value, string what, RoomState room)
        {
            Assert.IsTrue(IsFinite(value) && value >= 0f && value <= 1f, what + " of room " + room.Id + " is " + value);
        }
    }
}
