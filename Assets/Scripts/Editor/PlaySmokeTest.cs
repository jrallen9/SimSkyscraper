using System;
using System.IO;
using Game.Presentation.Controllers;
using Game.Simulation.Core;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Game.Presentation.Views;

namespace Game.Editor
{
    /// <summary>
    /// Plays the World scene, builds a small tower through the runner and writes a screenshot to
    /// Logs/smoke.png, then holds a simulated pointer over a free spot on floor 1 with the office
    /// tool selected and writes Logs/smoke_placement.png. Run from the menu, or from the command line without -batchmode (the Game
    /// view has to draw), in which case the editor quits afterwards:
    /// Unity -projectPath . -executeMethod Game.Editor.PlaySmokeTest.Run
    /// </summary>
    public static class PlaySmokeTest
    {
        private const string ScreenshotPath = "Logs/smoke.png";
        private const string PlacementPath = "Logs/smoke_placement.png";
        private const int FramesBeforeCapture = 300;
        private const double TimeoutSeconds = 150;

        // Never reset on entering Play mode: they carry the test across that transition.
        [NoAutoStaticsCleanup] private static double _deadline;
        [NoAutoStaticsCleanup] private static int _builtAtFrame;
        [NoAutoStaticsCleanup] private static int _capturedAtFrame;
        [NoAutoStaticsCleanup] private static int _errors;
        [NoAutoStaticsCleanup] private static bool _finishing;
        [NoAutoStaticsCleanup] private static bool _quitWhenDone;
        [NoAutoStaticsCleanup] private static int _hoverFrame;
        [NoAutoStaticsCleanup] private static bool _placementCaptured;
        [NoAutoStaticsCleanup] private static Mouse _pointer;

        [MenuItem("Game/Debug/Play Smoke Test")]
        public static void Run()
        {
            _quitWhenDone = Array.IndexOf(Environment.GetCommandLineArgs(), "Game.Editor.PlaySmokeTest.Run") >= 0;
            if (!_quitWhenDone && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!EditorSettings.enterPlayModeOptionsEnabled ||
                (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0)
            {
                Debug.LogError("Smoke test needs Enter Play Mode without domain reload.");
                if (_quitWhenDone) EditorApplication.Exit(1);
                return;
            }

            _builtAtFrame = _capturedAtFrame = _errors = _hoverFrame = 0;
            _finishing = _placementCaptured = false;
            _deadline = EditorApplication.timeSinceStartup + TimeoutSeconds;
            Directory.CreateDirectory("Logs");
            File.Delete(ScreenshotPath);
            File.Delete(PlacementPath);

            EditorSceneManager.OpenScene("Assets/Scenes/World.unity", OpenSceneMode.Single);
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
            Console.WriteLine("SMOKE error during play: " + message + "\n" + stackTrace);
        }

        private static void Poll()
        {
            if (_finishing)
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode) Stop();
                return;
            }
            if (EditorApplication.timeSinceStartup > _deadline) { Debug.LogError("Smoke test timed out."); Finish(); return; }
            if (!EditorApplication.isPlaying) return;

            Application.runInBackground = true;
            EditorApplication.QueuePlayerLoopUpdate();

            WorldBootstrap world = UnityEngine.Object.FindAnyObjectByType<WorldBootstrap>();
            if (world == null || world.Runner == null || world.Runner.Sim == null) return;

            if (_builtAtFrame == 0)
            {
                if (Time.frameCount < 5) return;
                Build(world);
                _builtAtFrame = Time.frameCount;
            }
            else if (_capturedAtFrame == 0)
            {
                if (Time.frameCount - _builtAtFrame < FramesBeforeCapture) return;
                TowerState state = world.Runner.Sim.State;
                Debug.Log("SMOKE state: tick " + state.Clock.Tick + ", rooms " + state.Rooms.Count + ", corridor cells " +
                          state.CorridorCells.Count + ", transports " + state.Transports.Count + ", view objects " + world.View.StructureCount);
                ScreenCapture.CaptureScreenshot(ScreenshotPath);
                _capturedAtFrame = Time.frameCount;
            }
            else if (_hoverFrame == 0)
            {
                if (Time.frameCount - _capturedAtFrame <= 30 || !File.Exists(ScreenshotPath)) return;
                world.Runner.SetSpeed(0);
                world.Rig.SetFloor(1);
                world.Tool.SetTool(ToolKind.Room, "room.office_small");
                _pointer = InputSystem.AddDevice<Mouse>("SmokeMouse");
                _hoverFrame = Time.frameCount;
            }
            else if (!_placementCaptured)
            {
                Hover(world);
                if (Time.frameCount - _hoverFrame < 60) return;
                Debug.Log("SMOKE placement: tool " + world.Tool.Tool + ", pointer in world " + world.Tool.PointerInWorld +
                          ", status '" + world.Tool.Status + "', people groups " + world.Runner.Sim.State.Batches.Count);
                ScreenCapture.CaptureScreenshot(PlacementPath);
                _placementCaptured = true;
                _hoverFrame = Time.frameCount;
            }
            else
            {
                Hover(world);
                if (Time.frameCount - _hoverFrame > 30 && File.Exists(PlacementPath)) Finish();
            }
        }

        /// <summary>Holds a virtual mouse over the free office spot on floor 1.</summary>
        private static void Hover(WorldBootstrap world)
        {
            Vector3 screen = world.Rig.Camera.WorldToScreenPoint(WorldSpace.CellCentre(19, 5, 1));
            _pointer.MakeCurrent();
            InputSystem.QueueStateEvent(_pointer, new MouseState { position = new Vector2(screen.x, screen.y) });
        }

        private static void Build(WorldBootstrap world)
        {
            SimulationRunner runner = world.Runner;
            // Input must reach the game even if the editor window is not focused.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            runner.Enqueue(Command.PlaceRoom("room.lobby", 0, 0, 0));
            for (int floor = 0; floor <= 1; floor++)
            {
                runner.Enqueue(Command.PlaceCorridor(0, 4, floor, 24, 1));
                foreach (int column in new[] { 2, 7, 12 }) runner.Enqueue(Command.PlaceRoom("room.office_small", column, 5, floor));
            }
            runner.Enqueue(Command.PlaceTransport("transport.stairs", 10, 3, 0, 1));
            // Turned offices, so door markers facing other ways can be seen.
            for (int floor = 0; floor <= 1; floor++)
            {
                runner.Enqueue(Command.PlaceRoom("room.office_small", 13, 0, floor, 1));
                runner.Enqueue(Command.PlaceRoom("room.office_small", 18, 1, floor, 2));
            }
            // Nothing above this one: the placement preview goes on top of it.
            runner.Enqueue(Command.PlaceRoom("room.office_small", 19, 5, 0));
            runner.SetSpeed(4);
            world.Rig.SetFloor(1);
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
            if (_pointer != null && _pointer.added) InputSystem.RemoveDevice(_pointer);
            _pointer = null;
            var file = new FileInfo(ScreenshotPath);
            bool captured = file.Exists && file.Length > 0 && File.Exists(PlacementPath);
            Debug.Log("SMOKE finished: screenshot " + (captured ? file.Length + " bytes" : "missing") + ", errors " + _errors);
            if (_quitWhenDone) EditorApplication.Exit(captured && _errors == 0 ? 0 : 1);
        }
    }
}
