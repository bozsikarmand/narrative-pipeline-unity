using System;
using System.Collections.Generic;
using Ink.Runtime;

namespace NarrativePipeline
{
    /// <summary>
    /// Engine-independent wrapper around an Ink <see cref="Story"/>: steps through lines and choices and
    /// exposes each with its stable key. Has no MonoBehaviour dependency, so tests can drive it directly.
    /// </summary>
    public sealed class DialogueSession
    {
        readonly Story story;
        List<DialogueChoice> choicesCache;

        public DialogueSession(Story story)
        {
            this.story = story ?? throw new ArgumentNullException(nameof(story));
        }

        /// <summary>Creates a session from the compiled Ink JSON (the .json the Ink compiler writes).</summary>
        public static DialogueSession FromCompiledJson(string compiledJson)
        {
            if (string.IsNullOrEmpty(compiledJson)) throw new ArgumentException("Compiled story JSON is empty.", nameof(compiledJson));
            return new DialogueSession(new Story(compiledJson));
        }

        /// <summary>The underlying Ink story, for variables and external functions.</summary>
        public Story Story => story;

        public bool CanContinue => story.canContinue;
        public bool HasChoices => !story.canContinue && story.currentChoices.Count > 0;
        public bool IsEnded => !story.canContinue && story.currentChoices.Count == 0;

        /// <summary>Raised after every <see cref="Continue"/>, including empty lines.</summary>
        public event Action<DialogueLine> LineReady;

        /// <summary>Produces the next line. Throws when the story cannot continue.</summary>
        public DialogueLine Continue()
        {
            if (!story.canContinue) throw new InvalidOperationException("The story cannot continue: it is waiting for a choice or has ended.");
            string text = story.Continue();
            choicesCache = null;
            var line = new DialogueLine(text.TrimEnd('\n', '\r'), story.currentTags);
            LineReady?.Invoke(line);
            return line;
        }

        /// <summary>Continues past empty lines; returns null if the story stops before any text.</summary>
        public DialogueLine ContinueToText()
        {
            while (story.canContinue)
            {
                var line = Continue();
                if (!line.IsEmpty) return line;
            }
            return null;
        }

        public IReadOnlyList<DialogueChoice> Choices
        {
            get
            {
                if (choicesCache != null) return choicesCache;
                var list = new List<DialogueChoice>(story.currentChoices.Count);
                foreach (var c in story.currentChoices) list.Add(new DialogueChoice(c.index, c.text, c.tags));
                choicesCache = list;
                return list;
            }
        }

        public void Choose(int index)
        {
            if (story.canContinue) throw new InvalidOperationException("Continue the story to its choices before choosing.");
            if (index < 0 || index >= story.currentChoices.Count)
                throw new ArgumentOutOfRangeException(nameof(index), index, $"The story offers {story.currentChoices.Count} choice(s).");
            story.ChooseChoiceIndex(index);
            choicesCache = null;
        }

        public void ChooseByKey(string key)
        {
            foreach (var c in Choices)
            {
                if (c.Key == key) { Choose(c.Index); return; }
            }
            throw new ArgumentException($"No current choice has the key '{key}'.", nameof(key));
        }

        /// <summary>Serialized story state, for save games and for branching in tests.</summary>
        public string SaveState() => story.state.ToJson();

        public void LoadState(string stateJson)
        {
            story.state.LoadJson(stateJson);
            choicesCache = null;
        }

        public void Reset()
        {
            story.ResetState();
            choicesCache = null;
        }
    }
}
