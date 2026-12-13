using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Slagwake.Editor
{
    /// <summary>Windows build. Batch: -executeMethod Slagwake.Editor.BuildPlayer.Windows (exits 1 on failure).</summary>
    public static class BuildPlayer
    {
        const string Output = "Builds/Windows/Slagwake.exe";

        [MenuItem("Slagwake/Build Windows Player")]
        public static void WindowsMenu() => Build();

        public static void Windows() => EditorApplication.Exit(Build() ? 0 : 1);

        static bool Build()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var report = BuildPipeline.BuildPlayer(scenes, Output, BuildTarget.StandaloneWindows64, BuildOptions.None);
            var ok = report.summary.result == BuildResult.Succeeded;
            Debug.Log($"Slagwake build: {report.summary.result}, {report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalErrors} errors -> {Output}");
            return ok;
        }
    }
}
