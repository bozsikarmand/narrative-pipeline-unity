using System.Collections.Generic;
using Ink.Runtime;
using NUnit.Framework;

namespace NarrativePipeline.Tests.Editor
{
    static class InkTestUtil
    {
        public static Story Compile(string source)
        {
            var errors = new List<string>();
            var compiler = new Ink.Compiler(source, new Ink.Compiler.Options
            {
                errorHandler = (message, type) => { if (type == Ink.ErrorType.Error) errors.Add(message); },
            });
            var story = compiler.Compile();
            Assert.That(errors, Is.Empty, "Ink compile errors:\n" + string.Join("\n", errors) + "\n--- source ---\n" + source);
            Assert.That(story, Is.Not.Null);
            return story;
        }

        public static DialogueSession Session(string source) => new DialogueSession(Compile(source));
    }
}
