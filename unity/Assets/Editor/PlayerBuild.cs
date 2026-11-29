// The Windows x64 standalone build: a resizable 1280x720 window (Alt+Enter toggles fullscreen).
// Menu: Knowledge Empire > Build Windows Player.
// CLI:  unity build unity --target StandaloneWindows64 --execute-method KnowledgeEmpire.EditorTools.PlayerBuild.BuildWindows --output "unity/Builds/Windows/Knowledge Empire.exe"
using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace KnowledgeEmpire.EditorTools
{
    public static class PlayerBuild
    {
        private const string DefaultOutput = "Builds/Windows/Knowledge Empire.exe";

        [MenuItem("Knowledge Empire/Build Windows Player")]
        public static void BuildWindows()
        {
            if (!OnTarget(BuildTarget.StandaloneWindows64)) return;
            Configure();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { MapSceneBuilder.ScenePath },
                locationPathName = OutputFromCommandLine() ?? DefaultOutput,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            var summary = report.summary;
            Debug.Log($"Build {summary.result}: {summary.outputPath}, {summary.totalSize / (1024 * 1024)} MB, {summary.totalErrors} errors");
            if (Application.isBatchMode && summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        // WebGL, servable from any plain static file server: Gzip with the JavaScript decompression fallback
        // (no special headers needed), no threads (no cross-origin isolation needed).
        // CLI:  unity build unity --target WebGL --execute-method KnowledgeEmpire.EditorTools.PlayerBuild.BuildWebGL --output "unity/Builds/WebGL"
        [MenuItem("Knowledge Empire/Build WebGL Player")]
        public static void BuildWebGL()
        {
            if (!OnTarget(BuildTarget.WebGL)) return;
            Configure();
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.threadsSupport = false;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            var output = OutputFromCommandLine() ?? "Builds/WebGL";
            var madeFolder = EmbedCampaign();
            BuildReport report;
            try
            {
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { MapSceneBuilder.ScenePath },
                    locationPathName = output,
                    target = BuildTarget.WebGL,
                    options = BuildOptions.None,
                });
            }
            finally
            {
                // The embedded copy exists only for the build; the campaign's one home stays StreamingAssets.
                AssetDatabase.DeleteAsset(EmbeddedPath);
                if (madeFolder) AssetDatabase.DeleteAsset("Assets/Resources");
            }
            var summary = report.summary;
            if (summary.result == BuildResult.Succeeded) AutoSyncSaves(System.IO.Path.Combine(output, "index.html"));
            Debug.Log($"Build {summary.result}: {summary.outputPath}, {summary.totalSize / (1024 * 1024)} MB, {summary.totalErrors} errors");
            if (Application.isBatchMode && summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        private const string EmbeddedPath = "Assets/Resources/" + KnowledgeEmpire.Game.EmbeddedCampaign.ResourceName + ".json";

        // WebGL cannot read StreamingAssets without a web request, so the campaign travels inside the build.
        private static bool EmbedCampaign()
        {
            var madeFolder = !AssetDatabase.IsValidFolder("Assets/Resources");
            if (madeFolder) AssetDatabase.CreateFolder("Assets", "Resources");
            System.IO.File.Copy("Assets/StreamingAssets/campaign.json", EmbeddedPath, true);
            AssetDatabase.ImportAsset(EmbeddedPath, ImportAssetOptions.ForceSynchronousImport);
            return madeFolder;
        }

        // Unity 6 syncs Application.persistentDataPath to IndexedDB on every file change when the page asks for it;
        // the default template ships that line commented out.
        private static void AutoSyncSaves(string indexHtml)
        {
            var html = System.IO.File.ReadAllText(indexHtml);
            const string off = "// config.autoSyncPersistentDataPath = true;";
            if (!html.Contains(off)) throw new InvalidOperationException("index.html no longer has the autoSyncPersistentDataPath line; saves would not persist.");
            System.IO.File.WriteAllText(indexHtml, html.Replace(off, "config.autoSyncPersistentDataPath = true;"));
        }

        // Build only from the matching active target. Built from another one (even after switching in the same call), URP
        // strips by the other target's quality level and pipeline asset: the Windows player lost its SSAO resources and
        // threw every frame, and the WebGL player drew the 3D world black. Switch first (Build Profiles), then build.
        private static bool OnTarget(BuildTarget target)
        {
            if (EditorUserBuildSettings.activeBuildTarget == target) return true;
            Debug.LogError($"Build refused: the active build target is {EditorUserBuildSettings.activeBuildTarget}. Switch it to {target} first, let the Editor finish importing, then build.");
            if (Application.isBatchMode) EditorApplication.Exit(1);
            return false;
        }

        private static void Configure()
        {
            PlayerSettings.productName = "Knowledge Empire";
            PlayerSettings.companyName = "Knowledge Empire team";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.allowFullscreenSwitch = true;
            PlayerSettings.usePlayerLog = true;
            // The lecturer screen posts to the lecturer's own server, normally plain http://localhost:3000, which players block by default.
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
            KeepPostProcessingShaders();
        }

        // URP strips post-processing shaders no Volume uses (Panini projection here), and its post pass then
        // disables itself entirely in the player ("PostProcessing render passes will not execute").
        private static void KeepPostProcessingShaders()
        {
            var settings = AssetDatabase.LoadMainAssetAtPath("Assets/Settings/UniversalRenderPipelineGlobalSettings.asset");
            var so = new SerializedObject(settings);
            var property = so.GetIterator();
            while (property.Next(true))
                if (property.propertyType == SerializedPropertyType.Boolean &&
                    (property.name == "m_StripUnusedPostProcessingVariantsAndResources" || property.name == "m_StripUnusedPostProcessingVariants"))
                    property.boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        // `unity build --output` reaches an execute-method as -buildOutput <path>.
        private static string? OutputFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(args, "-buildOutput");
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }
    }
}
