using System.IO;
using System.Linq;
using BillionCansFactory.Core;
using BillionCansFactory.Save;
using BillionCansFactory.UI;
using BillionCansFactory.World;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BillionCansFactory.Editor
{
    /// <summary>
    /// CI entry point used by GameCI to generate required scenes and build an Android APK.
    /// PreExport() is the Unity Build Automation entry point: it only prepares the
    /// project (generates scenes, applies release Player settings) and returns —
    /// Build Automation itself exports the player afterwards. It must NOT call
    /// BuildPipeline.BuildPlayer or exit the Editor, or the export directory
    /// stays empty and the build fails ("Export directory is empty").
    /// </summary>
    public static class CIAndroidBuild
    {
        private const string OutputPath = "build/Android/BillionCansFactory.apk";
        private static readonly string[] ScenePaths =
        {
            "Assets/_Project/Scenes/00_Bootstrap.unity",
            "Assets/_Project/Scenes/01_MainMenu.unity",
            "Assets/_Project/Scenes/02_Gameplay.unity"
        };

        /// <summary>Unity Build Automation pre-export method: prepare only, then return.</summary>
        public static void PreExport()
        {
            EnsureProjectFolders();
            EnsureScenes();
            ConfigurePlayer();
            Debug.Log("[CI] PreExport done: scenes generated and release settings applied; " +
                "Build Automation will export the player.");
        }

        public static void Build()
        {
            try
            {
                EnsureProjectFolders();
                EnsureScenes();
                ConfigurePlayer();
                BuildAndroid();
            }
            catch (System.Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        private static void EnsureProjectFolders()
        {
            Directory.CreateDirectory("Assets/_Project/Scenes");
            Directory.CreateDirectory("build/Android");
        }

        private static void EnsureScenes()
        {
            CreateScene(ScenePaths[0], "GameBootstrapper", true);
            CreateScene(ScenePaths[1], "MainMenuController", false);
            CreateScene(ScenePaths[2], "GameplayBootstrap", false);

            EditorBuildSettings.scenes = ScenePaths
                .Select(path => new EditorBuildSettingsScene(path, true)).ToArray();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void CreateScene(string path, string rootObjectName, bool bootstrap)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject(rootObjectName);
            if (bootstrap)
            {
                go.AddComponent<GameBootstrapper>();
                go.AddComponent<MobileSaveHandler>();
            }
            else if (rootObjectName == "MainMenuController")
            {
                go.AddComponent<MainMenuController>();
            }
            else
            {
                go.AddComponent<GameplayBootstrap>();
            }
            EditorSceneManager.SaveScene(scene, path);
        }

        private static void ConfigurePlayer()
        {
            BuildSetup.ApplyReleaseSettings();
            // Input System is required by the touch HUD's EventSystem module
            // and by PlayerInputReader — the game uses ONLY the new Input
            // System, so set the handler to 1 (Input System Package).
            // "Both" (2) is NOT supported on Android (Unity logs a warning
            // and the UI input module may receive no touches), which would
            // leave every menu button dead even with an EventSystem present.
            // PlayerSettings is a static class, so the active input handler
            // is set through the ProjectSettings asset instead (0 = Input
            // Manager, 1 = Input System Package, 2 = Both).
            var projectSettings = AssetDatabase.LoadAssetAtPath<Object>("ProjectSettings/ProjectSettings.asset");
            if (projectSettings == null)
            {
                Debug.LogWarning("[CI] ProjectSettings asset not found; input handler left as-is.");
            }
            else
            {
                var serialized = new SerializedObject(projectSettings);
                var inputSetting = serialized.FindProperty("activeInputHandler");
                if (inputSetting != null)
                {
                    inputSetting.intValue = 1; // Input System Package only.
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                else
                {
                    Debug.LogWarning("[CI] 'activeInputHandler' not found in ProjectSettings; " +
                        "set it to Input System Package in Player Settings or touch UI may not respond.");
                }
            }
            AssetDatabase.SaveAssets();
        }

        private static void BuildAndroid()
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.buildAppBundle = false;
            var options = new BuildPlayerOptions
            {
                scenes = ScenePaths,
                locationPathName = OutputPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("Android APK build failed: " + report.summary.result);
                EditorApplication.Exit(1);
                return;
            }
            Debug.Log("APK created: " + report.summary.outputPath + " (" + report.summary.totalSize + " bytes)");
            EditorApplication.Exit(0);
        }
    }
}
