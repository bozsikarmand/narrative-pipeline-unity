using System.IO;
using System.Linq;
using NarrativePipeline.Editor;
using NUnit.Framework;

namespace NarrativePipelineDemo.Tests
{
    /// <summary>Every branch of the demo story, in every language: runs in CI on every push.</summary>
    public class DemoPlaythroughTests
    {
        [Test]
        public void EveryBranchPlaysInEveryLanguage()
        {
            var o = new PlaythroughChecks.Options();
            if (!InkStoryCompiler.FindMasterFiles(o.Localization.InkRoot).Any())
                Assert.Ignore("No .ink story in the project yet.");
            var report = PlaythroughChecks.Run(o);
            TestContext.WriteLine(PlaythroughChecks.Markdown(report));
            Assert.That(report.Errors, Is.Empty, string.Join("\n", report.Errors));
            Assert.That(report.Stories.Values.Sum(s => s.Playthroughs), Is.GreaterThan(0));
        }
    }
}
