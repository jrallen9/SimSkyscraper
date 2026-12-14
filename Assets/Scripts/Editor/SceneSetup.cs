using System.IO;
using Game.Presentation.Controllers;
using Game.Simulation.Blueprints;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Game.Editor
{
    /// <summary>
    /// Wires the scenes and the assets they need, from the menu or headless:
    /// Unity -batchmode -quit -projectPath . -executeMethod Game.Editor.SceneSetup.Run
    /// Safe to run again.
    /// </summary>
    public static class SceneSetup
    {
        private const string SettingsFolder = "Assets/Settings";
        private const string UiFolder = "Assets/Settings/UI";
        private const string ThemePath = UiFolder + "/RuntimeTheme.tss";
        private const string PanelPath = UiFolder + "/HudPanelSettings.asset";
        private const string PipelinePath = SettingsFolder + "/UrpPipeline.asset";
        private const string RendererPath = SettingsFolder + "/UrpRenderer.asset";
        private const string CatalogPath = "Assets/Data/BlueprintCatalog.asset";

        [MenuItem("Game/Setup/Build World Scene")]
        public static void Run()
        {
            AssignRenderPipeline();
            PanelSettings panel = EnsurePanelSettings();
            var catalog = AssetDatabase.LoadAssetAtPath<BlueprintCatalog>(CatalogPath);
            if (catalog == null) Debug.LogError("Scene setup: no blueprint catalog at " + CatalogPath);

            Scene world = EditorSceneManager.OpenScene("Assets/Scenes/World.unity", OpenSceneMode.Single);
            WorldBootstrap bootstrap = Object.FindAnyObjectByType<WorldBootstrap>();
            if (bootstrap == null) bootstrap = new GameObject("World").AddComponent<WorldBootstrap>();
            bootstrap.Catalog = catalog;
            bootstrap.Panel = panel;
            EditorUtility.SetDirty(bootstrap);
            EditorSceneManager.MarkSceneDirty(world);
            EditorSceneManager.SaveScene(world);

            Scene boot = EditorSceneManager.OpenScene("Assets/Scenes/Boot.unity", OpenSceneMode.Single);
            if (Object.FindAnyObjectByType<BootLoader>() == null) new GameObject("Boot").AddComponent<BootLoader>();
            EditorSceneManager.MarkSceneDirty(boot);
            EditorSceneManager.SaveScene(boot);

            AssetDatabase.SaveAssets();
            Debug.Log("Scene setup finished.");
        }

        /// <summary>Moves the URP assets Unity created into Assets/Settings, creates the pipeline asset if there
        /// is none, and makes it the default.</summary>
        private static void AssignRenderPipeline()
        {
            if (!AssetDatabase.IsValidFolder(SettingsFolder)) AssetDatabase.CreateFolder("Assets", "Settings");
            foreach (string filter in new[] { "t:RenderPipelineAsset", "t:ScriptableRendererData", "t:RenderPipelineGlobalSettings", "t:VolumeProfile" })
                foreach (string guid in AssetDatabase.FindAssets(filter, new[] { "Assets" }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (Path.GetDirectoryName(path).Replace('\\', '/') != "Assets") continue;
                    string error = AssetDatabase.MoveAsset(path, SettingsFolder + "/" + Path.GetFileName(path));
                    if (!string.IsNullOrEmpty(error)) Debug.LogWarning("Scene setup: could not move " + path + ": " + error);
                }

            string[] pipelines = AssetDatabase.FindAssets("t:RenderPipelineAsset", new[] { "Assets" });
            if (pipelines.Length == 0)
            {
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, RendererPath);
                AssetDatabase.CreateAsset(UniversalRenderPipelineAsset.Create(renderer), PipelinePath);
                pipelines = new[] { AssetDatabase.AssetPathToGUID(PipelinePath) };
            }
            var pipeline = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(pipelines[0]));
            if (GraphicsSettings.defaultRenderPipeline != pipeline) GraphicsSettings.defaultRenderPipeline = pipeline;
        }

        private static PanelSettings EnsurePanelSettings()
        {
            if (!AssetDatabase.IsValidFolder(UiFolder)) AssetDatabase.CreateFolder(SettingsFolder, "UI");
            if (!File.Exists(ThemePath))
            {
                // The same one line Unity writes for "UI Toolkit > Default Runtime Theme File".
                File.WriteAllText(ThemePath, "@import url(\"unity-theme://default\");\n");
                AssetDatabase.ImportAsset(ThemePath);
            }
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            if (theme == null) Debug.LogError("Scene setup: the runtime theme at " + ThemePath + " did not import; HUD text will not draw.");

            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, PanelPath);
            }
            panel.themeStyleSheet = theme;
            panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            EditorUtility.SetDirty(panel);
            return panel;
        }
    }
}
