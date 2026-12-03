using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NarrativePipeline.Tests
{
    public class DialogueRunnerTests
    {
        const string Source = "Hi. #id:t_001\n#scene_only_tag\n* [Wave #id:t_002]\n  Bye. #id:t_003\n-> END";

        static string CompiledJson()
        {
            var story = new Ink.Compiler(Source).Compile();
            Assert.IsNotNull(story);
            return story.ToJson();
        }

        [UnityTest]
        public IEnumerator RunnerRaisesLineChoicesAndEndEvents()
        {
            var go = new GameObject("runner");
            try
            {
                var runner = go.AddComponent<DialogueRunner>();
                var lines = new List<string>();
                IReadOnlyList<DialogueChoice> choices = null;
                bool ended = false;
                runner.LineShown += l => lines.Add(l.Key);
                runner.ChoicesShown += c => choices = c;
                runner.Ended += () => ended = true;

                runner.StartStory(CompiledJson());
                yield return null;

                runner.Advance();
                Assert.AreEqual(new[] { "t_001" }, lines.ToArray());

                runner.Advance(); // tag-only line is skipped, choices come next
                Assert.IsNotNull(choices);
                Assert.AreEqual("t_002", choices[0].Key);

                runner.Choose(0);
                Assert.AreEqual("t_003", lines[lines.Count - 1]);

                runner.Advance();
                Assert.IsTrue(ended);
            }
            finally
            {
                Object.Destroy(go);
            }
        }
    }
}
