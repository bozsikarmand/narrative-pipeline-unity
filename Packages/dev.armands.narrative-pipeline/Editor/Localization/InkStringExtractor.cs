using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace NarrativePipeline.Editor
{
    /// <summary>One translatable string taken from the .ink source, with the context a translator needs.</summary>
    public sealed class SourceString
    {
        public string Key { get; internal set; }
        /// <summary>Text as the player sees it; <c>{variable}</c> placeholders are kept.</summary>
        public string Text { get; internal set; }
        public string Speaker { get; internal set; }
        public string Scene { get; internal set; }
        /// <summary>Text of the line shown just before this one in the source (context), or null.</summary>
        public string Previous { get; internal set; }
        /// <summary>From a <c>#maxlen:N</c> tag; 0 when not set.</summary>
        public int MaxLength { get; internal set; }
        public bool IsChoice { get; internal set; }
        public string SourceFile { get; internal set; }
        public int SourceLine { get; internal set; }
        /// <summary>Extra note for translators (used by the UI catalog).</summary>
        public string Note { get; internal set; }
    }

    public sealed class ExtractResult
    {
        public List<SourceString> Strings { get; } = new List<SourceString>();
        /// <summary>One title per story that has a global <c># title:</c> tag; they belong to the UI catalog.</summary>
        public List<SourceString> Titles { get; } = new List<SourceString>();
        public List<TagDiagnostic> Diagnostics { get; } = new List<TagDiagnostic>();
        public bool HasErrors => Diagnostics.Exists(d => d.Severity == TagSeverity.Error);
    }

    /// <summary>
    /// Reads keyed strings out of .ink sources: the same line classification as <see cref="InkLineTagger"/>,
    /// and for every <c>#id:</c> the text that the key stands for.
    /// </summary>
    public static class InkStringExtractor
    {
        static readonly Regex Spaces = new Regex(@"[ \t]{2,}", RegexOptions.Compiled);

        public static ExtractResult Extract(IReadOnlyList<InkSourceFile> files)
        {
            var result = new ExtractResult();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var file in files)
            {
                var lines = InkLineTagger.SplitLines(file.Text, out _);
                var title = ReadTitle(lines, file.Path);
                if (title != null) result.Titles.Add(title);
                string previous = null;
                foreach (var line in InkLineScanner.Scan(lines, file.Path))
                {
                    var segments = Segments(line);
                    foreach (var seg in segments)
                    {
                        var ids = InkLineTagger.IdTagRegex.Matches(seg.Raw);
                        if (ids.Count == 0)
                        {
                            if (InkLineTagger.Letters(InkLineTagger.StripTagsAndLogic(seg.Raw)) > 0)
                                result.Diagnostics.Add(new TagDiagnostic(file.Path, line.LineNumber, TagSeverity.Error,
                                    "Text without a key is not extracted. Run 'Add Missing Ink Line Keys' first."));
                            continue;
                        }
                        if (ids.Count > 1)
                        {
                            result.Diagnostics.Add(new TagDiagnostic(file.Path, line.LineNumber, TagSeverity.Error,
                                "More than one key on the same text; keep one."));
                            continue;
                        }
                        string key = ids[0].Groups[1].Value;
                        if (!seen.Add(key))
                        {
                            result.Diagnostics.Add(new TagDiagnostic(file.Path, line.LineNumber, TagSeverity.Error, $"Duplicate key '{key}'."));
                            continue;
                        }
                        var tags = ParseTags(seg.Raw);
                        var s = new SourceString
                        {
                            Key = key,
                            Text = CleanText(seg.Text),
                            Speaker = tags.TryGetValue(LineTags.SpeakerTag, out var sp) ? sp : null,
                            Scene = LineTags.SceneOf(key),
                            Previous = previous,
                            MaxLength = tags.TryGetValue("maxlen", out var ml) && int.TryParse(ml, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0,
                            IsChoice = seg.IsChoice,
                            SourceFile = file.Path,
                            SourceLine = line.LineNumber,
                        };
                        result.Strings.Add(s);
                        if (!seg.IsChoice || seg.IsShared) previous = s.Text;
                    }
                }
            }
            return result;
        }

        static readonly Regex TitleTagRegex = new Regex(@"^#\s*" + UiText.TitleTag + @"\s*:\s*(.+?)\s*$", RegexOptions.Compiled);

        /// <summary>The story's title from a <c># title:</c> line above its first content, as a UI string.</summary>
        static SourceString ReadTitle(string[] lines, string path)
        {
            for (int i = 0; i < lines.Length; i++)
            {
                string t = lines[i].Trim();
                if (t.Length == 0 || t.StartsWith("//", StringComparison.Ordinal)) continue;
                if (!t.StartsWith("#", StringComparison.Ordinal)) return null; // global tags come before any content
                var m = TitleTagRegex.Match(t);
                if (!m.Success) continue;
                string id = InkLineTagger.Sanitize(System.IO.Path.GetFileNameWithoutExtension(path));
                return new SourceString
                {
                    Key = UiText.StoryTitleKey(id),
                    Text = m.Groups[1].Value,
                    Scene = "story",
                    Note = "Title of a story, shown in the story menu when there is more than one story.",
                    SourceFile = path,
                    SourceLine = i + 1,
                };
            }
            return null;
        }

        readonly struct Segment
        {
            /// <summary>Source fragment whose tags belong to this text.</summary>
            public readonly string Raw;
            /// <summary>Source fragments that make up the visible text.</summary>
            public readonly string Text;
            public readonly bool IsChoice;
            /// <summary>Choice text that is also printed as output (<c>* Text</c> without brackets).</summary>
            public readonly bool IsShared;

            public Segment(string raw, string text, bool isChoice, bool isShared) { Raw = raw; Text = text; IsChoice = isChoice; IsShared = isShared; }
        }

        static List<Segment> Segments(InkLine line)
        {
            string code = line.Code;
            var list = new List<Segment>(2);
            switch (line.Kind)
            {
                case InkLineKind.Choice:
                {
                    int pos = InkLineTagger.SkipChoicePreamble(code);
                    int open = InkLineTagger.IndexOfTopLevel(code, '[', pos);
                    int close = open < 0 ? -1 : InkLineTagger.IndexOfTopLevel(code, ']', open + 1, stopAtTag: false);
                    if (open < 0 || close < 0)
                    {
                        string body = code.Substring(pos);
                        list.Add(new Segment(body, body, isChoice: true, isShared: true));
                        break;
                    }
                    string before = code.Substring(pos, open - pos);
                    string inner = code.Substring(open + 1, close - open - 1);
                    string after = code.Substring(close + 1);
                    list.Add(new Segment(inner, before + InkLineTagger.StripTags(inner), isChoice: true, isShared: false));
                    if (InkLineTagger.Letters(InkLineTagger.StripTagsAndLogic(before + after)) > 0 || InkLineTagger.HasIdTag(after))
                        list.Add(new Segment(after, before + after, isChoice: false, isShared: false));
                    break;
                }
                case InkLineKind.Gather:
                {
                    string body = code.Substring(InkLineTagger.GatherBodyStart(code));
                    list.Add(new Segment(body, body, false, false));
                    break;
                }
                case InkLineKind.BranchHeaderWithText:
                    break;
                default:
                    list.Add(new Segment(code, code, false, false));
                    break;
            }
            return list;
        }

        /// <summary>Visible text of a source fragment: no tags, diverts or glue; escapes resolved; spaces collapsed.</summary>
        internal static string CleanText(string fragment)
        {
            string s = InkLineTagger.StripTags(fragment);
            int divert = InkLineTagger.IndexOfTopLevelDivert(s);
            if (divert >= 0) s = s.Substring(0, divert);
            s = s.Replace("<>", string.Empty);
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length) { sb.Append(s[++i]); continue; }
                sb.Append(s[i]);
            }
            return Spaces.Replace(sb.ToString(), " ").Trim();
        }

        static Dictionary<string, string> ParseTags(string fragment)
        {
            var dict = new Dictionary<string, string>(StringComparer.Ordinal);
            int hash = fragment.IndexOf('#');
            if (hash < 0) return dict;
            string tail = fragment.Substring(hash);
            int divert = InkLineTagger.IndexOfTopLevelDivert(tail);
            if (divert >= 0) tail = tail.Substring(0, divert);
            foreach (var part in tail.Split('#'))
            {
                string p = part.Trim();
                if (p.Length == 0) continue;
                int colon = p.IndexOf(':');
                string name = (colon < 0 ? p : p.Substring(0, colon)).Trim();
                string value = colon < 0 ? string.Empty : p.Substring(colon + 1).Trim();
                if (!dict.ContainsKey(name)) dict[name] = value;
            }
            return dict;
        }
    }
}
