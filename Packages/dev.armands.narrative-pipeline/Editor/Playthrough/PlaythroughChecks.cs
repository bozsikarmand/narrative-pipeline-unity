using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace NarrativePipeline.Editor
{
    /// <summary>
    /// Plays every branch of every story in every locale: dead ends, loops without an exit, unreachable lines and
    /// choices, empty text, and text that does not fit once the real variable values are filled in. Lines tagged
    /// <c>#screenshot</c> are rendered to PNG per locale when a graphics device is available.
    /// </summary>
    public static class PlaythroughChecks
    {
        public const string ScreenshotTag = "screenshot";

        public sealed class Options
        {
            public LocalizationOptions Localization = new LocalizationOptions();
            public string DialogueViewPrefab = "Assets/Demo/UI/DialogueBox.prefab";
            /// <summary>Where screenshots and <c>playthrough.md</c> go; null for neither.</summary>
            public string OutputDirectory = "artifacts";
            public ExplorationOptions Exploration = new ExplorationOptions();
        }

        public sealed class Report
        {
            public List<string> Errors { get; } = new List<string>();
            public List<string> Warnings { get; } = new List<string>();
            public List<string> Locales { get; } = new List<string>();
            public Dictionary<string, ExplorationReport> Stories { get; } = new Dictionary<string, ExplorationReport>();
            public List<string> Screenshots { get; } = new List<string>();
            public string ScreenshotNote { get; internal set; }
            public bool HasErrors => Errors.Count > 0;
        }

        readonly struct Shot
        {
            public readonly string Locale, Key, Speaker, Text;
            public Shot(string locale, string key, string speaker, string text) { Locale = locale; Key = key; Speaker = speaker; Text = text; }
        }

        public static Report Run(Options o)
        {
            var report = new Report();
            var lo = o.Localization;
            var masters = InkStoryCompiler.FindMasterFiles(lo.InkRoot);
            var sources = InkStringExtractor.Extract(LocalizationCommands.ReadInk(lo.InkRoot)).Strings;
            var lineKeys = sources.Where(s => !s.IsChoice).Select(s => s.Key).ToList();
            var choiceKeys = sources.Where(s => s.IsChoice).Select(s => s.Key).ToList();

            // Locales: the source text as Ink produces it, plus every table of the collection except the source.
            var tables = new List<StringTable>();
            var collection = LocalizationEditorSettings.GetStringTableCollection(lo.Collection);
            if (collection != null)
                tables.AddRange(collection.StringTables.Where(t => t.LocaleIdentifier.Code != lo.SourceLocale).OrderBy(t => t.LocaleIdentifier.Code, StringComparer.Ordinal));
            report.Locales.Add(lo.SourceLocale);
            report.Locales.AddRange(tables.Select(t => t.LocaleIdentifier.Code));

            // Speaker names for screenshots come from the UI collection, as in the game.
            var uiTables = new Dictionary<string, StringTable>(StringComparer.Ordinal);
            var uiCollection = string.IsNullOrEmpty(lo.UiCollection) ? null : LocalizationEditorSettings.GetStringTableCollection(lo.UiCollection);
            if (uiCollection != null) foreach (var t in uiCollection.StringTables) uiTables[t.LocaleIdentifier.Code] = t;
            string SpeakerName(string locale, string id)
            {
                string fallback = UiText.DefaultSpeakerName(id);
                if (fallback == null) return null;
                var value = uiTables.TryGetValue(locale, out var t) ? t.GetEntry(UiText.SpeakerKey(id))?.Value : null;
                return string.IsNullOrEmpty(value) ? fallback : value;
            }

            var items = new List<RenderItem>();
            var seenItems = new HashSet<(string, string, string)>();
            var shots = new List<Shot>();
            void AddItem(string locale, string key, string text, bool choice)
            {
                if (seenItems.Add((locale, key, text))) items.Add(new RenderItem(locale, key, text, choice));
            }

            foreach (var path in masters)
            {
                var compiled = InkStoryCompiler.Compile(path);
                foreach (var e in compiled.Errors) report.Errors.Add($"{path}: error: {e}");
                if (compiled.Story == null) continue;
                var session = new DialogueSession(compiled.Story);
                var localizers = tables.Select(t => (code: t.LocaleIdentifier.Code, l: new StringTableLineLocalizer(t, compiled.Story))).ToList();

                var exploration = o.Exploration;
                var options = new ExplorationOptions
                {
                    MaxChoiceDepth = exploration.MaxChoiceDepth,
                    MaxStates = exploration.MaxStates,
                    StateKey = exploration.StateKey,
                    OnLine = (line, ctx) =>
                    {
                        AddItem(lo.SourceLocale, line.Key, line.Text, false);
                        bool shot = line.Tags.Has(ScreenshotTag);
                        if (shot) shots.Add(new Shot(lo.SourceLocale, line.Key, SpeakerName(lo.SourceLocale, line.Speaker), line.Text));
                        foreach (var (code, l) in localizers)
                        {
                            string text = l.Localize(line);
                            AddItem(code, line.Key, text, false);
                            if (shot) shots.Add(new Shot(code, line.Key, SpeakerName(code, line.Speaker), text));
                        }
                        exploration.OnLine?.Invoke(line, ctx);
                    },
                    OnChoices = (choices, ctx) =>
                    {
                        foreach (var c in choices)
                        {
                            AddItem(lo.SourceLocale, c.Key, c.Text, true);
                            foreach (var (code, l) in localizers) AddItem(code, c.Key, l.Localize(c), true);
                        }
                        exploration.OnChoices?.Invoke(choices, ctx);
                    },
                };
                var r = StoryExplorer.Explore(session, options);
                report.Stories.Add(path, r);
            }

            // A key counts as reached if any story reaches it.
            if (report.Stories.Count > 0)
            {
                var all = new ExplorationReport();
                foreach (var r in report.Stories.Values) { all.VisitedLineKeys.UnionWith(r.VisitedLineKeys); all.VisitedChoiceKeys.UnionWith(r.VisitedChoiceKeys); }
                all.AddUnreached(lineKeys, choiceKeys);
                report.Stories.Values.First().Issues.AddRange(all.Issues);
            }
            foreach (var kv in report.Stories)
                foreach (var i in kv.Value.Issues)
                    (i.IsError ? report.Errors : report.Warnings).Add($"{kv.Key}: {i}");

            DialogueBoxView view = null;
            if (!string.IsNullOrEmpty(o.DialogueViewPrefab))
            {
                view = AssetDatabase.LoadAssetAtPath<DialogueBoxView>(o.DialogueViewPrefab);
                if (view == null) report.Errors.Add($"{o.DialogueViewPrefab}: error: no DialogueBoxView prefab at this path");
                else foreach (var i in RenderCheck.Check(view, items)) report.Errors.Add("render: " + i);
            }

            if (o.OutputDirectory != null)
            {
                TakeScreenshots(view, shots, Path.Combine(o.OutputDirectory, "screenshots"), report);
                Directory.CreateDirectory(o.OutputDirectory);
                File.WriteAllText(Path.Combine(o.OutputDirectory, "playthrough.md"), Markdown(report));
            }
            return report;
        }

        static void TakeScreenshots(DialogueBoxView view, List<Shot> shots, string dir, Report report)
        {
            if (shots.Count == 0) return;
            if (view == null) { report.ScreenshotNote = "no dialogue view"; return; }
            if (!ViewCapture.IsSupported)
            {
                report.ScreenshotNote = $"{shots.Count} screenshot(s) skipped: no graphics device (-nographics)";
                report.Warnings.Add(report.ScreenshotNote);
                return;
            }
            using (var capture = new ViewCapture(view))
            {
                foreach (var s in shots.GroupBy(s => (s.Locale, s.Key)).Select(g => g.First()))
                {
                    capture.View.Show(s.Speaker, s.Text);
                    string file = Path.Combine(dir, s.Locale, s.Key + ".png");
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    File.WriteAllBytes(file, capture.RenderPng());
                    report.Screenshots.Add(file.Replace('\\', '/'));
                }
            }
        }

        public static string Markdown(Report r)
        {
            var sb = new StringBuilder("# Playthrough report\n\n");
            sb.Append($"Locales: {string.Join(", ", r.Locales)}. {r.Errors.Count} error(s), {r.Warnings.Count} warning(s).\n");
            foreach (var kv in r.Stories)
            {
                var s = kv.Value;
                sb.Append($"\n## {kv.Key}\n\n{s.Playthroughs} playthrough(s), {s.ChoicePoints} choice point(s), ")
                  .Append($"{s.VisitedLineKeys.Count} line(s) and {s.VisitedChoiceKeys.Count} choice(s) reached.\n\n| Ending | Playthroughs | Shortest path |\n|---|---|---|\n");
                foreach (var e in s.Endings) sb.Append($"| {e.Name} | {e.Playthroughs} | {(e.ExamplePath.Length == 0 ? "(no choices)" : e.ExamplePath)} |\n");
                if (s.Map.Transitions.Count > 0)
                    sb.Append("\nScenes, the choices between them and the endings, as reached:\n\n```mermaid\n")
                      .Append(s.Map.ToMermaid()).Append("```\n");
            }
            if (r.Errors.Count > 0) { sb.Append("\n## Errors\n\n"); foreach (var e in r.Errors) sb.Append("- ").Append(e).Append('\n'); }
            if (r.Warnings.Count > 0) { sb.Append("\n## Warnings\n\n"); foreach (var w in r.Warnings) sb.Append("- ").Append(w).Append('\n'); }
            if (r.Screenshots.Count > 0) { sb.Append("\n## Screenshots\n\n"); foreach (var f in r.Screenshots) sb.Append("- ").Append(f).Append('\n'); }
            return sb.ToString();
        }

        /// <summary>
        /// <c>-executeMethod NarrativePipeline.Editor.PlaythroughChecks.RunFromCommandLine [-dialogueView ...] [-out artifacts]</c>
        /// plus the localization options. Exit code 1 on any error.
        /// </summary>
        public static void RunFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            string Arg(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
            int exit;
            try
            {
                var o = new Options { Localization = LocalizationOptions.FromCommandLine() };
                o.DialogueViewPrefab = Arg("-dialogueView") ?? o.DialogueViewPrefab;
                o.OutputDirectory = Arg("-out") ?? o.OutputDirectory;
                var r = Run(o);
                Console.WriteLine(Markdown(r));
                exit = r.HasErrors ? 1 : 0;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
                exit = 2;
            }
            EditorApplication.Exit(exit);
        }

        [MenuItem("Tools/Narrative Pipeline/Run Playthrough Checks")]
        static void RunMenu()
        {
            var r = Run(new Options());
            foreach (var w in r.Warnings) Debug.LogWarning("[NarrativePipeline] " + w);
            foreach (var e in r.Errors) Debug.LogError("[NarrativePipeline] " + e);
            Debug.Log($"[NarrativePipeline] Playthrough checks done: {r.Errors.Count} error(s), {r.Warnings.Count} warning(s). Report: artifacts/playthrough.md");
        }
    }
}
