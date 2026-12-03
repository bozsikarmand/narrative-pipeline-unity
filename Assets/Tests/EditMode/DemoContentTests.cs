using System.IO;
using System.Linq;
using NarrativePipeline;
using NarrativePipeline.Editor;
using NUnit.Framework;
using UnityEditor;

namespace NarrativePipelineDemo.Tests
{
    /// <summary>Checks the demo's real assets and content: these run in CI on every push.</summary>
    public class DemoContentTests
    {
        const string DialogueBox = "Assets/Demo/UI/DialogueBox.prefab";

        static DialogueBoxView View()
        {
            var view = AssetDatabase.LoadAssetAtPath<DialogueBoxView>(DialogueBox);
            Assert.IsNotNull(view, "dialogue box prefab");
            return view;
        }

        [Test]
        public void DemoFontDrawsHungarianLetters()
        {
            Assert.AreEqual(string.Empty, RenderCheck.MissingGlyphs(View().BodyText.font, "áéíóöőúüű ÁÉÍÓÖŐÚÜŰ „idézet” – …"));
        }

        /// <summary>Acceptance: a deliberately overlong Hungarian line fails, a normal one passes.</summary>
        [Test]
        public void OverlongHungarianLineIsFlaggedAndNormalLineIsNot()
        {
            const string normal = "Leülsz mellé, és egy darabig csak hallgatjátok az esőt.";
            string overlong = string.Join(" ", Enumerable.Repeat("Leülsz mellé, és egy darabig csak hallgatjátok az esőt, ami az ablakpárkányon kopog.", 4));

            Assert.IsEmpty(RenderCheck.Check(View(), new[] { new RenderItem("hu", "demo_001", normal, false) }));
            var issue = RenderCheck.Check(View(), new[] { new RenderItem("hu", "demo_002", overlong, false) }).Single();
            Assert.AreEqual(RenderIssueKind.Overflow, issue.Kind);
        }

        /// <summary>All story content: keys, up-to-date .pot/.po, valid translations, and every string fits.</summary>
        [Test]
        public void StoryContentPassesAllLocalizationChecks()
        {
            var options = new LocalizationOptions();
            if (!Directory.GetFiles(options.InkRoot, "*.ink", SearchOption.AllDirectories).Any())
                Assert.Ignore("No .ink story in the project yet.");
            var report = LocalizationChecks.Run(options, DialogueBox);
            Assert.That(report.Errors, Is.Empty, string.Join("\n", report.Errors));
        }
    }
}
