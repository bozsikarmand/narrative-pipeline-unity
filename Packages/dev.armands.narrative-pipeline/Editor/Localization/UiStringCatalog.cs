using System;
using System.Collections.Generic;
using System.Linq;

namespace NarrativePipeline.Editor
{
    /// <summary>
    /// The UI catalog: the dialogue UI's texts (<see cref="UiText.Defaults"/>), the stories' titles and one display name
    /// per speaker.
    /// </summary>
    public static class UiStringCatalog
    {
        public static List<SourceString> Build(IEnumerable<SourceString> storyStrings, IEnumerable<SourceString> titles = null)
        {
            var list = UiText.Defaults.Select(e => new SourceString { Key = e.Key, Text = e.English, Scene = "ui", Note = e.Note }).ToList();
            if (titles != null) list.AddRange(titles.OrderBy(t => t.Key, StringComparer.Ordinal));
            foreach (var g in storyStrings.Where(s => !string.IsNullOrEmpty(s.Speaker) && s.Speaker != UiText.NarratorId)
                         .GroupBy(s => s.Speaker).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var first = g.First();
                list.Add(new SourceString
                {
                    Key = UiText.SpeakerKey(g.Key),
                    Text = UiText.DefaultSpeakerName(g.Key),
                    Scene = "speaker",
                    Note = $"Name of a character, shown above their lines (#speaker:{g.Key}). First line: \"{first.Text}\"",
                    SourceFile = first.SourceFile,
                    SourceLine = first.SourceLine,
                });
            }
            return list;
        }
    }
}
