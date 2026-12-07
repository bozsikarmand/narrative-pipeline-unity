using System;
using UnityEngine;

namespace NarrativePipeline
{
    /// <summary>One story the reader can choose in the story menu.</summary>
    [Serializable]
    public sealed class StoryOption
    {
        [Tooltip("Stable id, the story's file name without extension: the title is translated under story.title.<id>.")]
        [SerializeField] string id;
        [Tooltip("Compiled Ink story (.json). Its global '# title:' tag is the English title.")]
        [SerializeField] TextAsset compiledStory;

        [NonSerialized] string title;

        public StoryOption() { }

        public StoryOption(string id, TextAsset compiledStory)
        {
            this.id = id;
            this.compiledStory = compiledStory;
        }

        public string Id => id;
        public TextAsset CompiledStory => compiledStory;

        /// <summary>English title from the story's <c># title:</c> tag, or the id when it has none.</summary>
        public string Title
        {
            get
            {
                if (title == null)
                {
                    try { title = compiledStory ? UiText.TitleFromTags(new Ink.Runtime.Story(compiledStory.text).globalTags) : null; }
                    catch (Exception) { title = null; }
                    title ??= id ?? string.Empty;
                }
                return title;
            }
        }
    }
}
