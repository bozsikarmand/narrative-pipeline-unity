using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace NarrativePipeline.Tests.Editor
{
    public class DialogueSessionTests
    {
        const string Story = @"
-> intro
== intro ==
Morning. #speaker:anna #id:intro_001
Did you sleep? #speaker:anna #id:intro_002
* [Yes #id:intro_003]
  Good. #id:intro_004
* [No #id:intro_005]
  Pity. #id:intro_006
- See you. #id:intro_007
-> END
";

        [Test]
        public void ContinueReturnsTrimmedTextWithKeySpeakerAndScene()
        {
            var s = InkTestUtil.Session(Story);
            var line = s.Continue();
            Assert.AreEqual("Morning.", line.Text);
            Assert.AreEqual("intro_001", line.Key);
            Assert.AreEqual("anna", line.Speaker);
            Assert.AreEqual("intro", line.Scene);
            Assert.AreEqual(KeyIssue.None, line.KeyIssue);
        }

        [Test]
        public void ChoicesExposeKeysAndChoosingFollowsTheBranch()
        {
            var s = InkTestUtil.Session(Story);
            s.Continue(); s.Continue();
            Assert.IsTrue(s.HasChoices);
            CollectionAssert.AreEqual(new[] { "intro_003", "intro_005" }, new[] { s.Choices[0].Key, s.Choices[1].Key });
            Assert.AreEqual("No", s.Choices[1].Text);

            s.ChooseByKey("intro_005");
            Assert.AreEqual("intro_006", s.ContinueToText().Key);
            Assert.AreEqual("intro_007", s.ContinueToText().Key);
            Assert.IsTrue(s.IsEnded);
        }

        [Test]
        public void SaveAndLoadStateAllowsTakingTheOtherBranch()
        {
            var s = InkTestUtil.Session(Story);
            s.Continue(); s.Continue();
            string atChoice = s.SaveState();

            s.Choose(0);
            Assert.AreEqual("intro_004", s.ContinueToText().Key);

            s.LoadState(atChoice);
            Assert.AreEqual(2, s.Choices.Count);
            s.Choose(1);
            Assert.AreEqual("intro_006", s.ContinueToText().Key);
        }

        [Test]
        public void LineWithoutKeyIsFlaggedMissing()
        {
            var s = InkTestUtil.Session("Untagged line.\n-> END");
            var line = s.Continue();
            Assert.IsNull(line.Key);
            Assert.AreEqual(KeyIssue.Missing, line.KeyIssue);
        }

        [Test]
        public void MidLineDivertMergesLinesAndIsFlaggedMultiple()
        {
            var s = InkTestUtil.Session("Hello #id:a_001 -> next\n== next ==\nthere. #id:next_001\n-> END");
            var line = s.Continue();
            Assert.AreEqual(KeyIssue.Multiple, line.KeyIssue);
            CollectionAssert.AreEqual(new[] { "a_001", "next_001" }, line.Tags.Ids);
        }

        [Test]
        public void InvalidOperationsThrow()
        {
            var s = InkTestUtil.Session(Story);
            Assert.Throws<InvalidOperationException>(() => s.Choose(0), "choosing before reaching the choices");
            s.Continue(); s.Continue();
            Assert.Throws<ArgumentOutOfRangeException>(() => s.Choose(5));
            Assert.Throws<ArgumentException>(() => s.ChooseByKey("nope"));
            Assert.Throws<InvalidOperationException>(() => s.Continue());
        }

        [Test]
        public void EventsFireForEveryLine()
        {
            var s = InkTestUtil.Session(Story);
            var seen = new List<string>();
            s.LineReady += l => seen.Add(l.Key);
            s.Continue(); s.Continue();
            CollectionAssert.AreEqual(new[] { "intro_001", "intro_002" }, seen);
        }

        [Test]
        public void TagParsingHandlesFlagsWhitespaceAndUnknownNames()
        {
            var tags = LineTags.Parse(new[] { " id : x_001 ", "speaker:bob", "shake", "mood: calm" });
            Assert.AreEqual("x_001", tags.Key);
            Assert.AreEqual("bob", tags.Speaker);
            Assert.IsTrue(tags.Has("shake"));
            Assert.AreEqual("calm", tags.Get("mood"));
            Assert.AreEqual("x", LineTags.SceneOf("x_001"));
        }
    }
}
