using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DiceCraft.Editor
{
    /// <summary>
    /// Unverified Windows build for looking at work in progress (screenshots, art review).
    /// It writes only to the git-ignored artifacts cache and is never a delivery: releases go through
    /// <see cref="PrototypeBuild.BuildActiveProfile"/> and its test gate.
    /// </summary>
    public static class V072DevBuild
    {
        public const string Output="../artifacts/cache/v072/dev-build/DicePrototype.exe";
        public static void Build() => BuildAt(Output);

        // A disposable Player for checking V1.1.6's new command routes before the release freeze.
        // Never reuse a previous milestone's output or write into Builds/ or Releases/.
        public static void CheckRoutes116()
        {
            string output = $"../artifacts/cache/v116/route-checks/{DateTime.UtcNow:yyyyMMdd-HHmmss}/DicePrototype.exe";
            if (Directory.Exists(Path.GetDirectoryName(output))) throw new IOException("Existing route check output");
            Debug.Log("V116_ROUTE_CHECK " + Path.GetFullPath(output));
            BuildAt(output);
        }

        private static void BuildAt(string output)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes=new[]{"Assets/Game/Scenes/Bootstrap.unity"},locationPathName=output,
                target=BuildTarget.StandaloneWindows64,options=BuildOptions.None
            });
            Debug.Log($"V072_DEV_BUILD {report.summary.result} errors={report.summary.totalErrors} warnings={report.summary.totalWarnings} seconds={report.summary.totalTime.TotalSeconds:0}");
            if(report.summary.result!=BuildResult.Succeeded)throw new InvalidOperationException("Dev build failed: "+report.summary.result);
        }
    }
}
