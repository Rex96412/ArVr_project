using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PixelSurvival
{
    public static class BuildGame
    {
        [MenuItem("Pixel Survival/Build macOS game")]
        public static void BuildMac()
        {
            var path = Path.Combine("Builds", "Pixel Platform Survival.app");
            Directory.CreateDirectory("Builds");
            var report = BuildPipeline.BuildPlayer(new[] { "Assets/Scenes/Survival.unity" }, path,
                BuildTarget.StandaloneOSX, BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded)
                throw new System.InvalidOperationException("macOS build failed: " + report.summary.result);
            Debug.Log("Built " + Path.GetFullPath(path));
        }
    }
}
