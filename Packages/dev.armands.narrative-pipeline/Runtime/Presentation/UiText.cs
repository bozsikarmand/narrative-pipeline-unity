using System;
using System.Collections.Generic;
using System.Linq;

namespace NarrativePipeline
{
    /// <summary>
    /// Keys and English source texts of the dialogue UI. Export writes them (and one <c>speaker.&lt;id&gt;</c> entry per
    /// character) to the UI catalog, so menus and names are translated in the same PO workflow as the story.
    /// </summary>
    public static class UiText
    {
        public const string SpeakerPrefix = "speaker.";
        /// <summary>Lines with this speaker (or none) are shown without a name.</summary>
        public const string NarratorId = "narrator";

        public readonly struct Entry
        {
            public readonly string Key, English, Note;
            public Entry(string key, string english, string note) { Key = key; English = english; Note = note; }
        }

        public static readonly IReadOnlyList<Entry> Defaults = new[]
        {
            new Entry("menu.settings", "Settings", "Button that opens the settings menu."),
            new Entry("settings.title", "Settings", "Title of the settings menu."),
            new Entry("settings.speed", "Text speed", "Setting: how fast the text is typed out."),
            new Entry("settings.speed.slow", "Slow", "Text speed value."),
            new Entry("settings.speed.normal", "Normal", "Text speed value."),
            new Entry("settings.speed.fast", "Fast", "Text speed value."),
            new Entry("settings.speed.instant", "Instant", "Text speed value: the whole line appears at once."),
            new Entry("settings.size", "Text size", "Setting: text size (values are percentages)."),
            new Entry("settings.contrast", "High contrast", "Setting: black and white colours."),
            new Entry("settings.off", "Off", "Value of an on/off setting."),
            new Entry("settings.on", "On", "Value of an on/off setting."),
            new Entry("settings.language", "Language", "Setting: language (values are the language names in their own language)."),
            new Entry("settings.close", "Close", "Button that closes the settings menu."),
            new Entry("story.end", "The End", "Shown when the story is over."),
            new Entry("story.restart", "Play again", "Button shown at the end: starts the story from the beginning."),
        };

        static readonly Dictionary<string, string> English = Defaults.ToDictionary(e => e.Key, e => e.English, StringComparer.Ordinal);

        /// <summary>The English text of a UI key, or the key itself.</summary>
        public static string Default(string key) => English.TryGetValue(key, out var v) ? v : key;

        public static string SpeakerKey(string speakerId) => SpeakerPrefix + speakerId;

        /// <summary>English display name for a speaker id: <c>old_sailor</c> → <c>Old sailor</c>; null for the narrator.</summary>
        public static string DefaultSpeakerName(string speakerId)
        {
            if (string.IsNullOrEmpty(speakerId) || speakerId == NarratorId) return null;
            string s = speakerId.Replace('_', ' ');
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }
    }
}
