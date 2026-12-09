using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Tools > Build: Windows .exe builds, full screen, starting on the title screen (scene 0).
// Demo = the presentation build: DEMO_BUILD defined (DemoBuild.cs: weaker bosses, BossArena -> caves), its own product
// name so its save file is separate from the full game's. Builds go outside the project, to C:\Unity\Builds.
public static class GameBuild
{
    const string Root = "C:/Unity/Builds";
    const string Title = "SomberLight";
    // Test scenes that never ship
    static readonly string[] Skip = { "SampleScene", "SecondBossTest" };

    [MenuItem("Tools/Build/Demo (.exe)")]
    public static void Demo() => Build(true);

    [MenuItem("Tools/Build/Full Game (.exe)")]
    public static void Game() => Build(false);

    public static string Build(bool demo)
    {
        string folder = $"{Root}/{(demo ? "Demo" : "Game")}";
        string exe = $"{folder}/{Title}{(demo ? " Demo" : "")}.exe";
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled && !Skip.Contains(Path.GetFileNameWithoutExtension(s.path)))
                                               .Select(s => s.path).ToArray();
        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = exe,
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None,
            extraScriptingDefines = demo ? new[] { "DEMO_BUILD" } : null,
        };

        // The product name names the window and the save folder; put it back afterwards
        string product = PlayerSettings.productName;
        var mode = PlayerSettings.fullScreenMode;
        string result;
        try
        {
            PlayerSettings.productName = Title + (demo ? " Demo" : "");
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            result = $"{s.result} {exe} {s.totalSize / (1024 * 1024)} MB, {s.totalErrors} errors, {s.totalTime.TotalSeconds:F0} s, {scenes.Length} scenes";
        }
        catch (Exception e) { result = "Failed " + e.Message; }
        finally
        {
            PlayerSettings.productName = product;
            PlayerSettings.fullScreenMode = mode;
            AssetDatabase.SaveAssets();   // the build wrote the temporary name to ProjectSettings.asset
        }
        Debug.Log("GameBuild: " + result);
        Directory.CreateDirectory(Root);
        File.WriteAllText($"{Root}/last_build_{(demo ? "demo" : "game")}.txt", result);
        return result;
    }
}
