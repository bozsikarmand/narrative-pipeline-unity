using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace NarrativePipeline.Tests.Editor
{
    public class StoryExplorerTests
    {
        static ExplorationReport Explore(string ink, ExplorationOptions o = null) => StoryExplorer.Explore(InkTestUtil.Session(ink), o);

        static PlaythroughIssueKind[] Kinds(ExplorationReport r) => r.Issues.Select(i => i.Kind).ToArray();

        const string TwoEndings = @"-> intro
== intro ==
You wake up. #id:intro_001
* [Get up #id:intro_002] -> up
* [Sleep #id:intro_003]
  You sleep in. #id:intro_004 #ending:lazy
  -> END
== up ==
VAR coffee = false
You stand up. #id:up_001
* [Make coffee #id:up_002]
  ~ coffee = true
  -> door
* [Leave #id:up_003] -> door
== door ==
{coffee: You feel awake.|You feel tired.} #id:door_001 #ending:out
-> END
";

        [Test]
        public void VisitsEveryBranchAndNamesEndings()
        {
            var r = Explore(TwoEndings);
            Assert.That(r.Issues, Is.Empty, r.Summary());
            Assert.AreEqual(3, r.Playthroughs);
            Assert.That(r.Endings.Select(e => e.Name), Is.EqualTo(new[] { "lazy", "out" }));
            Assert.AreEqual(2, r.Endings.Single(e => e.Name == "out").Playthroughs);
            Assert.AreEqual("intro_003", r.Endings.Single(e => e.Name == "lazy").ExamplePath);
            Assert.That(r.VisitedChoiceKeys, Is.EquivalentTo(new[] { "intro_002", "intro_003", "up_002", "up_003" }));
            Assert.That(r.VisitedLineKeys, Does.Contain("door_001").And.Contain("intro_004"));
        }

        [Test]
        public void MapsScenesChoicesAndEndings()
        {
            var map = Explore(TwoEndings).Map;
            Assert.That(map.Scenes, Is.EqualTo(new[] { "intro", "up", "door" }));
            Assert.That(map.Endings, Is.EquivalentTo(new[] { "lazy", "out" }));
            Assert.That(map.Transitions.Select(t => $"{t.From}>{t.To}{(t.IsEnding ? "!" : "")}:{t.ChoiceKey}"), Is.EquivalentTo(new[]
            {
                ">intro:", "intro>up:intro_002", "up>door:up_002", "up>door:up_003", "door>out!:", "intro>lazy!:intro_003",
            }));

            string mermaid = map.ToMermaid();
            StringAssert.StartsWith("flowchart TD\n", mermaid);
            StringAssert.Contains("start --> s_intro\n", mermaid);
            StringAssert.Contains("s_intro -->|\"Get up\"| s_up\n", mermaid);
            StringAssert.Contains("s_intro -->|\"Sleep\"| e_lazy\n", mermaid);
            StringAssert.Contains("e_lazy([\"ending: lazy\"])\n", mermaid);
        }

        [Test]
        public void MapLabelsEndingsChosenByAnEarlierChoiceWithTheirVariables()
        {
            var map = Explore(@"VAR met = false
-> a
== a ==
Hi. #id:a_001
* [Wave #id:a_002]
  ~ met = true
  -> b
* [Ignore #id:a_003] -> b
== b ==
Later. #id:b_001
{ met:
  Friends. #id:b_002 #ending:friends
- else:
  Strangers. #id:b_003 #ending:strangers
}
-> END
").Map;
            var endings = map.Transitions.Where(t => t.IsEnding).ToDictionary(t => t.To);
            Assert.That(endings["friends"].Conditions, Is.EqualTo(new[] { "met = true" }));
            Assert.That(endings["strangers"].Conditions, Is.EqualTo(new[] { "met = false" }));
            Assert.That(map.Transitions.Where(t => !t.IsEnding).SelectMany(t => t.Conditions), Is.Empty,
                "moves after different choices need no condition");
            StringAssert.Contains("s_b -->|\"if met = true\"| e_friends\n", map.ToMermaid());
        }

        [Test]
        public void ObserversSeeLiveVariables()
        {
            var seen = new List<string>();
            Explore(TwoEndings, new ExplorationOptions
            {
                OnLine = (line, ctx) => { if (line.Key == "door_001") seen.Add($"{ctx.Story.variablesState["coffee"]}: {line.Text}"); },
            });
            Assert.That(seen, Is.EquivalentTo(new[] { "True: You feel awake.", "False: You feel tired." }));
        }

        [Test]
        public void StoryThatRunsOutOfContentIsADeadEnd()
        {
            var r = Explore("-> a\n== a ==\nHello. #id:a_001\n* [Go #id:a_002] -> b\n* [Stay #id:a_003] -> END\n== b ==\nNowhere. #id:b_001\n");
            var dead = r.Issues.Single(i => i.Kind == PlaythroughIssueKind.DeadEnd);
            Assert.AreEqual("b_001", dead.Key);
            Assert.AreEqual("a_002", dead.Path);
            Assert.AreEqual(1, r.Playthroughs);
        }

        [Test]
        public void LoopWithAnExitTerminatesAndLoopWithoutOneIsReported()
        {
            var ok = Explore("-> hub\n== hub ==\nWhat now? #id:hub_001\n+ [Look #id:hub_002] -> hub\n* [Leave #id:hub_003] -> END\n");
            Assert.That(ok.Issues, Is.Empty, ok.Summary());
            Assert.AreEqual(1, ok.Endings.Count);

            var stuck = Explore("-> hub\n== hub ==\nWhat now? #id:hub_001\n+ [Look #id:hub_002] -> hub\n+ [Wait #id:hub_003] -> hub\n");
            Assert.That(Kinds(stuck), Is.EqualTo(new[] { PlaythroughIssueKind.NoEnding }), stuck.Summary());
            Assert.AreEqual(0, stuck.Playthroughs);
        }

        [Test]
        public void LoopThatKeepsChangingStateHitsTheDepthLimit()
        {
            var r = Explore("VAR n = 0\n-> hub\n== hub ==\n~ n++\nRound {n}. #id:hub_001\n+ [Again #id:hub_002] -> hub\n* [Stop #id:hub_003] -> END\n",
                new ExplorationOptions { MaxChoiceDepth = 5 });
            Assert.That(Kinds(r), Has.Member(PlaythroughIssueKind.DepthLimit));
            Assert.That(Kinds(r), Has.No.Member(PlaythroughIssueKind.NoEnding), "an unexplored branch is not blamed");
        }

        [Test]
        public void EmptyKeyedLineAndMissingKeyAreReported()
        {
            var r = Explore("VAR seen = false\n{seen: Again.} #id:a_001\nNo key here.\n* [Ok #id:a_002] -> END\n");
            Assert.That(r.Issues.Select(i => (i.Kind, i.Key)), Is.EquivalentTo(new[]
            {
                (PlaythroughIssueKind.EmptyText, "a_001"),
                (PlaythroughIssueKind.KeyIssue, (string)null),
            }), r.Summary());
        }

        [Test]
        public void UnreachedSourceKeysAreReported()
        {
            var r = Explore("-> a\n== a ==\nHi. #id:a_001\n-> END\n== never ==\nLost. #id:never_001\n* [Lost choice #id:never_002] -> END\n");
            var missing = r.AddUnreached(new[] { "a_001", "never_001" }, new[] { "never_002" });
            Assert.That(missing, Is.EqualTo(new[] { "never_001", "never_002" }));
            Assert.That(r.Errors.Select(i => i.Kind), Is.All.EqualTo(PlaythroughIssueKind.Unreached));
        }

        [Test]
        public void StateLimitStopsExploration()
        {
            var r = Explore("VAR n = 0\n-> hub\n== hub ==\n~ n++\nRound {n}. #id:hub_001\n+ [A #id:hub_002] -> hub\n+ [B #id:hub_003] -> hub\n* [Stop #id:hub_004] -> END\n",
                new ExplorationOptions { MaxStates = 10 });
            Assert.That(Kinds(r), Has.Member(PlaythroughIssueKind.StateLimit));
        }
    }
}
