using System;
using NUnit.Framework;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Fields;
using Game.Simulation.Save;

namespace Game.Tests
{
    /// <summary>Milestone 2, S2-01 to S2-03: field layers, nuisance (Formulas.md 4) and desirability (Formulas.md 5).</summary>
    public sealed class FieldTests
    {
        private const string Counter = TestBlueprints.FoodCounter;
        private const string Home = TestBlueprints.Apartment;

        /// <summary>A food counter at columns 8 to 10, noise 0.8 and odour 0.5, on a ground floor.</summary>
        private static TowerSim WithCounter()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(Counter, 8, 0, 0));
            return sim;
        }

        private static float Soft(double raw) { return 1f - (float)Math.Exp(-raw); }

        [Test]
        public void NoiseFallsOffQuadraticallyAlongTheFloorAndFloorsCountExtra()
        {
            TowerSim sim = WithCounter();
            FieldLayer noise = sim.GetLayer(FieldLayerId.Noise);
            // Strength 0.8, radius 8. Two columns from the counter: 0.8 * (1 - 2/8)^2.
            Assert.AreEqual(Soft(0.8 * 0.75 * 0.75), noise.At(12, 0), 1e-5f);
            // On the counter itself the distance is zero.
            Assert.AreEqual(Soft(0.8), noise.At(9, 0), 1e-5f);
            // One floor up counts 3 columns: distance 2 + 3 = 5.
            Assert.AreEqual(Soft(0.8 * (1 - 5 / 8.0) * (1 - 5 / 8.0)), noise.At(12, 1), 1e-5f);
            // Out of radius: nine columns away, and three floors up (9 columns of floor distance).
            Assert.AreEqual(0f, noise.At(19, 0));
            Assert.AreEqual(0f, noise.At(9, 3));
        }

        [Test]
        public void KindsAreSeparateLayersWithTheirOwnRadius()
        {
            TowerSim sim = WithCounter();
            // Odour: strength 0.5, radius 5, two floors of weight 2. Two columns away: 0.5 * (1 - 2/5)^2.
            Assert.AreEqual(Soft(0.5 * 0.6 * 0.6), sim.GetLayer(FieldLayerId.Odour).At(12, 0), 1e-5f);
            Assert.AreEqual(0f, sim.GetLayer(FieldLayerId.Odour).At(16, 0));
            Assert.AreEqual(0f, sim.GetLayer(FieldLayerId.Vibration).At(9, 0));
        }

        [Test]
        public void StackedEmittersGiveDiminishingHarm()
        {
            TowerSim one = WithCounter();
            float single = one.GetLayer(FieldLayerId.Noise).At(12, 0);
            TowerSim two = WithCounter();
            TestTower.Do(two, Command.PlaceRoom(Counter, 13, 0, 0));
            float stacked = two.GetLayer(FieldLayerId.Noise).At(12, 0);
            Assert.Greater(stacked, single);
            Assert.Less(stacked, 2f * single);
            Assert.Less(stacked, 1f);
        }

        [Test]
        public void TheLayersFollowTheLayoutWithoutAnyTickInBetween()
        {
            TowerSim sim = WithCounter();
            Assert.AreEqual(0f, sim.GetLayer(FieldLayerId.Noise).At(19, 0), "Out of reach at first.");
            TestTower.Do(sim, Command.PlaceRoom(Counter, 14, 0, 0));
            Assert.Greater(sim.GetLayer(FieldLayerId.Noise).At(19, 0), 0f);
            TestTower.Do(sim, Command.Demolish(14, 0, 0, 3, 1));
            Assert.AreEqual(0f, sim.GetLayer(FieldLayerId.Noise).At(19, 0), "And clear again after the demolition.");
        }

        [Test]
        public void ARoomsLoadStacksEachKindByHowMuchItBothersTheTenant()
        {
            TowerSim sim = WithCounter();
            TestTower.Do(sim, Command.PlaceRoom(Home, 11, 0, 0));
            RoomState home = TestTower.LastRoom(sim);
            FieldLayer noise = sim.GetLayer(FieldLayerId.Noise), odour = sim.GetLayer(FieldLayerId.Odour);
            float n = (noise.At(11, 0) + noise.At(12, 0) + noise.At(13, 0)) / 3f;
            float o = (odour.At(11, 0) + odour.At(12, 0) + odour.At(13, 0)) / 3f;
            // Sensitivities 1, 0.5, 0.5, 0.5; vibration and crowd are zero here. The kinds stack: one loud neighbour counts in full.
            Assert.AreEqual(1f - (1f - n) * (1f - 0.5f * o), home.NuisanceLoad, 1e-5f);
            Assert.GreaterOrEqual(home.NuisanceLoad, n);
            Assert.AreEqual(n, home.Nuisance[(int)NuisanceKind.Noise], 1e-5f);
        }

        [Test]
        public void AnEmitterIsNotBotheredByKindsItHasNoSensitivityFor()
        {
            TowerSim sim = WithCounter();
            Assert.AreEqual(0f, TestTower.LastRoom(sim).NuisanceLoad);
        }

        [Test]
        public void DesirabilityComponentsFollowTheFormulaAndTheRoomApproachesItsTarget()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(Home, 2, 0, 0));
            RoomState home = TestTower.LastRoom(sim);
            TestTower.Run(sim, GameClock.TicksPerHour);
            Assert.AreEqual(0f, home.HeightScore, "Ground floor has no height score.");
            Assert.AreEqual(1f, home.QuietScore, 1e-6f, "Nothing nearby makes noise.");
            float target = home.DesirabilityTarget;
            Assert.AreEqual((1f * home.HeightScore + 1f * home.AccessScore + 2f * 1f) / 4f, target, 1e-5f);
            float first = home.Desirability;
            TestTower.Run(sim, 20 * GameClock.TicksPerDay);
            Assert.AreEqual(home.DesirabilityTarget, home.Desirability, 0.01f, "It settles on the target.");
            Assert.AreNotEqual(first, home.Desirability);
        }

        [Test]
        public void HeightRaisesTheScoreSmoothly()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 1, 10, 1));
            TestTower.Do(sim, Command.PlaceFloor(0, 0, 2, 10, 1));
            TestTower.Do(sim, Command.PlaceRoom(Home, 2, 0, 1));
            RoomState low = TestTower.LastRoom(sim);
            TestTower.Do(sim, Command.PlaceRoom(Home, 2, 0, 2));
            RoomState high = TestTower.LastRoom(sim);
            TestTower.Run(sim, GameClock.TicksPerHour);
            Assert.AreEqual(Smooth(1f / 80f), low.HeightScore, 1e-5f);
            Assert.AreEqual(Smooth(2f / 80f), high.HeightScore, 1e-5f);
            Assert.Greater(high.HeightScore, low.HeightScore);
        }

        private static float Smooth(float t) { return t * t * (3f - 2f * t); }

        [Test]
        public void ABadNeighbourLowersDesirabilityAndSatisfactionAndTheFixRecovers()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(Home, 2, 0, 0));
            RoomState quiet = TestTower.LastRoom(sim);
            TestTower.Do(sim, Command.PlaceRoom(Home, 14, 0, 0));
            RoomState noisy = TestTower.LastRoom(sim);
            TestTower.Do(sim, Command.PlaceRoom(Counter, 17, 0, 0));
            TestTower.Occupy(sim, quiet);
            TestTower.Occupy(sim, noisy);
            TestTower.Run(sim, 12 * GameClock.TicksPerDay);

            Assert.Greater(noisy.NuisanceLoad, 0.1f);
            Assert.AreEqual(0f, quiet.NuisanceLoad, 1e-6f);
            Assert.Less(noisy.Desirability, quiet.Desirability, "The room beside the counter is less desirable.");
            FactorEntry quietFactor = noisy.LastBreakdown.Find(e => e.Factor == FactorId.Quiet);
            Assert.Less(quietFactor.Value, 0.9f, "The inspector shows the nuisance as a factor.");
            Assert.AreEqual(Game.Simulation.Population.QuietModel.Value(sim.Balance, noisy.NuisanceLoad, noisy.NuisanceLoad), quietFactor.Value, 1e-5f);

            float before = noisy.Desirability;
            TestTower.Do(sim, Command.Demolish(17, 0, 0, 3, 1));
            TestTower.Run(sim, 12 * GameClock.TicksPerDay);
            Assert.AreEqual(0f, noisy.NuisanceLoad, 1e-6f);
            Assert.Greater(noisy.Desirability, before, "Desirability recovers once the counter is gone.");
        }

        [Test]
        public void TheDesirabilityLayerCoversExactlyTheRoomCells()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(Home, 2, 0, 0));
            TestTower.Run(sim, GameClock.TicksPerHour);
            FieldLayer layer = sim.GetLayer(FieldLayerId.Desirability);
            Assert.IsTrue(layer.IsValid(2, 0));
            Assert.IsTrue(layer.IsValid(4, 0));
            Assert.IsFalse(layer.IsValid(5, 0));
            Assert.IsFalse(layer.IsValid(25, 0), "The lobby has no desirability.");
            Assert.AreEqual(TestTower.LastRoom(sim).Desirability, layer.At(3, 0), 1e-6f);
        }

        [Test]
        public void ALoadedTowerContinuesExactlyAsOneThatNeverStopped()
        {
            TowerSim sim = WithCounter();
            TestTower.Do(sim, Command.PlaceRoom(Home, 11, 0, 0));
            TestTower.OccupyAll(sim);
            TestTower.Run(sim, 3 * GameClock.TicksPerDay + 17);
            TowerSim loaded; SaveHeader header; string error;
            Assert.IsTrue(SaveCodec.TryLoad(SaveCodec.Save(sim, "0.1.0", "t", "t"), sim.Blueprints, out loaded, out header, out error), error);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            TestTower.Run(sim, 4 * GameClock.TicksPerDay);
            TestTower.Run(loaded, 4 * GameClock.TicksPerDay);
            Assert.AreEqual(sim.ComputeStateHash(), loaded.ComputeStateHash());
            RoomState a = sim.State.Rooms[sim.State.Rooms.Count - 1], b = loaded.State.Rooms[loaded.State.Rooms.Count - 1];
            Assert.AreEqual(a.NuisanceLoad, b.NuisanceLoad, 1e-6f);
        }

        [Test]
        public void TheSatisfactionLayerShowsOccupiedRoomsOnlyAndIsFreshWithoutWaitingAnHour()
        {
            TowerSim sim = TestTower.NewSim();
            TestTower.BuildGround(sim);
            TestTower.Do(sim, Command.PlaceRoom(Home, 2, 0, 0));
            RoomState occupied = TestTower.LastRoom(sim);
            TestTower.Do(sim, Command.PlaceRoom(Home, 8, 0, 0));
            FieldLayer none = sim.GetLayer(FieldLayerId.Satisfaction);
            Assert.IsFalse(none.IsValid(3, 0), "Nobody lives there yet.");
            TestTower.Occupy(sim, occupied);
            FieldLayer layer = sim.GetLayer(FieldLayerId.Satisfaction);
            Assert.IsTrue(layer.IsValid(3, 0));
            Assert.IsFalse(layer.IsValid(9, 0), "A vacant room has no satisfaction.");
            Assert.AreEqual(occupied.Satisfaction, layer.At(3, 0), 1e-6f);
            // Desirability is also current on a brand-new tower.
            Assert.IsTrue(sim.GetLayer(FieldLayerId.Desirability).IsValid(3, 0));
        }

        [Test]
        public void TheAccessScoreMeasuresDistanceAndIgnoresQueues()
        {
            TowerSim sim = Game.Simulation.Tower.SampleTowers.Build(Game.Simulation.Tower.SampleTower.Small, TestBlueprints.Build(), 7);
            TestTower.Run(sim, GameClock.TicksPerHour);
            RoomState top = null, lobby = null;
            foreach (RoomState r in sim.State.Rooms)
            {
                if (r.Def.Category == RoomCategory.Entrance) lobby = r;
                if (r.Floor == Game.Simulation.Tower.SampleTowers.SmallTopFloor && top == null) top = r;
            }
            float access = top.AccessScore;
            float cost = sim.RouteCost(top.Id, lobby.Id);
            Assert.Greater(access, 0f);

            // A long queue at every elevator landing: routes get dearer, the room is no further away.
            foreach (TransportState t in sim.State.Transports)
                foreach (QueueState q in t.Queues) { q.WaitEma = 60f; q.RoutingWait = 60; }
            sim.Routes.WaitVersion++;
            Assert.Greater(sim.RouteCost(top.Id, lobby.Id), cost + 5f, "People do price the queue when they travel.");
            TestTower.Run(sim, GameClock.TicksPerHour);
            Assert.AreEqual(access, top.AccessScore);
        }
    }
}
