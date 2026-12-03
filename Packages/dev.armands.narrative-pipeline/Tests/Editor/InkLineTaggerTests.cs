using System.Collections.Generic;
using System.Linq;
using NarrativePipeline.Editor;
using NUnit.Framework;

namespace NarrativePipeline.Tests.Editor
{
    public class InkLineTaggerTests
    {
        static TagRunResult Tag(string source, string file = "Assets/Story/demo.ink") =>
            InkLineTagger.Run(new InkSourceFile(file, source), apply: true);

        static string Tagged(string source, string file = "Assets/Story/demo.ink") => Tag(source, file).Files[0].Text;

        static string[] Lines(string text) => text.Replace("\r\n", "\n").Split('\n');

        [Test]
        public void PlainLinesGetKnotPrefixedSequentialKeys()
        {
            var text = Tagged("== intro ==\nHello.\nWorld.\n-> END");
            CollectionAssert.AreEqual(new[] { "== intro ==", "Hello. #id:intro_001", "World. #id:intro_002", "-> END" }, Lines(text));
        }

        [Test]
        public void ContentBeforeTheFirstKnotUsesTheFileName()
        {
            var text = Tagged("First line.\n-> END", "Assets/Story/My Story.ink");
            Assert.AreEqual("First line. #id:my_story_001", Lines(text)[0]);
        }

        [Test]
        public void ExistingKeysAreKeptAndNumberingContinuesAfterTheHighest()
        {
            var text = Tagged("== intro ==\nOld. #id:intro_007\nNew.\n-> END");
            Assert.AreEqual("Old. #id:intro_007", Lines(text)[1]);
            Assert.AreEqual("New. #id:intro_008", Lines(text)[2]);
        }

        [Test]
        public void SecondRunChangesNothing()
        {
            const string src = "== a ==\nOne.\n* [Pick]\n  Two.\n* Mixed [in] out\n* Shared\n- Three. -> END";
            var once = Tagged(src);
            var twice = Tag(once);
            Assert.IsFalse(twice.Files[0].Changed);
            Assert.AreEqual(0, twice.AddedKeys);
            var check = InkLineTagger.Run(new InkSourceFile("demo.ink", once), apply: false);
            Assert.That(check.Diagnostics, Is.Empty, string.Join("\n", check.Diagnostics));
        }

        [Test]
        public void NonContentLinesAreLeftAlone()
        {
            const string src =
                "INCLUDE other.ink\nVAR x = 1\nCONST y = 2\n// comment\n/* block\nstill comment\n*/\n" +
                "== knot ==\n= stitch\n~ x = 3\n-> END\n<- thread\n#knot_tag\n{\n- x == 1:\n- else:\n}\n";
            var r = Tag(src);
            Assert.AreEqual(0, r.AddedKeys);
            Assert.IsFalse(r.Files[0].Changed);
        }

        [Test]
        public void KeyGoesBeforeATrailingDivertAndBeforeAComment()
        {
            var text = Tagged("== a ==\nBye. -> END // the end");
            Assert.AreEqual("Bye. #id:a_001 -> END // the end", Lines(text)[1]);
        }

        [Test]
        public void ChoiceKeysFollowTheBracketRules()
        {
            var text = Tagged(
                "== a ==\n" +
                "* [Only choice]\n" +      // inside the brackets
                "* Shared text\n" +        // at the end, shared by choice and output
                "* Hello [there] friend\n" +// two keys
                "+ (lab) {true} [Sticky] -> a\n" +
                "* -> a\n");               // fallback choice: no text, no key
            var l = Lines(text);
            Assert.AreEqual("* [Only choice #id:a_001]", l[1]);
            Assert.AreEqual("* Shared text #id:a_002", l[2]);
            Assert.AreEqual("* Hello [there #id:a_003] friend #id:a_004", l[3]);
            Assert.AreEqual("+ (lab) {true} [Sticky #id:a_005] -> a", l[4]);
            Assert.AreEqual("* -> a", l[5]);
        }

        [Test]
        public void GatherWithTextIsTaggedEmptyGatherIsNot()
        {
            var l = Lines(Tagged("== a ==\n- (top) Back again.\n-\n- -> END"));
            Assert.AreEqual("- (top) Back again. #id:a_001", l[1]);
            Assert.AreEqual("-", l[2]);
            Assert.AreEqual("- -> END", l[3]);
        }

        [Test]
        public void CheckModeReportsMissingKeysWithoutChangingText()
        {
            const string src = "== a ==\nNo key here.\n* [Nor here]\n-> END";
            var r = InkLineTagger.Run(new InkSourceFile("x.ink", src), apply: false);
            Assert.IsTrue(r.HasErrors);
            Assert.AreEqual(2, r.Diagnostics.Count(d => d.Severity == TagSeverity.Error));
            Assert.AreEqual(src, r.Files[0].Text);
            Assert.AreEqual(new[] { 2, 3 }, r.Diagnostics.Select(d => d.Line).ToArray());
        }

        [Test]
        public void DuplicateKeysAcrossFilesAreErrors()
        {
            var r = InkLineTagger.Run(new[]
            {
                new InkSourceFile("a.ink", "One. #id:x_001\n-> END"),
                new InkSourceFile("b.ink", "Two. #id:x_001\n-> END"),
            }, apply: false);
            var d = r.Diagnostics.Single();
            Assert.AreEqual(TagSeverity.Error, d.Severity);
            Assert.AreEqual("b.ink", d.File);
            StringAssert.Contains("x_001", d.Message);
        }

        [Test]
        public void MidLineDivertAndInlineAlternativesWarn()
        {
            var r = Tag("== a ==\nHello -> b\n== b ==\nIt is {&day|night}.\n-> END");
            Assert.AreEqual(2, r.Diagnostics.Count(d => d.Severity == TagSeverity.Warning));
            Assert.IsFalse(r.HasErrors);
        }

        [Test]
        public void CrlfLineEndingsArePreserved()
        {
            var text = Tagged("== a ==\r\nHi.\r\n-> END");
            Assert.AreEqual("== a ==\r\nHi. #id:a_001\r\n-> END", text);
        }

        /// <summary>
        /// The tagged output must compile, and walking every branch must yield exactly one key per
        /// line and choice: this checks the placement rules against the real Ink compiler.
        /// </summary>
        [Test]
        public void TaggedFixtureCompilesAndEveryBranchCarriesExactlyOneKey()
        {
            const string src = @"
VAR trust = 0
-> intro
== intro ==
The kettle clicks off. #speaker:narrator
Tea? #speaker:anna
* [Yes, please.]
  ~ trust += 1
  She pours two cups.
* No thanks
* I'd love [one.] some.
  She smiles.
- (after) The rain keeps on.
{
- trust > 0:
  She sits down next to you.
- else:
  She stays by the window.
}
-> ending
== ending ==
+ [Stay.] -> stay
+ [Leave.]
  You leave.
  -> END
= stay
You stay. -> END
";
            var r = Tag(src);
            Assert.IsFalse(r.HasErrors, string.Join("\n", r.Diagnostics));
            var tagged = r.Files[0].Text;
            var allKeys = new HashSet<string>(r.Keys);
            Assert.AreEqual(r.Keys.Count, allKeys.Count, "keys are unique");

            var session = InkTestUtil.Session(tagged);
            var seenLines = 0;
            var problems = new List<string>();
            Walk(session, session.SaveState(), allKeys, problems, ref seenLines, depth: 0);
            Assert.That(problems, Is.Empty, string.Join("\n", problems) + "\n--- tagged ---\n" + tagged);
            Assert.Greater(seenLines, 8);
        }

        static void Walk(DialogueSession s, string state, HashSet<string> keys, List<string> problems, ref int seen, int depth)
        {
            Assert.Less(depth, 20, "walk too deep");
            s.LoadState(state);
            while (s.CanContinue)
            {
                var line = s.Continue();
                if (line.IsEmpty) continue;
                seen++;
                if (line.KeyIssue != KeyIssue.None) problems.Add($"line '{line.Text}': {line.KeyIssue}");
                else if (!keys.Contains(line.Key)) problems.Add($"line '{line.Text}': unknown key {line.Key}");
            }
            if (!s.HasChoices) return;
            string atChoices = s.SaveState();
            int count = s.Choices.Count;
            for (int i = 0; i < count; i++)
            {
                s.LoadState(atChoices);
                var c = s.Choices[i];
                if (c.KeyIssue != KeyIssue.None) problems.Add($"choice '{c.Text}': {c.KeyIssue}");
                s.Choose(i);
                Walk(s, s.SaveState(), keys, problems, ref seen, depth + 1);
            }
        }
    }
}
