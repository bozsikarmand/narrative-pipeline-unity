using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NarrativePipeline;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NarrativePipelineDemo.Tests
{
    /// <summary>The real Boot scene, played with a virtual keyboard only: every ending of every story, through the story menu, in English and then in Hungarian.</summary>
    public class BootScenePlaythroughTests : InputTestFixture
    {
        Keyboard keyboard;
        DialoguePresenter presenter;

        public override void Setup()
        {
            base.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            PlayerPrefs.DeleteKey(ReaderSettings.PrefsKey);
        }

        /// <summary>The scene is loaded additively and unloaded here, so it cannot interfere with other tests.</summary>
        [UnityTearDown]
        public IEnumerator UnloadBootScene()
        {
            var scene = SceneManager.GetSceneByName("Boot");
            if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
        }

        public override void TearDown()
        {
            PlayerPrefs.DeleteKey(ReaderSettings.PrefsKey);
            base.TearDown();
        }

        IEnumerator Tap(ButtonControl key)
        {
            Press(key);
            yield return null;
            Release(key);
            yield return null;
        }

        /// <summary>Continues until choices are shown or the story ends.</summary>
        IEnumerator ContinueToChoicesOrEnd(System.Action<DialogueLine> onLine = null)
        {
            DialogueLine seen = null;
            for (int guard = 0; guard < 500 && !presenter.IsShowingChoices && !presenter.HasEnded; guard++)
            {
                if (presenter.CurrentLine != null && presenter.CurrentLine != seen) { seen = presenter.CurrentLine; onLine?.Invoke(seen); }
                yield return Tap(keyboard.spaceKey);
            }
            Assert.IsTrue(presenter.IsShowingChoices || presenter.HasEnded, "stuck: neither choices nor the end after 500 presses");
        }

        /// <summary>Waits up to ten seconds of real time: a frame count is too short in a fast batchmode run.</summary>
        static IEnumerator WaitFor(System.Func<bool> condition)
        {
            float until = Time.realtimeSinceStartup + 10f;
            while (!condition() && Time.realtimeSinceStartup < until) yield return null;
        }

        /// <summary>Focuses the button at <paramref name="index"/> with the arrow keys and presses Enter.</summary>
        IEnumerator Pick(int index)
        {
            for (int i = 0; i < index; i++) yield return Tap(keyboard.downArrowKey);
            Assert.AreEqual(presenter.View.ChoiceButtons[index].gameObject, EventSystem.current.currentSelectedGameObject);
            yield return Tap(keyboard.enterKey);
        }

        /// <summary>Plays one path of choice keys with arrows and Enter.</summary>
        IEnumerator PlayPath(string path, System.Action<DialogueLine> onLine = null)
        {
            var steps = path.Length == 0 ? new string[0] : path.Split(new[] { " > " }, System.StringSplitOptions.None);
            foreach (var key in steps)
            {
                yield return ContinueToChoicesOrEnd(onLine);
                var visible = presenter.VisibleChoices.Select(c => c.Key).ToList();
                int index = visible.IndexOf(key);
                Assert.GreaterOrEqual(index, 0, $"choice {key} is not on screen (shown: {string.Join(", ", visible)})");
                yield return Pick(index);
            }
            yield return ContinueToChoicesOrEnd(onLine);
            Assert.IsTrue(presenter.HasEnded, $"path {path} should end the story");
        }

        /// <summary>Picks story <paramref name="index"/> from the story menu.</summary>
        IEnumerator ChooseStory(int index)
        {
            Assert.IsTrue(presenter.IsShowingStoryMenu, "the story menu is shown");
            yield return Pick(index);
            Assert.IsFalse(presenter.IsShowingStoryMenu, "the story started");
            Assert.AreSame(presenter.Stories[index].CompiledStory, presenter.Runner.CompiledStory);
        }

        [UnityTest]
        public IEnumerator EveryEndingOfEveryStoryIsReachableWithTheKeyboardInEnglishAndHungarian()
        {
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Additive);
            presenter = Object.FindAnyObjectByType<DialoguePresenter>();
            Assert.IsNotNull(presenter, "Boot scene has a DialoguePresenter");
            Assert.That(presenter.Stories.Count, Is.GreaterThanOrEqualTo(2), "the demo offers at least two stories");
            yield return LocalizationSettings.InitializationOperation;
            yield return WaitFor(() => presenter.Localizer is StringTableLineLocalizer);
            yield return WaitFor(() => presenter.IsShowingStoryMenu);
            Assert.AreEqual(presenter.Stories.Select(presenter.StoryTitle).ToList(),
                presenter.View.ChoiceButtons.Where(b => b.gameObject.activeSelf).Select(b => b.GetComponentInChildren<TMPro.TMP_Text>().text).ToList(),
                "the menu lists every story by title");

            var reports = new List<ExplorationReport>();
            for (int s = 0; s < presenter.Stories.Count; s++)
            {
                if (s > 0) yield return Pick(1); // Choose another story
                yield return ChooseStory(s);
                var report = StoryExplorer.Explore(DialogueSession.FromCompiledJson(presenter.Stories[s].CompiledStory.text));
                Assert.That(report.Errors, Is.Empty, report.Summary());
                Assert.That(report.Endings.Count, Is.GreaterThanOrEqualTo(2), $"story {presenter.Stories[s].Id} has at least two endings");
                reports.Add(report);
                for (int e = 0; e < report.Endings.Count; e++)
                {
                    if (e > 0) yield return Pick(0); // Play again
                    yield return PlayPath(report.Endings[e].ExamplePath);
                }
            }

            // Switch to Hungarian with the keyboard: Esc, down to Language, right until hu, Esc.
            yield return Tap(keyboard.escapeKey);
            Assert.IsTrue(presenter.IsMenuOpen, $"Esc opens the settings menu (ended {presenter.HasEnded}, story menu {presenter.IsShowingStoryMenu})");
            for (int i = 0; i < 3; i++) yield return Tap(keyboard.downArrowKey);
            Assert.AreEqual(presenter.SettingsMenu.Language.gameObject, EventSystem.current.currentSelectedGameObject,
                "the arrows stay in the settings menu (the end screen's buttons are behind it)");
            for (int i = 0; i < 5 && presenter.Settings.locale != "hu"; i++) yield return Tap(keyboard.rightArrowKey);
            Assert.AreEqual("hu", presenter.Settings.locale);
            yield return Tap(keyboard.escapeKey);
            // The table loads asynchronously; wait until the presenter uses the Hungarian one.
            yield return WaitFor(() => presenter.Localizer is StringTableLineLocalizer l && l.Table.LocaleIdentifier.Code == "hu");
            Assert.IsTrue(presenter.Localizer is StringTableLineLocalizer loc && loc.Table.LocaleIdentifier.Code == "hu",
                $"Hungarian table loaded (selected locale {LocalizationSettings.SelectedLocale?.Identifier.Code}, localizer {presenter.Localizer?.GetType().Name} " +
                $"{(presenter.Localizer as StringTableLineLocalizer)?.Table.LocaleIdentifier.Code})");

            var hu = LocalizationSettings.StringDatabase.GetTableAsync("Dialogue");
            yield return hu;
            int checkedLines = 0;
            for (int s = 0; s < presenter.Stories.Count; s++)
            {
                yield return Pick(1); // Choose another story
                yield return ChooseStory(s);
                int before = checkedLines;
                for (int e = 0; e < reports[s].Endings.Count; e++)
                {
                    if (e > 0) yield return Pick(0); // Play again
                    yield return PlayPath(reports[s].Endings[e].ExamplePath, line =>
                    {
                        var entry = hu.Result.GetEntry(line.Key);
                        if (entry == null || string.IsNullOrEmpty(entry.Value) || entry.Value.Contains("{")) return;
                        Assert.AreEqual(entry.Value, presenter.View.BodyText.text, $"{line.Key} is shown in Hungarian");
                        checkedLines++;
                    });
                }
                Assert.Greater(checkedLines, before, $"Hungarian lines of story {presenter.Stories[s].Id} were checked");
            }
            Debug.Log($"[Demo] Hungarian lines checked on screen: {checkedLines}");
        }
    }
}
