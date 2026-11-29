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
