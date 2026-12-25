using System;
using System.IO;
using Game.Presentation.Controllers;
using Game.Simulation.Blueprints;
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
    /// Logs/smoke.png, then holds a simulated pointer over bare floor on level 1 with the office
    /// tool selected and writes Logs/smoke_placement.png. Run from the menu, or from the command line without -batchmode (the Game
    /// view has to draw), in which case the editor quits afterwards:
    /// Unity -projectPath . -executeMethod Game.Editor.PlaySmokeTest.Run
    /// The second mode, RunPeople, lets a connected tower run at 8x to 10:30 on day 1 and writes
    /// Logs/smoke_people.png, plus Logs/smoke_people_busy.png when people are first about.
    /// </summary>
    public static class PlaySmokeTest
    {
        private const string ScreenshotPath = "Logs/smoke.png";
        private const string PlacementPath = "Logs/smoke_placement.png";
        private const string PeoplePath = "Logs/smoke_people.png";
        private const string BusyPath = "Logs/smoke_people_busy.png";
        private const long PeopleCaptureTick = 10 * 60 + 30;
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
        [NoAutoStaticsCleanup] private static bool _people;
        [NoAutoStaticsCleanup] private static int _lastFrame;
        [NoAutoStaticsCleanup] private static int _loggedHour;
        [NoAutoStaticsCleanup] private static int _frames;
        [NoAutoStaticsCleanup] private static int _framesWithPeople;
        [NoAutoStaticsCleanup] private static int _mostPeople;
        [NoAutoStaticsCleanup] private static bool _busyCaptured;

        [MenuItem("Game/Debug/Play Smoke Test")]
        public static void Run()
        {
            Begin(false, "Game.Editor.PlaySmokeTest.Run");
        }

        [MenuItem("Game/Debug/Play Smoke Test (people)")]
        public static void RunPeople()
        {
            Begin(true, "Game.Editor.PlaySmokeTest.RunPeople");
        }

        private static void Begin(bool people, string method)
        {
            _people = people;
            _lastFrame = _frames = _framesWithPeople = _mostPeople = 0;
            _loggedHour = -1;
            _busyCaptured = false;
            _quitWhenDone = Array.IndexOf(Environment.GetCommandLineArgs(), method) >= 0;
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
            File.Delete(PeoplePath);
            File.Delete(BusyPath);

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
                if (_people) BuildForPeople(world); else Build(world);
                _builtAtFrame = Time.frameCount;
            }
            else if (_people) WatchPeople(world);
            else if (_capturedAtFrame == 0)
            {
                if (Time.frameCount - _builtAtFrame < FramesBeforeCapture) return;
                TowerState state = world.Runner.Sim.State;
                Debug.Log("SMOKE state: tick " + state.Clock.Tick + ", rooms " + state.Rooms.Count + ", floor cells " +
                          state.FloorCells.Count + ", transports " + state.Transports.Count + ", view objects " + world.View.StructureCount);
                ScreenCapture.CaptureScreenshot(ScreenshotPath);
                _capturedAtFrame = Time.frameCount;
            }
            else if (_hoverFrame == 0)
            {
                if (Time.frameCount - _capturedAtFrame <= 30 || !File.Exists(ScreenshotPath)) return;
                world.Runner.SetSpeed(0);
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

        /// <summary>A tower with nothing cut off: every floor runs to the stairs and the elevator.</summary>
        private static void BuildForPeople(WorldBootstrap world)
        {
            SimulationRunner runner = world.Runner;
            // Floor first: nothing can be placed without it. The upper floor is shorter, so its end wall shows.
            runner.Enqueue(Command.PlaceFloor(0, 0, 0, 40, 1));
            runner.Enqueue(Command.PlaceFloor(0, 0, 1, 26, 1));
            runner.Enqueue(Command.PlaceRoom("room.lobby", 18, 0, 0));
            for (int floor = 0; floor <= 1; floor++)
                foreach (int column in new[] { 2, 7, 12 }) runner.Enqueue(Command.PlaceRoom("room.office_small", column, 0, floor));
            runner.Enqueue(Command.PlaceTransport("transport.stairs", 17, 0, 0, 1));
            runner.Enqueue(Command.PlaceTransport("transport.elevator_standard", 19, 0, 0, 1, 1));
            runner.SetSpeed(8);
            world.Rig.LookAt(18, 2);
        }

        private static void WatchPeople(WorldBootstrap world)
        {
            if (_capturedAtFrame != 0)
            {
                if (Time.frameCount - _capturedAtFrame > 30 && File.Exists(PeoplePath)) Finish();
                return;
            }
            if (Time.frameCount == _lastFrame) return;
            _lastFrame = Time.frameCount;

            TowerState state = world.Runner.Sim.State;
            long tick = state.Clock.Tick;
            int people = Visible(world, "Person");
            if (world.Runner.Sim.State.Rooms.Exists(r => r.Occupancy == OccupancyState.Occupied && r.Def.Category != RoomCategory.Entrance))
            {
                _frames++;
                if (people > 0) _framesWithPeople++;
                if (people > _mostPeople) _mostPeople = people;
                if (!_busyCaptured && people >= 3) { ScreenCapture.CaptureScreenshot(BusyPath); _busyCaptured = true; }
            }
            int hour = (int)(tick / 60);
            if (hour != _loggedHour) { _loggedHour = hour; Report(world, "hourly"); }
            if (tick < PeopleCaptureTick) return;

            Report(world, "capture");
            Debug.Log("SMOKE people: from the first move-in, frames with a person visible " + _framesWithPeople + " of " + _frames + ", most at once " + _mostPeople);
            ScreenCapture.CaptureScreenshot(PeoplePath);
            _capturedAtFrame = Time.frameCount;
        }

        private static void Report(WorldBootstrap world, string label)
        {
            TowerState state = world.Runner.Sim.State;
            int lettable = 0, occupied = 0, unreachable = 0;
            foreach (RoomState room in state.Rooms)
            {
                if (room.Def.Category == RoomCategory.Entrance) continue;
                lettable++;
                if (room.Occupancy == OccupancyState.Occupied) occupied++;
                if (!room.Reachable) unreachable++;
            }
            int riding = 0, queued = 0, walking = 0;
            foreach (BatchState batch in state.Batches)
            {
                if (batch.Phase == BatchPhase.Riding) riding++;
                else if (batch.Phase == BatchPhase.Queued) queued++;
                else if (batch.Phase == BatchPhase.Walking) walking++;
            }
            long tick = state.Clock.Tick;
            Debug.Log("SMOKE " + label + " " + (tick / 60).ToString("00") + ":" + (tick % 60).ToString("00") + ": speed " + world.Runner.Speed +
                      "x, occupied " + occupied + " of " + lettable + " offices, unreachable " + unreachable + ", batches " + state.Batches.Count +
                      " (walking " + walking + ", queued " + queued + ", riding " + riding + "), people shown " + Visible(world, "Person") +
                      ", cars shown " + Visible(world, "Car"));
        }

        private static int Visible(WorldBootstrap world, string name)
        {
            Transform moving = world.View.transform.Find("Moving");
            int count = 0;
            if (moving != null)
                foreach (Transform child in moving)
                    if (child.name == name && child.gameObject.activeSelf) count++;
            return count;
        }

        /// <summary>Holds a virtual mouse over bare floor on level 1.</summary>
        private static void Hover(WorldBootstrap world)
        {
            Vector3 screen = world.Rig.Camera.WorldToScreenPoint(WorldSpace.LayerCentre(29, 1, 1f, 1f, 0f));
            _pointer.MakeCurrent();
            InputSystem.QueueStateEvent(_pointer, new MouseState { position = new Vector2(screen.x, screen.y) });
        }

        private static void Build(WorldBootstrap world)
        {
            SimulationRunner runner = world.Runner;
            // Input must reach the game even if the editor window is not focused.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            // Floor first: nothing can be placed without it. Each floor is shorter than the one below, so the end walls show.
            runner.Enqueue(Command.PlaceFloor(0, 0, 0, 40, 1));
            runner.Enqueue(Command.PlaceFloor(0, 0, 1, 34, 1));
            runner.Enqueue(Command.PlaceFloor(0, 0, 2, 20, 1));
            runner.Enqueue(Command.PlaceRoom("room.lobby", 18, 0, 0));
            for (int floor = 0; floor <= 1; floor++)
                foreach (int column in new[] { 2, 7, 12 }) runner.Enqueue(Command.PlaceRoom("room.office_small", column, 0, floor));
            runner.Enqueue(Command.PlaceRoom("room.apartment_small", 22, 0, 1));
            runner.Enqueue(Command.PlaceTransport("transport.stairs", 17, 0, 0, 1));
            runner.Enqueue(Command.PlaceTransport("transport.stairs", 17, 0, 1, 2));
            runner.Enqueue(Command.PlaceTransport("transport.elevator_standard", 19, 0, 0, 1, 1));
            // Columns 28 to 33 on floor 1 stay bare: the placement preview goes there.
            runner.SetSpeed(4);
            world.Rig.LookAt(18, 2);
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
            var file = new FileInfo(_people ? PeoplePath : ScreenshotPath);
            bool captured = file.Exists && file.Length > 0 && (_people || File.Exists(PlacementPath));
            Debug.Log("SMOKE finished: screenshot " + (captured ? file.Length + " bytes" : "missing") + ", errors " + _errors);
            if (_quitWhenDone) EditorApplication.Exit(captured && _errors == 0 ? 0 : 1);
        }
    }
}
