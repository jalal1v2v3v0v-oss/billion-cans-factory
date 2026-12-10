using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BillionCansFactory.Editor
{
    /// <summary>
    /// Phase F: one-click builds from the Unity Editor.
    /// Menu: Billion Cans &gt; Build Android APK (Trial) /
    ///       Billion Cans &gt; Build Android AAB (Google Play) /
    ///       Billion Cans &gt; Build iOS Xcode Project.
    ///
    /// Scenes (in order): 00_Bootstrap, 01_MainMenu, 02_Gameplay.
    /// Outputs under Builds/ (git-ignored by default; keep them out
    /// of the repo — only the .aab goes to Play Console).
    ///
    /// APK (trial): install it on a real phone with adb or by tapping
    /// the file, and run the phone test checklist in the README.
    /// It is signed with Unity's debug keystore — good for testing,
    /// NEVER for Play.
    ///
    /// AAB (Google Play): requires a release keystore configured in
    /// Player &gt; Publishing Settings. Without it the build stops with
    /// a clear error instead of producing a useless bundle. The AAB is
    /// the only format Play accepts for new apps.
    ///
    /// iOS: builds an Xcode project (not a finished app). Open it in
    /// Xcode on a Mac, sign with the Apple Developer account, archive,
    /// and upload to TestFlight / App Store. This machine cannot build
    /// iOS — there is no macOS here — so the Unity project is delivered
    /// ready for that step on a Mac.
    /// </summary>
    public static class BuildAutomation
    {
        private static readonly string[] Scenes =
        {
            "Assets/_Project/Scenes/00_Bootstrap.unity",
            "Assets/_Project/Scenes/01_MainMenu.unity",
            "Assets/_Project/Scenes/02_Gameplay.unity",
        };

        [MenuItem("Billion Cans/Build Android APK (Trial)")]
        public static void BuildAndroidApk()
        {
            BuildSetup.ApplyReleaseSettings();
            EditorUserBuildSettings.buildAppBundle = false;
            BuildAndroid("Builds/Android/billion-cans-factory.apk", BuildOptions.None);
        }

        [MenuItem("Billion Cans/Build Android AAB (Google Play)")]
        public static void BuildAndroidAab()
        {
            if (!PlayerSettings.Android.useCustomKeystore)
            {
                Debug.LogError("[Build] AAB needs a release keystore. Set one in " +
                    "Edit > Project Settings > Player > Publishing Settings, then build again. " +
                    "See Publishing/RELEASE_CHECKLIST.md.");
                return;
            }
            BuildSetup.ApplyReleaseSettings();
            EditorUserBuildSettings.buildAppBundle = true;
            BuildAndroid("Builds/Android/billion-cans-factory.aab", BuildOptions.None);
        }

        [MenuItem("Billion Cans/Build iOS Xcode Project")]
        public static void BuildIos()
        {
            BuildSetup.ApplyReleaseSettings();
            var options = new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = "Builds/iOS",
                target = BuildTarget.iOS,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            LogResult(report, "iOS Xcode project");
        }

        private static void BuildAndroid(string outputPath, BuildOptions options)
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            var buildOptions = new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                options = options,
            };
            var report = BuildPipeline.BuildPlayer(buildOptions);
            LogResult(report, Path.GetFileName(outputPath));
        }

        private static void LogResult(BuildReport report, string what)
        {
            if (report.summary.result == BuildResult.Succeeded)
                Debug.Log("[Build] " + what + " built OK: " + report.summary.outputPath +
                    " (" + (report.summary.totalSize / 1024 / 1024) + " MB).");
            else
                Debug.LogError("[Build] " + what + " FAILED: " + report.summary.result + ". " +
                    "See the Console for the first error.");
        }
    }
}
