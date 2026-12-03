using System;
using System.Collections.Generic;

namespace NarrativePipeline
{
    /// <summary>Whether a line or choice carries exactly one stable key.</summary>
    public enum KeyIssue
    {
        None,
        /// <summary>No <c>#id:</c> tag: the content cannot be localized.</summary>
        Missing,
        /// <summary>More than one <c>#id:</c> tag, usually two source lines merged by a mid-line divert.</summary>
        Multiple,
    }

    /// <summary>
    /// Parses Ink tags of the form <c>name:value</c>. Known names: <c>id</c> (stable line key)
    /// and <c>speaker</c>. A tag without a colon is a flag with an empty value.
    /// </summary>
    public sealed class LineTags
    {
        public const string IdTag = "id";
        public const string SpeakerTag = "speaker";

        static readonly IReadOnlyList<string> Empty = Array.Empty<string>();

        readonly List<string> ids = new List<string>();
        readonly Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);

        public IReadOnlyList<string> Raw { get; }
        public IReadOnlyList<string> Ids => ids;
        public string Key => ids.Count > 0 ? ids[0] : null;
        public KeyIssue KeyIssue => ids.Count == 0 ? KeyIssue.Missing : ids.Count > 1 ? KeyIssue.Multiple : KeyIssue.None;
        public string Speaker => Get(SpeakerTag);

        LineTags(IReadOnlyList<string> raw)
        {
            Raw = raw ?? Empty;
            foreach (var tag in Raw)
            {
                if (string.IsNullOrWhiteSpace(tag)) continue;
                int colon = tag.IndexOf(':');
                string name = (colon < 0 ? tag : tag.Substring(0, colon)).Trim();
                string value = colon < 0 ? string.Empty : tag.Substring(colon + 1).Trim();
                if (name == IdTag)
                {
                    if (value.Length > 0) ids.Add(value);
                    continue;
                }
                if (!values.ContainsKey(name)) values.Add(name, value);
            }
        }

        public static LineTags Parse(IReadOnlyList<string> tags) => new LineTags(tags == null ? Empty : new List<string>(tags));

        /// <summary>Value of the first tag with this name, or null.</summary>
        public string Get(string name) => values.TryGetValue(name, out var v) ? v : null;

        public bool Has(string name) => values.ContainsKey(name);

        /// <summary>Scene part of a key such as <c>intro_003</c> → <c>intro</c>.</summary>
        public static string SceneOf(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            int us = key.LastIndexOf('_');
            return us > 0 ? key.Substring(0, us) : key;
        }
    }
}
