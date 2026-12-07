using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NarrativePipeline
{
    /// <summary>
    /// Shows a <see cref="DialogueRunner"/>'s story in a <see cref="DialogueBoxView"/> and applies the reader's settings.
    /// Input: Space / Enter / gamepad A / click to continue (first press finishes the typewriter), arrows or d-pad and
    /// Enter / A to pick a choice, number keys 1–9 as shortcuts, Esc / Start for the settings menu.
    /// With two or more <see cref="Stories"/>, a story menu opens first, in the dialogue box: the titles are its choices,
    /// so it is operated exactly like a choice. The end screen then also offers the menu again.
    /// </summary>
    [AddComponentMenu("Narrative Pipeline/Dialogue Presenter")]
    public sealed class DialoguePresenter : MonoBehaviour
    {
        [SerializeField] DialogueRunner runner;
        [SerializeField] DialogueBoxView view;
        [SerializeField] SettingsMenuView settingsMenu;
        [Tooltip("Optional on-screen button that opens the settings menu (for mouse and touch).")]
        [SerializeField] Button menuButton;
        [Tooltip("Load and save the reader settings in PlayerPrefs.")]
        [SerializeField] bool persistSettings = true;
        [Tooltip("Stories to choose from. With two or more, a story menu opens first (turn off the runner's Start Automatically).")]
        [SerializeField] List<StoryOption> stories = new List<StoryOption>();

        readonly TextReveal reveal = new TextReveal();
        InputAction advanceAction, menuAction, numberAction;
        ILineLocalizer localizer = SourceTextLocalizer.Instance;
        DialogueLine line;
        IReadOnlyList<DialogueChoice> choices;
        bool choicesVisible;
        // Set when choices appear while a continue key is still held: that press must not also pick a choice
        // (gamepad A and Enter are the UI submit button too).
        bool waitForRelease;
        int blockedFrame = -1;

        public ReaderSettings Settings { get; private set; }
        public IReadOnlyList<LocaleOption> Locales { get; set; } = Array.Empty<LocaleOption>();
        public DialogueBoxView View => view;
        public SettingsMenuView SettingsMenu => settingsMenu;
        public DialogueRunner Runner => runner;
        public TMPro.TMP_Text MenuButtonLabel => menuButton ? menuButton.GetComponentInChildren<TMPro.TMP_Text>(true) : null;

        public bool IsRevealing => reveal.IsRevealing;
        public bool IsShowingChoices => choices != null && choicesVisible;
        public bool HasEnded { get; private set; }
        /// <summary>The story menu is on screen: <see cref="ChooseVisible"/> starts the story at that position.</summary>
        public bool IsShowingStoryMenu { get; private set; }
        /// <summary>True with two or more playable stories.</summary>
        public bool HasStoryMenu => Playable.Count >= 2;
        /// <summary>The stories in menu order (those with a compiled story).</summary>
        public IReadOnlyList<StoryOption> Stories => Playable;

        List<StoryOption> Playable => stories == null ? new List<StoryOption>() : stories.Where(s => s != null && s.CompiledStory).ToList();

        /// <summary>Sets the stories of the menu (the demo builder and tests).</summary>
        public void SetStories(IEnumerable<StoryOption> options) => stories = options?.ToList() ?? new List<StoryOption>();

        /// <summary>A story's title in the current language.</summary>
        public string StoryTitle(StoryOption story) => uiText(NarrativePipeline.UiText.StoryTitleKey(story.Id), story.Title);
        public bool IsMenuOpen => settingsMenu != null && settingsMenu.IsOpen;
        public DialogueLine CurrentLine => line;
        /// <summary>The choices on screen, in display order (empty when none are shown).</summary>
        public IReadOnlyList<DialogueChoice> VisibleChoices => IsShowingChoices ? choices : (IReadOnlyList<DialogueChoice>)Array.Empty<DialogueChoice>();

        /// <summary>UI text lookup (key, English fallback): menu texts, speaker names, the end screen.</summary>
        public Func<string, string, string> UiText
        {
            get => uiText;
            set { uiText = value ?? ((k, f) => f); Render(animate: false); }
        }
        Func<string, string, string> uiText = (key, fallback) => fallback;

        string Ui(string key) => uiText(key, NarrativePipeline.UiText.Default(key));

        /// <summary>Display name for a <c>#speaker:</c> id, or null for the narrator.</summary>
        public string SpeakerName(string speakerId)
        {
            string fallback = NarrativePipeline.UiText.DefaultSpeakerName(speakerId);
            return fallback == null ? null : uiText(NarrativePipeline.UiText.SpeakerKey(speakerId), fallback);
        }

        /// <summary>Raised when the reader picks another language in the settings menu.</summary>
        public event Action<string> LocaleRequested;
        public event Action StoryEnded;

        /// <summary>Text source; setting it redraws the current line in the new language.</summary>
        public ILineLocalizer Localizer
        {
            get => localizer;
            set { localizer = value ?? SourceTextLocalizer.Instance; Render(animate: false); }
        }

        public void Configure(DialogueRunner dialogueRunner, DialogueBoxView dialogueView, SettingsMenuView menu, Button openMenuButton, bool persist)
        {
            bool active = isActiveAndEnabled;
            if (active) OnDisable();
            runner = dialogueRunner; view = dialogueView; settingsMenu = menu; menuButton = openMenuButton; persistSettings = persist;
            if (!persist) Settings = new ReaderSettings();
            if (active) OnEnable();
        }

        void Start()
        {
            if (HasStoryMenu && (runner == null || runner.Session == null)) ShowStoryMenu();
        }

        void Awake()
        {
            Settings = persistSettings ? ReaderSettings.Load() : new ReaderSettings();

            advanceAction = new InputAction("Advance", InputActionType.Button);
            advanceAction.AddBinding("<Keyboard>/space");
            advanceAction.AddBinding("<Keyboard>/enter");
            advanceAction.AddBinding("<Keyboard>/numpadEnter");
            advanceAction.AddBinding("<Gamepad>/buttonSouth");
            advanceAction.performed += _ => Submit();

            menuAction = new InputAction("Menu", InputActionType.Button);
            menuAction.AddBinding("<Keyboard>/escape");
            menuAction.AddBinding("<Gamepad>/start");
            menuAction.performed += _ => ToggleMenu();

            numberAction = new InputAction("Choice number", InputActionType.Button);
            for (int i = 1; i <= 9; i++) numberAction.AddBinding($"<Keyboard>/{i}").WithName(i.ToString());
            numberAction.performed += ctx =>
            {
                if (ctx.control is UnityEngine.InputSystem.Controls.KeyControl key) ChooseVisible(key.keyCode - UnityEngine.InputSystem.Key.Digit1);
            };
        }

        void OnEnable()
        {
            if (Settings == null) Settings = new ReaderSettings();
            if (runner)
            {
                runner.LineShown += OnLine;
                runner.ChoicesShown += OnChoices;
                runner.Ended += OnEnded;
            }
            if (settingsMenu)
            {
                settingsMenu.Changed += OnSettingsChanged;
                settingsMenu.Closed += OnMenuClosed;
            }
            if (menuButton) menuButton.onClick.AddListener(OpenMenu);
            advanceAction?.Enable(); menuAction?.Enable(); numberAction?.Enable();
            ApplySettings();
        }

        void OnDisable()
        {
            if (runner)
            {
                runner.LineShown -= OnLine;
                runner.ChoicesShown -= OnChoices;
                runner.Ended -= OnEnded;
            }
            if (settingsMenu)
            {
                settingsMenu.Changed -= OnSettingsChanged;
                settingsMenu.Closed -= OnMenuClosed;
            }
            if (menuButton) menuButton.onClick.RemoveListener(OpenMenu);
            advanceAction?.Disable(); menuAction?.Disable(); numberAction?.Disable();
        }

        void OnDestroy()
        {
            advanceAction?.Dispose(); menuAction?.Dispose(); numberAction?.Dispose();
        }

        void Update()
        {
            if (IsMenuOpen) return;
            if (waitForRelease && (advanceAction == null || !advanceAction.IsPressed())) waitForRelease = false;
            reveal.Tick(Time.unscaledDeltaTime);
            if (!reveal.IsRevealing && choices != null && !choicesVisible) ShowChoices();
        }

        /// <summary>Continue: finishes the typewriter, or shows the next line. Ignored while choices or the menu are up.</summary>
        public void Submit()
        {
            if (Time.frameCount == blockedFrame || IsMenuOpen || IsShowingStoryMenu || runner == null || runner.Session == null) return;
            if (reveal.IsRevealing)
            {
                reveal.Complete();
                if (choices != null) ShowChoices();
                return;
            }
            if (choices != null || HasEnded) return;
            runner.Advance();
        }

        /// <summary>Picks the n-th visible choice (0-based).</summary>
        public void ChooseVisible(int index)
        {
            if (IsShowingStoryMenu) { StartStoryAt(index); return; }
            if (IsMenuOpen || !IsShowingChoices || waitForRelease || index < 0 || index >= choices.Count) return;
            // The key or button press that chose must not also continue the next line in the same frame.
            blockedFrame = Time.frameCount;
            var chosen = choices[index];
            choices = null;
            choicesVisible = false;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            runner.Choose(chosen.Index);
        }

        public void ToggleMenu()
        {
            if (IsMenuOpen) settingsMenu.Close();
            else OpenMenu();
        }

        public void OpenMenu()
        {
            if (settingsMenu == null || IsMenuOpen || Time.frameCount == blockedFrame) return;
            settingsMenu.Open(Settings, view ? view.TextScaleSteps : null, Locales);
        }

        void OnMenuClosed()
        {
            blockedFrame = Time.frameCount;
            // A language change redraws the buttons while the menu is open, so the button that had the focus is gone
            // and the menu cannot give it back. Without this, the keyboard has nothing to act on (story menu, end screen).
            var es = EventSystem.current;
            if (es == null || view == null || (es.currentSelectedGameObject && es.currentSelectedGameObject.activeInHierarchy)) return;
            var first = view.ChoiceButtons.FirstOrDefault(b => b && b.gameObject.activeInHierarchy);
            if (first) es.SetSelectedGameObject(first.gameObject);
        }

        void OnSettingsChanged(ReaderSettings changed)
        {
            string previousLocale = Settings.locale;
            Settings = changed.Clone();
            ApplySettings();
            if (persistSettings) Settings.Save();
            if (Settings.locale != previousLocale && !string.IsNullOrEmpty(Settings.locale)) LocaleRequested?.Invoke(Settings.locale);
        }

        void ApplySettings()
        {
            if (view)
            {
                var steps = view.TextScaleSteps;
                float scale = steps != null && steps.Length > 0 ? steps[Mathf.Clamp(Settings.textScaleIndex, 0, steps.Length - 1)] : 1f;
                view.ApplyTextScale(scale);
                view.SetHighContrast(Settings.highContrast);
                if (settingsMenu)
                {
                    settingsMenu.ApplyTheme(view.CurrentTheme);
                    settingsMenu.ApplyTextScale(scale, view.ChoiceFontSize);
                }
                if (menuButton)
                {
                    var t = view.CurrentTheme;
                    if (menuButton.targetGraphic) menuButton.targetGraphic.color = t.choice;
                    foreach (var label in menuButton.GetComponentsInChildren<TMPro.TMP_Text>(true)) label.color = t.choiceText;
                    var frame = menuButton.GetComponent<SelectionOutline>();
                    if (frame) frame.Color = t.focus;
                }
            }
            if (Settings.InstantText) reveal.Complete();
            if (settingsMenu && settingsMenu.IsOpen) settingsMenu.Refresh();
        }

        void OnLine(DialogueLine shown)
        {
            line = shown;
            HasEnded = false;
            IsShowingStoryMenu = false;
            // When the line is the last before a choice, the choices appear as soon as it is fully shown.
            var session = runner.Session;
            choices = session != null && session.HasChoices ? session.Choices.ToList() : null;
            choicesVisible = false;
            Render(animate: true);
        }

        void OnChoices(IReadOnlyList<DialogueChoice> offered)
        {
            choices = offered.ToList();
            choicesVisible = false;
            Render(animate: false);
        }

        void OnEnded()
        {
            HasEnded = true;
            line = null;
            choices = null;
            choicesVisible = false;
            waitForRelease = advanceAction != null && advanceAction.IsPressed();
            Render(animate: false);
            StoryEnded?.Invoke();
        }

        /// <summary>Starts the story again (the end screen's button).</summary>
        public void Restart()
        {
            if (IsMenuOpen || waitForRelease || runner == null || runner.Session == null) return;
            blockedFrame = Time.frameCount;
            HasEnded = false;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            runner.Restart();
        }

        /// <summary>Shows the story menu (at start, and from the end screen's second button).</summary>
        public void ShowStoryMenu()
        {
            // From the end screen, the key that ended the story must be released first (as for Play again).
            if (IsMenuOpen || !HasStoryMenu || (HasEnded && waitForRelease)) return;
            blockedFrame = Time.frameCount;
            IsShowingStoryMenu = true;
            HasEnded = false;
            line = null;
            choices = null;
            choicesVisible = false;
            reveal.Complete();
            waitForRelease = advanceAction != null && advanceAction.IsPressed();
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            Render(animate: false);
        }

        /// <summary>Starts the story at <paramref name="index"/> of <see cref="Stories"/> and shows its first line.</summary>
        public void StartStoryAt(int index)
        {
            var playable = Playable;
            if (!IsShowingStoryMenu || IsMenuOpen || waitForRelease || runner == null || index < 0 || index >= playable.Count) return;
            blockedFrame = Time.frameCount;
            IsShowingStoryMenu = false;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            runner.CompiledStory = playable[index].CompiledStory;
            runner.StartStory(playable[index].CompiledStory.text);
            runner.Advance();
        }

        void ShowChoices()
        {
            choicesVisible = true;
            waitForRelease = advanceAction != null && advanceAction.IsPressed();
            Render(animate: false);
        }

        void Render(bool animate)
        {
            if (view == null) return;
            if (IsShowingStoryMenu)
            {
                var titles = Playable.Select(StoryTitle).ToList();
                var items = view.Show(null, Ui("story.choose"), titles);
                for (int i = 0; i < items.Count; i++)
                {
                    int index = i;
                    items[i].onClick.AddListener(() => StartStoryAt(index));
                }
                if (items.Count > 0 && EventSystem.current && !IsMenuOpen) EventSystem.current.SetSelectedGameObject(items[0].gameObject);
                return;
            }
            if (HasEnded)
            {
                var labels = HasStoryMenu ? new[] { Ui("story.restart"), Ui("story.menu") } : new[] { Ui("story.restart") };
                var end = view.Show(null, Ui("story.end"), labels);
                if (end.Count > 0)
                {
                    end[0].onClick.AddListener(Restart);
                    if (end.Count > 1) end[1].onClick.AddListener(ShowStoryMenu);
                    if (EventSystem.current && !IsMenuOpen) EventSystem.current.SetSelectedGameObject(end[0].gameObject);
                }
                return;
            }
            string body = line != null ? localizer.Localize(line) : string.Empty;
            var choiceTexts = choicesVisible && choices != null ? choices.Select(c => localizer.Localize(c)).ToList() : null;
            var buttons = view.Show(SpeakerName(line?.Speaker), body, choiceTexts);
            if (animate) reveal.Begin(view.BodyText, Settings.CharactersPerSecond);
            else if (!reveal.IsRevealing && view.BodyText) view.BodyText.maxVisibleCharacters = int.MaxValue;
            if (choiceTexts == null) return;
            for (int i = 0; i < buttons.Count; i++)
            {
                int index = i;
                buttons[i].onClick.AddListener(() => ChooseVisible(index));
            }
            if (buttons.Count > 0 && EventSystem.current && !IsMenuOpen) EventSystem.current.SetSelectedGameObject(buttons[0].gameObject);
        }
    }
}
