using System;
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
    /// Builds the Linux play-simulation player (2026-12-11): the real
    /// game plus the BCF_SIM-guarded SimDriver tour, so Muse can run
    /// and screenshot the game on its Linux VM. The define is set for
    /// the Standalone target group ONLY — Android builds never see it
    /// and never contain the driver. Scene/material preparation mirrors
    /// CIAndroidBuild (generated scenes, Resources materials pinning
    /// shaders, Input System handler) without touching that file.
    ///
    /// Run: Unity -batchmode -quit -projectPath . -buildTarget
    /// StandaloneLinux64 -executeMethod
    /// BillionCansFactory.Editor.SimBuild.BuildLinux
    /// Output: $BCF_SIM_OUT or build/LinuxSim/BillionCansFactorySim.x86_64
    /// </summary>
    public static class SimBuild
    {
        private static readonly string[] ScenePaths =
        {
            "Assets/_Project/Scenes/00_Bootstrap.unity",
            "Assets/_Project/Scenes/01_MainMenu.unity",
            "Assets/_Project/Scenes/02_Gameplay.unity"
        };

        public static void BuildLinux()
        {
            try
            {
                EnsureMaterials();
                EnsureScenes();
                ConfigureStandalone();
                BuildPlayer();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        private static void EnsureMaterials()
        {
            Directory.CreateDirectory("Assets/_Project/Resources");
            EnsureMaterial("Assets/_Project/Resources/BCFDefault.mat",
                "Standard");
            EnsureMaterial("Assets/_Project/Resources/BCFParticles.mat",
                "Particles/Standard Unlit");
            EnsureMaterial("Assets/_Project/Resources/BCFText.mat",
                "Unlit/Transparent");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void EnsureMaterial(string path, string shaderName)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogWarning("[SIMBUILD] shader not found: " + shaderName);
                return;
            }
            AssetDatabase.CreateAsset(new Material(shader), path);
        }

        private static void EnsureScenes()
        {
            Directory.CreateDirectory("Assets/_Project/Scenes");
            CreateScene(ScenePaths[0], "GameBootstrapper", true);
            CreateScene(ScenePaths[1], "MainMenuController", false);
            CreateScene(ScenePaths[2], "GameplayBootstrap", false);
            EditorBuildSettings.scenes = ScenePaths
                .Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void CreateScene(string path, string rootName,
            bool bootstrap)
        {
            var scene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject(rootName);
            if (bootstrap)
            {
                go.AddComponent<GameBootstrapper>();
                go.AddComponent<MobileSaveHandler>();
            }
            else if (rootName == "MainMenuController")
            {
                go.AddComponent<MainMenuController>();
            }
            else
            {
                go.AddComponent<GameplayBootstrap>();
            }
            EditorSceneManager.SaveScene(scene, path);
        }

        private static void ConfigureStandalone()
        {
            // Driver code in, for Standalone only.
            string defines = PlayerSettings.GetScriptingDefineSymbolsForGroup(
                BuildTargetGroup.Standalone);
            if (!defines.Split(';').Contains("BCF_SIM"))
            {
                PlayerSettings.SetScriptingDefineSymbolsForGroup(
                    BuildTargetGroup.Standalone,
                    string.IsNullOrEmpty(defines)
                        ? "BCF_SIM" : defines + ";BCF_SIM");
            }
            // Mono + OpenGLCore: fastest build, runs on Mesa software GL
            // under Xvfb (no GPU on the VM).
            PlayerSettings.SetScriptingBackend(
                BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64,
                new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLCore });
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;

            // Input System only, same as the Android build.
            var projectSettings = AssetDatabase.LoadAssetAtPath<
                UnityEngine.Object>("ProjectSettings/ProjectSettings.asset");
            if (projectSettings != null)
            {
                var serialized = new SerializedObject(projectSettings);
                var inputSetting = serialized.FindProperty("activeInputHandler");
                if (inputSetting != null)
                {
                    inputSetting.intValue = 1;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            AssetDatabase.SaveAssets();
        }

        private static void BuildPlayer()
        {
            string output = Environment.GetEnvironmentVariable("BCF_SIM_OUT");
            if (string.IsNullOrEmpty(output))
                output = "build/LinuxSim/BillionCansFactorySim.x86_64";
            Directory.CreateDirectory(Path.GetDirectoryName(
                Path.GetFullPath(output)));
            EditorUserBuildSettings.SwitchActiveBuildTarget(
                BuildTargetGroup.Standalone, BuildTarget.StandaloneLinux64);
            var options = new BuildPlayerOptions
            {
                scenes = ScenePaths,
                locationPathName = output,
                target = BuildTarget.StandaloneLinux64,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("[SIMBUILD] Linux build failed: " +
                    report.summary.result);
                EditorApplication.Exit(1);
                return;
            }
            Debug.Log("[SIMBUILD] Linux sim player: " +
                report.summary.outputPath + " (" +
                report.summary.totalSize + " bytes)");
            EditorApplication.Exit(0);
        }
    }
}
