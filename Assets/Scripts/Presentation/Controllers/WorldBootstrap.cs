using System;
using System.IO;
using Game.Presentation.UI;
using Game.Presentation.Views;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Save;
using Game.Simulation.Tower;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation.Controllers
{
    /// <summary>
    /// Composition root of the World scene: bakes the blueprints, creates the simulation and wires
    /// the runner, camera, view, placement tool and HUD together. Everything on screen is created
    /// here in code, so the scene file holds only this component and its two asset references.
    /// </summary>
    public sealed class WorldBootstrap : MonoBehaviour
    {
        public BlueprintCatalog Catalog;
        public PanelSettings Panel;
        public ulong Seed = 1;

        public SimulationRunner Runner { get; private set; }
        public TowerView View { get; private set; }
        public CameraRig Rig { get; private set; }
        public PlacementTool Tool { get; private set; }
        public PlotView Plot { get; private set; }
        public SkylineView Skyline { get; private set; }
        public RoomActivityView Activity { get; private set; }
        public ShaftLabelsView ShaftLabels { get; private set; }

        private BlueprintDatabase _blueprints;

        private void Start()
        {
            if (Catalog == null) { Debug.LogError("WorldBootstrap has no blueprint catalog assigned."); enabled = false; return; }
            _blueprints = BlueprintBaker.Bake(Catalog);
            // A new game starts with the starting rooms and earns the rest through research (Formulas.md 54).
            SimSettings settings = SimSettings.Default(Seed);
            settings.ResearchStart = true;
            var sim = new TowerSim(_blueprints, settings);

            Camera cam = Camera.main;
            if (cam == null)
            {
                var camObject = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = camObject.AddComponent<Camera>();
            }
            cam.orthographic = true;
            cam.orthographicSize = 10f;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 1000f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.62f, 0.7f);

            if (FindAnyObjectByType<Light>() == null)
            {
                var lightObject = new GameObject("Sun");
                Light sun = lightObject.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = 1.1f;
                lightObject.transform.rotation = Quaternion.Euler(50f, 20f, 0f);
            }

            Runner = Child<SimulationRunner>("Simulation");
            View = Child<TowerView>("Tower view");
            Plot = Child<PlotView>("Plot");
            Skyline = Child<SkylineView>("Skyline");
            Rig = Child<CameraRig>("Camera rig");
            Activity = Child<RoomActivityView>("Room activity");
            ShaftLabels = Child<ShaftLabelsView>("Shaft labels");
            Tool = Child<PlacementTool>("Placement tool");

            Rig.Camera = cam;
            Skyline.Runner = Runner;
            Skyline.Camera = cam;
            Activity.Runner = Runner;
            Activity.Camera = cam;
            ShaftLabels.Runner = Runner;
            ShaftLabels.Tool = Tool;
            ShaftLabels.Camera = cam;
            Tool.Runner = Runner;
            Tool.Rig = Rig;

            Runner.SimChanged += OnSimChanged;
            Runner.Ticked += View.RefreshMoving;
            Runner.SetSim(sim);
            Runner.SetSpeed(0);

            if (Panel != null)
            {
                var hudObject = new GameObject("HUD");
                hudObject.transform.SetParent(transform, false);
                UIDocument document = hudObject.AddComponent<UIDocument>();
                document.panelSettings = Panel;
                Hud hud = hudObject.AddComponent<Hud>();
                hud.Document = document;
                hud.Runner = Runner;
                hud.Tool = Tool;
                hud.Rig = Rig;
                hud.View = View;
                hud.World = this;
                hud.Build();
            }
            else Debug.LogWarning("WorldBootstrap has no PanelSettings assigned, so there is no HUD. Run Game > Setup > Build World Scene.");
        }

        private T Child<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.AddComponent<T>();
        }

        private void OnSimChanged(TowerSim sim)
        {
            View.Bind(sim);
            Rig.Configure(sim.Grid.MinFloor, sim.Grid.MaxFloor, sim.Grid.Columns);
            Plot.Configure(sim.Grid.Columns, sim.Grid.MinFloor, sim.Grid.MaxFloor);
        }

        private static string QuickSavePath { get { return Path.Combine(Application.persistentDataPath, "QuickSave.sav"); } }

        /// <summary>Writes the quick save. Returns a line for the status bar.</summary>
        public string QuickSave()
        {
            try
            {
                string json = SaveCodec.Save(Runner.Sim, Application.version, "Tower", DateTime.UtcNow.ToString("o"));
                SaveCodec.WriteFile(QuickSavePath, json);
                return "Saved.";
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return "Could not save: " + e.Message;
            }
        }

        /// <summary>Swaps in one of the ready-made test towers, keeping the speed, and frames it. Never touches the quick save.</summary>
        public string LoadSample(SampleTower kind)
        {
            try
            {
                TowerSim sim = SampleTowers.Build(kind, _blueprints, Seed);
                int speed = Runner.Speed;
                Runner.SetSim(sim);
                Runner.SetSpeed(speed);
                Rig.Frame(sim);
                return "Loaded the " + SampleTowers.DisplayName(kind).ToLowerInvariant() + ".";
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return "Could not load the test tower: " + e.Message;
            }
        }

        /// <summary>Starts a new sandbox with the chosen start options (Formulas.md 66), paused, and frames the empty plot. Never touches the quick save.</summary>
        public string NewSandbox(SandboxOptions options)
        {
            try
            {
                Swap(new TowerSim(_blueprints, SandboxOptions.Settings(options, Seed, _blueprints.Balance)));
                return "A new sandbox. It cannot be lost.";
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return "Could not start the sandbox: " + e.Message;
            }
        }

        /// <summary>Starts a scenario (Formulas.md 66), paused, and frames what it starts from. Never touches the quick save.</summary>
        public string NewScenario(string scenarioId)
        {
            try
            {
                TowerSim sim = Scenarios.Start(_blueprints, scenarioId, Seed);
                Swap(sim);
                return "Scenario started: " + sim.Scenario.Title + ".";
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return "Could not start the scenario: " + e.Message;
            }
        }

        private void Swap(TowerSim sim)
        {
            Runner.SetSim(sim);
            Runner.SetSpeed(0);
            Rig.Frame(sim);
        }

        /// <summary>Loads the quick save and rebuilds the picture from the loaded state.</summary>
        public string QuickLoad()
        {
            try
            {
                if (!File.Exists(QuickSavePath)) return "There is no quick save yet.";
                TowerSim sim; SaveHeader header; string error;
                if (!SaveCodec.TryLoad(SaveCodec.ReadFile(QuickSavePath), _blueprints, out sim, out header, out error)) return "Could not load: " + error;
                int speed = Runner.Speed;
                Runner.SetSim(sim);
                Runner.SetSpeed(speed);
                return "Loaded.";
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return "Could not load: " + e.Message;
            }
        }
    }
}
