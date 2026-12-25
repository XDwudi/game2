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
        /// <summary>V1.1.7 (S2, F6): the debug entrance is off in a package for players (DebugAccess117). These local builds turn
        /// it on by this symbol; it is never in the project settings or in a release profile.</summary>
        public const string DebugAccessSymbol="DICE_DEBUG_ACCESS";
        public static void Build() => BuildAt(Output,BuildOptions.None);

        // V1.1.7 (S2, F6): the release profiles are no longer Development builds. The fixture tools that need the debug entrance
        // or Unity's development player (PlayerVerification.V06, Art07ScreenRecorder, Art07ResourceDiagnostic) take this one.
        public static void BuildVerification117() => BuildAt(FreshOutput("v117/verification-build"),BuildOptions.Development);

        // A disposable Player for checking V1.1.6's new command routes before the release freeze.
        // Never reuse a previous milestone's output or write into Builds/ or Releases/.
        public static void CheckRoutes116()
        {
            string output = FreshOutput("v116/route-checks");
            Debug.Log("V116_ROUTE_CHECK " + Path.GetFullPath(output));
            BuildAt(output,BuildOptions.None);
        }

        private static string FreshOutput(string folder)
        {
            string output = $"../artifacts/cache/{folder}/{DateTime.UtcNow:yyyyMMdd-HHmmss}/DicePrototype.exe";
            if (Directory.Exists(Path.GetDirectoryName(output))) throw new IOException("Existing build output: " + output);
            return output;
        }

        private static void BuildAt(string output,BuildOptions options)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes=new[]{"Assets/Game/Scenes/Bootstrap.unity"},locationPathName=output,
                target=BuildTarget.StandaloneWindows64,options=options,extraScriptingDefines=new[]{DebugAccessSymbol}
            });
            Debug.Log($"V072_DEV_BUILD {report.summary.result} errors={report.summary.totalErrors} warnings={report.summary.totalWarnings} seconds={report.summary.totalTime.TotalSeconds:0}");
            if(report.summary.result!=BuildResult.Succeeded)throw new InvalidOperationException("Dev build failed: "+report.summary.result);
        }
    }
}
