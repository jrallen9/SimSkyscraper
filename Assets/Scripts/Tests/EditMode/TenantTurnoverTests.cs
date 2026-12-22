using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Population;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Owner's ruling of 22 December 2026: an abandoned room lets again only as its problems are put right, and a tenant can move in at a higher tier.</summary>
    public class TenantTurnoverTests
    {
        private const int Top = 8;

        /// <summary>A narrow tower with a stairwell only, and one apartment on the top floor.</summary>
        private static TowerSim StairsOnly(out RoomState home)
        {
            TowerSim sim = new TowerSim(TestBlueprints.Build(), SimSettings.Default(7));
            sim.State.Economy.Balance = long.MaxValue / 4;
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 0, 16, 1));
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Lobby, 0, 0, 0, 0, 8));
            for (int f = 1; f <= Top; f++)
            {
                TestTower.Do(sim, Command.PlaceFloor(0, 0, f, 16, 1));
                TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Stairs, 9, 0, f - 1, f));
            }
            TestTower.Do(sim, Command.PlaceRoom(TestBlueprints.Apartment, 12, 0, Top));
            home = sim.State.Rooms[sim.State.Rooms.Count - 1];
            sim.State.Demand.Residential = 1f;
            return sim;
        }

        private static void LeaveUnhappy(TowerSim sim, RoomState room, FactorId reason)
        {
            if (room.Occupancy == OccupancyState.Vacant) OccupancySystem.MoveIn(sim, room);
            OccupancySystem.BeginMoveOut(sim, room, reason);
            OccupancySystem.FinishMoveOut(sim, room);
        }

        /// <summary>Runs whole days with demand for homes held high, so only the room itself decides whether it lets.</summary>
        private static void RunWithDemand(TowerSim sim, int days)
        {
            for (int h = 0; h < days * GameClock.HoursPerDay; h++)
            {
                sim.State.Demand.Residential = 1f;
                TestTower.Run(sim, GameClock.TicksPerHour);
            }
        }

        [Test]
        public void ARoomNobodyGaveUpLetsAsBefore()
        {
            RoomState home;
            TowerSim sim = StairsOnly(out home);
            Assert.IsFalse(TenantProspect.Abandoned(home), "Never let.");
            Assert.AreEqual(1f, TenantProspect.LetFactor(sim, home));
            LeaveUnhappy(sim, home, FactorId.Evicted);
            Assert.IsFalse(TenantProspect.Abandoned(home), "An eviction is the player's choice, not a complaint.");
            Assert.AreEqual(1f, TenantProspect.LetFactor(sim, home));
        }

        [Test]
        public void AnAbandonedRoomStaysEmptyUntilTheTripIsPutRight()
        {
            RoomState home;
            TowerSim sim = StairsOnly(out home);
            // Tenants who will not climb eight floors of stairs.
            home.Cohort.ComfortTripTicks = 20;
            home.Cohort.MaxTripTicks = 26;
            LeaveUnhappy(sim, home, FactorId.Trip);
            Assert.IsTrue(TenantProspect.Abandoned(home));
            float before = TenantProspect.Satisfaction(sim, home);
            Assert.Less(before, sim.Balance.MoveOutThreshold, "By stairs alone the room still looks bad to the next tenant.");
            Assert.AreEqual(0f, MoveInSystem.ChancePerHour(sim, home, sim.CurrentDay + 30), "Nobody takes it, however long it stands.");
            RunWithDemand(sim, 20);
            Assert.AreEqual(OccupancyState.Vacant, home.Occupancy);

            // The player puts in an elevator: the same room, the same stairs, a short trip.
            TestTower.Do(sim, Command.PlaceTransport(TestBlueprints.Elevator, 6, 0, 0, Top, 1));
            TestTower.Run(sim, 2);
            float after = TenantProspect.Satisfaction(sim, home);
            Assert.Greater(after, sim.Balance.RecoverThreshold);
            Assert.AreEqual(1f, TenantProspect.LetFactor(sim, home));
            sim.State.Demand.Residential = 1f;
            Assert.Greater(MoveInSystem.ChancePerHour(sim, home, sim.CurrentDay + 30), 0f);
            RunWithDemand(sim, 30);
            Assert.AreNotEqual(OccupancyState.Vacant, home.Occupancy, "It lets again once the trip is fixed.");
        }

        [Test]
        public void TheChanceOfLettingRisesSmoothlyAsTheProblemEases()
        {
            RoomState home;
            TowerSim sim = StairsOnly(out home);
            LeaveUnhappy(sim, home, FactorId.Trip);
            float last = -1f;
            bool between = false;
            // Tighten and loosen what the tenants will put up with, from hopeless to easy.
            for (int max = 10; max <= 120; max += 2)
            {
                home.Cohort.ComfortTripTicks = max / 3;
                home.Cohort.MaxTripTicks = max;
                float f = TenantProspect.LetFactor(sim, home);
                Assert.GreaterOrEqual(f, last, "Never falls as the trip becomes more acceptable.");
                if (f > 0.05f && f < 0.95f) between = true;
                last = f;
            }
            Assert.AreEqual(1f, last);
            Assert.IsTrue(between, "There is a middle: no cliff edge.");
        }

        [Test]
        public void ANewTenantComesInAtTheTierTheRoomCanAttract()
        {
            RoomState home;
            TowerSim sim = StairsOnly(out home);
            BalanceDef b = sim.Balance;
            ulong rng = sim.State.Rng.State;
            home.Desirability = b.TierUp_1 - 0.01f;
            Assert.AreEqual(1, MoveInSystem.EntryTier(sim, home));
            Assert.AreEqual(rng, sim.State.Rng.State, "A plain room draws no random number, so plain towers run as before.");

            home.Desirability = 0.99f;
            b.TierEntryShare_2 = 1f; b.TierEntryShare_3 = 1f;
            Assert.AreEqual(3, MoveInSystem.EntryTier(sim, home), "Every prospect is of the top tier the room can attract.");
            b.TierEntryShare_3 = 0f;
            Assert.AreEqual(2, MoveInSystem.EntryTier(sim, home));
            b.TierEntryShare_2 = 0f;
            Assert.AreEqual(1, MoveInSystem.EntryTier(sim, home));

            home.Desirability = (b.TierUp_1 + b.TierUp_2) / 2f;
            b.TierEntryShare_2 = 1f; b.TierEntryShare_3 = 1f;
            Assert.AreEqual(2, MoveInSystem.EntryTier(sim, home), "Good enough for tier 2 only.");

            // With the shipped shares a very good room gets a mix, and each tier turns up.
            TowerSim mixed = StairsOnly(out home);
            home.Desirability = 0.99f;
            int[] seen = new int[4];
            for (int i = 0; i < 2000; i++) seen[MoveInSystem.EntryTier(mixed, home)]++;
            Assert.Greater(seen[1], 100); Assert.Greater(seen[2], 100); Assert.Greater(seen[3], 100);
            Assert.AreEqual(TierDemand.For(mixed, RoomCategory.Residential, 3).EntryShare, seen[3] / 2000f, 0.05f);

            OccupancySystem.MoveIn(mixed, home, 3);
            Assert.AreEqual(3, home.Tier);
            Assert.AreEqual(0, home.TierProgressDays);
        }

        [Test]
        public void DemandForATierFallsAsTheTowerFillsWithThatTier()
        {
            TowerSim sim = Game.Simulation.Tower.SampleTowers.Build(Game.Simulation.Tower.SampleTower.Small, TestBlueprints.Build(), 7);
            BalanceDef b = sim.Balance;
            var homes = new System.Collections.Generic.List<RoomState>();
            foreach (RoomState r in sim.State.Rooms) if (r.Def.Category == RoomCategory.Residential && r.Occupancy == OccupancyState.Occupied) homes.Add(r);
            Assert.Greater(homes.Count, 10);

            TierDemand none = TierDemand.For(sim, RoomCategory.Residential, 2);
            Assert.AreEqual(b.TierEntryShare_2, none.MarketShare, 1e-6f);
            Assert.AreEqual(0f, none.HeldShare);
            Assert.AreEqual(1f, none.Unmet, "The tower holds no tier 2 tenants: demand for them is wholly unmet.");
            Assert.AreEqual(b.TierEntryShare_2 * (1f + b.TierDemandGain), none.EntryShare, 1e-6f);
            Assert.AreEqual(b.TierEntryShare_2 * b.TierEntryShare_3, TierDemand.For(sim, RoomCategory.Residential, 3).MarketShare, 1e-6f, "Tier 3 is a share of tier 2.");
            Assert.AreEqual(1f, TierDemand.For(sim, RoomCategory.Residential, 1).EntryShare, "Anyone will take a tier 1 room.");

            float last = float.MaxValue;
            for (int i = 0; i < homes.Count; i++)
            {
                homes[i].TierIndex = 1;
                TierDemand d = TierDemand.For(sim, RoomCategory.Residential, 2);
                Assert.LessOrEqual(d.EntryShare, last, "Each tier 2 tenant gained leaves less demand for the next.");
                Assert.GreaterOrEqual(d.Unmet, -1f);
                last = d.EntryShare;
            }
            TierDemand full = TierDemand.For(sim, RoomCategory.Residential, 2);
            Assert.AreEqual(1f, full.HeldShare);
            Assert.AreEqual(-1f, full.Unmet, "Twice the market's share and more: demand is as low as it goes.");
            Assert.AreEqual(b.TierEntryShare_2 * (1f - b.TierDemandGain), full.EntryShare, 1e-6f);
            Assert.Greater(full.EntryShare, 0f, "It thins out; it does not stop dead.");
            Assert.AreEqual(1f, TierDemand.For(sim, RoomCategory.Workplace, 2).Unmet, "Offices are counted on their own.");
        }
    }
}
