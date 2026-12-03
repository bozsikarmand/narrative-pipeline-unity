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
        static readonly Regex IncludeRegex = new Regex(@"^\s*INCLUDE\s+(.+?)\s*$", RegexOptions.Multiline | RegexOptions.Compiled);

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
