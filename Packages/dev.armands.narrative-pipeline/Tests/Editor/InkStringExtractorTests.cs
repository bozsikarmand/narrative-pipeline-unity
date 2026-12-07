using System.Linq;
using NarrativePipeline.Editor;
using NUnit.Framework;

namespace NarrativePipeline.Tests.Editor
{
    public class InkStringExtractorTests
    {
        static ExtractResult Extract(string src) => InkStringExtractor.Extract(new[] { new InkSourceFile("Assets/s.ink", src) });

        [Test]
        public void ExtractsVisibleTextWithContext()
        {
            var r = Extract(
                "VAR name = \"Anna\"\n" +
                "== intro ==\n" +
                "Hello, {name}. <> #speaker:bob #maxlen:40 #id:intro_001\n" +
                "It's 50\\% \\#1. #id:intro_002 -> next\n" +
                "== next ==\n" +
                "* [Go on #id:next_001] -> END\n" +
                "* Stay #id:next_002\n" +
                "* Hello [there #id:next_003] friend #id:next_004\n" +
                "- (g) After. #id:next_005\n" +
                "-> END\n");
            Assert.IsFalse(r.HasErrors, string.Join("\n", r.Diagnostics));
            var byKey = r.Strings.ToDictionary(s => s.Key);

            var first = byKey["intro_001"];
            Assert.AreEqual("Hello, {name}.", first.Text);
            Assert.AreEqual("bob", first.Speaker);
            Assert.AreEqual(40, first.MaxLength);
            Assert.AreEqual("intro", first.Scene);
            Assert.AreEqual(3, first.SourceLine);
            Assert.IsNull(first.Previous);

            Assert.AreEqual("It's 50% #1.", byKey["intro_002"].Text);
            Assert.AreEqual("Hello, {name}.", byKey["intro_002"].Previous);

            Assert.AreEqual("Go on", byKey["next_001"].Text);
            Assert.IsTrue(byKey["next_001"].IsChoice);
            Assert.AreEqual("It's 50% #1.", byKey["next_001"].Previous, "choices see the line before them");
            Assert.AreEqual("Stay", byKey["next_002"].Text);
            Assert.AreEqual("Hello there", byKey["next_003"].Text);
            Assert.IsTrue(byKey["next_003"].IsChoice);
            Assert.AreEqual("Hello friend", byKey["next_004"].Text);
            Assert.IsFalse(byKey["next_004"].IsChoice);
            Assert.AreEqual("After.", byKey["next_005"].Text);
        }

        [Test]
        public void UntaggedTextAndDoubleKeysAreErrors()
        {
            var r = Extract("== a ==\nNo key.\nTwo keys. #id:a_001 #id:a_002\n-> END");
            Assert.AreEqual(2, r.Diagnostics.Count(d => d.Severity == TagSeverity.Error));
            Assert.IsEmpty(r.Strings);
        }

        [Test]
        public void ExtractsExactlyWhatTheTaggerTagged()
        {
            const string src = "== a ==\nOne.\n* [Two]\n  Three. -> END\n* Four [five] six\n- Seven.\n{\n- true:\n  Eight.\n}\n-> END";
            var tagged = InkLineTagger.Run(new InkSourceFile("Assets/s.ink", src), apply: true);
            var r = Extract(tagged.Files[0].Text);
            Assert.IsFalse(r.HasErrors, string.Join("\n", r.Diagnostics));
            CollectionAssert.AreEqual(tagged.Keys, r.Strings.Select(s => s.Key));
            CollectionAssert.AreEqual(new[] { "One.", "Two", "Three.", "Four five", "Four six", "Seven.", "Eight." }, r.Strings.Select(s => s.Text));
        }

        [Test]
        public void ReadsTheTitleTagAboveTheFirstContentAsAUiString()
        {
            var r = InkStringExtractor.Extract(new[]
            {
                new InkSourceFile("Assets/Story/night-ferry.ink", "// header\n# title: Night Ferry\nVAR x = 1\n== a ==\nHi. #id:a_001\n-> END\n"),
                new InkSourceFile("Assets/Story/late.ink", "== b ==\nHi. #id:b_001\n# title: Too late\n-> END\n"),
            });
            Assert.AreEqual(1, r.Titles.Count, "a title tag after content is not a global tag");
            Assert.AreEqual(UiText.StoryTitleKey("night_ferry"), r.Titles[0].Key);
            Assert.AreEqual("Night Ferry", r.Titles[0].Text);
            Assert.AreEqual(2, r.Titles[0].SourceLine);
            Assert.That(r.Strings.Select(s => s.Key), Has.None.StartsWith(UiText.StoryTitlePrefix), "titles are UI strings, not dialogue");
        }
    }
}
