using System.Linq;
using NarrativePipeline.Editor;
using NUnit.Framework;

namespace NarrativePipeline.Tests.Editor
{
    public class UiStringCatalogTests
    {
        [Test]
        public void ContainsUiDefaultsAndOneNamePerSpeakerExceptTheNarrator()
        {
            var story = InkStringExtractor.Extract(new[] { new InkSourceFile("s.ink",
                "== a ==\nRain. #id:a_001 #speaker:narrator\nHello. #id:a_002 #speaker:old_sailor\nAgain. #id:a_003 #speaker:old_sailor\n-> END") }).Strings;
            var ui = UiStringCatalog.Build(story);

            Assert.That(ui.Select(s => s.Key), Is.SupersetOf(UiText.Defaults.Select(e => e.Key)));
            var speakers = ui.Where(s => s.Key.StartsWith(UiText.SpeakerPrefix)).ToList();
            Assert.AreEqual(1, speakers.Count);
            Assert.AreEqual("speaker.old_sailor", speakers[0].Key);
            Assert.AreEqual("Old sailor", speakers[0].Text);
            StringAssert.Contains("Hello.", speakers[0].Note);
        }

        [Test]
        public void TemplateCarriesTheTranslatorNote()
        {
            var pot = PoCatalog.BuildTemplate(UiStringCatalog.Build(Enumerable.Empty<SourceString>())).Write();
            StringAssert.Contains("msgctxt \"settings.speed.instant\"", pot);
            StringAssert.Contains("#. Text speed value: the whole line appears at once.", pot);
        }

        [Test]
        public void IncludesStoryTitles()
        {
            var extract = InkStringExtractor.Extract(new[] { new InkSourceFile("story.ink", "# title: The Caller\n== a ==\nHi. #id:a_001\n-> END") });
            var title = UiStringCatalog.Build(extract.Strings, extract.Titles).Single(s => s.Key == "story.title.story");
            Assert.AreEqual("The Caller", title.Text);
            StringAssert.Contains("story menu", title.Note);
        }
    }
}
