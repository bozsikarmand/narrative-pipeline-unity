using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;

namespace NarrativePipeline.Editor
{
    /// <summary>
    /// Every content check in one place, for CI and for the project's EditMode tests:
    /// keys complete, .pot/.po up to date, translations valid, and every string renders in the dialogue box.
    /// </summary>
    public static class LocalizationChecks
    {
        public sealed class Report
        {
            public List<string> Errors { get; } = new List<string>();
            public List<string> Warnings { get; } = new List<string>();
            public int Strings { get; set; }
            public List<string> Locales { get; } = new List<string>();
            public bool HasErrors => Errors.Count > 0;
        }

        public static Report Run(LocalizationOptions o, string dialogueViewPrefab)
        {
            var report = new Report();
            var ink = LocalizationCommands.ReadInk(o.InkRoot);

            // 1. Keys.
            var tags = InkLineTagger.Run(ink, apply: false);
            foreach (var d in tags.Diagnostics) (d.Severity == TagSeverity.Error ? report.Errors : report.Warnings).Add(d.ToString());

            // 1b. The compiled JSON the game plays matches the .ink.
            foreach (var l in InkStoryCompiler.CompileAll(o.InkRoot, checkOnly: true).Lines.Where(l => l.Contains(": error:"))) report.Errors.Add(l);

            // 2. Extraction and template/catalog freshness.
            var extract = InkStringExtractor.Extract(ink);
            foreach (var d in extract.Diagnostics) if (!report.Errors.Contains(d.ToString())) (d.Severity == TagSeverity.Error ? report.Errors : report.Warnings).Add(d.ToString());
            report.Strings = extract.Strings.Count;
            var export = LocalizationCommands.Export(o, checkOnly: true);
            foreach (var l in export.Lines.Where(l => l.Contains(": error:"))) report.Errors.Add(l);

            // 3. Translations: every catalog (each story, UI). Only story strings are render-checked in the dialogue box.
            var items = extract.Strings.Select(s => new RenderItem(o.SourceLocale, s.Key, s.Text, s.IsChoice)).ToList();
            report.Locales.Add(o.SourceLocale);
            foreach (var c in LocalizationCommands.Catalogs(o, extract.Strings, extract.Titles))
            {
                if (!Directory.Exists(c.PoDirectory)) continue;
                bool story = c.Collection == o.Collection;
                foreach (var poPath in Directory.GetFiles(c.PoDirectory, "*.po").OrderBy(p => p, StringComparer.Ordinal))
                {
                    string lang = Path.GetFileNameWithoutExtension(poPath);
                    var po = PoDocument.Parse(File.ReadAllText(poPath));
                    if (!report.Locales.Contains(lang)) report.Locales.Add(lang);
                    foreach (var i in TranslationChecks.CheckCatalog(lang, c.Strings, po))
                        (i.Severity == CheckSeverity.Error ? report.Errors : report.Warnings).Add($"{poPath.Replace('\\', '/')}: {i}");
                    if (!story) continue;
                    // What the player sees: the translation, or the source text where there is none.
                    foreach (var s in c.Strings)
                    {
                        var e = po.Find(s.Key);
                        bool usable = e != null && e.IsTranslated && !e.IsFuzzy;
                        items.Add(new RenderItem(lang, s.Key, usable ? e.Str : s.Text, s.IsChoice));
                    }
                }
            }

            // 4. Render.
            if (!string.IsNullOrEmpty(dialogueViewPrefab) && items.Count > 0)
            {
                var view = AssetDatabase.LoadAssetAtPath<DialogueBoxView>(dialogueViewPrefab);
                if (view == null) report.Errors.Add($"{dialogueViewPrefab}: error: no DialogueBoxView prefab at this path");
                else foreach (var i in RenderCheck.Check(view, items)) report.Errors.Add(i.ToString());
            }
            return report;
        }

        /// <summary>
        /// <c>-executeMethod NarrativePipeline.Editor.LocalizationChecks.RunFromCommandLine [-dialogueView Assets/Demo/UI/DialogueBox.prefab]
        /// [-inkRoot] [-poDir] [-collection]</c>. Exit code 1 on any error.
        /// </summary>
        public static void RunFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-dialogueView");
            string view = i >= 0 && i + 1 < args.Length ? args[i + 1] : "Assets/Demo/UI/DialogueBox.prefab";
            int exit;
            try
            {
                var r = Run(LocalizationOptions.FromCommandLine(), view);
                foreach (var w in r.Warnings) Console.WriteLine("[NarrativePipeline] warning: " + w);
                foreach (var e in r.Errors) Console.WriteLine("[NarrativePipeline] " + e);
                Console.WriteLine($"[NarrativePipeline] {r.Strings} string(s), locales: {string.Join(", ", r.Locales)}; {r.Errors.Count} error(s), {r.Warnings.Count} warning(s).");
                exit = r.HasErrors ? 1 : 0;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
                exit = 2;
            }
            EditorApplication.Exit(exit);
        }

        [MenuItem("Tools/Narrative Pipeline/Run Localization Checks")]
        static void RunMenu()
        {
            var r = Run(new LocalizationOptions(), "Assets/Demo/UI/DialogueBox.prefab");
            foreach (var w in r.Warnings) UnityEngine.Debug.LogWarning("[NarrativePipeline] " + w);
            foreach (var e in r.Errors) UnityEngine.Debug.LogError("[NarrativePipeline] " + e);
            UnityEngine.Debug.Log($"[NarrativePipeline] Checks done: {r.Errors.Count} error(s), {r.Warnings.Count} warning(s).");
        }
    }
}
