using System.Collections;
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
    /// <summary>The real Boot scene, played with a virtual keyboard only: every ending, then once in Hungarian.</summary>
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
                for (int i = 0; i < index; i++) yield return Tap(keyboard.downArrowKey);
                Assert.AreEqual(presenter.View.ChoiceButtons[index].gameObject, EventSystem.current.currentSelectedGameObject);
                yield return Tap(keyboard.enterKey);
            }
            yield return ContinueToChoicesOrEnd(onLine);
            Assert.IsTrue(presenter.HasEnded, $"path {path} should end the story");
        }

        [UnityTest]
        public IEnumerator EveryEndingIsReachableWithTheKeyboardAndTheStoryPlaysInHungarian()
        {
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Additive);
            presenter = Object.FindAnyObjectByType<DialoguePresenter>();
            Assert.IsNotNull(presenter, "Boot scene has a DialoguePresenter");
            if (presenter.Runner.CompiledStory == null) Assert.Ignore("No compiled story assigned in the Boot scene yet.");
            yield return LocalizationSettings.InitializationOperation;
            for (int i = 0; i < 300 && !(presenter.Localizer is StringTableLineLocalizer); i++) yield return null;

            var report = StoryExplorer.Explore(DialogueSession.FromCompiledJson(presenter.Runner.CompiledStory.text));
            Assert.That(report.Errors, Is.Empty, report.Summary());
            Assert.That(report.Endings.Count, Is.GreaterThanOrEqualTo(2), "the demo story has at least two endings");

            for (int e = 0; e < report.Endings.Count; e++)
            {
                if (e > 0) yield return Tap(keyboard.enterKey); // Play again
                yield return PlayPath(report.Endings[e].ExamplePath);
            }

            // Switch to Hungarian with the keyboard: Esc, down to Language, right until hu, Esc.
            yield return Tap(keyboard.escapeKey);
            for (int i = 0; i < 3; i++) yield return Tap(keyboard.downArrowKey);
            for (int i = 0; i < 5 && presenter.Settings.locale != "hu"; i++) yield return Tap(keyboard.rightArrowKey);
            Assert.AreEqual("hu", presenter.Settings.locale);
            yield return Tap(keyboard.escapeKey);
            // The table loads asynchronously; wait until the presenter uses the Hungarian one.
            for (int i = 0; i < 600 && !(presenter.Localizer is StringTableLineLocalizer l && l.Table.LocaleIdentifier.Code == "hu"); i++) yield return null;
            Assert.IsTrue(presenter.Localizer is StringTableLineLocalizer loc && loc.Table.LocaleIdentifier.Code == "hu",
                $"Hungarian table loaded (selected locale {LocalizationSettings.SelectedLocale?.Identifier.Code}, localizer {presenter.Localizer?.GetType().Name} " +
                $"{(presenter.Localizer as StringTableLineLocalizer)?.Table.LocaleIdentifier.Code})");

            var hu = LocalizationSettings.StringDatabase.GetTableAsync("Dialogue");
            yield return hu;
            int checkedLines = 0;
            yield return Tap(keyboard.enterKey); // Play again
            yield return PlayPath(report.Endings[0].ExamplePath, line =>
            {
                var entry = hu.Result.GetEntry(line.Key);
                if (entry == null || string.IsNullOrEmpty(entry.Value) || entry.Value.Contains("{")) return;
                Assert.AreEqual(entry.Value, presenter.View.BodyText.text, $"{line.Key} is shown in Hungarian");
                checkedLines++;
            });
            Debug.Log($"[Demo] Hungarian lines checked on screen: {checkedLines}");
        }
    }
}
