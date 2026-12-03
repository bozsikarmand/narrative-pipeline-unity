using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine.Localization.Metadata;
using UnityEngine.Localization.Tables;

namespace NarrativePipeline.Editor
{
    public sealed class TableImportReport
    {
        public int Written { get; set; }
        public List<string> SkippedEmpty { get; } = new List<string>();
        public List<string> SkippedFuzzy { get; } = new List<string>();
        /// <summary>Keys in the .po that the source no longer has; not imported.</summary>
        public List<string> Unknown { get; } = new List<string>();
        /// <summary>Entries removed from the table because their key is gone from the source.</summary>
        public List<string> Removed { get; } = new List<string>();

        public override string ToString() =>
            $"{Written} written, {SkippedEmpty.Count} untranslated, {SkippedFuzzy.Count} fuzzy (skipped), {Unknown.Count} unknown, {Removed.Count} removed";
    }

    /// <summary>
    /// Writes source strings and .po translations into Unity Localization string tables. Works on table
    /// objects only (no asset lookups), so tests can use in-memory tables.
    /// </summary>
    public static class StringTableSync
    {
        /// <summary>
        /// Fills the source-language table and the shared key list from the extracted strings, adds the
        /// translator context as a <see cref="Comment"/> (carried into XLIFF exports), and removes keys
        /// that are no longer in the source.
        /// </summary>
        public static TableImportReport ApplySource(IReadOnlyList<SourceString> strings, StringTable sourceTable)
        {
            var report = new TableImportReport();
            var shared = sourceTable.SharedData;
            var keep = new HashSet<string>(strings.Select(s => s.Key), StringComparer.Ordinal);

            foreach (var s in strings)
            {
                SetValue(sourceTable, s.Key, s.Text);
                var sharedEntry = shared.GetEntry(s.Key);
                var comment = sharedEntry.Metadata.GetMetadata<Comment>();
                if (comment == null)
                {
                    comment = new Comment();
                    sharedEntry.Metadata.AddMetadata(comment);
                }
                comment.CommentText = ContextComment(s);
                report.Written++;
            }

            foreach (var entry in shared.Entries.ToList())
            {
                if (keep.Contains(entry.Key)) continue;
                shared.RemoveKey(entry.Key);
                report.Removed.Add(entry.Key);
            }
            PurgeOrphans(sourceTable);
            MarkDirty(sourceTable);
            return report;
        }

        /// <summary>Writes translated, non-fuzzy entries of <paramref name="po"/> into <paramref name="table"/>.</summary>
        public static TableImportReport ApplyTranslations(PoDocument po, StringTable table, bool includeFuzzy = false)
        {
            var report = new TableImportReport();
            var shared = table.SharedData;
            foreach (var e in po.Entries)
            {
                if (e.Obsolete || e.Context == null) continue;
                if (shared.GetEntry(e.Context) == null) { report.Unknown.Add(e.Context); continue; }
                if (!e.IsTranslated) { report.SkippedEmpty.Add(e.Context); RemoveValue(table, e.Context); continue; }
                if (e.IsFuzzy && !includeFuzzy) { report.SkippedFuzzy.Add(e.Context); RemoveValue(table, e.Context); continue; }
                SetValue(table, e.Context, e.Str);
                report.Written++;
            }
            report.Removed.AddRange(PurgeOrphans(table));
            MarkDirty(table);
            return report;
        }

        /// <summary>Removes values whose key is no longer in the shared key list (left behind when a key is deleted).</summary>
        public static List<string> PurgeOrphans(StringTable table)
        {
            var removed = new List<string>();
            foreach (var entry in table.Values.ToList())
            {
                if (table.SharedData.GetEntry(entry.KeyId) != null) continue;
                removed.Add(entry.KeyId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                table.Remove(entry.KeyId);
            }
            return removed;
        }

        static void SetValue(StringTable table, string key, string value)
        {
            var entry = table.GetEntry(key) ?? table.AddEntry(key, value);
            entry.Value = value;
            entry.IsSmart = false; // {placeholders} are filled from Ink variables, not by Smart Format
        }

        static void RemoveValue(StringTable table, string key)
        {
            // Untranslated or fuzzy: no value, so the runtime falls back to the source text.
            if (table.GetEntry(key) != null) table.RemoveEntry(key);
        }

        static string ContextComment(SourceString s)
        {
            var parts = new List<string>();
            if (s.IsChoice) parts.Add("choice");
            if (!string.IsNullOrEmpty(s.Speaker)) parts.Add("speaker: " + s.Speaker);
            if (!string.IsNullOrEmpty(s.Scene)) parts.Add("scene: " + s.Scene);
            if (!string.IsNullOrEmpty(s.Previous)) parts.Add("previous: " + s.Previous);
            if (s.MaxLength > 0) parts.Add("max length: " + s.MaxLength);
            if (!string.IsNullOrEmpty(s.Note)) parts.Add(s.Note);
            return string.Join("; ", parts);
        }

        static void MarkDirty(StringTable table)
        {
            EditorUtility.SetDirty(table);
            if (table.SharedData != null) EditorUtility.SetDirty(table.SharedData);
        }
    }
}
