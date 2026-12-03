using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace NarrativePipelineDemo.Editor
{
    /// <summary>
    /// Player builds for the demo: Windows, Linux and WebGL. The Localization string tables are Addressables content,
    /// so it is built first, explicitly, instead of relying on the per-machine "build Addressables with the player"
    /// preference.
    /// Batch mode: <c>-buildTarget WebGL -executeMethod NarrativePipelineDemo.Editor.DemoBuild.BuildFromCommandLine
    /// -customBuildTarget WebGL -customBuildPath builds/WebGL/NarrativePipelineDemo</c>
    /// (the parameter names GameCI's unity-builder passes to a custom build method); add <c>-development</c> for a
    /// development build with full stack traces.
    /// </summary>
    public static class DemoBuild
    {
        public const string BuildName = "NarrativePipelineDemo";

        [MenuItem("Tools/Narrative Pipeline Demo/Build/WebGL")]
        static void BuildWebGL() => Build(BuildTarget.WebGL, DefaultPath(BuildTarget.WebGL));

        [MenuItem("Tools/Narrative Pipeline Demo/Build/Linux")]
        static void BuildLinux() => Build(BuildTarget.StandaloneLinux64, DefaultPath(BuildTarget.StandaloneLinux64));

        [MenuItem("Tools/Narrative Pipeline Demo/Build/Windows")]
        static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, DefaultPath(BuildTarget.StandaloneWindows64));

        /// <summary><c>builds/&lt;target&gt;/NarrativePipelineDemo</c> plus the platform's executable extension.</summary>
        public static string DefaultPath(BuildTarget target) => WithExtension(Path.Combine("builds", target.ToString(), BuildName), target);

        static string WithExtension(string path, BuildTarget target)
        {
            if (Path.HasExtension(path)) return path;
            return target switch
            {
                BuildTarget.StandaloneWindows64 => path + ".exe",
                BuildTarget.StandaloneLinux64 => path + ".x86_64",
                _ => path, // WebGL: a folder
            };
        }

        /// <summary>The name Unity's <c>-buildTarget</c> command line option expects.</summary>
        public static string CommandLineTargetName(BuildTarget target) => target switch
        {
            BuildTarget.StandaloneLinux64 => "Linux64",
            BuildTarget.StandaloneWindows64 => "Win64",
            _ => target.ToString(),
        };

        public static void BuildFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            string Arg(params string[] names)
            {
                foreach (var name in names)
                {
                    int i = Array.IndexOf(args, name);
                    if (i >= 0 && i + 1 < args.Length) return args[i + 1];
                }
                return null;
            }

            var targetName = Arg("-customBuildTarget") ?? EditorUserBuildSettings.activeBuildTarget.ToString();
            if (!Enum.TryParse(targetName, true, out BuildTarget target))
            {
                Debug.LogError($"[Build] Unknown build target '{targetName}'.");
                EditorApplication.Exit(1);
                return;
            }
            var path = Arg("-customBuildPath");
            path = path == null ? DefaultPath(target) : WithExtension(path, target);
            EditorApplication.Exit(Build(target, path, Array.IndexOf(args, "-development") >= 0) ? 0 : 1);
        }

        public static bool Build(BuildTarget target, string locationPath, bool development = false)
        {
            var group = BuildPipeline.GetBuildTargetGroup(target);
            if (EditorUserBuildSettings.activeBuildTarget != target)
            {
                // Switching recompiles the scripts for the new platform after this call returns; building in the same
                // run fails in the Addressables step ("Unable to build with the current configuration").
                if (Application.isBatchMode)
                {
                    Debug.LogError($"[Build] The editor is on {EditorUserBuildSettings.activeBuildTarget}, not {target}: " +
                                   $"start Unity with -buildTarget {CommandLineTargetName(target)} (GameCI does this).");
                    return false;
                }
                if (!EditorUserBuildSettings.SwitchActiveBuildTarget(group, target))
                    Debug.LogError($"[Build] Cannot switch to {target}; is its build support module installed?");
                else
                    Debug.LogWarning($"[Build] Switched to {target}. Run the build again once the scripts have recompiled.");
                return false;
            }

            if (!File.Exists(DemoAssetBuilder.StoryJsonPath))
                Debug.LogWarning($"[Build] {DemoAssetBuilder.StoryJsonPath} is missing: the build has no story.");

            if (target == BuildTarget.WebGL)
            {
                // Gzip with a JavaScript fallback: plays on hosts that don't send Content-Encoding headers (itch.io).
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
                PlayerSettings.WebGL.decompressionFallback = true;
            }

            if (!BuildAddressables()) return false;

            // A development WebGL build reports managed exceptions with their full stack trace; restored afterwards
            // so the project setting stays as committed.
            var exceptionSupport = PlayerSettings.WebGL.exceptionSupport;
            if (development && target == BuildTarget.WebGL)
                PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithStacktrace;

            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(locationPath)));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = locationPath,
                target = target,
                targetGroup = group,
                // Development: full stack traces in the browser console and the player log.
                options = development ? BuildOptions.Development : BuildOptions.None,
            });

            PlayerSettings.WebGL.exceptionSupport = exceptionSupport;

            var s = report.summary;
            Debug.Log($"[Build] {target}: {s.result}, {s.totalErrors} error(s), {s.totalSize / (1024f * 1024f):F1} MB, " +
                      $"{s.totalTime.TotalSeconds:F0} s → {locationPath}");
            return s.result == BuildResult.Succeeded;
        }

        static bool BuildAddressables()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                Debug.Log("[Build] No Addressables settings: nothing to build before the player.");
                return true;
            }
            AddressableAssetSettings.CleanPlayerContent(settings.ActivePlayerDataBuilder);
            AddressableAssetSettings.BuildPlayerContent(out var result);
            if (!string.IsNullOrEmpty(result.Error))
            {
                Debug.LogError($"[Build] Addressables content build failed: {result.Error}");
                return false;
            }
            Debug.Log($"[Build] Addressables content built in {result.Duration:F1} s.");
            return true;
        }
    }
}
