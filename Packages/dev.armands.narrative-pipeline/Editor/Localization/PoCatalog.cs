using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace NarrativePipeline.Editor
{
    public sealed class MergeReport
    {
        public List<string> Added { get; } = new List<string>();
        /// <summary>Keys whose source text changed; their translation is kept but marked fuzzy.</summary>
        public List<string> Changed { get; } = new List<string>();
        /// <summary>Keys no longer in the source; translated ones are kept as obsolete entries.</summary>
        public List<string> Removed { get; } = new List<string>();
        public int Unchanged { get; set; }

        public override string ToString() =>
            $"{Added.Count} new, {Changed.Count} changed (fuzzy), {Removed.Count} removed, {Unchanged} unchanged";
    }

    /// <summary>Builds the .pot template from the source strings and merges it into translations.</summary>
    public static class PoCatalog
    {
        /// <summary>The template: one entry per key, source text in msgid, context in comments.</summary>
        public static PoDocument BuildTemplate(IEnumerable<SourceString> strings)
        {
            var doc = PoDocument.CreateEmpty(language: null);
            foreach (var s in strings)
            {
                var e = new PoEntry { Context = s.Key, Id = s.Text };
                if (s.IsChoice) e.ExtractedComments.Add("type: choice");
                if (!string.IsNullOrEmpty(s.Speaker)) e.ExtractedComments.Add("speaker: " + s.Speaker);
                if (!string.IsNullOrEmpty(s.Scene)) e.ExtractedComments.Add("scene: " + s.Scene);
                if (!string.IsNullOrEmpty(s.Previous)) e.ExtractedComments.Add("previous: " + s.Previous);
                if (s.MaxLength > 0) e.ExtractedComments.Add("max length: " + s.MaxLength.ToString(CultureInfo.InvariantCulture));
                if (!string.IsNullOrEmpty(s.Note)) e.ExtractedComments.Add(s.Note);
                if (s.SourceFile != null) e.References.Add(s.SourceFile + ":" + s.SourceLine.ToString(CultureInfo.InvariantCulture));
                doc.Entries.Add(e);
            }
            return doc;
        }

        /// <summary>
        /// Like <c>msgmerge</c>, keyed by msgctxt: source text, comments and order come from the template;
        /// translations, translator comments and flags come from the existing file.
        /// </summary>
        public static PoDocument Merge(PoDocument existing, PoDocument template, string language, out MergeReport report)
        {
            report = new MergeReport();
            var result = PoDocument.CreateEmpty(language);
            var old = new Dictionary<string, PoEntry>(StringComparer.Ordinal);
            if (existing != null)
            {
                foreach (var h in existing.Headers) result.SetHeader(h.Key, h.Value);
                result.Language = language;
                foreach (var e in existing.Entries)
                    if (e.Context != null && !old.ContainsKey(e.Context)) old[e.Context] = e;
            }

            var inTemplate = new HashSet<string>(StringComparer.Ordinal);
            foreach (var t in template.Entries)
            {
                inTemplate.Add(t.Context);
                var e = new PoEntry { Context = t.Context, Id = t.Id };
                e.ExtractedComments.AddRange(t.ExtractedComments);
                e.References.AddRange(t.References);

                if (!old.TryGetValue(t.Context, out var prev) || (prev.Obsolete && !prev.IsTranslated))
                {
                    report.Added.Add(t.Context);
                }
                else
                {
                    e.Str = prev.Str;
                    e.TranslatorComments.AddRange(prev.TranslatorComments);
                    foreach (var f in prev.Flags) e.Flags.Add(f);
                    if (prev.Id == t.Id && !prev.Obsolete)
                    {
                        e.PreviousId = prev.PreviousId;
                        report.Unchanged++;
                    }
                    else
                    {
                        if (prev.IsTranslated) e.Flags.Add("fuzzy");
                        e.PreviousId = prev.PreviousId ?? prev.Id;
                        report.Changed.Add(t.Context);
                    }
                }
                result.Entries.Add(e);
            }

            foreach (var kv in old)
            {
                if (inTemplate.Contains(kv.Key)) continue;
                if (!kv.Value.Obsolete) report.Removed.Add(kv.Key);
                if (!kv.Value.IsTranslated) continue;
                var o = new PoEntry { Context = kv.Value.Context, Id = kv.Value.Id, Str = kv.Value.Str, Obsolete = true };
                o.TranslatorComments.AddRange(kv.Value.TranslatorComments);
                result.Entries.Add(o);
            }
            return result;
        }
    }
}
