using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Localization.Plugins.XLIFF;
using UnityEngine;
using UnityEngine.Localization;

namespace NarrativePipeline.Editor
{
    /// <summary>Pipeline options; command-line flags override the defaults.</summary>
    public sealed class LocalizationOptions
    {
        public string InkRoot = "Assets";
        public string PoDirectory = "localization";
        public string Collection = "Dialogue";
        public string TablesDirectory = "Assets/Demo/Localization";
        public string SourceLocale = "en";

        public string TemplatePath => Path.Combine(PoDirectory, Collection.ToLowerInvariant() + ".pot").Replace('\\', '/');

        /// <summary>
        /// One catalog per story (<c>&lt;poDir&gt;/&lt;story&gt;/&lt;story&gt;.pot</c> and its <c>.po</c> files), so each
        /// story is translated, reviewed and diffed on its own; all of them still fill the one String Table collection.
        /// False (<c>-singleCatalog</c>): every story in <c>&lt;poDir&gt;/&lt;collection&gt;.pot</c>.
        /// </summary>
        public bool CatalogPerStory = true;

        /// <summary>Collection for menu texts and speaker names; empty to skip the UI catalog.</summary>
        public string UiCollection = "UI";
        public string UiPoDirectory => Path.Combine(PoDirectory, UiCollection.ToLowerInvariant()).Replace('\\', '/');
        public string UiTemplatePath => Path.Combine(UiPoDirectory, UiCollection.ToLowerInvariant() + ".pot").Replace('\\', '/');

        public static LocalizationOptions FromCommandLine()
        {
            var a = Environment.GetCommandLineArgs();
            var o = new LocalizationOptions();
            o.InkRoot = Arg(a, "-inkRoot") ?? o.InkRoot;
            o.PoDirectory = Arg(a, "-poDir") ?? o.PoDirectory;
            o.Collection = Arg(a, "-collection") ?? o.Collection;
            o.TablesDirectory = Arg(a, "-tablesDir") ?? o.TablesDirectory;
            o.SourceLocale = Arg(a, "-sourceLocale") ?? o.SourceLocale;
            if (a.Contains("-singleCatalog")) o.CatalogPerStory = false;
            return o;
        }

        static string Arg(string[] args, string name)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }

    /// <summary>
    /// Export: .ink → <c>&lt;collection&gt;.pot</c>, merged into every <c>&lt;lang&gt;.po</c> (msgmerge-style).
    /// Import: .ink + .po → Unity Localization string tables. Both run from the menu or in batch mode.
    /// </summary>
    public static class LocalizationCommands
    {
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        // ---- Export -------------------------------------------------------------------------------------

        [MenuItem("Tools/Narrative Pipeline/Export Strings (POT, update PO)")]
        static void ExportMenu() => Log(Export(new LocalizationOptions(), checkOnly: false));

        /// <summary>
        /// <c>-executeMethod NarrativePipeline.Editor.LocalizationCommands.ExportFromCommandLine [-check]
        /// [-inkRoot Assets] [-poDir localization] [-collection Dialogue]</c>. With <c>-check</c> nothing is
        /// written; exit code 1 if the .pot/.po files are out of date or the source has errors.
        /// </summary>
        public static void ExportFromCommandLine()
        {
            bool check = Environment.GetCommandLineArgs().Contains("-check");
            RunBatch(() => Export(LocalizationOptions.FromCommandLine(), check));
        }

        /// <summary>A set of strings with its own .pot, .po directory and String Table collection.</summary>
        public sealed class Catalog
        {
            public string Collection;
            public string TemplatePath;
            public string PoDirectory;
            public List<SourceString> Strings;
        }

        /// <summary>
        /// The story catalogs (one per story, or one for all with <see cref="LocalizationOptions.CatalogPerStory"/> off),
        /// and the UI catalog (menu texts, speaker names) unless disabled.
        /// </summary>
        public static List<Catalog> Catalogs(LocalizationOptions o, List<SourceString> storyStrings, List<SourceString> titles = null)
        {
            var list = new List<Catalog>();
            if (o.CatalogPerStory)
            {
                var storyOf = InkStoryCompiler.StoryOfFiles(o.InkRoot);
                string StoryOf(SourceString s) =>
                    storyOf.TryGetValue(Path.GetFullPath(s.SourceFile), out var name) ? name : Path.GetFileNameWithoutExtension(s.SourceFile);
                foreach (var group in storyStrings.GroupBy(StoryOf).OrderBy(g => g.Key, StringComparer.Ordinal))
                {
                    string dir = Path.Combine(o.PoDirectory, group.Key).Replace('\\', '/');
                    list.Add(new Catalog { Collection = o.Collection, TemplatePath = $"{dir}/{group.Key}.pot", PoDirectory = dir, Strings = group.ToList() });
                }
            }
            else
                list.Add(new Catalog { Collection = o.Collection, TemplatePath = o.TemplatePath, PoDirectory = o.PoDirectory, Strings = storyStrings });
            if (!string.IsNullOrEmpty(o.UiCollection))
                list.Add(new Catalog { Collection = o.UiCollection, TemplatePath = o.UiTemplatePath, PoDirectory = o.UiPoDirectory, Strings = UiStringCatalog.Build(storyStrings, titles) });
            return list;
        }

        public static CommandResult Export(LocalizationOptions o, bool checkOnly)
        {
            var r = new CommandResult();
            var extract = InkStringExtractor.Extract(ReadInk(o.InkRoot));
            r.Lines.AddRange(extract.Diagnostics.Select(d => d.ToString()));
            if (extract.HasErrors) { r.Failed = true; r.Lines.Add("Source has errors; nothing exported."); return r; }

            foreach (var c in Catalogs(o, extract.Strings, extract.Titles))
            {
                var template = PoCatalog.BuildTemplate(c.Strings);
                r.Lines.Add($"{c.Strings.Count} string(s) in {c.TemplatePath}");
                WriteIfChanged(c.TemplatePath, template.Write(), checkOnly, r);
                if (!Directory.Exists(c.PoDirectory)) continue;
                foreach (var poPath in Directory.GetFiles(c.PoDirectory, "*.po").OrderBy(p => p, StringComparer.Ordinal))
                {
                    string lang = Path.GetFileNameWithoutExtension(poPath);
                    var existing = PoDocument.Parse(File.ReadAllText(poPath));
                    var merged = PoCatalog.Merge(existing, template, lang, out var report);
                    r.Lines.Add($"{poPath}: {report}");
                    WriteIfChanged(poPath.Replace('\\', '/'), merged.Write(), checkOnly, r);
                }
            }
            return r;
        }

        /// <summary>
        /// <c>-executeMethod NarrativePipeline.Editor.LocalizationCommands.AddLanguageFromCommandLine -lang hu</c>:
        /// exports, then creates an empty <c>&lt;lang&gt;.po</c> for every catalog that does not have one yet.
        /// </summary>
        public static void AddLanguageFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-lang");
            string lang = i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            RunBatch(() => AddLanguage(LocalizationOptions.FromCommandLine(), lang));
        }

        public static CommandResult AddLanguage(LocalizationOptions o, string lang)
        {
            var r = new CommandResult();
            if (string.IsNullOrWhiteSpace(lang)) { r.Failed = true; r.Lines.Add("error: give a language code, e.g. -lang hu"); return r; }
            var extract = InkStringExtractor.Extract(ReadInk(o.InkRoot));
            if (extract.HasErrors) { r.Failed = true; r.Lines.AddRange(extract.Diagnostics.Select(d => d.ToString())); return r; }
            foreach (var c in Catalogs(o, extract.Strings, extract.Titles))
            {
                string path = Path.Combine(c.PoDirectory, lang + ".po").Replace('\\', '/');
                if (File.Exists(path)) { r.Lines.Add($"{path} exists"); continue; }
                Directory.CreateDirectory(c.PoDirectory);
                var po = PoCatalog.Merge(null, PoCatalog.BuildTemplate(c.Strings), lang, out _);
                File.WriteAllText(path, po.Write(), Utf8);
                r.Lines.Add($"{path} created ({c.Strings.Count} string(s) to translate)");
            }
            r.Lines.AddRange(Export(o, checkOnly: false).Lines);
            return r;
        }

        // ---- Import -------------------------------------------------------------------------------------

        [MenuItem("Tools/Narrative Pipeline/Import Translations into String Tables")]
        static void ImportMenu() => Log(Import(new LocalizationOptions()));

        /// <summary>
        /// <c>-executeMethod NarrativePipeline.Editor.LocalizationCommands.ImportFromCommandLine
        /// [-inkRoot Assets] [-poDir localization] [-collection Dialogue] [-tablesDir Assets/Demo/Localization] [-sourceLocale en]</c>
        /// </summary>
        public static void ImportFromCommandLine() => RunBatch(() => Import(LocalizationOptions.FromCommandLine()));

        public static CommandResult Import(LocalizationOptions o)
        {
            var r = new CommandResult();
            var extract = InkStringExtractor.Extract(ReadInk(o.InkRoot));
            r.Lines.AddRange(extract.Diagnostics.Select(d => d.ToString()));
            if (extract.HasErrors) { r.Failed = true; r.Lines.Add("Source has errors; nothing imported."); return r; }

            LocalizationProject.EnsureSettings(o.TablesDirectory);
            var sourceLocale = LocalizationProject.EnsureLocale(o.SourceLocale, o.TablesDirectory + "/Locales");
            // Several story catalogs can fill one collection: its source table takes all their strings at once, since
            // ApplySource removes every key it is not given.
            foreach (var group in Catalogs(o, extract.Strings, extract.Titles).GroupBy(c => c.Collection))
            {
                var collection = LocalizationProject.EnsureCollection(group.Key, o.TablesDirectory + "/Tables");
                var sourceTable = LocalizationProject.EnsureTable(collection, sourceLocale);
                r.Lines.Add($"{group.Key}/{o.SourceLocale} (source): {StringTableSync.ApplySource(group.SelectMany(c => c.Strings).ToList(), sourceTable)}");
                foreach (var c in group)
                foreach (var poPath in Directory.Exists(c.PoDirectory) ? Directory.GetFiles(c.PoDirectory, "*.po").OrderBy(p => p, StringComparer.Ordinal).ToArray() : Array.Empty<string>())
                {
                    string lang = Path.GetFileNameWithoutExtension(poPath);
                    if (lang == o.SourceLocale) continue;
                    var locale = LocalizationProject.EnsureLocale(lang, o.TablesDirectory + "/Locales");
                    var table = LocalizationProject.EnsureTable(collection, locale);
                    var report = StringTableSync.ApplyTranslations(PoDocument.Parse(File.ReadAllText(poPath)), table);
                    r.Lines.Add($"{c.Collection}/{lang} from {poPath}: {report}");
                    foreach (var k in report.SkippedFuzzy) r.Lines.Add($"{poPath}: warning: '{k}' is fuzzy (source text changed); the source text is shown until it is reviewed.");
                    foreach (var k in report.Unknown) r.Lines.Add($"{poPath}: warning: '{k}' is not in the source; run Export to update the .po.");
                }
            }
            AssetDatabase.SaveAssets();
            return r;
        }

        // ---- XLIFF (secondary exchange format) -----------------------------------------------------------

        [MenuItem("Tools/Narrative Pipeline/Export XLIFF 1.2")]
        static void ExportXliffMenu() => Log(ExportXliff(new LocalizationOptions()));

        /// <summary><c>-executeMethod NarrativePipeline.Editor.LocalizationCommands.ExportXliffFromCommandLine [-poDir] [-collection] [-sourceLocale]</c></summary>
        public static void ExportXliffFromCommandLine() => RunBatch(() => ExportXliff(LocalizationOptions.FromCommandLine()));

        /// <summary>Writes <c>&lt;poDir&gt;/xliff/&lt;collection&gt;_&lt;lang&gt;.xlf</c> with the Localization package's exporter.</summary>
        public static CommandResult ExportXliff(LocalizationOptions o)
        {
            var r = new CommandResult();
            var collection = UnityEditor.Localization.LocalizationEditorSettings.GetStringTableCollection(o.Collection);
            if (collection == null)
            {
                r.Failed = true;
                r.Lines.Add($"error: no string table collection '{o.Collection}'. Run Import first.");
                return r;
            }
            string dir = Path.Combine(o.PoDirectory, "xliff").Replace('\\', '/');
            Directory.CreateDirectory(dir);
            Xliff.Export(new LocaleIdentifier(o.SourceLocale), dir, o.Collection.ToLowerInvariant(), XliffVersion.V12, new[] { collection });
            r.Lines.Add($"XLIFF written to {dir}");
            return r;
        }

        // ---- Helpers ------------------------------------------------------------------------------------

        public sealed class CommandResult
        {
            public List<string> Lines { get; } = new List<string>();
            public bool Failed { get; set; }
        }

        internal static List<InkSourceFile> ReadInk(string root) =>
            (Directory.Exists(root) ? Directory.GetFiles(root, "*.ink", SearchOption.AllDirectories) : Array.Empty<string>())
                .OrderBy(p => p, StringComparer.Ordinal)
                .Select(p => new InkSourceFile(p.Replace('\\', '/'), File.ReadAllText(p)))
                .ToList();

        static void WriteIfChanged(string path, string content, bool checkOnly, CommandResult r)
        {
            string current = File.Exists(path) ? File.ReadAllText(path) : null;
            if (current == content) return;
            if (checkOnly)
            {
                r.Failed = true;
                r.Lines.Add($"{path}: error: out of date. Run 'Export Strings' and commit the result.");
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllText(path, content, Utf8);
            r.Lines.Add($"{path}: written");
        }

        static void Log(CommandResult r)
        {
            foreach (var l in r.Lines)
            {
                if (l.Contains(": error:")) Debug.LogError("[NarrativePipeline] " + l);
                else if (l.Contains(": warning:")) Debug.LogWarning("[NarrativePipeline] " + l);
                else Debug.Log("[NarrativePipeline] " + l);
            }
        }

        static void RunBatch(Func<CommandResult> action)
        {
            int exit;
            try
            {
                var r = action();
                foreach (var l in r.Lines) Console.WriteLine("[NarrativePipeline] " + l);
                exit = r.Failed ? 1 : 0;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
                exit = 2;
            }
            EditorApplication.Exit(exit);
        }
    }
}
