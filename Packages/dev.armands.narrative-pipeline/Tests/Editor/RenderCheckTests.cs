using System.Linq;
using NarrativePipeline.Editor;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NarrativePipeline.Tests.Editor
{
    /// <summary>Render check against a small dialogue box built in code with the project's default TMP font.</summary>
    public class RenderCheckTests
    {
        DialogueBoxView view;

        [SetUp]
        public void BuildView()
        {
            var font = TMP_Settings.defaultFontAsset;
            if (font == null) Assert.Ignore("TMP Essential Resources are not imported in this project.");

            var root = new GameObject("view", typeof(RectTransform));
            ((RectTransform)root.transform).sizeDelta = new Vector2(400f, 80f);
            TMP_Text Text(string name, Transform parent)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
                go.transform.SetParent(parent, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                var t = go.GetComponent<TextMeshProUGUI>();
                t.font = font;
                t.textWrappingMode = TextWrappingModes.Normal;
                return t;
            }
            var body = Text("body", root.transform);
            var button = new GameObject("choice", typeof(RectTransform), typeof(Button));
            button.transform.SetParent(root.transform, false);
            ((RectTransform)button.transform).sizeDelta = new Vector2(400f, 50f);
            var label = Text("label", button.transform);
            view = root.AddComponent<DialogueBoxView>();
            view.Configure(null, body, null, button.GetComponent<Button>(), label, 20f, 30f, 24f, new[] { 1f, 1.5f });
        }

        [TearDown]
        public void Destroy()
        {
            if (view != null) Object.DestroyImmediate(view.gameObject);
        }

        static RenderItem Line(string text, bool choice = false) => new RenderItem("hu", "k_001", text, choice);

        [Test]
        public void ShortTextFitsAtEveryScale()
        {
            Assert.IsEmpty(RenderCheck.Check(view, new[] { Line("Szia."), Line("Igen.", choice: true) }));
        }

        [Test]
        public void LongTextOverflowsAtScaleOne()
        {
            var issue = RenderCheck.Check(view, new[] { Line(string.Join(" ", Enumerable.Repeat("Megszentségteleníthetetlenségeskedéseitekért", 6))) }).Single();
            Assert.AreEqual(RenderIssueKind.Overflow, issue.Kind);
            Assert.AreEqual(1f, issue.Scale);
        }

        [Test]
        public void TextThatFitsAtScaleOneCanOverflowAtLargerScale()
        {
            // Two lines at 30 px fit in 80 px; at 45 px they do not.
            var issue = RenderCheck.Check(view, new[] { Line("Ez egy kicsit hosszabb mondat, két sorba tördelve.") }).Single();
            Assert.AreEqual(RenderIssueKind.Overflow, issue.Kind);
            Assert.AreEqual(1.5f, issue.Scale);
        }

        [Test]
        public void ChoicesAreMeasuredInTheChoiceLabel()
        {
            var issues = RenderCheck.Check(view, new[] { Line("Ez a választás túl hosszú egy gombhoz, két sor is kell neki.", choice: true) });
            Assert.AreEqual(RenderIssueKind.Overflow, issues.Single().Kind);
        }

        [Test]
        public void PlaceholdersAreMeasuredWithAWideSample()
        {
            Assert.IsEmpty(RenderCheck.Check(view, new[] { Line("Szia, {n}!") }, placeholderSample: "A"));
            Assert.IsNotEmpty(RenderCheck.Check(view, new[] { Line("Szia, {n}!") }, placeholderSample: new string('W', 60)));
        }

        [Test]
        public void CharactersMissingFromTheFontAreReported()
        {
            var issue = RenderCheck.Check(view, new[] { Line("Szia 漢") }).Single(i => i.Kind == RenderIssueKind.MissingGlyphs);
            StringAssert.Contains("U+6F22", issue.Detail);
        }

        [Test]
        public void EmptyTranslationIsReported()
        {
            Assert.AreEqual(RenderIssueKind.EmptyText, RenderCheck.Check(view, new[] { Line("<b></b>") }).Single().Kind);
        }
    }
}
