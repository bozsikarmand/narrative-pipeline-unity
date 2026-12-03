using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace NarrativePipeline.Editor
{
    /// <summary>Menu item and command-line entry point for <see cref="InkLineTagger"/>.</summary>
    public static class InkLineTaggerCommands
    {
        const string MenuPath = "Tools/Narrative Pipeline/Add Missing Ink Line Keys";

        [MenuItem(MenuPath)]
        static void TagProjectMenu()
        {
            var result = TagDirectory("Assets", apply: true);
            Report(result);
            if (result.AddedKeys > 0) AssetDatabase.Refresh();
            Debug.Log($"[NarrativePipeline] {result.AddedKeys} key(s) added in {result.Files.Count(f => f.Changed)} file(s).");
        }

        /// <summary>
        /// Batch mode: <c>-executeMethod NarrativePipeline.Editor.InkLineTaggerCommands.RunFromCommandLine
        /// [-inkRoot Assets] [-check]</c>. With <c>-check</c> nothing is written and the exit code is 1 when any
        /// line lacks a key or a key is duplicated.
        /// </summary>
        public static void RunFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            string root = ArgValue(args, "-inkRoot") ?? "Assets";
            bool check = args.Contains("-check");
            int exit;
            try
            {
                var result = TagDirectory(root, apply: !check);
                Report(result);
                Console.WriteLine(check
                    ? $"[NarrativePipeline] Checked {result.Files.Count} ink file(s), {result.Keys.Count} key(s)."
                    : $"[NarrativePipeline] Added {result.AddedKeys} key(s) in {result.Files.Count(f => f.Changed)} file(s).");
                exit = result.HasErrors ? 1 : 0;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
                exit = 2;
            }
            EditorApplication.Exit(exit);
        }

        public static TagRunResult TagDirectory(string root, bool apply)
        {
            var paths = Directory.Exists(root)
                ? Directory.GetFiles(root, "*.ink", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal).ToList()
                : new List<string>();
            var sources = paths.Select(p => new InkSourceFile(p.Replace('\\', '/'), File.ReadAllText(p))).ToList();
            var result = InkLineTagger.Run(sources, apply);
            if (apply)
            {
                var utf8 = new UTF8Encoding(false);
                foreach (var f in result.Files.Where(f => f.Changed)) File.WriteAllText(f.Path, f.Text, utf8);
            }
            return result;
        }

        static void Report(TagRunResult result)
        {
            foreach (var d in result.Diagnostics)
            {
                if (Application.isBatchMode) Console.WriteLine(d.ToString());
                else if (d.Severity == TagSeverity.Error) Debug.LogError(d.ToString());
                else Debug.LogWarning(d.ToString());
            }
        }

        static string ArgValue(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
