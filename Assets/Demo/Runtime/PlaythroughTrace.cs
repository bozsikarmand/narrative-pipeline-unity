using System;
using System.Linq;
using System.Text.RegularExpressions;
using NarrativePipeline;
using UnityEngine;
using UnityEngine.EventSystems;

namespace NarrativePipelineDemo
{
    /// <summary>
    /// Writes what the reader sees to the log, one JSON line per change, so a browser test can play the WebGL build
    /// with the keyboard and check it. Off unless asked for: <c>?trace</c> in the page URL, or <c>-trace</c> on the
    /// command line of a desktop player. The browser shows the log in its console.
    /// </summary>
    public sealed class PlaythroughTrace : MonoBehaviour
    {
        public const string Prefix = "[trace] ";

        [Serializable]
        sealed class State
        {
            public string mode;      // menu, typing (a line being typed out), line, choices, end or settings
            public string locale;    // the reader's language setting
            public string table;     // the language of the dialogue table in use
            public string key;       // line key on screen
            public string text;      // text on screen, as shown
            public string ending;    // the ending: on its last line and on the end screen
            public string[] choices; // keys of the choices on screen
            public string[] buttons; // labels of the buttons on screen
            public string[] stories; // story ids in menu order, on the story menu
            public int selectedButton = -1;
            public string selected;  // name of the selected control
        }

        DialoguePresenter presenter;
        string lastEnding;
        string last;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartIfRequested()
        {
            if (!Requested()) return;
            var go = new GameObject(nameof(PlaythroughTrace));
            DontDestroyOnLoad(go);
            go.AddComponent<PlaythroughTrace>();
            Debug.Log(Prefix + "{\"mode\":\"started\"}");
        }

        static bool Requested() =>
            Regex.IsMatch(Application.absoluteURL ?? string.Empty, @"[?&]trace(=|&|#|$)")
            || Environment.GetCommandLineArgs().Contains("-trace");

        void LateUpdate()
        {
            if (!presenter) presenter = FindAnyObjectByType<DialoguePresenter>();
            if (!presenter) return;
            if (presenter.CurrentLine != null) lastEnding = presenter.CurrentLine.Tags.Get(StoryExplorer.EndingTag);

            var state = Read();
            if (state == null) return;
            string json = JsonUtility.ToJson(state);
            if (json == last) return;
            last = json;
            Debug.Log(Prefix + json);
        }

        /// <summary>The screen as the reader sees it, or null between screens.</summary>
        State Read()
        {
            string mode =
                presenter.IsMenuOpen ? "settings" :
                presenter.IsShowingStoryMenu ? "menu" :
                presenter.HasEnded ? "end" :
                presenter.IsShowingChoices ? "choices" :
                presenter.CurrentLine != null ? (presenter.IsRevealing ? "typing" : "line") : null;
            if (mode == null) return null;

            var view = presenter.View;
            var shown = view.ChoiceButtons.Where(b => b && b.gameObject.activeInHierarchy).ToList();
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            return new State
            {
                mode = mode,
                locale = presenter.Settings?.locale,
                table = (presenter.Localizer as StringTableLineLocalizer)?.Table?.LocaleIdentifier.Code,
                key = mode == "typing" || mode == "line" || mode == "choices" ? presenter.CurrentLine?.Key : null,
                text = mode == "line" || mode == "choices" ? view.BodyText.text : null, // typing: not yet complete
                ending = mode == "end" || mode == "line" || mode == "choices" ? lastEnding : null,
                choices = presenter.VisibleChoices.Select(c => c.Key).ToArray(),
                buttons = shown.Select(b => b.GetComponentInChildren<TMPro.TMP_Text>()?.text).ToArray(),
                selectedButton = shown.FindIndex(b => b.gameObject == selected),
                selected = selected ? selected.name : null,
                stories = mode == "menu" ? presenter.Stories.Select(s => s.Id).ToArray() : null,
            };
        }
    }
}
