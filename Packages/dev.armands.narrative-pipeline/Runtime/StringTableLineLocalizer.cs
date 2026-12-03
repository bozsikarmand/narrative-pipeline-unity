using System;
using System.Text.RegularExpressions;
using Ink.Runtime;
using UnityEngine.Localization.Tables;

namespace NarrativePipeline
{
    /// <summary>
    /// Replaces the text of a line or choice with the entry for its key in a loaded <see cref="StringTable"/>,
    /// and fills <c>{variable}</c> placeholders from the Ink story's variables.
    /// The table must already be loaded (e.g. via <c>LocalizationSettings.StringDatabase.GetTableAsync</c>),
    /// so this works the same on WebGL, where synchronous loading is not available.
    /// </summary>
    public sealed class StringTableLineLocalizer : ILineLocalizer
    {
        static readonly Regex Placeholder = new Regex(@"\{([A-Za-z_][A-Za-z0-9_.]*)\}", RegexOptions.Compiled);

        readonly StringTable table;
        readonly Func<Story> story;

        /// <summary>Raised with the key when a keyed line has no entry or an empty one; the Ink text is used instead.</summary>
        public event Action<string> MissingEntry;

        public StringTableLineLocalizer(StringTable table, Story story = null) : this(table, () => story) { }

        /// <summary>For a story that may be restarted: <paramref name="story"/> returns the one currently playing.</summary>
        public StringTableLineLocalizer(StringTable table, Func<Story> story)
        {
            this.table = table ? table : throw new ArgumentNullException(nameof(table));
            this.story = story ?? (() => null);
        }

        public StringTable Table => table;

        /// <summary>
        /// False once the table has been destroyed. Unity Localization releases the previous locale's tables when the
        /// locale changes, and in a player build (WebGL included) that unloads them; until the new table arrives,
        /// lines fall back to the source text.
        /// </summary>
        public bool IsAlive => table != null;

        public string Localize(DialogueLine line) => line == null ? null : Localize(line.Key, line.Text);

        public string Localize(DialogueChoice choice) => choice == null ? null : Localize(choice.Key, choice.Text);

        /// <summary>Localized text for <paramref name="key"/>, or <paramref name="fallback"/> if there is none.</summary>
        public string Localize(string key, string fallback)
        {
            if (string.IsNullOrEmpty(key) || !IsAlive) return fallback;
            var entry = table.GetEntry(key);
            string value = entry?.Value;
            if (string.IsNullOrEmpty(value))
            {
                MissingEntry?.Invoke(key);
                return fallback;
            }
            return FillPlaceholders(value);
        }

        string FillPlaceholders(string text)
        {
            var current = story();
            if (current == null || text.IndexOf('{') < 0) return text;
            return Placeholder.Replace(text, m =>
            {
                object v = current.variablesState[m.Groups[1].Value];
                return v == null ? m.Value : Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
            });
        }
    }
}
