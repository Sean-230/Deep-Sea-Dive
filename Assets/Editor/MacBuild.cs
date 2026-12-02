using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// macOS player from the build-settings scenes.
// Headless: -executeMethod MacBuild.Run -buildOut <folder>/Name.app [-smokeBuild]
// -smokeBuild adds the automatic run of SmokeRun.cs (started with "-smoke <folder>") and uses its own product name,
// so its saved settings never touch the real game's.
public static class MacBuild
{
    public static void Run()
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-buildOut");
        if (i < 0) throw new Exception("MacBuild: pass -buildOut <path ending in .app>");
        bool smoke = Array.IndexOf(args, "-smokeBuild") >= 0;
        var options = new BuildPlayerOptions
        {
            scenes = Array.ConvertAll(Array.FindAll(EditorBuildSettings.scenes, s => s.enabled), s => s.path),
            locationPathName = args[i + 1],
            target = BuildTarget.StandaloneOSX,
            extraScriptingDefines = smoke ? new[] { "DSD_SMOKE" } : null
        };
        var name = PlayerSettings.productName;
        BuildReport report;
        try
        {
            if (smoke) PlayerSettings.productName = name + " Smoke";
            report = BuildPipeline.BuildPlayer(options);
        }
        finally { PlayerSettings.productName = name; }
        var result = report.summary;
        Debug.Log($"MacBuild: {result.result}, {result.totalErrors} errors, {result.totalWarnings} warnings, {result.totalSize / 1048576} MB");
        if (result.result != BuildResult.Succeeded) throw new Exception("MacBuild: failed");
    }
}
