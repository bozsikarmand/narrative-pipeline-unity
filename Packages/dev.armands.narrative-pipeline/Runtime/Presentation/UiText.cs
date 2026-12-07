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
        public const string StoryTitlePrefix = "story.title.";
        /// <summary>Global Ink tag that names a story: <c># title: The Night Ferry</c> at the top of the file.</summary>
        public const string TitleTag = "title";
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
            new Entry("story.choose", "Choose a story", "Shown above the list of stories when there is more than one."),
            new Entry("story.menu", "Choose another story", "Button shown at the end when there is more than one story: back to the list."),
        };

        static readonly Dictionary<string, string> English = Defaults.ToDictionary(e => e.Key, e => e.English, StringComparer.Ordinal);

        /// <summary>The English text of a UI key, or the key itself.</summary>
        public static string Default(string key) => English.TryGetValue(key, out var v) ? v : key;

        public static string SpeakerKey(string speakerId) => SpeakerPrefix + speakerId;

        /// <summary>UI key of a story's title; <paramref name="storyId"/> is the story's file name without extension.</summary>
        public static string StoryTitleKey(string storyId) => StoryTitlePrefix + storyId;

        /// <summary>The value of the <c>title</c> tag among an Ink story's global tags, or null.</summary>
        public static string TitleFromTags(IEnumerable<string> globalTags)
        {
            if (globalTags == null) return null;
            foreach (var tag in globalTags)
            {
                int colon = tag?.IndexOf(':') ?? -1;
                if (colon > 0 && tag.Substring(0, colon).Trim() == TitleTag)
                {
                    string value = tag.Substring(colon + 1).Trim();
                    if (value.Length > 0) return value;
                }
            }
            return null;
        }

        /// <summary>English display name for a speaker id: <c>old_sailor</c> → <c>Old sailor</c>; null for the narrator.</summary>
        public static string DefaultSpeakerName(string speakerId)
        {
            if (string.IsNullOrEmpty(speakerId) || speakerId == NarratorId) return null;
            string s = speakerId.Replace('_', ' ');
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }
    }
}
