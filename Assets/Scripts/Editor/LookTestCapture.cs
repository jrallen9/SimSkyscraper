using System;
using System.IO;
using Game.Presentation.Controllers;
using Game.Presentation.UI;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Tower;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Plays the World scene with the small test tower, lets it run for a few game days so tenants
    /// settle and tiers move, then saves screenshots of the field overlays and of the room
    /// inspector into Docs/04_Milestones/LookTests. Run from the menu, or from the command line
    /// without -batchmode (the Game view has to draw), when the editor quits afterwards:
    /// Unity -projectPath . -executeMethod Game.Editor.LookTestCapture.Run
    /// Like the play smoke test it needs Enter Play Mode without domain reload.
    /// </summary>
    public static class LookTestCapture
    {
        private const string Folder = "Docs/04_Milestones/LookTests";
        private const long RunTicks = 12L * 24 * 60;
        private const double TimeoutSeconds = 300;

        private static readonly string[] Shots = { "OverlayNoise.png", "OverlayOdour.png", "OverlayDesirability.png", "OverlaySatisfaction.png", "OverlayInspector.png" };
        // Overlay chosen for each shot: 1 Noise, 2 Odour, 5 Desirability, 6 Satisfaction.
        private static readonly int[] Overlays = { 1, 2, 5, 6, 6 };

        [NoAutoStaticsCleanup] private static double _deadline;
        [NoAutoStaticsCleanup] private static int _stage;
        [NoAutoStaticsCleanup] private static int _stageFrame;
        [NoAutoStaticsCleanup] private static int _errors;
        [NoAutoStaticsCleanup] private static bool _finishing;
        [NoAutoStaticsCleanup] private static bool _quitWhenDone;
        [NoAutoStaticsCleanup] private static bool _loaded;

        [MenuItem("Game/Debug/Capture Look Tests")]
        public static void Run()
        {
            _quitWhenDone = Array.IndexOf(Environment.GetCommandLineArgs(), "Game.Editor.LookTestCapture.Run") >= 0;
            if (!_quitWhenDone && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!EditorSettings.enterPlayModeOptionsEnabled ||
                (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0)
            {
                Debug.LogError("Look test capture needs Enter Play Mode without domain reload.");
                if (_quitWhenDone) EditorApplication.Exit(1);
                return;
            }
            _stage = _stageFrame = _errors = 0;
            _finishing = _loaded = false;
            _deadline = EditorApplication.timeSinceStartup + TimeoutSeconds;
            Directory.CreateDirectory(Folder);
            foreach (string shot in Shots) File.Delete(Path.Combine(Folder, shot));

            EditorSceneManager.OpenScene("Assets/Scenes/World.unity", OpenSceneMode.Single);
            // These scripts drive the game itself, so they start on the empty plot, not on the title screen.
            WorldBootstrap bootstrap = UnityEngine.Object.FindAnyObjectByType<WorldBootstrap>();
            if (bootstrap != null) bootstrap.ShowTitle = false;
            var gameView = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if (gameView != null) EditorWindow.GetWindow(gameView).Focus();

            Application.logMessageReceived += OnLog;
            EditorApplication.update += Poll;
            EditorApplication.isPlaying = true;
        }

        private static void OnLog(string message, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            _errors++;
            Console.WriteLine("LOOK error during play: " + message + "\n" + stackTrace);
        }

        private static void Poll()
        {
            if (_finishing)
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode) Stop();
                return;
            }
            if (EditorApplication.timeSinceStartup > _deadline) { Debug.LogError("Look test capture timed out."); Finish(); return; }
            if (!EditorApplication.isPlaying) return;

            Application.runInBackground = true;
            EditorApplication.QueuePlayerLoopUpdate();

            WorldBootstrap world = UnityEngine.Object.FindAnyObjectByType<WorldBootstrap>();
            Hud hud = UnityEngine.Object.FindAnyObjectByType<Hud>();
            if (world == null || world.Runner == null || world.Runner.Sim == null || hud == null || Time.frameCount < 5) return;

            if (!_loaded)
            {
                Debug.Log("LOOK " + world.LoadSample(SampleTower.Small));
                world.Runner.SetSpeed(32);
                _loaded = true;
                return;
            }
            TowerState state = world.Runner.Sim.State;
            if (_stage == 0 && _stageFrame == 0)
            {
                if (state.Clock.Tick < RunTicks) return;
                world.Runner.SetSpeed(0);
                world.Rig.Frame(world.Runner.Sim);
                hud.SetOverlay(Overlays[0]);
                _stageFrame = 1;
                return;
            }
            if (_stage >= Shots.Length) { Finish(); return; }

            string path = Path.Combine(Folder, Shots[_stage]);
            _stageFrame++;
            if (_stageFrame == 5 && _stage == Shots.Length - 1) world.Tool.SelectRoom(PickRoom(world.Runner.Sim));
            if (_stageFrame == 40) ScreenCapture.CaptureScreenshot(path);
            if (_stageFrame > 70 && File.Exists(path))
            {
                Debug.Log("LOOK saved " + path + " (" + new FileInfo(path).Length + " bytes)");
                _stage++;
                _stageFrame = 1;
                if (_stage < Shots.Length) hud.SetOverlay(Overlays[_stage]);
            }
        }

        /// <summary>An occupied room with tiers that has the most nuisance on it: the inspector has most to show there.</summary>
        private static int PickRoom(TowerSim sim)
        {
            RoomState best = null;
            foreach (RoomState room in sim.State.Rooms)
            {
                if (room.Def.MaxTenantTier <= 1 || room.Occupancy != OccupancyState.Occupied) continue;
                if (best == null || room.NuisanceLoad > best.NuisanceLoad ||
                    (room.NuisanceLoad == best.NuisanceLoad && room.Tier > best.Tier)) best = room;
            }
            return best != null ? best.Id : 0;
        }

        private static void Finish()
        {
            _finishing = true;
            EditorApplication.isPlaying = false;
        }

        private static void Stop()
        {
            EditorApplication.update -= Poll;
            Application.logMessageReceived -= OnLog;
            int saved = 0;
            foreach (string shot in Shots)
            {
                var file = new FileInfo(Path.Combine(Folder, shot));
                if (file.Exists && file.Length > 0) saved++;
            }
            Debug.Log("LOOK finished: " + saved + " of " + Shots.Length + " screenshots, errors " + _errors);
            if (_quitWhenDone) EditorApplication.Exit(saved == Shots.Length && _errors == 0 ? 0 : 1);
        }
    }
}
