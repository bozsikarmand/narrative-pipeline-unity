using NUnit.Framework;

namespace NarrativePipeline.Tests.Editor
{
    public class SmokeEditModeTests
    {
        [Test]
        public void RuntimeAssemblyIsReachable()
        {
            Assert.AreEqual("dev.armands.narrative-pipeline", PipelineInfo.PackageName);
        }
    }
}
