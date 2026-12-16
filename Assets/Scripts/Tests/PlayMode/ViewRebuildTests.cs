using Game.Presentation.Controllers;
using Game.Presentation.Views;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.PlayMode
{
    /// <summary>S1-10: the picture is derived. Throwing it away and rebuilding it changes no simulation state.</summary>
    public sealed class ViewRebuildTests
    {
        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.Destroy(_root);
        }

        private static BlueprintDatabase Blueprints()
        {
#if UNITY_EDITOR
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<BlueprintCatalog>("Assets/Data/BlueprintCatalog.asset");
            Assert.IsNotNull(catalog, "Assets/Data/BlueprintCatalog.asset is missing.");
            return BlueprintBaker.Bake(catalog);
#else
            Assert.Ignore("Needs the editor to load the blueprint catalog.");
            return null;
#endif
        }

        private TowerSim BuildSmallTower(out SimulationRunner runner, out TowerView view)
        {
            var sim = new TowerSim(Blueprints(), SimSettings.Default(3));
            _root = new GameObject("View rebuild test");
            runner = _root.AddComponent<SimulationRunner>();
            runner.enabled = false; // the test drives Step itself
            view = new GameObject("View").AddComponent<TowerView>();
            view.transform.SetParent(_root.transform, false);
            runner.SetSim(sim);
            view.Bind(sim);

            runner.Enqueue(Command.PlaceFloor(0, 0, 0, 26, 10));
            runner.Enqueue(Command.PlaceFloor(0, 0, 1, 24, 10));
            runner.Enqueue(Command.PlaceRoom("room.lobby", 0, 0, 0));
            runner.Enqueue(Command.PlaceCorridor(0, 4, 0, 24, 1));
            runner.Enqueue(Command.PlaceRoom("room.office_small", 2, 5, 0));
            runner.Enqueue(Command.PlaceCorridor(0, 4, 1, 24, 1));
            runner.Enqueue(Command.PlaceRoom("room.office_small", 2, 5, 1));
            runner.Enqueue(Command.PlaceTransport("transport.stairs", 10, 3, 0, 1));
            runner.Step(0f); // paused: applies the commands without advancing the clock
            return sim;
        }

        [Test]
        public void CommandsAppliedWhilePausedReachTheViewThroughEvents()
        {
            SimulationRunner runner; TowerView view;
            TowerSim sim = BuildSmallTower(out runner, out view);
            Assert.AreEqual(0, sim.State.PendingCommands.Count);
            Assert.Greater(sim.State.Rooms.Count, 0, "No room was accepted; the scripted layout no longer fits the placement rules.");
            Assert.AreEqual(sim.State.Rooms.Count + sim.State.CorridorCells.Count + 2, view.StructureCount,
                "One object per room and corridor cell, plus two stair segments.");
            Assert.AreEqual(2, view.FloorSlabCount, "One slab per floor that has floor plate.");
        }

        [Test]
        public void DeletingEveryViewObjectAndRebuildingRestoresThePictureWithoutChangingState()
        {
            SimulationRunner runner; TowerView view;
            TowerSim sim = BuildSmallTower(out runner, out view);
            runner.SetSpeed(4);
            for (int i = 0; i < 200; i++) runner.Step(0.1f);

            int before = view.StructureCount;
            ulong hash = sim.ComputeStateHash();

            view.Clear();
            Assert.AreEqual(0, view.StructureCount);
            view.Rebuild();
            view.RefreshMoving();

            Assert.AreEqual(before, view.StructureCount);
            Assert.AreEqual(2, view.FloorSlabCount, "The floor slabs come back from state too.");
            Assert.AreEqual(hash, sim.ComputeStateHash());
        }

        [Test]
        public void ASlowFrameSlowsGameTimeInsteadOfSkippingTicks()
        {
            SimulationRunner runner; TowerView view;
            TowerSim sim = BuildSmallTower(out runner, out view);
            runner.SetSpeed(4);
            long start = sim.State.Clock.Tick;
            int ran = runner.Step(10f); // a ten second frame asks for far more ticks than the cap
            Assert.AreEqual(runner.MaxTicksPerFrame, ran);
            Assert.AreEqual(start + ran, sim.State.Clock.Tick, "Every tick that ran advanced the clock by exactly one.");
            Assert.AreEqual(1, runner.Step(1f / (runner.TicksPerSecond * 4)), "The backlog was dropped, not carried over.");
        }
    }
}
