using System.Collections.Generic;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Fields;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Noise refinement (Formulas.md 41): one loud neighbour counts in full, the sources are named, a better tenant minds more.</summary>
    public sealed class NoiseTests
    {
        private static TowerSim Ground()
        {
            TowerSim sim = TestTower.NewSim(1, TestBlueprints.Build());
            TestTower.BuildGround(sim);
            return sim;
        }

        private static RoomState Place(TowerSim sim, string id, int column, int floor)
        {
            TestTower.Do(sim, Command.PlaceRoom(id, column, 0, floor));
            return TestTower.LastRoom(sim);
        }

        [Test]
        public void OneLoudNeighbourCountsInFullForAHomeAndByHalfForAnOffice()
        {
            TowerSim sim = Ground();
            RoomState home = Place(sim, TestBlueprints.Apartment, 14, 0);
            RoomState office = Place(sim, TestBlueprints.Office, 2, 0);
            RoomState lounge = Place(sim, TestBlueprints.Lounge, 8, 0);
            sim.Fields.EnsureCurrent();
            int noise = (int)NuisanceKind.Noise;
            Assert.Greater(home.Nuisance[noise], 0.1f);
            Assert.Greater(office.Nuisance[noise], 0.1f);
            Assert.AreEqual(home.Nuisance[noise], home.NuisanceLoad, 1e-5f, "Only noise reaches it, and a home's sensitivity to noise is 1.");
            Assert.AreEqual(office.Def.Sensitivity[noise] * office.Nuisance[noise], office.NuisanceLoad, 1e-5f);
            Assert.AreEqual(0f, lounge.NuisanceLoad, "The lounge does not mind itself.");
        }

        [Test]
        public void TheSourcesOfARoomsNuisanceAreNamedStrongestFirst()
        {
            TowerSim sim = Ground();
            TestTower.Do(sim, TestTower.UpperFloor(1));
            RoomState home = Place(sim, TestBlueprints.Apartment, 14, 0);
            RoomState counterBeside = Place(sim, TestBlueprints.FoodCounter, 17, 0);
            RoomState loungeAbove = Place(sim, TestBlueprints.Lounge, 14, 1);
            List<NuisanceSource> sources = new List<NuisanceSource>();
            sim.Fields.Sources(home, sources);
            Assert.GreaterOrEqual(sources.Count, 2);
            Assert.AreSame(counterBeside, sources[0].Room, "Next door on the same floor reaches further than through a floor.");
            Assert.AreEqual(NuisanceKind.Noise, sources[0].Kind);
            bool lounge = false;
            for (int i = 1; i < sources.Count; i++)
            {
                Assert.LessOrEqual(sources[i].Bother, sources[i - 1].Bother);
                lounge |= sources[i].Room == loungeAbove;
            }
            Assert.IsTrue(lounge);

            TestTower.Do(sim, Command.Demolish(17, 0, 0, counterBeside.Width, 1));
            sim.Fields.Sources(home, sources);
            foreach (NuisanceSource s in sources) Assert.AreNotSame(counterBeside, s.Room);
            TestTower.Do(sim, Command.Demolish(14, 0, 1, loungeAbove.Width, 1));
            sim.Fields.Sources(home, sources);
            Assert.AreEqual(0, sources.Count);
            Assert.AreEqual(0f, home.NuisanceLoad);
        }

        private static float SatisfactionBesideALounge(int tierIndex, float rentSlider, bool lounge, out RoomState home)
        {
            TowerSim sim = Ground();
            home = Place(sim, TestBlueprints.Apartment, 14, 0);
            if (lounge) { Place(sim, TestBlueprints.Lounge, 17, 0); Place(sim, TestBlueprints.Lounge, 8, 0); }
            TestTower.Occupy(sim, home);
            home.TierIndex = tierIndex;
            if (rentSlider != 1f) TestTower.Do(sim, Command.SetRentSlider(RoomCategory.Residential, rentSlider));
            TestTower.Run(sim, 3 * GameClock.TicksPerDay);
            return home.Satisfaction;
        }

        [Test]
        public void ATenantOfAHigherTierMindsTheSameNoiseMore()
        {
            RoomState home;
            float quiet = SatisfactionBesideALounge(0, 1f, false, out home);
            float first = SatisfactionBesideALounge(0, 1f, true, out home);
            float load = home.NuisanceLoad;
            float third = SatisfactionBesideALounge(2, 1f, true, out home);
            Assert.AreEqual(load, home.NuisanceLoad, 1e-5f);
            Assert.Greater(load, 0.5f);
            Assert.Less(first, quiet - 0.08f);
            Assert.Less(third, first - 0.02f);
            Assert.Greater(third, 0.45f);
        }

        [Test]
        public void HeavyNoiseAloneLeavesTheTenantDiscontentedButDoesNotEmptyTheRoom()
        {
            TowerSim sim = Ground();
            RoomState home = Place(sim, TestBlueprints.Apartment, 14, 0);
            Place(sim, TestBlueprints.Lounge, 17, 0); Place(sim, TestBlueprints.Lounge, 8, 0);
            TestTower.Occupy(sim, home);
            home.TierIndex = 2;
            TestTower.Run(sim, (int)(sim.Balance.MoveOutGraceDays + 6) * GameClock.TicksPerDay);
            Assert.Greater(home.Satisfaction, sim.Balance.MoveOutThreshold, "Noise alone costs comfort, not the tenancy.");
            Assert.AreEqual(OccupancyState.Occupied, home.Occupancy);
            FactorEntry worst = default(FactorEntry); float most = -1f;
            foreach (FactorEntry e in home.LastBreakdown)
                if (e.Weight * (1f - e.Value) > most) { most = e.Weight * (1f - e.Value); worst = e; }
            Assert.AreEqual(FactorId.Quiet, worst.Factor, "And the inspector's breakdown shows quiet as what costs most.");
        }
    }
}
