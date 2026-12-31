using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.EditorTools
{
    public class BuildTools : IPreprocessBuildWithReport
    {
        static readonly string[] PcvrScenes =
        {
            "Assets/Scenes/NEW_R147_Showroom.unity",
            "Assets/Scenes/RaceTest_NewTrack_2500.unity",
            "Assets/Scenes/Bridge_Standalone.unity",
            "Assets/Scenes/Ocean_Tunnel_Track.unity"
        };

        static readonly string[] RequiredRuntimeShaders =
        {
            "Custom/URP/HollowTeleportVR",
            "Custom/URP/HollowRift",
            "Custom/URP/HollowBubble",
            "VRRacing/MirrorScreen"
        };

        const string ReleasePlayerPath = "Builds/Windows/VRRacing.exe";
        const string DevPlayerPath = "Builds/Windows_Dev/VRRacing_Dev.exe";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            EnsureRequiredShadersIncluded();
        }

        [MenuItem("VR Racing/Build/Ensure Runtime Shaders Included")]
        public static void EnsureRequiredShadersIncluded()
        {
            UnityEngine.Object graphicsSettings = GraphicsSettings.GetGraphicsSettings();
            if (graphicsSettings == null)
                return;

            var serialized = new SerializedObject(graphicsSettings);
            SerializedProperty arrayProp = serialized.FindProperty("m_AlwaysIncludedShaders");
            if (arrayProp == null || !arrayProp.isArray)
                return;

            var existing = new HashSet<Shader>();
            for (int i = 0; i < arrayProp.arraySize; i++)
            {
                var s = arrayProp.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                if (s != null)
                    existing.Add(s);
            }

            int added = 0;
            foreach (string shaderName in RequiredRuntimeShaders)
            {
                Shader shader = Shader.Find(shaderName);
                if (shader == null)
                {
                    Debug.LogWarning($"[BuildTools] Required shader not found: {shaderName}");
                    continue;
                }

                if (existing.Add(shader))
                {
                    int idx = arrayProp.arraySize;
                    arrayProp.InsertArrayElementAtIndex(idx);
                    arrayProp.GetArrayElementAtIndex(idx).objectReferenceValue = shader;
                    added++;
                }
            }

            if (added > 0)
            {
                serialized.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
                Debug.Log($"[BuildTools] Added {added} runtime shader(s) to GraphicsSettings AlwaysIncludedShaders.");
            }
        }

        [MenuItem("VR Racing/Build Windows Player")]
        public static void BuildWindowsPlayer()
        {
            // NEW R14.28. Keep the existing menu destination. CI may target
            // an isolated versioned output without overwriting the last build.
            string output = Application.isBatchMode
                ? System.Environment.GetEnvironmentVariable("VR_RACING_BUILD_DIR")
                : null;
            if (!string.IsNullOrWhiteSpace(output) && !Path.IsPathRooted(output))
                throw new System.ArgumentException("VR_RACING_BUILD_DIR requires an absolute path");
            BuildPcvr(string.IsNullOrWhiteSpace(output) ? ReleasePlayerPath :
                Path.Combine(output, "VRRacing.exe"), BuildOptions.None);
        }

        [MenuItem("VR Racing/Build Windows Player (Development)")]
        public static void BuildWindowsPlayerDevelopment()
        {
            BuildPcvr(DevPlayerPath, BuildOptions.Development);
        }

        static void BuildPcvr(string outputPath, BuildOptions buildOptions)
        {
            EnsureRequiredShadersIncluded();

            // 当前机器仅安装 Windows Mono 后端；若项目设置仍指向 IL2CPP 则自动切到 Mono，避免直接失败
            if (PlayerSettings.GetScriptingBackend(BuildTargetGroup.Standalone) != ScriptingImplementation.Mono2x)
            {
                PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
                Debug.Log("[BuildTools] Switched Standalone Scripting Backend to Mono2x.");
            }

            string fullOutputPath = Path.GetFullPath(outputPath);
            string outputDir = Path.GetDirectoryName(fullOutputPath);
            if (!string.IsNullOrEmpty(outputDir) && !Directory.Exists(outputDir))
                Directory.CreateDirectory(outputDir);

            var validScenes = new List<string>(PcvrScenes.Length);
            foreach (string scenePath in PcvrScenes)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) != null)
                    validScenes.Add(scenePath);
                else
                    Debug.LogError($"[BuildTools] Missing scene in PCVR build list: {scenePath}");
            }

            if (validScenes.Count == 0)
            {
                Debug.LogError("[BuildTools] No valid scenes found; aborting build.");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            var options = new BuildPlayerOptions
            {
                scenes = validScenes.ToArray(),
                locationPathName = fullOutputPath,
                target = BuildTarget.StandaloneWindows64,
                options = buildOptions
            };

            // RC1. Only stamp release players. A desktop build must not change
            // the shared project version or move existing user data.
            string previousVersion = PlayerSettings.bundleVersion;
            BuildReport report;
            try
            {
                if ((buildOptions & BuildOptions.Development) == 0)
                    PlayerSettings.bundleVersion = "1.0.0-rc.1";
                report = BuildPipeline.BuildPlayer(options);
            }
            finally
            {
                if (PlayerSettings.bundleVersion != previousVersion)
                    PlayerSettings.bundleVersion = previousVersion;
            }
            Debug.Log($"[BuildTools] result={report.summary.result}, scenes={validScenes.Count}, " +
                      $"size={report.summary.totalSize / (1024 * 1024)}MB, " +
                      $"errors={report.summary.totalErrors}, time={report.summary.totalTime}, path={fullOutputPath}");

            if (!Application.isBatchMode)
            {
                if (report.summary.result == BuildResult.Succeeded)
                {
                    EditorUtility.RevealInFinder(fullOutputPath);
                }
                else
                {
                    EditorUtility.DisplayDialog(
                        "Windows 打包失败",
                        $"结果: {report.summary.result}（错误数: {report.summary.totalErrors}）\n请查看 Unity Console 窗口中的红字报错。",
                        "确定");
                }
            }
            else
            {
                EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
            }
        }
    }
}
