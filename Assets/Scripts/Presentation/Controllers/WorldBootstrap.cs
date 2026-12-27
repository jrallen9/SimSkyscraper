using System;
using System.Collections.Generic;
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
        /// <summary>
        /// True opens the game on the title screen, over a ready-made tower that runs behind it. The editor's capture and
        /// smoke scripts set it false before they press Play, so they start on the empty plot as they always did.
        /// </summary>
        public bool ShowTitle = true;

        public SimulationRunner Runner { get; private set; }
        public TowerView View { get; private set; }
        public CameraRig Rig { get; private set; }
        public PlacementTool Tool { get; private set; }
        public PlotView Plot { get; private set; }
        public SkylineView Skyline { get; private set; }
        public RoomActivityView Activity { get; private set; }
        public ShaftLabelsView ShaftLabels { get; private set; }

        /// <summary>The tower that runs behind the title screen, while it is the one on screen. It is never a game in progress.</summary>
        public TowerSim Backdrop { get; private set; }

        private BlueprintDatabase _blueprints;

        private void Start()
        {
            // Words first: every name and label below is read from the text table.
            GameText.Ensure();
            if (Catalog == null) { Debug.LogError("WorldBootstrap has no blueprint catalog assigned."); enabled = false; return; }
            _blueprints = BlueprintBaker.Bake(Catalog);
            // A new game starts with the starting rooms and earns the rest through research (Formulas.md 54).
            SimSettings settings = SimSettings.Default(Seed);
            settings.ResearchStart = true;
            TowerSim sim = ShowTitle && Panel != null ? BuildBackdrop() : null;
            Backdrop = sim;
            if (sim == null) sim = new TowerSim(_blueprints, settings);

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
            Runner.SetSpeed(Backdrop != null ? BackdropSpeed : 0);
            if (Backdrop != null) Rig.Frame(sim);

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
                if (Backdrop != null) hud.ShowTitle();
            }
            else Debug.LogWarning("WorldBootstrap has no PanelSettings assigned, so there is no HUD. Run Game > Setup > Build World Scene.");
        }

        private T Child<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.AddComponent<T>();
        }

        /// <summary>The speed the tower behind the title screen runs at: enough for people and elevators to be seen moving.</summary>
        private const int BackdropSpeed = 2;

        private TowerSim BuildBackdrop()
        {
            try { return SampleTowers.Build(SampleTower.Large, _blueprints, Seed); }
            catch (Exception e) { Debug.LogException(e); return null; }
        }

        /// <summary>
        /// Leaves the game on screen and puts the title screen's tower in its place, running. Returns false, and changes
        /// nothing, if that tower cannot be built. Never touches the quick save.
        /// </summary>
        public bool ShowBackdrop()
        {
            TowerSim sim = BuildBackdrop();
            if (sim == null) return false;
            Backdrop = sim;
            Runner.SetSim(sim);
            Runner.SetSpeed(BackdropSpeed);
            Rig.Frame(sim);
            return true;
        }

        private void OnSimChanged(TowerSim sim)
        {
            if (!ReferenceEquals(sim, Backdrop)) Backdrop = null;
            View.Bind(sim);
            Rig.Configure(sim.Grid.MinFloor, sim.Grid.MaxFloor, sim.Grid.Columns);
            Plot.Configure(sim.Grid.Columns, sim.Grid.MinFloor, sim.Grid.MaxFloor);
        }

        private static string QuickSavePath { get { return Path.Combine(Application.persistentDataPath, "QuickSave.sav"); } }

        /// <summary>True when there is a quick save to load.</summary>
        public bool HasQuickSave { get { try { return File.Exists(QuickSavePath); } catch (Exception) { return false; } } }

        /// <summary>When the quick save was written, in the player's own time, for the title screen. Empty when there is none.</summary>
        public string QuickSaveTime
        {
            get
            {
                try { return File.Exists(QuickSavePath) ? File.GetLastWriteTime(QuickSavePath).ToString("d MMM yyyy, HH:mm") : ""; }
                catch (Exception) { return ""; }
            }
        }

        /// <summary>Writes the quick save. Returns a line for the status bar.</summary>
        public string QuickSave()
        {
            string message;
            TryQuickSave(out message);
            return message;
        }

        /// <summary>Writes the quick save and says whether it was written, so a menu that saves and then leaves can stop when it was not.</summary>
        public bool TryQuickSave(out string message)
        {
            try
            {
                string json = SaveCodec.Save(Runner.Sim, Application.version, "Tower", DateTime.UtcNow.ToString("o"));
                SaveCodec.WriteFile(QuickSavePath, json);
                message = Loc.T("world.saved");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                message = Loc.T("world.could_not_save", e.Message);
                return false;
            }
        }

        // ---- The list of saves (Sprint5.md S5-02) ----

        private static string SaveRoot { get { return Application.persistentDataPath; } }

        /// <summary>Every save there is, newest first: the quick save and the named saves. Never throws.</summary>
        public List<SaveSlot> ListSaves()
        {
            try { return SaveSlots.List(SaveRoot); }
            catch (Exception e) { Debug.LogException(e); return new List<SaveSlot>(); }
        }

        /// <summary>True if saving under this name would write over a save that is already there.</summary>
        public bool SaveExists(string name) { return SaveSlots.Exists(SaveRoot, name); }

        /// <summary>Saves the tower under a name of the player's choosing and says whether it was written.</summary>
        public bool TrySaveAs(string name, out string message)
        {
            try
            {
                string clean = SaveSlots.CleanName(name);
                SaveSlots.Write(SaveRoot, clean, Runner.Sim, Application.version, DateTime.UtcNow.ToString("o"));
                message = Loc.T("world.saved_as", clean);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                message = Loc.T("world.could_not_save", e.Message);
                return false;
            }
        }

        /// <summary>Loads one save of the list. The tower on screen is kept if it cannot be loaded.</summary>
        public bool TryLoadSave(SaveSlot slot, out string message)
        {
            if (slot == null) { message = Loc.T("world.there_is_no_such_save"); return false; }
            if (!TryLoadPath(slot.Path, out message)) return false;
            message = Loc.T("world.loaded", slot.Name);
            return true;
        }

        public bool DeleteSave(SaveSlot slot) { return SaveSlots.Delete(SaveRoot, slot); }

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
                return Loc.T("world.loaded_the", SampleTowers.DisplayName(kind).ToLowerInvariant());
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return Loc.T("world.could_not_load_the_test_tower", e.Message);
            }
        }

        /// <summary>Starts a new sandbox with the chosen start options (Formulas.md 66), paused, and frames the empty plot. Never touches the quick save.</summary>
        public string NewSandbox(SandboxOptions options)
        {
            try
            {
                Swap(new TowerSim(_blueprints, SandboxOptions.Settings(options, Seed, _blueprints.Balance)));
                return Loc.T("world.a_new_sandbox_it_cannot_be");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return Loc.T("world.could_not_start_the_sandbox", e.Message);
            }
        }

        /// <summary>Starts a scenario (Formulas.md 66), paused, and frames what it starts from. Never touches the quick save.</summary>
        public string NewScenario(string scenarioId)
        {
            try
            {
                TowerSim sim = Scenarios.Start(_blueprints, scenarioId, Seed);
                Swap(sim);
                return Loc.T("world.scenario_started", sim.Scenario.Title);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return Loc.T("world.could_not_start_the_scenario", e.Message);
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
            string message;
            TryQuickLoad(out message);
            return message;
        }

        /// <summary>
        /// Loads the quick save and says whether it was loaded. Over a game in progress the speed is kept; from the title
        /// screen the loaded tower starts paused and is framed, because the camera was on the title screen's tower.
        /// </summary>
        public bool TryQuickLoad(out string message)
        {
            if (!HasQuickSave) { message = Loc.T("world.there_is_no_quick_save_yet"); return false; }
            return TryLoadPath(QuickSavePath, out message);
        }

        private bool TryLoadPath(string path, out string message)
        {
            try
            {
                if (!File.Exists(path)) { message = Loc.T("world.that_save_is_no_longer_there"); return false; }
                TowerSim sim; SaveHeader header; string error;
                if (!SaveCodec.TryLoad(SaveCodec.ReadFile(path), _blueprints, out sim, out header, out error)) { message = Loc.T("world.could_not_load", error); return false; }
                if (Backdrop != null) Swap(sim);
                else
                {
                    int speed = Runner.Speed;
                    Runner.SetSim(sim);
                    Runner.SetSpeed(speed);
                }
                message = Loc.T("world.loaded_2");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                message = Loc.T("world.could_not_load", e.Message);
                return false;
            }
        }
    }
}
