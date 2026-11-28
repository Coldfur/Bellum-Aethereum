using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEditor.Build;

namespace Eldoria.EditorTools
{
    /// <summary>
    /// Builds the playable Windows game: Builds/BellumAethereum/BellumAethereum.exe (with its BellumAethereum_Data folder next to it), opening on the
    /// main menu. Needs no Unity install to run.
    /// Menu: Bellum Aethereum > Build Game (Windows), or -executeMethod Eldoria.EditorTools.GameBuilder.BuildWindows
    /// (batchmode exits with code 1 if the build fails).
    /// </summary>
    public static class GameBuilder
    {
        public const string OutputDir = "Builds/BellumAethereum";
        public const string ExeName = "BellumAethereum.exe";
        public const string SteamAppIdFile = "steam_appid.txt";

        /// <summary>Shaders the game loads by name at runtime (so the build must keep them).</summary>
        private static readonly string[] RuntimeShaders = { "Sprites/Default", "Universal Render Pipeline/Unlit" };

        [MenuItem("Bellum Aethereum/Build Game (Windows)")]
        public static void BuildWindows()
        {
            ProjectScenes.Apply();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0 || !scenes[0].EndsWith("MainMenu.unity"))
                Fail("The main menu must be the first scene in the build (run Bellum Aethereum > Build Main Menu).");

            EnsureShadersIncluded();

            PlayerSettings.companyName = "Bellum Aethereum";
            PlayerSettings.productName = "Bellum Aethereum";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;

            if (Directory.Exists(OutputDir)) Directory.Delete(OutputDir, recursive: true);
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(OutputDir, ExeName),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
                Fail($"Build {summary.result}: {summary.totalErrors} error(s).");
            // Until the game has its own App ID it runs on Steam as Valve's test app (480, "Spacewar"): Steam reads that
            // from steam_appid.txt next to the exe. (A game launched through Steam doesn't need the file.)
            if (!File.Exists(SteamAppIdFile)) Fail($"{SteamAppIdFile} is missing from the project folder.");
            File.Copy(SteamAppIdFile, Path.Combine(OutputDir, SteamAppIdFile), overwrite: true);
            Debug.Log($"[Eldoria] Built {summary.outputPath} ({summary.totalSize / (1024f * 1024f):0.0} MB) in {summary.totalTime.TotalSeconds:0} s.");
        }

        /// <summary>Adds the shaders the game finds by name to Graphics Settings > Always Included Shaders.</summary>
        private static void EnsureShadersIncluded()
        {
            var graphics = AssetDatabase.LoadAssetAtPath<Object>("ProjectSettings/GraphicsSettings.asset");
            var so = new SerializedObject(graphics);
            var list = so.FindProperty("m_AlwaysIncludedShaders");
            foreach (var name in RuntimeShaders)
            {
                var shader = Shader.Find(name);
                if (shader == null) Fail($"Shader '{name}' not found.");
                bool present = false;
                for (int i = 0; i < list.arraySize; i++)
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader) present = true;
                if (present) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        private static void Fail(string message)
        {
            Debug.LogError("[Eldoria] " + message);
            if (Application.isBatchMode) EditorApplication.Exit(1);
            throw new BuildFailedException(message);
        }
    }
}
