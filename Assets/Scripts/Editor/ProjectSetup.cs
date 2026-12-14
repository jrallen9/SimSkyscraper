using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// One-time project setup, run from the menu or headless:
    /// Unity -batchmode -projectPath . -executeMethod Game.Editor.ProjectSetup.Run
    /// Installs the packages the project needs at the versions this editor recommends, and
    /// applies the project settings the repository relies on. Safe to run again.
    /// </summary>
    public static class ProjectSetup
    {
        private static readonly string[] Packages =
        {
            "com.unity.render-pipelines.universal",
            "com.unity.inputsystem",
            "com.unity.test-framework",
        };

        private static readonly string[] BuildScenes =
        {
            "Assets/Scenes/Boot.unity",
            "Assets/Scenes/World.unity",
        };

        // Tracks a request in flight; resetting it on Play would lose the request.
        [NoAutoStaticsCleanup]
        private static AddAndRemoveRequest _request;

        [MenuItem("Game/Setup/Apply Project Setup")]
        public static void Run()
        {
            PlayerSettings.productName = "SimSkyscraper";
            EditorSettings.serializationMode = SerializationMode.ForceText;
            VersionControlSettings.mode = "Visible Meta Files";

            // _Sandbox is tracked in git but never part of a build (OD-22, anti-pattern A12).
            var scenes = new EditorBuildSettingsScene[BuildScenes.Length];
            for (int i = 0; i < BuildScenes.Length; i++) scenes[i] = new EditorBuildSettingsScene(BuildScenes[i], true);
            EditorBuildSettings.scenes = scenes;
            AssetDatabase.SaveAssets();

            _request = Client.AddAndRemove(Packages, null);
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            if (_request == null || !_request.IsCompleted) return;
            EditorApplication.update -= Poll;
            bool ok = _request.Status == StatusCode.Success;
            if (ok) Debug.Log("Project setup finished: packages installed and settings applied.");
            else Debug.LogError("Project setup could not install packages: " + (_request.Error != null ? _request.Error.message : "unknown error"));
            _request = null;
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
