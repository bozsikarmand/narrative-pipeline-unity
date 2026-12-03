using System.Linq;
using NarrativePipeline.Editor;
using NUnit.Framework;

namespace NarrativePipeline.Tests.Editor
{
    public class TranslationChecksTests
    {
        static string[] Errors(string src, string tr, int max = 0) =>
            TranslationChecks.Compare("hu", "k", src, tr, max).Where(i => i.Severity == CheckSeverity.Error).Select(i => i.Message).ToArray();

        [Test]
        public void MatchingTranslationHasNoIssues()
        {
            Assert.IsEmpty(TranslationChecks.Compare("hu", "k", "Hello, <i>{name}</i>!", "Szia, <i>{name}</i>!"));
        }

        [Test]
        public void MissingAndUnknownPlaceholdersAreErrors()
        {
            var e = Errors("Hello, {name}. You have {count} coins.", "Szia, {nev}.");
            Assert.That(e, Has.Some.Contains("missing placeholder(s) {name}, {count}"));
            Assert.That(e, Has.Some.Contains("unknown placeholder(s) {nev}"));
        }

        [Test]
        public void TagMismatchAndBadNestingAreErrors()
        {
            Assert.That(Errors("<b>Stop</b>", "<i>Állj</i>"), Has.Some.Contains("missing tag(s) <b> </b>"));
            Assert.That(Errors("<b><i>Stop</i></b>", "<b><i>Állj</b></i>"), Has.Some.Contains("not properly nested"));
            Assert.IsEmpty(Errors("<color=#ffcc00>Gold</color>", "<COLOR=#ffcc00>Arany</color>"), "tag names are case-insensitive");
        }

        [Test]
        public void LengthLimitCountsVisibleCharactersOnly()
        {
            Assert.IsEmpty(Errors("<b>Hi</b>", "<b>Szia</b>", max: 4));
            Assert.That(Errors("Hi", "Szervusz", max: 4), Has.Some.Contains("too long: 8 characters, limit 4"));
        }

        [Test]
        public void WhitespaceDifferenceIsAWarning()
        {
            var issues = TranslationChecks.Compare("hu", "k", "Yes.", "Igen. ");
            Assert.AreEqual(CheckSeverity.Warning, issues.Single().Severity);
        }

        [Test]
        public void CatalogCheckSkipsFuzzyAndCountsUntranslated()
        {
            var sources = InkStringExtractor.Extract(new[] { new InkSourceFile("s.ink", "== a ==\nOne {x}. #id:a_001\nTwo. #id:a_002\nThree. #id:a_003\n-> END") }).Strings;
            var po = PoDocument.CreateEmpty("hu");
            po.Entries.Add(new PoEntry { Context = "a_001", Id = "One {x}.", Str = "Egy." });          // placeholder lost
            po.Entries.Add(new PoEntry { Context = "a_002", Id = "Two.", Str = "Kettő {y}." });
            po.Entries[1].Flags.Add("fuzzy");                                                       // not checked
            var issues = TranslationChecks.CheckCatalog("hu", sources, po);

            Assert.That(issues.Where(i => i.Severity == CheckSeverity.Error).Select(i => i.Key), Is.EqualTo(new[] { "a_001" }));
            Assert.That(issues.Select(i => i.Message), Has.Some.Contains("1 string(s) untranslated"));
            Assert.That(issues.Select(i => i.Message), Has.Some.Contains("1 fuzzy string(s)"));
        }
    }
}
