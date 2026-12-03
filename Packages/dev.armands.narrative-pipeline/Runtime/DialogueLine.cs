using System.Collections.Generic;

namespace NarrativePipeline
{
    /// <summary>One line of output from the story, with its stable key and metadata.</summary>
    public sealed class DialogueLine
    {
        public string Key { get; }
        public string Text { get; }
        public string Speaker { get; }
        public string Scene { get; }
        public KeyIssue KeyIssue { get; }
        public LineTags Tags { get; }

        /// <summary>True for lines that hold only tags or whitespace; a UI usually skips them.</summary>
        public bool IsEmpty => string.IsNullOrWhiteSpace(Text);

        public DialogueLine(string text, IReadOnlyList<string> tags)
        {
            Text = text ?? string.Empty;
            Tags = LineTags.Parse(tags);
            Key = Tags.Key;
            KeyIssue = Tags.KeyIssue;
            Speaker = Tags.Speaker;
            Scene = LineTags.SceneOf(Key);
        }

        public override string ToString() => Key == null ? Text : $"[{Key}] {Text}";
    }

    /// <summary>A choice currently offered by the story.</summary>
    public sealed class DialogueChoice
    {
        public int Index { get; }
        public string Key { get; }
        public string Text { get; }
        public KeyIssue KeyIssue { get; }
        public LineTags Tags { get; }

        public DialogueChoice(int index, string text, IReadOnlyList<string> tags)
        {
            Index = index;
            Text = text ?? string.Empty;
            Tags = LineTags.Parse(tags);
            Key = Tags.Key;
            KeyIssue = Tags.KeyIssue;
        }

        public override string ToString() => Key == null ? $"{Index}: {Text}" : $"{Index}: [{Key}] {Text}";
    }
}
