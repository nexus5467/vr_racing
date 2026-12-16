using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace VRRacing.EditorTools
{
    public static class BuildTools
    {
        const string ScenePath = "Assets/Scenes/RaceTest.unity";
        const string PlayerPath = "Builds/Windows/VRRacing.exe";

        [MenuItem("VR Racing/Build Windows Player")]
        public static void BuildWindowsPlayer()
        {
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = PlayerPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[BuildTools] result={report.summary.result}, size={report.summary.totalSize / (1024 * 1024)}MB, " +
                      $"errors={report.summary.totalErrors}, time={report.summary.totalTime}");

            if (Application.isBatchMode)
                EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
