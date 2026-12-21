using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AIGC.Editor
{
    /// <summary>Builds the enabled build scenes for Windows x64. Pass -buildPath to override the output.</summary>
    public static class WindowsBuild
    {
        public const string DefaultPath = "Builds/Phase2/AIGC.exe";

        [MenuItem("Tools/AIGC/Build Windows Player")]
        public static void Build()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-buildPath");
            string path = index >= 0 && index + 1 < args.Length ? args[index + 1] : DefaultPath;
            BuildScenes(EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(), path);
        }

        internal static void BuildScenes(string[] scenes, string path, BuildOptions extra = BuildOptions.None)
        {
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                options = extra
            };
            var summary = BuildPipeline.BuildPlayer(options).summary;
            if (summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Windows build {summary.result} with {summary.totalErrors} errors.");
            Debug.Log($"[AIGC] Built {path}: {summary.totalSize / (1024f * 1024f):0.0} MB in {summary.totalTime.TotalSeconds:0} s.");
        }
    }
}
