using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace NarrativePipeline.Editor
{
    /// <summary>One gettext entry. <see cref="Context"/> (msgctxt) holds the stable line key.</summary>
    public sealed class PoEntry
    {
        public string Context { get; set; }
        public string Id { get; set; } = string.Empty;
        public string Str { get; set; } = string.Empty;
        /// <summary><c># </c> comments, written by translators; preserved on merge.</summary>
        public List<string> TranslatorComments { get; } = new List<string>();
        /// <summary><c>#.</c> comments, generated from the source (speaker, scene, previous line...).</summary>
        public List<string> ExtractedComments { get; } = new List<string>();
        /// <summary><c>#:</c> source references (<c>file:line</c>).</summary>
        public List<string> References { get; } = new List<string>();
        /// <summary><c>#,</c> flags such as <c>fuzzy</c>.</summary>
        public SortedSet<string> Flags { get; } = new SortedSet<string>(StringComparer.Ordinal);
        /// <summary><c>#| msgid</c>: the source text the translation was made for, kept when it changed.</summary>
        public string PreviousId { get; set; }
        /// <summary><c>#~</c>: the key no longer exists in the source; the translation is kept for reference.</summary>
        public bool Obsolete { get; set; }

        public bool IsFuzzy => Flags.Contains("fuzzy");
        public bool IsTranslated => Str.Length > 0;
    }

    /// <summary>Minimal reader and writer for gettext .po/.pot files (no plural forms).</summary>
    public sealed class PoDocument
    {
        /// <summary>Header fields in order, e.g. <c>Language</c>, <c>Content-Type</c>.</summary>
        public List<KeyValuePair<string, string>> Headers { get; } = new List<KeyValuePair<string, string>>();
        public List<PoEntry> Entries { get; } = new List<PoEntry>();

        public string Language
        {
            get => GetHeader("Language");
            set => SetHeader("Language", value);
        }

        public static PoDocument CreateEmpty(string language)
        {
            var doc = new PoDocument();
            if (!string.IsNullOrEmpty(language)) doc.SetHeader("Language", language);
            doc.SetHeader("MIME-Version", "1.0");
            doc.SetHeader("Content-Type", "text/plain; charset=UTF-8");
            doc.SetHeader("Content-Transfer-Encoding", "8bit");
            doc.SetHeader("X-Generator", "narrative-pipeline-unity");
            return doc;
        }

        public string GetHeader(string name)
        {
            foreach (var h in Headers) if (string.Equals(h.Key, name, StringComparison.OrdinalIgnoreCase)) return h.Value;
            return null;
        }

        public void SetHeader(string name, string value)
        {
            for (int i = 0; i < Headers.Count; i++)
            {
                if (string.Equals(Headers[i].Key, name, StringComparison.OrdinalIgnoreCase))
                {
                    Headers[i] = new KeyValuePair<string, string>(name, value);
                    return;
                }
            }
            Headers.Add(new KeyValuePair<string, string>(name, value));
        }

        public PoEntry Find(string context) => Entries.FirstOrDefault(e => !e.Obsolete && e.Context == context);

        // ---- Writing ----------------------------------------------------------------------------------

        public string Write()
        {
            var sb = new StringBuilder();
            sb.Append("msgid \"\"\n");
            sb.Append("msgstr \"\"\n");
            foreach (var h in Headers) sb.Append('"').Append(Escape(h.Key + ": " + h.Value + "\n")).Append("\"\n");

            foreach (var e in Entries.Where(e => !e.Obsolete).Concat(Entries.Where(e => e.Obsolete)))
            {
                sb.Append('\n');
                foreach (var c in e.TranslatorComments) sb.Append("# ").Append(c).Append('\n');
                foreach (var c in e.ExtractedComments) sb.Append("#. ").Append(c).Append('\n');
                foreach (var r in e.References) sb.Append("#: ").Append(r).Append('\n');
                if (e.Flags.Count > 0) sb.Append("#, ").Append(string.Join(", ", e.Flags)).Append('\n');
                string p = e.Obsolete ? "#~ " : string.Empty;
                if (e.PreviousId != null && !e.Obsolete) sb.Append("#| msgid ").Append(Quote(e.PreviousId)).Append('\n');
                if (e.Context != null) sb.Append(p).Append("msgctxt ").Append(Quote(e.Context)).Append('\n');
                sb.Append(p).Append("msgid ").Append(Quote(e.Id)).Append('\n');
                sb.Append(p).Append("msgstr ").Append(Quote(e.Str)).Append('\n');
            }
            return sb.ToString();
        }

        static string Quote(string s) => "\"" + Escape(s) + "\"";

        static string Escape(string s)
        {
            var sb = new StringBuilder(s.Length + 8);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        // ---- Reading ----------------------------------------------------------------------------------

        public static PoDocument Parse(string text)
        {
            var doc = new PoDocument();
            var lines = text.Replace("\r\n", "\n").Split('\n');
            PoEntry cur = new PoEntry();
            string field = null;          // which string the next continuation line extends
            bool curHasContent = false;
            bool headerDone = false;

            void Flush()
            {
                if (!curHasContent) { cur = new PoEntry(); field = null; return; }
                if (!headerDone && cur.Context == null && cur.Id.Length == 0 && !cur.Obsolete)
                {
                    foreach (var hl in cur.Str.Split('\n'))
                    {
                        int colon = hl.IndexOf(':');
                        if (colon > 0) doc.Headers.Add(new KeyValuePair<string, string>(hl.Substring(0, colon).Trim(), hl.Substring(colon + 1).Trim()));
                    }
                    headerDone = true;
                }
                else
                {
                    headerDone = true;
                    doc.Entries.Add(cur);
                }
                cur = new PoEntry();
                field = null;
                curHasContent = false;
            }

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd();
                if (line.Length == 0) { Flush(); continue; }

                bool obsolete = false;
                if (line.StartsWith("#~", StringComparison.Ordinal))
                {
                    obsolete = true;
                    line = line.Substring(2).TrimStart();
                }
                else if (line.StartsWith("#", StringComparison.Ordinal))
                {
                    // A comment after a complete entry starts a new one.
                    if (field == "msgstr") Flush();
                    curHasContent = true;
                    if (line.StartsWith("#.", StringComparison.Ordinal)) cur.ExtractedComments.Add(line.Substring(2).Trim());
                    else if (line.StartsWith("#:", StringComparison.Ordinal)) cur.References.AddRange(line.Substring(2).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
                    else if (line.StartsWith("#,", StringComparison.Ordinal))
                    {
                        foreach (var f in line.Substring(2).Split(',')) if (f.Trim().Length > 0) cur.Flags.Add(f.Trim());
                    }
                    else if (line.StartsWith("#|", StringComparison.Ordinal))
                    {
                        string rest = line.Substring(2).Trim();
                        if (rest.StartsWith("msgid ", StringComparison.Ordinal)) cur.PreviousId = Unquote(rest.Substring(6), i);
                    }
                    else cur.TranslatorComments.Add(line.Length > 1 && line[1] == ' ' ? line.Substring(2) : line.Substring(1));
                    continue;
                }

                if (line.StartsWith("msgctxt ", StringComparison.Ordinal))
                {
                    if (field == "msgstr") Flush();
                    if (obsolete) cur.Obsolete = true;
                    cur.Context = Unquote(line.Substring(8), i); field = "msgctxt"; curHasContent = true;
                }
                else if (line.StartsWith("msgid ", StringComparison.Ordinal))
                {
                    if (field == "msgstr") Flush();
                    if (obsolete) cur.Obsolete = true;
                    cur.Id = Unquote(line.Substring(6), i); field = "msgid"; curHasContent = true;
                }
                else if (line.StartsWith("msgstr ", StringComparison.Ordinal))
                {
                    if (obsolete) cur.Obsolete = true;
                    cur.Str = Unquote(line.Substring(7), i); field = "msgstr"; curHasContent = true;
                }
                else if (line.StartsWith("\"", StringComparison.Ordinal))
                {
                    string more = Unquote(line, i);
                    switch (field)
                    {
                        case "msgctxt": cur.Context += more; break;
                        case "msgid": cur.Id += more; break;
                        case "msgstr": cur.Str += more; break;
                        default: throw new FormatException($"Line {i + 1}: string continuation without a keyword.");
                    }
                }
                else if (line.StartsWith("msgid_plural", StringComparison.Ordinal) || line.StartsWith("msgstr[", StringComparison.Ordinal))
                {
                    throw new FormatException($"Line {i + 1}: plural forms are not supported.");
                }
                else throw new FormatException($"Line {i + 1}: unexpected content '{line}'.");
            }
            Flush();
            return doc;
        }

        static string Unquote(string s, int lineIndex)
        {
            s = s.Trim();
            if (s.Length < 2 || s[0] != '"' || s[s.Length - 1] != '"')
                throw new FormatException($"Line {lineIndex + 1}: expected a quoted string.");
            var sb = new StringBuilder(s.Length);
            for (int i = 1; i < s.Length - 1; i++)
            {
                char c = s[i];
                if (c != '\\') { sb.Append(c); continue; }
                if (++i >= s.Length - 1) throw new FormatException($"Line {lineIndex + 1}: dangling backslash.");
                switch (s[i])
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    default: sb.Append('\\').Append(s[i]); break;
                }
            }
            return sb.ToString();
        }
    }
}
