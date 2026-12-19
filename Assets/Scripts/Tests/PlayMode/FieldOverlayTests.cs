using System;
using Game.Presentation.Views;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Fields;
using Game.Simulation.Tower;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.PlayMode
{
    /// <summary>Milestone 2 map modes: the field overlay tints from the simulation layers and refills without allocating.</summary>
    public sealed class FieldOverlayTests
    {
        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null) UnityEngine.Object.Destroy(_root);
        }

        private TowerSim SmallTower(out TowerView view)
        {
#if UNITY_EDITOR
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<BlueprintCatalog>("Assets/Data/BlueprintCatalog.asset");
            Assert.IsNotNull(catalog, "Assets/Data/BlueprintCatalog.asset is missing.");
            TowerSim sim = SampleTowers.Build(SampleTower.Small, BlueprintBaker.Bake(catalog), 3);
#else
            Assert.Ignore("Needs the editor to load the blueprint catalog.");
            TowerSim sim = null;
#endif
            _root = new GameObject("Field overlay test");
            view = _root.AddComponent<TowerView>();
            view.Bind(sim);
            return sim;
        }

        [Test]
        public void DesirabilityTintsOnlyCellsUnderRoomsAndNuisanceTintsBuiltFloor()
        {
            TowerView view;
            TowerSim sim = SmallTower(out view);
            // The desirability layer is painted by the hourly system, so let a game hour pass first.
            for (int i = 0; i < 2 * GameClock.TicksPerHour; i++) sim.Tick();
            view.ShowFieldOverlay(true, FieldLayerId.Desirability);
            FieldLayer layer = sim.GetLayer(FieldLayerId.Desirability);
            int valid = 0;
            for (int i = 0; i < layer.Valid.Length; i++) if (layer.Valid[i]) valid++;
            Assert.Greater(valid, 0);
            Assert.AreEqual(valid, view.Fields.LastTintedCells, "Desirability tints exactly the valid cells.");

            view.ShowFieldOverlay(true, FieldLayerId.Noise);
            Assert.GreaterOrEqual(view.Fields.LastTintedCells, sim.State.FloorCells.Count / sim.Grid.Rows,
                "Noise tints at least every built column and floor.");
            view.ShowFieldOverlay(false, FieldLayerId.Noise);
            Assert.IsFalse(view.FieldOverlayOn);
        }

        [Test]
        public void SatisfactionTintsOnlyOccupiedRooms()
        {
            TowerView view;
            TowerSim sim = SmallTower(out view);
            // Let tenants move in and a satisfaction pass run.
            for (int i = 0; i < 3 * GameClock.TicksPerDay; i++) sim.Tick();
            view.ShowFieldOverlay(true, FieldLayerId.Satisfaction);
            FieldLayer layer = sim.GetLayer(FieldLayerId.Satisfaction);
            int valid = 0;
            for (int i = 0; i < layer.Valid.Length; i++) if (layer.Valid[i]) valid++;
            Assert.Greater(valid, 0, "Some room is occupied.");
            Assert.AreEqual(valid, view.Fields.LastTintedCells, "Satisfaction tints exactly the valid cells, so vacant rooms stay untinted.");
            view.Fields.Refresh();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++) view.Fields.Refresh();
            Assert.AreEqual(0L, GC.GetAllocatedBytesForCurrentThread() - before, "Refresh must not allocate.");
        }

        [Test]
        public void RefillingTheTextureAllocatesNothing()
        {
            TowerView view;
            SmallTower(out view);
            view.ShowFieldOverlay(true, FieldLayerId.Noise);
            view.Fields.Refresh(); // warm up: first use builds the texture and the mesh
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++) view.Fields.Refresh();
            long after = GC.GetAllocatedBytesForCurrentThread();
            Assert.AreEqual(0L, after - before, "Refresh must not allocate.");
        }

        [Test]
        public void ColoursRunGreenToRedAndDesirabilityRunsTheOtherWay()
        {
            Color32 calm = FieldOverlayView.NuisanceColour(0f), bad = FieldOverlayView.NuisanceColour(1f);
            Assert.Greater(calm.g, calm.r);
            Assert.Greater(bad.r, bad.g);
            Color32 low = FieldOverlayView.DesirabilityColour(0f), high = FieldOverlayView.DesirabilityColour(1f);
            Assert.Greater(low.r, low.g);
            Assert.Greater(high.g, high.r);
        }
    }
}
