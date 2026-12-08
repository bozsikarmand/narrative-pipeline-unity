using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace NarrativePipeline.Editor
{
    /// <summary>Compiles .ink stories straight from source (with their INCLUDEs), independent of import settings.</summary>
    public static class InkStoryCompiler
    {
        internal static readonly Regex IncludeRegex = new Regex(@"^\s*INCLUDE\s+(.+?)\s*$", RegexOptions.Multiline | RegexOptions.Compiled);

        public sealed class Result
        {
            public string Path { get; internal set; }
            public Ink.Runtime.Story Story { get; internal set; }
            public List<string> Errors { get; } = new List<string>();
            public List<string> Warnings { get; } = new List<string>();
        }

        /// <summary>The .ink files under <paramref name="root"/> that no other file INCLUDEs: the stories to play.</summary>
        public static List<string> FindMasterFiles(string root)
        {
            if (!Directory.Exists(root)) return new List<string>();
            var files = Directory.GetFiles(root, "*.ink", SearchOption.AllDirectories)
                .Select(p => Path.GetFullPath(p)).OrderBy(p => p, StringComparer.Ordinal).ToList();
            var included = new HashSet<string>(StringComparer.Ordinal);
            foreach (var f in files)
                foreach (Match m in IncludeRegex.Matches(File.ReadAllText(f)))
                    included.Add(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f), m.Groups[1].Value)));
            string cwd = Path.GetFullPath(".") + Path.DirectorySeparatorChar;
            return files.Where(f => !included.Contains(f))
                .Select(f => (f.StartsWith(cwd, StringComparison.Ordinal) ? f.Substring(cwd.Length) : f).Replace('\\', '/'))
                .ToList();
        }

        /// <summary>
        /// The story each .ink file under <paramref name="root"/> belongs to: the master file's name without extension,
        /// for the master itself and every file it INCLUDEs (directly or not). Keys are full paths.
        /// </summary>
        public static Dictionary<string, string> StoryOfFiles(string root)
        {
            var story = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var master in FindMasterFiles(root))
            {
                string name = System.IO.Path.GetFileNameWithoutExtension(master);
                var stack = new Stack<string>();
                stack.Push(System.IO.Path.GetFullPath(master));
                while (stack.Count > 0)
                {
                    string f = stack.Pop();
                    if (story.ContainsKey(f) || !File.Exists(f)) continue;
                    story[f] = name;
                    foreach (Match m in IncludeRegex.Matches(File.ReadAllText(f)))
                        stack.Push(System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(f), m.Groups[1].Value)));
                }
            }
            return story;
        }

        public static Result Compile(string path)
        {
            var result = new Result { Path = path };
            var compiler = new Ink.Compiler(File.ReadAllText(path), new Ink.Compiler.Options
            {
                sourceFilename = path,
                fileHandler = new RelativeFileHandler(Path.GetDirectoryName(Path.GetFullPath(path))),
                errorHandler = (message, type) => (type == Ink.ErrorType.Error ? result.Errors : result.Warnings).Add(message),
            });
            try { result.Story = compiler.Compile(); }
            catch (Exception e) { result.Errors.Add(e.Message); }
            if (result.Errors.Count > 0) result.Story = null;
            return result;
        }

        /// <summary>Where the compiled JSON of a master file goes: next to it, as the Ink Unity integration does.</summary>
        public static string JsonPathFor(string masterPath) => System.IO.Path.ChangeExtension(masterPath, ".json").Replace('\\', '/');

        /// <summary>
        /// Compiles every master .ink under <paramref name="root"/> to JSON. With <paramref name="checkOnly"/> nothing is
        /// written and stale or missing JSON is an error (for CI: the game plays the JSON, not the .ink).
        /// </summary>
        public static LocalizationCommands.CommandResult CompileAll(string root, bool checkOnly)
        {
            var r = new LocalizationCommands.CommandResult();
            foreach (var master in FindMasterFiles(root))
            {
                var c = Compile(master);
                foreach (var e in c.Errors) { r.Failed = true; r.Lines.Add($"{master}: error: {e}"); }
                foreach (var w in c.Warnings) r.Lines.Add($"{master}: warning: {w}");
                if (c.Story == null) continue;
                string json = c.Story.ToJson(), target = JsonPathFor(master);
                string current = File.Exists(target) ? File.ReadAllText(target) : null;
                if (current == json) { r.Lines.Add($"{target}: up to date"); continue; }
                if (checkOnly) { r.Failed = true; r.Lines.Add($"{target}: error: {(current == null ? "missing" : "out of date")}. Run 'Compile Ink Stories' and commit the result."); continue; }
                File.WriteAllText(target, json, new System.Text.UTF8Encoding(false));
                r.Lines.Add($"{target}: written");
            }
            if (!checkOnly) UnityEditor.AssetDatabase.Refresh();
            return r;
        }

        [UnityEditor.MenuItem("Tools/Narrative Pipeline/Compile Ink Stories")]
        static void CompileMenu()
        {
            foreach (var l in CompileAll(new LocalizationOptions().InkRoot, checkOnly: false).Lines) UnityEngine.Debug.Log("[NarrativePipeline] " + l);
        }

        /// <summary><c>-executeMethod NarrativePipeline.Editor.InkStoryCompiler.CompileAllFromCommandLine [-check] [-inkRoot Assets]</c></summary>
        public static void CompileAllFromCommandLine()
        {
            bool check = Environment.GetCommandLineArgs().Contains("-check");
            var r = CompileAll(LocalizationOptions.FromCommandLine().InkRoot, check);
            foreach (var l in r.Lines) Console.WriteLine("[NarrativePipeline] " + l);
            UnityEditor.EditorApplication.Exit(r.Failed ? 1 : 0);
        }

        /// <summary>Resolves INCLUDEs relative to the master file, as the Ink Unity integration does.</summary>
        sealed class RelativeFileHandler : Ink.IFileHandler
        {
            readonly string root;
            public RelativeFileHandler(string root) { this.root = root; }
            public string ResolveInkFilename(string includeName) => Path.Combine(root, includeName);
            public string LoadInkFileContents(string fullFilename) => File.ReadAllText(fullFilename);
        }
    }
}
