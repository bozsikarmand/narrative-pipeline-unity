using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace NarrativePipeline.Editor
{
    public enum TagSeverity { Warning, Error }

    public readonly struct TagDiagnostic
    {
        public readonly string File;
        /// <summary>1-based line number.</summary>
        public readonly int Line;
        public readonly TagSeverity Severity;
        public readonly string Message;

        public TagDiagnostic(string file, int line, TagSeverity severity, string message)
        {
            File = file; Line = line; Severity = severity; Message = message;
        }

        public override string ToString() =>
            $"{File}({Line}): {(Severity == TagSeverity.Error ? "error" : "warning")}: {Message}";
    }

    public sealed class InkSourceFile
    {
        public string Path { get; }
        public string Text { get; }

        public InkSourceFile(string path, string text)
        {
            Path = path ?? throw new ArgumentNullException(nameof(path));
            Text = text ?? throw new ArgumentNullException(nameof(text));
        }
    }

    public sealed class TaggedFile
    {
        public string Path { get; internal set; }
        public string OriginalText { get; internal set; }
        public string Text { get; internal set; }
        public int AddedKeys { get; internal set; }
        public bool Changed => !string.Equals(OriginalText, Text, StringComparison.Ordinal);
    }

    public sealed class TagRunResult
    {
        public List<TaggedFile> Files { get; } = new List<TaggedFile>();
        public List<TagDiagnostic> Diagnostics { get; } = new List<TagDiagnostic>();
        /// <summary>Every key in the processed sources (existing and added), in source order.</summary>
        public List<string> Keys { get; } = new List<string>();

        public bool HasErrors => Diagnostics.Exists(d => d.Severity == TagSeverity.Error);
        public int AddedKeys { get { int n = 0; foreach (var f in Files) n += f.AddedKeys; return n; } }
    }

    /// <summary>
    /// Gives every line of Ink content and every choice a stable key: an <c>#id:&lt;knot&gt;_&lt;nnn&gt;</c> tag
    /// written into the .ink source. Existing keys are never changed, so translations stay attached
    /// when the text around them is edited.
    ///
    /// Placement rules (checked against the Ink compiler in the tests):
    /// <list type="bullet">
    /// <item>Content line: at the end, before a trailing divert (<c>Text #id:x -&gt; next</c>).</item>
    /// <item><c>* [Choice]</c>: inside the brackets, so it tags the choice only.</item>
    /// <item><c>* Choice</c>: at the end; the choice and its echoed output share the key (same text).</item>
    /// <item><c>* Start [choice] output</c>: one key inside the brackets (choice text) and one at the end (output text).</item>
    /// </list>
    /// Lines it does not tag (logic, inline alternatives on one line, etc.) are reported; the runtime
    /// session flags any line that still reaches the player without exactly one key.
    /// </summary>
    public static class InkLineTagger
    {
        static readonly Regex IdTagRegex = new Regex(@"#\s*id\s*:\s*([^\s#\]]+)", RegexOptions.Compiled);
        static readonly Regex KnotRegex = new Regex(@"^={2,}\s*(function\s+)?([A-Za-z_][A-Za-z0-9_]*)", RegexOptions.Compiled);
        static readonly Regex StitchRegex = new Regex(@"^=\s*[A-Za-z_][A-Za-z0-9_]*", RegexOptions.Compiled);
        static readonly Regex KeyNumberRegex = new Regex(@"^(.*)_(\d+)$", RegexOptions.Compiled);
        static readonly string[] SkipPrefixes = { "~", "VAR ", "CONST ", "LIST ", "INCLUDE ", "EXTERNAL ", "TODO", "->", "<-", "#" };

        /// <summary>Tags (or, with <paramref name="apply"/> false, only checks) a set of .ink files that belong together.</summary>
        public static TagRunResult Run(IReadOnlyList<InkSourceFile> files, bool apply)
        {
            var result = new TagRunResult();
            var registry = new KeyRegistry();

            // Pass 1: existing keys across all files (uniqueness is project-wide).
            foreach (var file in files)
            {
                foreach (var (lineNo, key) in KeysIn(file.Text))
                {
                    if (registry.TryGetFirst(key, out var first))
                        result.Diagnostics.Add(new TagDiagnostic(file.Path, lineNo, TagSeverity.Error,
                            $"Duplicate key '{key}' (first used at {first.file}:{first.line}). Give one of them a new key."));
                    else
                        registry.Add(key, file.Path, lineNo);
                }
            }

            // Pass 2: classify lines and add missing keys.
            foreach (var file in files)
                result.Files.Add(ProcessFile(file, apply, registry, result));

            foreach (var f in result.Files)
                foreach (var (_, key) in KeysIn(f.Text))
                    result.Keys.Add(key);

            return result;
        }

        /// <summary>All <c>#id:</c> keys in a source, outside comments, with 1-based line numbers.</summary>
        public static IEnumerable<(int line, string key)> KeysIn(string text)
        {
            var lines = SplitLines(text, out _);
            bool inBlock = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string t = lines[i].Trim();
                if (inBlock) { if (t.Contains("*/")) inBlock = false; continue; }
                if (t.StartsWith("/*", StringComparison.Ordinal)) { if (!t.Contains("*/")) inBlock = true; continue; }
                foreach (Match m in IdTagRegex.Matches(StripComment(lines[i], out _)))
                    yield return (i + 1, m.Groups[1].Value);
            }
        }

        public static TagRunResult Run(InkSourceFile file, bool apply) => Run(new[] { file }, apply);

        static TaggedFile ProcessFile(InkSourceFile file, bool apply, KeyRegistry registry, TagRunResult result)
        {
            var lines = SplitLines(file.Text, out string newline);
            string prefix = Sanitize(System.IO.Path.GetFileNameWithoutExtension(file.Path));
            if (prefix.Length == 0) prefix = "story";
            bool inBlockComment = false;
            int braceDepth = 0;
            int added = 0;

            for (int i = 0; i < lines.Length; i++)
            {
                string raw = lines[i];
                int lineNo = i + 1;
                var ctx = new LineContext(file.Path, lineNo, result.Diagnostics);

                if (inBlockComment)
                {
                    if (raw.Contains("*/")) inBlockComment = false;
                    continue;
                }
                string trimmedRaw = raw.Trim();
                if (trimmedRaw.StartsWith("/*", StringComparison.Ordinal))
                {
                    if (!trimmedRaw.Contains("*/")) inBlockComment = true;
                    continue;
                }

                string code = StripComment(raw, out string comment);
                string t = code.Trim();
                int depthBefore = braceDepth;
                braceDepth = Math.Max(0, braceDepth + BraceDelta(code));

                if (t.Length == 0) continue;

                var knot = KnotRegex.Match(t);
                if (knot.Success)
                {
                    prefix = Sanitize(knot.Groups[2].Value);
                    continue;
                }
                if (t.StartsWith("=", StringComparison.Ordinal) && StitchRegex.IsMatch(t)) continue;
                if (StartsWithAny(t, SkipPrefixes)) continue;

                // Multi-line conditional blocks: "{cond:" / "{" open, "}" closes, "- cond:" are branch headers.
                if (BraceDelta(code) > 0 && t.StartsWith("{", StringComparison.Ordinal)) continue;
                if (t == "}" || (t.StartsWith("}", StringComparison.Ordinal) && Letters(t.Substring(1)) == 0)) continue;
                if (depthBefore > 0 && t.StartsWith("-", StringComparison.Ordinal) && !t.StartsWith("->", StringComparison.Ordinal))
                {
                    if (Letters(AfterFirstTopLevelColon(t)) > 0)
                        ctx.Warn("Content on a conditional branch header is not tagged; move it to its own line.");
                    continue;
                }

                string newCode;
                if (t[0] == '*' || t[0] == '+')
                    newCode = TagChoice(code, prefix, registry, apply, ctx, ref added);
                else if (t[0] == '-' && !t.StartsWith("->", StringComparison.Ordinal))
                    newCode = TagGather(code, prefix, registry, apply, ctx, ref added);
                else
                    newCode = TagContent(code, 0, prefix, registry, apply, ctx, ref added);

                if (apply && !ReferenceEquals(newCode, code) && newCode != code)
                    lines[i] = newCode + comment;
            }

            var text = string.Join(newline, lines);
            return new TaggedFile { Path = file.Path, OriginalText = file.Text, Text = apply ? text : file.Text, AddedKeys = added };
        }

        // ---- Line kinds ----------------------------------------------------------------------------

        static string TagChoice(string code, string prefix, KeyRegistry reg, bool apply, LineContext ctx, ref int added)
        {
            int pos = SkipChoicePreamble(code);
            int open = IndexOfTopLevel(code, '[', pos);
            if (open < 0)
            {
                // "* Text": the choice and its echoed output share one key.
                return TagContent(code, pos, prefix, reg, apply, ctx, ref added, isChoice: true);
            }
            int close = IndexOfTopLevel(code, ']', open + 1, stopAtTag: false);
            if (close < 0)
            {
                ctx.Error("Choice has '[' without a matching ']'.");
                return code;
            }

            string before = code.Substring(pos, open - pos);
            string inner = code.Substring(open + 1, close - open - 1);
            string after = code.Substring(close + 1);
            string result = code;

            // Key for the choice text: inside the brackets.
            if (Letters(StripTagsAndLogic(before)) + Letters(StripTagsAndLogic(inner)) > 0 && !HasIdTag(inner))
            {
                if (!apply) ctx.Error("Choice has no key.");
                else
                {
                    string key = reg.Next(prefix); added++;
                    string innerTagged = inner.TrimEnd() + " #id:" + key;
                    result = code.Substring(0, open + 1) + innerTagged + code.Substring(close);
                    close = open + 1 + innerTagged.Length;
                }
            }

            // Key for the output text ("before" + "after"): at the end of the line.
            if (Letters(StripTagsAndLogic(before)) + Letters(StripTagsAndLogic(after)) > 0)
            {
                string afterPart = result.Substring(close + 1);
                if (Letters(StripTagsAndLogic(after)) > 0) WarnInlineLogic(after, ctx);
                if (!HasIdTag(afterPart))
                {
                    if (!apply) ctx.Error("Output text of a mixed choice ('a [b] c') has no key.");
                    else
                    {
                        string key = reg.Next(prefix); added++;
                        result = result.Substring(0, close + 1) + InsertKey(afterPart, key, ctx, warnMerge: Letters(StripTagsAndLogic(after)) > 0);
                    }
                }
            }
            return result;
        }

        static string TagGather(string code, string prefix, KeyRegistry reg, bool apply, LineContext ctx, ref int added)
        {
            int pos = 0;
            while (pos < code.Length && (code[pos] == '-' || char.IsWhiteSpace(code[pos])))
            {
                if (code[pos] == '-' && pos + 1 < code.Length && code[pos + 1] == '>') break;
                pos++;
            }
            pos = SkipLabel(code, pos);
            return TagContent(code, pos, prefix, reg, apply, ctx, ref added);
        }

        static string TagContent(string code, int start, string prefix, KeyRegistry reg, bool apply, LineContext ctx,
            ref int added, bool isChoice = false)
        {
            string body = code.Substring(start);
            if (Letters(StripTagsAndLogic(body)) == 0 && !HasInterpolation(body)) return code;
            if (HasIdTag(body)) return code;
            WarnInlineLogic(body, ctx);
            if (!apply)
            {
                ctx.Error(isChoice ? "Choice has no key." : "Line has no key.");
                return code;
            }
            string key = reg.Next(prefix); added++;
            return code.Substring(0, start) + InsertKey(body, key, ctx, warnMerge: true);
        }

        /// <summary>Appends <c>#id:key</c> at the end of <paramref name="segment"/>, before a trailing divert.</summary>
        static string InsertKey(string segment, string key, LineContext ctx, bool warnMerge)
        {
            int divert = IndexOfTopLevelDivert(segment);
            if (divert < 0) return segment.TrimEnd() + " #id:" + key;

            string head = segment.Substring(0, divert).TrimEnd();
            string tail = segment.Substring(divert);
            if (warnMerge && Letters(StripTagsAndLogic(head)) > 0 && !IsTerminalDivert(tail))
                ctx.Warn("Text followed by a divert on the same line is joined with the next line at runtime, which then carries two keys. Put the divert on its own line.");
            return head + " #id:" + key + " " + tail.TrimStart();
        }

        // ---- Helpers --------------------------------------------------------------------------------

        sealed class KeyRegistry
        {
            readonly Dictionary<string, (string file, int line)> keys = new Dictionary<string, (string, int)>(StringComparer.Ordinal);
            readonly Dictionary<string, int> maxNumber = new Dictionary<string, int>(StringComparer.Ordinal);

            public bool TryGetFirst(string key, out (string file, int line) first) => keys.TryGetValue(key, out first);

            public void Add(string key, string file, int line)
            {
                keys[key] = (file, line);
                var m = KeyNumberRegex.Match(key);
                if (m.Success && int.TryParse(m.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int n))
                {
                    string p = m.Groups[1].Value;
                    if (!maxNumber.TryGetValue(p, out int cur) || n > cur) maxNumber[p] = n;
                }
            }

            public string Next(string prefix)
            {
                maxNumber.TryGetValue(prefix, out int n);
                string key;
                do { n++; key = prefix + "_" + n.ToString("000", CultureInfo.InvariantCulture); } while (keys.ContainsKey(key));
                maxNumber[prefix] = n;
                keys[key] = ("(new)", 0);
                return key;
            }
        }

        readonly struct LineContext
        {
            readonly string file;
            readonly int line;
            readonly List<TagDiagnostic> sink;

            public LineContext(string file, int line, List<TagDiagnostic> sink) { this.file = file; this.line = line; this.sink = sink; }
            public void Warn(string message) => sink.Add(new TagDiagnostic(file, line, TagSeverity.Warning, message));
            public void Error(string message) => sink.Add(new TagDiagnostic(file, line, TagSeverity.Error, message));
        }

        static void WarnInlineLogic(string body, LineContext ctx)
        {
            // {a|b}, {cond: x|y}, {&a|b}: one key would cover several different texts.
            int depth = 0;
            foreach (char c in StripTags(body))
            {
                if (c == '{') depth++;
                else if (c == '}') depth = Math.Max(0, depth - 1);
                else if (depth > 0 && (c == '|' || c == ':'))
                {
                    ctx.Warn("Inline alternatives or conditions produce several texts under one key; split them into separate lines for localization.");
                    return;
                }
            }
        }

        internal static string[] SplitLines(string text, out string newline)
        {
            newline = text.Contains("\r\n") ? "\r\n" : "\n";
            return text.Replace("\r\n", "\n").Split('\n');
        }

        /// <summary>Splits off a <c>//</c> line comment (returned with its leading whitespace).</summary>
        static string StripComment(string line, out string comment)
        {
            for (int i = 0; i + 1 < line.Length; i++)
            {
                if (line[i] == '\\') { i++; continue; }
                if (line[i] == '/' && line[i + 1] == '/' && (i == 0 || line[i - 1] != ':'))
                {
                    int start = i;
                    while (start > 0 && char.IsWhiteSpace(line[start - 1])) start--;
                    comment = line.Substring(start);
                    return line.Substring(0, start);
                }
            }
            comment = string.Empty;
            return line;
        }

        static int SkipChoicePreamble(string code)
        {
            int pos = 0;
            while (pos < code.Length && (code[pos] == '*' || code[pos] == '+' || char.IsWhiteSpace(code[pos]))) pos++;
            pos = SkipLabel(code, pos);
            // Conditions: one or more {..} blocks before the text.
            while (pos < code.Length && code[pos] == '{')
            {
                int end = MatchingBrace(code, pos);
                if (end < 0) break;
                pos = end + 1;
                while (pos < code.Length && char.IsWhiteSpace(code[pos])) pos++;
            }
            return pos;
        }

        static int SkipLabel(string code, int pos)
        {
            while (pos < code.Length && char.IsWhiteSpace(code[pos])) pos++;
            if (pos < code.Length && code[pos] == '(')
            {
                int end = code.IndexOf(')', pos);
                if (end > 0) pos = end + 1;
                while (pos < code.Length && char.IsWhiteSpace(code[pos])) pos++;
            }
            return pos;
        }

        static int MatchingBrace(string s, int open)
        {
            int depth = 0;
            for (int i = open; i < s.Length; i++)
            {
                if (s[i] == '\\') { i++; continue; }
                if (s[i] == '{') depth++;
                else if (s[i] == '}' && --depth == 0) return i;
            }
            return -1;
        }

        static int IndexOfTopLevel(string s, char target, int from, bool stopAtTag = true)
        {
            int depth = 0;
            for (int i = from; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\') { i++; continue; }
                if (c == '{') depth++;
                else if (c == '}') depth = Math.Max(0, depth - 1);
                else if (stopAtTag && depth == 0 && c == '#') return -1; // tags end the text part
                else if (depth == 0 && c == target) return i;
            }
            return -1;
        }

        static int IndexOfTopLevelDivert(string s)
        {
            int depth = 0;
            for (int i = 0; i + 1 < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\') { i++; continue; }
                if (c == '{') depth++;
                else if (c == '}') depth = Math.Max(0, depth - 1);
                else if (depth == 0 && c == '-' && s[i + 1] == '>') return i;
            }
            return -1;
        }

        static bool IsTerminalDivert(string tail)
        {
            string t = tail.Trim();
            return t == "-> END" || t == "-> DONE" || t == "->END" || t == "->DONE" || t.StartsWith("->->", StringComparison.Ordinal);
        }

        static int BraceDelta(string code)
        {
            int d = 0;
            for (int i = 0; i < code.Length; i++)
            {
                if (code[i] == '\\') { i++; continue; }
                if (code[i] == '{') d++;
                else if (code[i] == '}') d--;
            }
            return d;
        }

        static string AfterFirstTopLevelColon(string t)
        {
            int i = t.IndexOf(':');
            return i < 0 ? string.Empty : t.Substring(i + 1);
        }

        static bool HasIdTag(string s) => IdTagRegex.IsMatch(s);

        static bool HasInterpolation(string s)
        {
            int open = s.IndexOf('{');
            return open >= 0 && s.IndexOf('}', open) > open;
        }

        static string StripTags(string s)
        {
            int depth = 0;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\') { i++; continue; }
                if (s[i] == '{') depth++;
                else if (s[i] == '}') depth = Math.Max(0, depth - 1);
                else if (depth == 0 && s[i] == '#') return s.Substring(0, i);
            }
            return s;
        }

        /// <summary>Removes tags, diverts, glue and {logic} so that only literal text remains.</summary>
        static string StripTagsAndLogic(string s)
        {
            s = StripTags(s);
            int divert = IndexOfTopLevelDivert(s);
            if (divert >= 0) s = s.Substring(0, divert);
            var sb = new StringBuilder(s.Length);
            int depth = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length) { if (depth == 0) sb.Append(s[i + 1]); i++; continue; }
                if (c == '{') { depth++; continue; }
                if (c == '}') { depth = Math.Max(0, depth - 1); continue; }
                if (depth == 0) sb.Append(c);
            }
            return sb.Replace("<>", string.Empty).ToString();
        }

        static int Letters(string s)
        {
            int n = 0;
            foreach (char c in s) if (char.IsLetterOrDigit(c)) n++;
            return n;
        }

        static bool StartsWithAny(string s, string[] prefixes)
        {
            foreach (var p in prefixes) if (s.StartsWith(p, StringComparison.Ordinal)) return true;
            return false;
        }

        internal static string Sanitize(string name)
        {
            var sb = new StringBuilder(name.Length);
            foreach (char c in name.ToLowerInvariant())
                sb.Append((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') ? c : '_');
            return sb.ToString().Trim('_');
        }
    }
}
