using System.Collections.Generic;
using System.IO;
using System.Linq;
using NarrativePipeline;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.TextCore.LowLevel;

namespace NarrativePipelineDemo.Editor
{
    /// <summary>
    /// Builds the demo's generated assets from code, so they can be recreated and reviewed:
    /// TMP essential resources, the dynamic font asset, the UI prefabs (from <see cref="DefaultDialogueUI"/>) and the Boot scene.
    /// Batch mode: <c>-executeMethod NarrativePipelineDemo.Editor.DemoAssetBuilder.BuildAll</c>.
    /// </summary>
    public static class DemoAssetBuilder
    {
        public const string FontPath = "Assets/Demo/Fonts/AtkinsonHyperlegibleNext/AtkinsonHyperlegibleNext-Variable.ttf";
        public const string FontAssetPath = "Assets/Demo/Fonts/AtkinsonHyperlegibleNext/AtkinsonHyperlegibleNext SDF.asset";
        public const string PrefabPath = "Assets/Demo/UI/DialogueBox.prefab";
        public const string SettingsMenuPath = "Assets/Demo/UI/SettingsMenu.prefab";
        public const string BootScenePath = "Assets/Demo/Scenes/Boot.unity";
        /// <summary>The main compiled story; the Ink integration writes it next to the .ink file.</summary>
        public const string StoryJsonPath = "Assets/Demo/Story/story.json";
        /// <summary>Every compiled story here is in the story menu: the main story first, then by file name.</summary>
        public const string StoryDirectory = "Assets/Demo/Story";

        /// <summary>The demo's stories in menu order.</summary>
        public static List<StoryOption> Stories() =>
            (Directory.Exists(StoryDirectory) ? Directory.GetFiles(StoryDirectory, "*.json") : new string[0])
                .Select(p => p.Replace('\\', '/'))
                .OrderBy(p => p == StoryJsonPath ? 0 : 1).ThenBy(p => p, System.StringComparer.Ordinal)
                .Select(p => new StoryOption(Path.GetFileNameWithoutExtension(p), AssetDatabase.LoadAssetAtPath<TextAsset>(p)))
                .Where(s => s.CompiledStory != null)
                .ToList();
        const string TmpEssentials = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";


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
            BuildPrefabs(font);
            BuildBootScene(font);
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

        static void BuildPrefabs(TMP_FontAsset font)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            var box = DefaultDialogueUI.BuildDialogueBox(null, font);
            PrefabUtility.SaveAsPrefabAsset(box.gameObject, PrefabPath);
            Object.DestroyImmediate(box.gameObject);
            var menu = DefaultDialogueUI.BuildSettingsMenu(null, font);
            PrefabUtility.SaveAsPrefabAsset(menu.gameObject, SettingsMenuPath);
            Object.DestroyImmediate(menu.gameObject);
        }

        /// <summary>Boot scene: camera, canvas with backdrop, dialogue box, menu button and settings menu, and the dialogue logic.</summary>
        static void BuildBootScene(TMP_FontAsset font)
        {
            var scene = EditorSceneManager.OpenScene(BootScenePath, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
                if (root.name != "Main Camera") Object.DestroyImmediate(root);

            var camera = Object.FindAnyObjectByType<Camera>();
            if (camera != null)
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.08f, 0.09f, 0.11f);
            }

            var canvas = DefaultDialogueUI.CreateCanvas();
            UseDefaultUiActionsAsset(Object.FindAnyObjectByType<InputSystemUIInputModule>());
            var root2 = (RectTransform)canvas.transform;
            DefaultDialogueUI.BuildBackdrop(root2);
            var box = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), root2)).GetComponent<DialogueBoxView>();
            var menuButton = DefaultDialogueUI.BuildMenuButton(root2, font);
            var menu = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SettingsMenuPath), root2)).GetComponent<SettingsMenuView>();

            var logic = new GameObject("Dialogue", typeof(DialogueRunner), typeof(DialoguePresenter), typeof(LocalizedDialogue));
            var runner = logic.GetComponent<DialogueRunner>();
            var stories = Stories();
            runner.CompiledStory = stories.Count > 0 ? stories[0].CompiledStory : null;
            // With more than one story, the presenter's story menu chooses what to play.
            runner.StartAutomatically = stories.Count < 2;
            var presenter = logic.GetComponent<DialoguePresenter>();
            presenter.Configure(runner, box, menu, menuButton, persist: true);
            presenter.SetStories(stories);
            logic.GetComponent<LocalizedDialogue>().Configure(presenter, "Dialogue", "UI");
            foreach (var click in canvas.GetComponentsInChildren<ClickToAdvance>(true)) click.Presenter = presenter;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        const string DefaultActionsPath = "Packages/com.unity.inputsystem/InputSystem/Runtime/Plugins/PlayerInput/DefaultInputActions.inputactions";

        /// <summary>Points the UI module at the Input System's default actions asset, as the Inspector does (no inline copy in the scene).</summary>
        static void UseDefaultUiActionsAsset(InputSystemUIInputModule module)
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(DefaultActionsPath);
            var refs = AssetDatabase.LoadAllAssetsAtPath(DefaultActionsPath).OfType<InputActionReference>().ToList();
            InputActionReference Ref(string action) => refs.FirstOrDefault(r => r.action != null && r.action.name == action && r.action.actionMap.name == "UI");
            module.actionsAsset = asset;
            module.point = Ref("Point");
            module.leftClick = Ref("Click");
            module.middleClick = Ref("MiddleClick");
            module.rightClick = Ref("RightClick");
            module.scrollWheel = Ref("ScrollWheel");
            module.move = Ref("Navigate");
            module.submit = Ref("Submit");
            module.cancel = Ref("Cancel");
            module.trackedDevicePosition = Ref("TrackedDevicePosition");
            module.trackedDeviceOrientation = Ref("TrackedDeviceOrientation");
        }
    }
}
