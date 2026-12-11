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
            EnsureDefaultMaterials();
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
                EnsureDefaultMaterials();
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

        /// <summary>
        /// Builds #11-#13 rendered the whole world magenta: the
        /// generated scenes contain no materials, so Unity strips the
        /// built-in Standard shader from the player as unreferenced
        /// and every runtime primitive gets the error shader. Create
        /// real material assets under Resources (always shipped,
        /// which keeps their shaders alive) for DefaultMaterial to
        /// clone at runtime, and pin both shaders in GraphicsSettings'
        /// Always Included Shaders as a second guarantee.
        /// </summary>
        private static void EnsureDefaultMaterials()
        {
            Directory.CreateDirectory("Assets/_Project/Resources");
            EnsureMaterialAsset("Assets/_Project/Resources/BCFDefault.mat", "Standard");
            EnsureMaterialAsset("Assets/_Project/Resources/BCFParticles.mat",
                "Particles/Standard Unlit");
            // Batch A: depth-tested material for 3D sign text (the
            // built-in font shader ignores depth — signs showed
            // through walls).
            EnsureMaterialAsset("Assets/_Project/Resources/BCFText.mat",
                "Unlit/Transparent");
            EnsureAlwaysIncludedShader("Standard");
            EnsureAlwaysIncludedShader("Particles/Standard Unlit");
            EnsureAlwaysIncludedShader("Unlit/Transparent");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void EnsureMaterialAsset(string path, string shaderName)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogWarning("[CI] Shader not found in Editor: " + shaderName);
                return;
            }
            AssetDatabase.CreateAsset(new Material(shader), path);
            Debug.Log("[CI] Created material asset " + path + " (" + shaderName + ").");
        }

        private static void EnsureAlwaysIncludedShader(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null) return;
            var graphicsSettings = AssetDatabase.LoadAssetAtPath<Object>(
                "ProjectSettings/GraphicsSettings.asset");
            if (graphicsSettings == null)
            {
                Debug.LogWarning("[CI] GraphicsSettings asset not found; " +
                    "Always Included Shaders left as-is.");
                return;
            }
            var serialized = new SerializedObject(graphicsSettings);
            var shaders = serialized.FindProperty("m_AlwaysIncludedShaders");
            if (shaders == null)
            {
                Debug.LogWarning("[CI] 'm_AlwaysIncludedShaders' not found " +
                    "in GraphicsSettings.");
                return;
            }
            for (int i = 0; i < shaders.arraySize; i++)
            {
                if (shaders.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                    return; // already pinned
            }
            int index = shaders.arraySize;
            shaders.InsertArrayElementAtIndex(index);
            shaders.GetArrayElementAtIndex(index).objectReferenceValue = shader;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log("[CI] Pinned shader in Always Included Shaders: " + shaderName);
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
