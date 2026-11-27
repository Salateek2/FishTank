using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FishTank.EditorTools
{
    /// <summary>
    /// FishTank > Build Android APK: configures the Android player settings and builds
    /// Builds/Android/FishTank.apk, ready to sideload onto a phone.
    /// Can also run headless (with the editor closed):
    ///   Unity.exe -batchmode -quit -projectPath . -buildTarget Android
    ///             -executeMethod FishTank.EditorTools.AndroidBuild.Build
    /// </summary>
    public static class AndroidBuild
    {
        const string ScenePath = "Assets/Scenes/FishTank.unity";
        const string OutputPath = "Builds/Android/FishTank.apk";
        const string AppId = "com.DefaultCompany.FishTank";

        [MenuItem("FishTank/Build Android APK")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("FishTank: stop Play mode before building for Android.");
                return;
            }

            ConfigurePlayerSettings();

            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            EditorUserBuildSettings.buildAppBundle = false; // plain APK, installable directly

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = OutputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"FishTank: Android build succeeded, {summary.totalSize / (1024 * 1024)} MB -> {Path.GetFullPath(OutputPath)}");
                if (!Application.isBatchMode) EditorUtility.RevealInFinder(OutputPath);
            }
            else
            {
                Debug.LogError($"FishTank: Android build {summary.result} with {summary.totalErrors} error(s).");
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        static void ConfigurePlayerSettings()
        {
            PlayerSettings.productName = "FishTank";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, AppId);

            // 64-bit IL2CPP: required by Google Play and by most current phones.
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;

            // The tank is wide, so play in landscape (either way up).
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
        }
    }
}
