using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using Game.Presentation.Controllers;
using Game.Presentation.UI;
using Game.Simulation.Blueprints;
using Game.Simulation.Core;
using Game.Simulation.Population;
using Game.Simulation.Tower;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace Game.Editor
{
    /// <summary>
    /// Plays the World scene with the small test tower plus a garden, a security post, a clinic and a
    /// maintenance bay, lets it run for several game days, then saves screenshots of the budget
    /// window with its charts, the demand panel, the debug console and the room inspector into
    /// LookTests/m2-screens. The picture is the 3D view and the HUD drawn into render textures and
    /// joined on the CPU, so it works with -batchmode (but without -nographics, which has no
    /// renderer). Needs Enter Play Mode without domain reload, like the other captures:
    /// Unity -batchmode -projectPath . -executeMethod Game.Editor.HudScreenCapture.Run
    /// </summary>
    public static class HudScreenCapture
    {
        private const string Folder = "LookTests/m2-screens";
        private const int Width = 1920, Height = 1080;
        /// <summary>Saved size: small enough for each picture to stay under 300 KB so they can be committed.</summary>
        private const int OutWidth = 1280, OutHeight = 720;
        private const long RunDays = 6;
        private const double TimeoutSeconds = 420;

        [NoAutoStaticsCleanup] private static double _deadline;
        [NoAutoStaticsCleanup] private static IEnumerator _script;
        [NoAutoStaticsCleanup] private static int _errors, _shots;
        [NoAutoStaticsCleanup] private static bool _finishing;
        [NoAutoStaticsCleanup] private static RenderTexture _uiTexture, _sceneTexture;
        [NoAutoStaticsCleanup] private static PanelSettings _panel;
        [NoAutoStaticsCleanup] private static RenderTexture _panelTarget;
        [NoAutoStaticsCleanup] private static Texture2D _readback;

        [MenuItem("Game/Debug/Capture HUD Screens")]
        public static void Run()
        {
            if (!EditorSettings.enterPlayModeOptionsEnabled || (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0)
            {
                Debug.LogError("HUD screen capture needs Enter Play Mode without domain reload.");
                EditorApplication.Exit(1);
                return;
            }
            _errors = _shots = 0;
            _finishing = false;
            _script = null;
            _deadline = EditorApplication.timeSinceStartup + TimeoutSeconds;
            Directory.CreateDirectory(Folder);
            foreach (string file in Directory.GetFiles(Folder, "*.png")) File.Delete(file);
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
            if (message.Contains("SearchDatabase") || (stackTrace != null && stackTrace.Contains("UnityEditor.Search"))) return;
            _errors++;
            Console.WriteLine("SCREENS error during play: " + message + "\n" + stackTrace);
        }

        private static void Poll()
        {
            if (_finishing)
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode) Stop();
                return;
            }
            if (EditorApplication.timeSinceStartup > _deadline) { Debug.LogError("HUD screen capture timed out."); Finish(); return; }
            if (!EditorApplication.isPlaying) return;
            Application.runInBackground = true;
            EditorApplication.QueuePlayerLoopUpdate();
            if (_script == null) _script = Script();
            try { if (!_script.MoveNext()) Finish(); }
            catch (Exception e) { Debug.LogError("HUD screen capture failed: " + e); Finish(); }
        }

        private static void Finish()
        {
            _finishing = true;
            if (_panel != null) _panel.targetTexture = _panelTarget;
            EditorApplication.isPlaying = false;
        }

        private static void Stop()
        {
            EditorApplication.update -= Poll;
            Application.logMessageReceived -= OnLog;
            Console.WriteLine("SCREENS finished: " + _shots + " screenshots, errors " + _errors);
            EditorApplication.Exit(_errors == 0 && _shots > 0 ? 0 : 1);
        }

        private static IEnumerator Frames(int count) { for (int i = 0; i < count; i++) yield return null; }

        private static IEnumerator Script()
        {
            WorldBootstrap world = null;
            Hud hud = null;
            while (world == null || world.Runner == null || world.Runner.Sim == null || hud == null || Time.frameCount < 5)
            {
                world = UnityEngine.Object.FindAnyObjectByType<WorldBootstrap>();
                hud = UnityEngine.Object.FindAnyObjectByType<Hud>();
                yield return null;
            }

            Console.WriteLine("SCREENS " + world.LoadSample(SampleTower.Small));
            world.Runner.SetSpeed(0);
            world.Rig.Frame(world.Runner.Sim);
            _panel = hud.Document.panelSettings;
            _panelTarget = _panel.targetTexture;
            _uiTexture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            _sceneTexture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            _panel.targetTexture = _uiTexture;
            _panel.clearColor = true;
            _panel.colorClearValue = Color.clear;
            _readback = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            Console.WriteLine("SCREENS screen " + Screen.width + "x" + Screen.height + " dpi " + Screen.dpi);
            yield return Frames(10);
            IPanel livePanel = hud.Document.rootVisualElement.panel;
            Console.WriteLine("SCREENS panel ppp " + livePanel.scaledPixelsPerPoint);
            hud = UnityEngine.Object.FindAnyObjectByType<Hud>();
            yield return Frames(10);

            // Nothing has happened yet: the ledger is empty and no demand terms exist.
            Show(hud, "_budget");
            yield return Frames(8);
            Capture(world, "BudgetEmpty.png");
            Show(hud, "_demandPanel");
            yield return Frames(8);
            Capture(world, "DemandEmpty.png");
            Show(hud, null);

            // Services in front of the tower: ground floor extended, four rooms on it.
            TowerSim sim = world.Runner.Sim;
            Place(world, Command.PlaceFloor(30, 0, 0, 20, 1));
            yield return Frames(3);
            // The screens show every room, so everything research would grant is handed out first.
            foreach (string unlock in ResearchRoster.Everything(sim.Blueprints)) world.Runner.Enqueue(Command.Unlock(unlock));
            yield return Frames(3);
            Place(world, Command.PlaceRoom("room.garden", 30, 0, 0));
            Place(world, Command.PlaceRoom("room.security_post", 36, 0, 0));
            Place(world, Command.PlaceRoom("room.clinic", 39, 0, 0));
            Place(world, Command.PlaceRoom("room.maintenance_bay", 43, 0, 0));
            yield return Frames(3);
            Console.WriteLine("SCREENS rooms " + world.Runner.Sim.State.Rooms.Count);
            world.Rig.Frame(world.Runner.Sim);

            // One game day on one tick of the ledger is not enough: run several days at speed 32.
            world.Runner.Sim.Scheduler.Profiling = true;
            world.Runner.Sim.Scheduler.ResetProfile();
            world.Runner.SetSpeed(32);
            long target = RunDays * 24 * 60;
            long oneDay = 24 * 60;
            while (world.Runner.Sim.State.Clock.Tick < oneDay + 100) yield return null;
            world.Runner.SetSpeed(0);
            Show(hud, "_budget");
            yield return Frames(8);
            Capture(world, "BudgetOneDay.png");
            Show(hud, null);
            world.Runner.SetSpeed(32);
            while (world.Runner.Sim.State.Clock.Tick < target) yield return null;
            world.Runner.SetSpeed(0);
            sim = world.Runner.Sim;
            world.Rig.Frame(sim);
            Console.WriteLine("SCREENS day " + (GameClock.Day(sim.State.Clock.Tick) + 1) + " ledger days " + sim.State.Economy.LedgerDays.Count + " balance " + sim.State.Economy.Balance);

            Show(hud, "_budget");
            yield return Frames(8);
            Capture(world, "Budget.png");
            Show(hud, "_demandPanel");
            yield return Frames(8);
            Capture(world, "Demand.png");
            Show(hud, null);

            // The debug console, opened with a real backquote key press when the keyboard device allows it.
            Keyboard keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Backquote));
            InputSystem.Update();
            yield return Frames(2);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.Update();
            yield return Frames(6);
            bool opened = IsOpen(hud, "_debugPanel");
            Console.WriteLine("SCREENS backquote key opened the console: " + opened);
            if (!opened) { Show(hud, "_debugPanel"); yield return Frames(6); }
            // A few ticks so the readout is live.
            world.Runner.SetSpeed(8);
            yield return Frames(30);
            world.Runner.SetSpeed(0);
            yield return Frames(8);
            Capture(world, "Debug.png");
            Show(hud, null);

            // Inspector: the rooms with the most to say.
            sim = world.Runner.Sim;
            // No tenant has left unhappy in a few quiet days, so make one room look like it: this only sets up the picture for the abandoned-room lines.
            foreach (RoomState room in sim.State.Rooms)
                if (room.Def.Category == RoomCategory.Workplace && room.Occupancy == OccupancyState.Occupied && room.Id != Pick(sim, r => r.HasServiceScore && r.Def.Category == RoomCategory.Workplace, r => r.Wear)) { room.Occupancy = OccupancyState.Vacant; room.VacatedOnDay = sim.CurrentDay - 1; room.TopFactor = FactorId.Quiet; break; }
            var picks = new[] { Pick(sim, r => r.HasServiceScore && r.Def.Category == RoomCategory.Workplace, r => r.Wear),
                                Pick(sim, r => r.Def.Category == RoomCategory.Residential && r.Occupancy != OccupancyState.Vacant, r => r.AmenityScore),
                                Pick(sim, r => r.Wear > 0.0005f, r => r.Wear),
                                Pick(sim, r => r.Def.Id == "room.clinic" || r.Def.Id == "room.security_post", r => 0f),
                                Pick(sim, r => TenantProspect.Abandoned(r), r => 0f) };
            string[] names = { "InspectorOfficeServices.png", "InspectorApartmentAmenity.png", "InspectorWorn.png", "InspectorFacility.png", "InspectorAbandoned.png" };
            var report = new StringBuilder();
            for (int i = 0; i < picks.Length; i++)
            {
                if (picks[i] == 0) { Console.WriteLine("SCREENS no room found for " + names[i]); continue; }
                world.Tool.SelectRoom(picks[i]);
                yield return Frames(8);
                Label label = (Label)typeof(Hud).GetField("_inspector", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(hud);
                VisualElement panel = (VisualElement)typeof(Hud).GetField("_inspectorPanel", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(hud);
                Console.WriteLine("SCREENS inspector for " + names[i] + " panel height " + panel.resolvedStyle.height.ToString("0") + " of " + Height + ", text:\n" + label.text);
                Capture(world, names[i]);
            }
            world.Tool.SelectRoom(0);
        }

        private static void Place(WorldBootstrap world, Command command)
        {
            RejectReason reason = world.Runner.Sim.Validate(command);
            if (reason != RejectReason.None) Console.WriteLine("SCREENS refused " + command.Kind + " " + command.BlueprintId + " at " + command.Column + ": " + reason);
            else world.Runner.Enqueue(command);
        }

        private static int Pick(TowerSim sim, Func<RoomState, bool> filter, Func<RoomState, float> score)
        {
            RoomState best = null;
            foreach (RoomState room in sim.State.Rooms)
                if (filter(room) && (best == null || score(room) > score(best))) best = room;
            return best != null ? best.Id : 0;
        }

        private static FieldInfo Field(string name) { return typeof(Hud).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance); }

        private static bool IsOpen(Hud hud, string field)
        {
            var element = (VisualElement)Field(field).GetValue(hud);
            return element != null && element.style.display != DisplayStyle.None;
        }

        /// <summary>Shows one of the HUD windows by its field name and hides the other two; null hides all of them.</summary>
        private static void Show(Hud hud, string field)
        {
            foreach (string name in new[] { "_budget", "_demandPanel", "_debugPanel" })
                ((VisualElement)Field(name).GetValue(hud)).style.display = name == field ? DisplayStyle.Flex : DisplayStyle.None;
            if (field == "_budget") typeof(Hud).GetMethod("RefreshBudget", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(hud, new object[] { hud.Runner.Sim });
            if (field == "_demandPanel") typeof(Hud).GetMethod("RefreshDemand", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(hud, new object[] { hud.Runner.Sim });
            if (field == "_debugPanel") typeof(Hud).GetMethod("RefreshDebug", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(hud, new object[] { hud.Runner.Sim });
        }

        /// <summary>The 3D view drawn into one texture and the HUD (already drawn into another by its panel) laid over it.</summary>
        private static void Capture(WorldBootstrap world, string file)
        {
            Camera camera = world.Rig.Camera;
            RenderTexture previous = RenderTexture.active;
            camera.targetTexture = _sceneTexture;
            camera.Render();
            camera.targetTexture = null;
            RenderTexture.active = _sceneTexture;
            _readback.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            Color32[] scene = _readback.GetPixels32();
            RenderTexture.active = _uiTexture;
            _readback.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            Color32[] ui = _readback.GetPixels32();
            RenderTexture.active = previous;
            for (int i = 0; i < scene.Length; i++)
            {
                // The panel draws premultiplied colour: result = ui + scene * (1 - alpha).
                int inverse = 255 - ui[i].a;
                scene[i] = new Color32((byte)Mathf.Min(255, ui[i].r + scene[i].r * inverse / 255), (byte)Mathf.Min(255, ui[i].g + scene[i].g * inverse / 255),
                                       (byte)Mathf.Min(255, ui[i].b + scene[i].b * inverse / 255), 255);
            }
            _readback.SetPixels32(scene);
            _readback.Apply();
            string path = Path.Combine(Folder, file);
            var small = new RenderTexture(OutWidth, OutHeight, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(_readback, small);
            RenderTexture.active = small;
            var shrunk = new Texture2D(OutWidth, OutHeight, TextureFormat.RGB24, false);
            shrunk.ReadPixels(new Rect(0, 0, OutWidth, OutHeight), 0, 0);
            shrunk.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(path, shrunk.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(shrunk);
            small.Release();
            _shots++;
            Console.WriteLine("SCREENS saved " + path + " (" + new FileInfo(path).Length + " bytes)");
        }
    }
}
