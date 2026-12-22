using System;
using NUnit.Framework;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;

namespace Game.Tests
{
    /// <summary>Milestone 2, S2-07: amenity rooms, leisure trips and the amenity score (Formulas.md 5 and 23).</summary>
    public sealed class AmenityTests
    {
        private static TowerSim Ground()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            return sim;
        }

        private static RoomState Place(TowerSim sim, string id, int column)
        {
            TestTower.Do(sim, Command.PlaceRoom(id, column, 0, 0));
            return TestTower.LastRoom(sim);
        }

        [Test]
        public void WithNoAmenityInTheTowerTheScoreIsNotCounted()
        {
            TowerSim sim = Ground();
            RoomState home = Place(sim, TestBlueprints.Apartment, 2);
            TestTower.Run(sim, GameClock.TicksPerHour);
            Assert.IsFalse(home.HasAmenityScore);
        }

        [Test]
        public void ANearGardenScoresHighAndADistantOneLowAndItEntersDesirability()
        {
            TowerSim sim = Ground();
            RoomState near = Place(sim, TestBlueprints.Apartment, 8);
            RoomState far = Place(sim, TestBlueprints.Apartment, 0);
            Place(sim, TestBlueprints.Garden, 11);
            TestTower.Run(sim, GameClock.TicksPerHour);
            Assert.IsTrue(near.HasAmenityScore);
            Assert.Greater(near.AmenityScore, far.AmenityScore);
            Assert.Greater(near.AmenityScore, 0.2f);
            RoomDef d = near.Def;
            float own = d.HeightWeight * near.HeightScore + d.AccessWeight * near.AccessScore + d.QuietWeight * near.QuietScore;
            float ownWeight = d.HeightWeight + d.AccessWeight + d.QuietWeight;
            float with = (own + d.AmenityWeight * near.AmenityScore) / (ownWeight + d.AmenityWeight);
            // The garden joins the mean only where it raises it.
            Assert.AreEqual(System.Math.Max(with, own / ownWeight), near.DesirabilityTarget, 1e-5f);
        }

        [Test]
        public void AFacilityNeverLowersARoomItReachesAndLiftsOneItScoresAbove()
        {
            // Own scores average 0.8. A service at 0.5 and a garden at 0.3 are both below it: neither counts.
            Assert.AreEqual(0.8f, Game.Simulation.Fields.DesirabilitySystem.Blend(3f, 2.4f, 1f, 0.5f, 1f, 0.3f), 1e-6f);
            // A service at 1 lifts it; the weak garden still stays out.
            Assert.AreEqual(3.4f / 4f, Game.Simulation.Fields.DesirabilitySystem.Blend(3f, 2.4f, 1f, 1f, 1f, 0.3f), 1e-6f);
            // Both above: both count.
            Assert.AreEqual(4.3f / 5f, Game.Simulation.Fields.DesirabilitySystem.Blend(3f, 2.4f, 1f, 1f, 1f, 0.9f), 1e-6f);
            // Never below the room's own mean, and never falling as a facility's score rises.
            float last = 0f;
            for (int i = 0; i <= 20; i++)
            {
                float v = Game.Simulation.Fields.DesirabilitySystem.Blend(3f, 2.4f, 1.5f, i / 20f, 1f, 0.6f);
                Assert.GreaterOrEqual(v, 0.8f);
                Assert.GreaterOrEqual(v, last);
                last = v;
            }
            // A room with no weights of its own takes the facility scores as they are.
            Assert.AreEqual(0.4f, Game.Simulation.Fields.DesirabilitySystem.Blend(0f, 0f, 1f, 0.4f, 0f, 0f), 1e-6f);
        }

        [Test]
        public void ResidentsWalkToTheGardenOnRestDaysAndTheTenantlessRoomTakesThem()
        {
            TowerSim sim = Ground();
            for (int i = 0; i < 5; i++) TestTower.Occupy(sim, Place(sim, TestBlueprints.Apartment, i * 3));
            RoomState garden = Place(sim, TestBlueprints.Garden, 15);
            int restTicks = 0, workTicks = 0;
            for (int i = 0; i < 14 * GameClock.TicksPerDay; i++)
            {
                sim.Tick();
                if (garden.Visitors <= 0) continue;
                int day = sim.CurrentDay;
                if (GameClock.DayTypeOf(day, sim.Balance.DaysPerWeek, sim.Balance.WorkDaysPerWeek) == DayType.RestDay) restTicks++; else workTicks++;
            }
            Assert.AreEqual(OccupancyState.Vacant, garden.Occupancy, "A garden never has a tenant.");
            Assert.Greater(restTicks, 0, "People come on rest days.");
            Assert.Greater(restTicks * 2, workTicks, "Rest days draw at least as much as work days, per the schedules, in the days that exist.");
            string problem;
            Assert.IsTrue(sim.CheckPeopleConservation(out problem), problem);
        }

        [Test]
        public void WithoutAGardenLeisureTripsDoNothingAndNobodyFails()
        {
            TowerSim sim = Ground();
            var homes = new System.Collections.Generic.List<RoomState>();
            for (int i = 0; i < 5; i++) { RoomState h = Place(sim, TestBlueprints.Apartment, i * 3); TestTower.Occupy(sim, h); homes.Add(h); }
            TestTower.Run(sim, 8 * GameClock.TicksPerDay);
            foreach (RoomState h in homes) Assert.AreEqual(h.OccupantCount, h.Present + h.Outside + h.AtVisit + InBatches(sim, h), "Everyone is accounted for.");
            string problem;
            Assert.IsTrue(sim.CheckPeopleConservation(out problem), problem);
        }

        private static int InBatches(TowerSim sim, RoomState room)
        {
            int n = 0;
            foreach (BatchState b in sim.State.Batches) if (b.CohortRoomId == room.Id) n += b.Count;
            return n;
        }

        [Test]
        public void OutsideVisitorsStillGoToShopsAndNotToTheGarden()
        {
            TowerSim sim = Ground();
            TestTower.Occupy(sim, Place(sim, TestBlueprints.FoodCounter, 8));
            RoomState garden = Place(sim, TestBlueprints.Garden, 15);
            TestTower.Run(sim, 8 * GameClock.TicksPerDay);
            Assert.AreEqual(0, garden.VisitsToday + garden.Visitors, "The garden draws people who live or work in the tower.");
        }
    }
}
