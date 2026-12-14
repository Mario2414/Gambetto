using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Gambetto.Editor
{
    /// <summary>
    /// Builds an Android APK for testing on a phone. Run it from the menu (Gambetto > Build Android APK)
    /// or from the command line:
    /// Unity -batchmode -quit -projectPath Source/Gambetto -executeMethod Gambetto.Editor.AndroidBuild.Build -apkPath path/to/Gambetto.apk
    /// </summary>
    public static class AndroidBuild
    {
        private const string DefaultOutput = "../../Builds/Android/Gambetto.apk";

        [MenuItem("Gambetto/Build Android APK")]
        public static void BuildFromMenu() => Run(DefaultOutput);

        public static void Build()
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, "-apkPath");
            var output = index >= 0 && index + 1 < args.Length ? args[index + 1] : DefaultOutput;
            var report = Run(output);
            if (Application.isBatchMode)
                EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        private static BuildReport Run(string output)
        {
            // The game is designed for a wide screen, so it stays in landscape.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.GambettoDev.Gambetto");
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            EditorUserBuildSettings.buildAppBundle = false;

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = output,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"AndroidBuild: {report.summary.result}, {report.summary.totalErrors} errors, " +
                      $"{report.summary.totalSize / (1024 * 1024)} MB, {output}");
            return report;
        }
    }
}
