using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NarrativePipeline.Tests
{
    public class SmokePlayModeTests
    {
        [UnityTest]
        public IEnumerator FramesAdvanceInPlayMode()
        {
            int start = Time.frameCount;
            yield return null;
            Assert.Greater(Time.frameCount, start);
        }
    }
}
