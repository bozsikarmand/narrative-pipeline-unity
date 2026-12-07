using System;
using System.Collections.Generic;
using UnityEngine;

namespace NarrativePipeline
{
    /// <summary>
    /// Scene component that runs a compiled Ink story and raises events for the UI:
    /// call <see cref="Advance"/> to move on, <see cref="Choose"/> to pick a choice.
    /// </summary>
    [AddComponentMenu("Narrative Pipeline/Dialogue Runner")]
    public sealed class DialogueRunner : MonoBehaviour
    {
        [Tooltip("Compiled Ink story (.json written by the Ink compiler).")]
        [SerializeField] TextAsset compiledStory;

        [Tooltip("Start the story and show its first line in Start().")]
        [SerializeField] bool startAutomatically = true;

        public DialogueSession Session { get; private set; }

        public event Action<DialogueLine> LineShown;
        public event Action<IReadOnlyList<DialogueChoice>> ChoicesShown;
        public event Action Ended;

        public TextAsset CompiledStory
        {
            get => compiledStory;
            set => compiledStory = value;
        }

        /// <summary>Start the story in <c>Start()</c>. Off when a story menu chooses what to play.</summary>
        public bool StartAutomatically
        {
            get => startAutomatically;
            set => startAutomatically = value;
        }

        void Start()
        {
            if (startAutomatically && compiledStory != null && Session == null)
            {
                StartStory(compiledStory.text);
                Advance();
            }
        }

        /// <summary>Starts (or restarts) the story from compiled JSON. Call <see cref="Advance"/> to show the first line.</summary>
        public void StartStory(string compiledJson)
        {
            Session = DialogueSession.FromCompiledJson(compiledJson);
            startedJson = compiledJson;
        }

        string startedJson;

        /// <summary>Starts the current story again from the beginning and shows its first line.</summary>
        public void Restart()
        {
            if (startedJson == null) throw new InvalidOperationException("StartStory has not been called.");
            StartStory(startedJson);
            Advance();
        }

        /// <summary>Shows the next line with text, or the choices, or ends.</summary>
        public void Advance()
        {
            if (Session == null) throw new InvalidOperationException("StartStory has not been called.");
            var line = Session.ContinueToText();
            if (line != null) { LineShown?.Invoke(line); return; }
            if (Session.HasChoices) { ChoicesShown?.Invoke(Session.Choices); return; }
            Ended?.Invoke();
        }

        public void Choose(int index)
        {
            if (Session == null) throw new InvalidOperationException("StartStory has not been called.");
            Session.Choose(index);
            Advance();
        }
    }
}
