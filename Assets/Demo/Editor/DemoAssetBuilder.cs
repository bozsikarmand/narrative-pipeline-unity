using System.IO;
using NarrativePipeline;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace NarrativePipelineDemo.Editor
{
    /// <summary>
    /// Builds the demo's generated assets from code, so they can be recreated and reviewed:
    /// TMP essential resources, the dynamic font asset and the dialogue box prefab.
    /// Batch mode: <c>-executeMethod NarrativePipelineDemo.Editor.DemoAssetBuilder.BuildAll</c>.
    /// </summary>
    public static class DemoAssetBuilder
    {
        public const string FontPath = "Assets/Demo/Fonts/AtkinsonHyperlegibleNext/AtkinsonHyperlegibleNext-Variable.ttf";
        public const string FontAssetPath = "Assets/Demo/Fonts/AtkinsonHyperlegibleNext/AtkinsonHyperlegibleNext SDF.asset";
        public const string PrefabPath = "Assets/Demo/UI/DialogueBox.prefab";
        const string TmpEssentials = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";

        static readonly Color Panel = new Color(0.07f, 0.07f, 0.09f, 0.92f);
        static readonly Color ChoicePanel = new Color(0.16f, 0.17f, 0.21f, 1f);
        static readonly Color Text = new Color(0.96f, 0.96f, 0.94f, 1f);
        static readonly Color Accent = new Color(1f, 0.84f, 0.45f, 1f);

        [MenuItem("Tools/Narrative Pipeline Demo/Rebuild Demo Assets")]
        public static void BuildAll()
        {
            if (!File.Exists(TmpSettingsPath))
            {
                // The package import finishes after this call returns, so building has to wait for the next run.
                ImportTmpEssentials();
                Debug.LogWarning("[Demo] Imported TMP Essential Resources; run Rebuild Demo Assets again.");
                return;
            }
            var font = EnsureFontAsset();
            BuildDialogueBox(font);
            AssetDatabase.SaveAssets();
            Debug.Log("[Demo] Demo assets rebuilt.");
        }

        const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";

        public static void ImportTmpEssentials()
        {
            if (File.Exists(TmpSettingsPath)) return;
            UnityEditor.AssetPackage.Package.Import(TmpEssentials, false);
        }

        /// <summary>
        /// Batch mode (without <c>-quit</c>): <c>-executeMethod NarrativePipelineDemo.Editor.DemoAssetBuilder.ImportTmpEssentialsAndExit</c>.
        /// The import runs asynchronously, so the editor exits from the completion callback.
        /// </summary>
        public static void ImportTmpEssentialsAndExit()
        {
            if (File.Exists(TmpSettingsPath)) { EditorApplication.Exit(0); return; }
            AssetDatabase.importPackageCompleted += _ => { AssetDatabase.Refresh(); EditorApplication.Exit(File.Exists(TmpSettingsPath) ? 0 : 1); };
            AssetDatabase.importPackageFailed += (_, error) => { Debug.LogError(error); EditorApplication.Exit(1); };
            ImportTmpEssentials();
        }

        static TMP_FontAsset EnsureFontAsset()
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (existing != null) return existing;

            var source = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            var asset = TMP_FontAsset.CreateFontAsset(source, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            asset.name = Path.GetFileNameWithoutExtension(FontAssetPath);
            AssetDatabase.CreateAsset(asset, FontAssetPath);
            // The atlas texture and material are sub-assets of the font asset.
            foreach (var tex in asset.atlasTextures) { tex.name = asset.name + " Atlas"; AssetDatabase.AddObjectToAsset(tex, asset); }
            asset.material.name = asset.name + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            // Glyphs added while editing are dropped at build time, so the atlas does not grow in git.
            var fontSo = new SerializedObject(asset);
            fontSo.FindProperty("m_ClearDynamicDataOnBuild").boolValue = true;
            fontSo.ApplyModifiedPropertiesWithoutUndo();

            var settings = TMP_Settings.instance;
            if (settings != null)
            {
                var so = new SerializedObject(settings);
                so.FindProperty("m_defaultFontAsset").objectReferenceValue = asset;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            return asset;
        }

        static void BuildDialogueBox(TMP_FontAsset font)
        {
            var root = new GameObject("DialogueBox", typeof(RectTransform), typeof(Image), typeof(DialogueBoxView));
            var rt = (RectTransform)root.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(1500f, 320f);
            rt.anchoredPosition = new Vector2(0f, 40f);
            root.GetComponent<Image>().color = Panel;

            var speaker = NewText("Speaker", rt, font, 34f, FontStyles.Bold, Accent);
            Place(speaker.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -64), new Vector2(-40, -16));

            var body = NewText("Body", rt, font, 38f, FontStyles.Normal, Text);
            Place(body.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(40, 28), new Vector2(-40, -72));

            var choices = new GameObject("Choices", typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            choices.SetParent(rt, false);
            choices.anchorMin = new Vector2(0, 1); choices.anchorMax = new Vector2(1, 1);
            choices.pivot = new Vector2(0.5f, 0f);
            choices.anchoredPosition = new Vector2(0, 16); choices.sizeDelta = new Vector2(0, 0);
            var layout = choices.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 12; layout.childControlHeight = false; layout.childControlWidth = true; layout.childForceExpandHeight = false;

            var button = new GameObject("ChoiceTemplate", typeof(RectTransform), typeof(Image), typeof(Button));
            var brt = (RectTransform)button.transform;
            brt.SetParent(choices, false);
            brt.sizeDelta = new Vector2(1500f, 96f); // one label line fits at the largest text scale
            button.GetComponent<Image>().color = ChoicePanel;
            var label = NewText("Label", brt, font, 34f, FontStyles.Normal, Text);
            Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(28, 10), new Vector2(-28, -10));
            label.alignment = TextAlignmentOptions.MidlineLeft;
            button.SetActive(false);

            root.GetComponent<DialogueBoxView>().Configure(speaker, body, choices, button.GetComponent<Button>(), label,
                34f, 38f, 34f, new[] { 1f, 1.25f, 1.5f });

            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
        }

        static TextMeshProUGUI NewText(string name, RectTransform parent, TMP_FontAsset font, float size, FontStyles style, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.font = font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.alignment = TextAlignmentOptions.TopLeft;
            t.text = string.Empty;
            return t;
        }

        static void Place(RectTransform r, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
        {
            r.anchorMin = min; r.anchorMax = max; r.offsetMin = offMin; r.offsetMax = offMax;
        }
    }
}
