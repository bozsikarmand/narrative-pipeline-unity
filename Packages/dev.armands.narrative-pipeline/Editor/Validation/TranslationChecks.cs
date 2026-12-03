using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace NarrativePipeline.Editor
{
    public enum CheckSeverity { Warning, Error }

    public sealed class CheckIssue
    {
        public string Locale { get; }
        public string Key { get; }
        public CheckSeverity Severity { get; }
        public string Message { get; }

        public CheckIssue(string locale, string key, CheckSeverity severity, string message)
        {
            Locale = locale; Key = key; Severity = severity; Message = message;
        }

        public override string ToString() =>
            $"{Locale}/{Key}: {(Severity == CheckSeverity.Error ? "error" : "warning")}: {Message}";
    }

    /// <summary>
    /// Text-level checks of a translation against its source: placeholders, rich-text tags, length limit
    /// and surrounding whitespace. Engine-independent; the render check covers what only TMP can see.
    /// </summary>
    public static class TranslationChecks
    {
        static readonly Regex PlaceholderRegex = new Regex(@"\{[^{}]*\}", RegexOptions.Compiled);
        static readonly Regex TagRegex = new Regex(@"</?([A-Za-z][\w-]*)(=[^>]*)?\s*/?>", RegexOptions.Compiled);
        static readonly HashSet<string> PairedTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "b", "i", "u", "s", "color", "size", "mark", "sup", "sub", "font", "link", "noparse", "nobr", "lowercase", "uppercase", "smallcaps", "style", "align", "indent", "cspace", "mspace", "voffset", "alpha", "line-height",
        };

        public static List<string> Placeholders(string text) =>
            PlaceholderRegex.Matches(text ?? string.Empty).Cast<Match>().Select(m => m.Value).ToList();

        /// <summary>Rich-text tags, normalized (lower-case name, value kept): <c>&lt;color=#f00&gt;</c>, <c>&lt;/i&gt;</c>.</summary>
        public static List<string> Tags(string text) =>
            TagRegex.Matches(text ?? string.Empty).Cast<Match>()
                .Select(m => (m.Value.StartsWith("</", StringComparison.Ordinal) ? "</" : "<") + m.Groups[1].Value.ToLowerInvariant() + m.Groups[2].Value + ">")
                .ToList();

        /// <summary>Compares one translation with its source.</summary>
        public static List<CheckIssue> Compare(string locale, string key, string source, string translation, int maxLength = 0)
        {
            var issues = new List<CheckIssue>();
            void Error(string m) => issues.Add(new CheckIssue(locale, key, CheckSeverity.Error, m));
            void Warn(string m) => issues.Add(new CheckIssue(locale, key, CheckSeverity.Warning, m));

            var missing = MultisetDiff(Placeholders(source), Placeholders(translation));
            var extra = MultisetDiff(Placeholders(translation), Placeholders(source));
            if (missing.Count > 0) Error("missing placeholder(s) " + string.Join(", ", missing));
            if (extra.Count > 0) Error("unknown placeholder(s) " + string.Join(", ", extra));

            var tagsMissing = MultisetDiff(Tags(source), Tags(translation));
            var tagsExtra = MultisetDiff(Tags(translation), Tags(source));
            if (tagsMissing.Count > 0) Error("missing tag(s) " + string.Join(" ", tagsMissing));
            if (tagsExtra.Count > 0) Error("unexpected tag(s) " + string.Join(" ", tagsExtra));
            string unbalanced = FirstUnbalancedTag(translation);
            if (unbalanced != null && FirstUnbalancedTag(source) == null) Error("tags are not properly nested near " + unbalanced);

            if (maxLength > 0)
            {
                int len = VisibleLength(translation);
                if (len > maxLength) Error($"too long: {len} characters, limit {maxLength.ToString(CultureInfo.InvariantCulture)}");
            }

            if (LeadingSpace(source) != LeadingSpace(translation) || TrailingSpace(source) != TrailingSpace(translation))
                Warn("leading or trailing whitespace differs from the source");
            return issues;
        }

        /// <summary>
        /// Checks every translated, non-fuzzy entry of <paramref name="po"/> against the source strings, and warns
        /// about untranslated and fuzzy entries (they fall back to the source text at runtime).
        /// </summary>
        public static List<CheckIssue> CheckCatalog(string locale, IReadOnlyList<SourceString> sources, PoDocument po)
        {
            var issues = new List<CheckIssue>();
            var byKey = sources.ToDictionary(s => s.Key, StringComparer.Ordinal);
            int untranslated = 0, fuzzy = 0;
            foreach (var e in po.Entries)
            {
                if (e.Obsolete || e.Context == null || !byKey.TryGetValue(e.Context, out var src)) continue;
                if (!e.IsTranslated) { untranslated++; continue; }
                if (e.IsFuzzy) { fuzzy++; continue; }
                if (e.Id != src.Text)
                {
                    issues.Add(new CheckIssue(locale, e.Context, CheckSeverity.Error, "the .po is out of date for this key (msgid differs from the source); run Export"));
                    continue;
                }
                issues.AddRange(Compare(locale, e.Context, src.Text, e.Str, src.MaxLength));
            }
            int notInPo = sources.Count(s => po.Find(s.Key) == null);
            if (untranslated + notInPo > 0) issues.Add(new CheckIssue(locale, "*", CheckSeverity.Warning, $"{untranslated + notInPo} string(s) untranslated (source text is shown)"));
            if (fuzzy > 0) issues.Add(new CheckIssue(locale, "*", CheckSeverity.Warning, $"{fuzzy} fuzzy string(s) need review (source text is shown)"));
            return issues;
        }

        public static int VisibleLength(string text) => TagRegex.Replace(text ?? string.Empty, string.Empty).Length;

        static List<string> MultisetDiff(List<string> a, List<string> b)
        {
            var rest = new List<string>(b);
            var diff = new List<string>();
            foreach (var x in a) { if (!rest.Remove(x)) diff.Add(x); }
            return diff;
        }

        static string FirstUnbalancedTag(string text)
        {
            var stack = new Stack<string>();
            foreach (Match m in TagRegex.Matches(text ?? string.Empty))
            {
                string name = m.Groups[1].Value.ToLowerInvariant();
                if (!PairedTags.Contains(name) || m.Value.EndsWith("/>", StringComparison.Ordinal)) continue;
                if (!m.Value.StartsWith("</", StringComparison.Ordinal)) { stack.Push(name); continue; }
                if (stack.Count == 0 || stack.Pop() != name) return m.Value;
            }
            return stack.Count > 0 ? "<" + stack.Peek() + ">" : null;
        }

        static bool LeadingSpace(string s) => s.Length > 0 && char.IsWhiteSpace(s[0]);
        static bool TrailingSpace(string s) => s.Length > 0 && char.IsWhiteSpace(s[s.Length - 1]);
    }
}
