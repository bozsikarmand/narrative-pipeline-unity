using System.Collections;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace NarrativePipeline.Tests
{
    /// <summary>Screenshots in PlayMode, including headless CI: renders a dialogue box into a texture.</summary>
    public class ViewCaptureTests
    {
        static DialogueBoxView BuildViewPrefab(TMP_FontAsset font)
        {
            var root = new GameObject("Box", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)root.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(1500f, 320f);
            root.GetComponent<Image>().color = new Color(0.2f, 0.22f, 0.27f);
            var body = new GameObject("Body", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            body.transform.SetParent(rt, false);
            body.rectTransform.anchorMin = Vector2.zero; body.rectTransform.anchorMax = Vector2.one;
            body.rectTransform.offsetMin = new Vector2(40, 28); body.rectTransform.offsetMax = new Vector2(-40, -28);
            body.font = font; body.color = Color.white;
            var view = root.AddComponent<DialogueBoxView>();
            view.Configure(null, body, null, null, null, 34f, 38f, 34f, new[] { 1f });
            return view;
        }

        [UnityTest]
        public IEnumerator RendersTheDialogueBoxToAnImage()
        {
            Debug.Log($"[NarrativePipeline] graphics device: {SystemInfo.graphicsDeviceType}");
            if (!ViewCapture.IsSupported) Assert.Ignore("No graphics device (-nographics): screenshots are skipped.");
            var font = TMP_Settings.defaultFontAsset;
            if (font == null) Assert.Ignore("TMP Essential Resources are not imported in this project.");

            var prefab = BuildViewPrefab(font);
            using (var capture = new ViewCapture(prefab, 960, 540))
            {
                capture.View.Show(null, "Árvíztűrő tükörfúrógép.");
                yield return null;
                var tex = capture.Render();
                float coverage = capture.Coverage(tex);
                Directory.CreateDirectory(ArtifactsDir);
                File.WriteAllBytes(Path.Combine(ArtifactsDir, "view-capture-test.png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                Assert.That(coverage, Is.GreaterThan(0.05f), "the dialogue box should cover part of the image");
            }
            Object.DestroyImmediate(prefab.gameObject);
        }

        static string ArtifactsDir => Path.Combine(Path.GetDirectoryName(Application.dataPath), "artifacts", "screenshots");
    }
}
