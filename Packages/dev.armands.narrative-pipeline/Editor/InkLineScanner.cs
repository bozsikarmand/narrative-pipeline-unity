using System;
using System.Collections.Generic;

namespace NarrativePipeline.Editor
{
    internal enum InkLineKind
    {
        /// <summary>Plain content line (also content inside multi-line conditional blocks).</summary>
        Content,
        /// <summary>Choice line starting with <c>*</c> or <c>+</c>.</summary>
        Choice,
        /// <summary>Gather line starting with <c>-</c>.</summary>
        Gather,
        /// <summary>Branch header inside a multi-line conditional (<c>- cond:</c>) that also holds text.</summary>
        BranchHeaderWithText,
    }

    internal readonly struct InkLine
    {
        /// <summary>0-based index into the split lines.</summary>
        public readonly int Index;
        public readonly InkLineKind Kind;
        /// <summary>The line without its <c>//</c> comment.</summary>
        public readonly string Code;
        /// <summary>The comment with its leading whitespace (empty if none).</summary>
        public readonly string Comment;
        /// <summary>Sanitized name of the enclosing knot, or of the file before the first knot.</summary>
        public readonly string Prefix;

        public InkLine(int index, InkLineKind kind, string code, string comment, string prefix)
        {
            Index = index; Kind = kind; Code = code; Comment = comment; Prefix = prefix;
        }

        public int LineNumber => Index + 1;
    }

    /// <summary>
    /// Classifies the lines of an .ink source: which ones can carry player-visible text. Shared by the
    /// line tagger and the string extractor so both see exactly the same lines.
    /// </summary>
    internal static class InkLineScanner
    {
        public static IEnumerable<InkLine> Scan(string[] lines, string filePath)
        {
            string prefix = InkLineTagger.Sanitize(System.IO.Path.GetFileNameWithoutExtension(filePath));
            if (prefix.Length == 0) prefix = "story";
            bool inBlockComment = false;
            int braceDepth = 0;

            for (int i = 0; i < lines.Length; i++)
            {
                string raw = lines[i];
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

                string code = InkLineTagger.StripComment(raw, out string comment);
                string t = code.Trim();
                int depthBefore = braceDepth;
                braceDepth = Math.Max(0, braceDepth + InkLineTagger.BraceDelta(code));
                if (t.Length == 0) continue;

                var knot = InkLineTagger.KnotRegex.Match(t);
                if (knot.Success)
                {
                    prefix = InkLineTagger.Sanitize(knot.Groups[2].Value);
                    continue;
                }
                if (t.StartsWith("=", StringComparison.Ordinal) && InkLineTagger.StitchRegex.IsMatch(t)) continue;
                if (InkLineTagger.StartsWithAny(t, InkLineTagger.SkipPrefixes)) continue;

                // Multi-line conditional blocks: "{cond:" / "{" open, "}" closes, "- cond:" are branch headers.
                if (InkLineTagger.BraceDelta(code) > 0 && t.StartsWith("{", StringComparison.Ordinal)) continue;
                if (t == "}" || (t.StartsWith("}", StringComparison.Ordinal) && InkLineTagger.Letters(t.Substring(1)) == 0)) continue;
                if (depthBefore > 0 && t.StartsWith("-", StringComparison.Ordinal) && !t.StartsWith("->", StringComparison.Ordinal))
                {
                    if (InkLineTagger.Letters(InkLineTagger.AfterFirstTopLevelColon(t)) > 0)
                        yield return new InkLine(i, InkLineKind.BranchHeaderWithText, code, comment, prefix);
                    continue;
                }

                InkLineKind kind = t[0] == '*' || t[0] == '+' ? InkLineKind.Choice
                    : t[0] == '-' && !t.StartsWith("->", StringComparison.Ordinal) ? InkLineKind.Gather
                    : InkLineKind.Content;
                yield return new InkLine(i, kind, code, comment, prefix);
            }
        }
    }
}
