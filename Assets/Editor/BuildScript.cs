using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildScript
{
    const string OutputDir = @"C:\Users\Helin Harman\Desktop\LastHaven";

    [MenuItem("Build/Windows 64-bit (Desktop)")]
    public static void BuildWindows()
    {
        // Make sure a normal player is built, not a Visual Studio solution.
        EditorUserBuildSettings.SetPlatformSettings("Standalone", "CreateSolution", "false");
        System.IO.Directory.CreateDirectory(OutputDir);
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = System.IO.Path.Combine(OutputDir, "LastHaven.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(options);
        Debug.Log("BUILD RESULT: " + report.summary.result + " size=" + report.summary.totalSize + " errors=" + report.summary.totalErrors);
        if (Application.isBatchMode)
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
