using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.TestTools;

namespace NarrativePipeline.Tests
{
    /// <summary>Plays a story start to end with a virtual keyboard only, through the default UI.</summary>
    public class KeyboardPlaythroughTests : InputTestFixture
    {
        const string Story = @"-> intro
== intro ==
You wake up. #id:intro_001 #speaker:narrator
* [Get up #id:intro_002] -> up
* [Sleep in #id:intro_003] -> sleep
== up ==
You stand by the window. #id:up_001
-> END
== sleep ==
You sleep until noon. #id:sleep_001
Nobody minds. #id:sleep_002
-> END
";

        Keyboard keyboard;
        DefaultDialogueUI.Parts ui;
        DialogueRunner runner;
        DialoguePresenter presenter;
        readonly List<GameObject> created = new List<GameObject>();

        public override void Setup()
        {
            base.Setup();
            var font = TMP_Settings.defaultFontAsset;
            if (font == null) Assert.Ignore("TMP Essential Resources are not imported in this project.");
            keyboard = InputSystem.AddDevice<Keyboard>();

            var canvas = DefaultDialogueUI.CreateCanvas();
            created.Add(canvas.gameObject);
            created.Add(Object.FindAnyObjectByType<EventSystem>().gameObject);
            ui = DefaultDialogueUI.Build(canvas, font);

            var go = new GameObject("Dialogue", typeof(DialogueRunner), typeof(DialoguePresenter));
            created.Add(go);
            runner = go.GetComponent<DialogueRunner>();
            presenter = go.GetComponent<DialoguePresenter>();
            presenter.Configure(runner, ui.Box, ui.Menu, ui.MenuButton, persist: false);
            ui.Connect(presenter);

            var errors = new List<string>();
            var story = new Ink.Compiler(Story, new Ink.Compiler.Options
            {
                errorHandler = (m, t) => { if (t == Ink.ErrorType.Error) errors.Add(m); },
            }).Compile();
            Assert.That(errors, Is.Empty);
            storyJson = story.ToJson();
        }

        string storyJson;

        /// <summary>Starts the story inside the test: frames may pass between SetUp and the test body.</summary>
        void StartStory()
        {
            runner.StartStory(storyJson);
            runner.Advance();
        }

        public override void TearDown()
        {
            foreach (var go in created) if (go) Object.DestroyImmediate(go);
            created.Clear();
            base.TearDown();
        }

        IEnumerator Tap(ButtonControl key)
        {
            Press(key);
            yield return null;
            Release(key);
            yield return null;
        }

        GameObject Selected => EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;

        [UnityTest]
        public IEnumerator ArrowsAndEnterPickTheSecondChoice()
        {
            StartStory();
            // Checked before the first frame: a batchmode frame can be long enough to type the whole short line.
            Assert.AreEqual("intro_001", presenter.CurrentLine.Key);
            Assert.IsTrue(presenter.IsRevealing, "normal text speed types the line out");
            yield return null;

            yield return Tap(keyboard.spaceKey);
            Assert.IsFalse(presenter.IsRevealing, "the first press finishes the line");
            Assert.IsTrue(presenter.IsShowingChoices);
            Assert.AreEqual(ui.Box.ChoiceButtons[0].gameObject, Selected, "the first choice has focus");

            yield return Tap(keyboard.downArrowKey);
            Assert.AreEqual(ui.Box.ChoiceButtons[1].gameObject, Selected);

            yield return Tap(keyboard.enterKey);
            Assert.AreEqual("sleep_001", presenter.CurrentLine.Key, "Enter chooses once and does not also skip the next line");

            yield return Tap(keyboard.spaceKey); // finish typing
            yield return Tap(keyboard.spaceKey);
            Assert.AreEqual("sleep_002", presenter.CurrentLine.Key);
            yield return Tap(keyboard.spaceKey);
            yield return Tap(keyboard.spaceKey);
            Assert.IsTrue(presenter.HasEnded);
            Assert.AreEqual(UiText.Default("story.end"), ui.Box.BodyText.text);
            Assert.AreEqual(ui.Box.ChoiceButtons[0].gameObject, Selected, $"the end screen's Play again button has focus (buttons {ui.Box.ChoiceButtons.Count}: {string.Join(",", System.Linq.Enumerable.Select(ui.Box.ChoiceButtons, b => b.gameObject.GetHashCode() + ":" + b.GetComponentInChildren<TMPro.TMP_Text>().text))}; selected {(Selected ? Selected.GetHashCode() + ":" + Selected.GetComponentInChildren<TMPro.TMP_Text>().text + " active " + Selected.activeInHierarchy : "none")})");

            yield return Tap(keyboard.enterKey);
            Assert.IsFalse(presenter.HasEnded);
            Assert.AreEqual("intro_001", presenter.CurrentLine.Key, "Play again starts from the beginning");
        }

        [UnityTest]
        public IEnumerator NumberKeyChoosesAndTheMenuIsKeyboardOperable()
        {
            StartStory();
            yield return Tap(keyboard.spaceKey);
            yield return Tap(keyboard.digit1Key);
            Assert.AreEqual("up_001", presenter.CurrentLine.Key);

            yield return Tap(keyboard.escapeKey);
            Assert.IsTrue(presenter.IsMenuOpen);
            Assert.AreEqual(ui.Menu.Speed.gameObject, Selected);

            yield return Tap(keyboard.rightArrowKey); // speed: Normal -> Fast
            Assert.AreEqual(2, presenter.Settings.textSpeedIndex);
            yield return Tap(keyboard.downArrowKey);
            yield return Tap(keyboard.rightArrowKey); // size: 100% -> 125%
            Assert.AreEqual(1, presenter.Settings.textScaleIndex);
            Assert.AreEqual(DefaultDialogueUI.BodySize * 1.25f, ui.Box.BodyText.fontSize, 0.01f);
            yield return Tap(keyboard.downArrowKey);
            yield return Tap(keyboard.enterKey); // high contrast on
            Assert.IsTrue(presenter.Settings.highContrast);
            Assert.AreEqual(Color.white, ui.Box.BodyText.color);

            yield return Tap(keyboard.escapeKey);
            Assert.IsFalse(presenter.IsMenuOpen);
            Assert.AreEqual("up_001", presenter.CurrentLine.Key, "closing the menu does not advance");

            yield return Tap(keyboard.spaceKey);
            yield return Tap(keyboard.spaceKey);
            Assert.IsTrue(presenter.HasEnded);
        }

        [UnityTest]
        public IEnumerator GamepadAloneCanPlayAndOpenTheMenu()
        {
            var pad = InputSystem.AddDevice<Gamepad>();
            StartStory();
            yield return Tap(pad.buttonSouth); // finish typing
            Assert.IsTrue(presenter.IsShowingChoices);
            yield return Tap(pad.dpad.down);
            yield return Tap(pad.buttonSouth);
            Assert.AreEqual("sleep_001", presenter.CurrentLine.Key);

            yield return Tap(pad.startButton);
            Assert.IsTrue(presenter.IsMenuOpen);
            yield return Tap(pad.dpad.right);
            Assert.AreEqual(2, presenter.Settings.textSpeedIndex);
            yield return Tap(pad.startButton);
            Assert.IsFalse(presenter.IsMenuOpen);

            for (int i = 0; i < 4 && !presenter.HasEnded; i++) yield return Tap(pad.buttonSouth);
            Assert.IsTrue(presenter.HasEnded);
        }

        [UnityTest]
        public IEnumerator InstantTextShowsTheWholeLineAtOnce()
        {
            StartStory();
            yield return Tap(keyboard.escapeKey);
            yield return Tap(keyboard.leftArrowKey); // Normal -> Slow
            yield return Tap(keyboard.leftArrowKey); // Slow -> Instant (wraps)
            Assert.IsTrue(presenter.Settings.InstantText);
            yield return Tap(keyboard.escapeKey);
            yield return Tap(keyboard.spaceKey);     // finishes the first line (it started typing before the change)
            yield return Tap(keyboard.digit2Key);
            Assert.AreEqual("sleep_001", presenter.CurrentLine.Key);
            Assert.IsFalse(presenter.IsRevealing);
            yield return Tap(keyboard.spaceKey);
            Assert.AreEqual("sleep_002", presenter.CurrentLine.Key, "with instant text one press shows the next line");
        }

        const string SecondStory = @"# title: The Other Story
-> other
== other ==
Another morning. #id:other_001
-> END
";

        string Compile(string source)
        {
            var errors = new List<string>();
            var story = new Ink.Compiler(source, new Ink.Compiler.Options
            {
                errorHandler = (m, t) => { if (t == Ink.ErrorType.Error) errors.Add(m); },
            }).Compile();
            Assert.That(errors, Is.Empty);
            return story.ToJson();
        }

        [UnityTest]
        public IEnumerator TheStoryMenuPicksAStoryAndTheEndScreenReturnsToIt()
        {
            var first = new TextAsset(storyJson);
            var second = new TextAsset(Compile(SecondStory));
            presenter.SetStories(new[] { new StoryOption("first", first), new StoryOption("other", second) });
            Assert.IsTrue(presenter.HasStoryMenu);
            presenter.ShowStoryMenu();
            yield return null;

            Assert.IsTrue(presenter.IsShowingStoryMenu);
            Assert.AreEqual(UiText.Default("story.choose"), ui.Box.BodyText.text);
            Assert.AreEqual("first", presenter.StoryTitle(presenter.Stories[0]), "a story without a title tag is listed by its id");
            Assert.AreEqual("The Other Story", ui.Box.ChoiceButtons[1].GetComponentInChildren<TMP_Text>().text, "the title tag names the story");
            Assert.AreEqual(ui.Box.ChoiceButtons[0].gameObject, Selected, "the first story has focus");

            yield return Tap(keyboard.spaceKey);
            Assert.IsTrue(presenter.IsShowingStoryMenu, "Space does not leave the menu");

            yield return Tap(keyboard.downArrowKey);
            yield return Tap(keyboard.enterKey);
            Assert.IsFalse(presenter.IsShowingStoryMenu);
            Assert.AreSame(second, runner.CompiledStory);
            Assert.AreEqual("other_001", presenter.CurrentLine.Key, "Enter starts the story once and does not skip its first line");

            yield return Tap(keyboard.spaceKey);
            yield return Tap(keyboard.spaceKey);
            Assert.IsTrue(presenter.HasEnded);
            Assert.AreEqual(2, ui.Box.ChoiceButtons.Count, "the end screen offers Play again and Choose another story");
            Assert.AreEqual(UiText.Default("story.menu"), ui.Box.ChoiceButtons[1].GetComponentInChildren<TMP_Text>().text);

            yield return Tap(keyboard.downArrowKey);
            yield return Tap(keyboard.enterKey);
            Assert.IsTrue(presenter.IsShowingStoryMenu, "the second button returns to the menu");

            yield return Tap(keyboard.digit1Key);
            Assert.AreSame(first, runner.CompiledStory, "a number key picks a story");
            Assert.AreEqual("intro_001", presenter.CurrentLine.Key);
        }

        [UnityTest]
        public IEnumerator AfterALanguageChangeInTheSettingsTheStoryMenuKeepsTheKeyboardFocus()
        {
            presenter.SetStories(new[] { new StoryOption("first", new TextAsset(storyJson)), new StoryOption("other", new TextAsset(Compile(SecondStory))) });
            presenter.ShowStoryMenu();
            yield return null;

            yield return Tap(keyboard.escapeKey);
            Assert.IsTrue(presenter.IsMenuOpen);
            presenter.UiText = (key, fallback) => fallback; // what a language change does: the box's buttons are redrawn
            yield return Tap(keyboard.escapeKey);
            Assert.IsFalse(presenter.IsMenuOpen);
            Assert.AreEqual(ui.Box.ChoiceButtons[0].gameObject, Selected, "the first story has the focus again");

            yield return Tap(keyboard.enterKey);
            Assert.IsFalse(presenter.IsShowingStoryMenu, "Enter starts the focused story");
        }
    }
}
