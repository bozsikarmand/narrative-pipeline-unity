namespace NarrativePipeline
{
    /// <summary>Turns a line or choice into the text to show in the reader's language.</summary>
    public interface ILineLocalizer
    {
        string Localize(DialogueLine line);
        string Localize(DialogueChoice choice);
    }

    /// <summary>Shows the Ink text as it is (the source language).</summary>
    public sealed class SourceTextLocalizer : ILineLocalizer
    {
        public static readonly SourceTextLocalizer Instance = new SourceTextLocalizer();
        public string Localize(DialogueLine line) => line?.Text;
        public string Localize(DialogueChoice choice) => choice?.Text;
    }
}
