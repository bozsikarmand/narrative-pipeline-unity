using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace NarrativePipeline
{
    /// <summary>
    /// Builds the default text-first dialogue UI from code: dialogue box with choices, settings menu, menu button and a
    /// click-to-continue backdrop. Used for the demo's prefabs and by tests, so both use exactly the same UI.
    /// </summary>
    public static class DefaultDialogueUI
    {
        public const float SpeakerSize = 34f, BodySize = 38f, ChoiceSize = 34f;
        public static readonly float[] TextScales = { 1f, 1.25f, 1.5f };

        public sealed class Parts
        {
            public Canvas Canvas;
            public ClickToAdvance Backdrop;
            public DialogueBoxView Box;
            public Button MenuButton;
            public SettingsMenuView Menu;

            /// <summary>Points the click-to-continue areas at <paramref name="presenter"/>.</summary>
            public void Connect(DialoguePresenter presenter)
            {
                foreach (var c in Canvas.GetComponentsInChildren<ClickToAdvance>(true)) c.Presenter = presenter;
            }
        }

        /// <summary>A screen-space overlay canvas scaled for 1920×1080, plus an Input System event system if there is none.</summary>
        public static Canvas CreateCanvas(string name = "Dialogue UI")
        {
            var canvas = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            if (Object.FindAnyObjectByType<EventSystem>() == null) CreateEventSystem();
            return canvas;
        }

        public static EventSystem CreateEventSystem()
        {
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            // In the Editor, assign an actions asset instead (an inline copy would be saved into the scene).
            if (Application.isPlaying) go.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            return go.GetComponent<EventSystem>();
        }

        public static Parts Build(Canvas canvas, TMP_FontAsset font)
        {
            var parts = new Parts { Canvas = canvas };
            var root = (RectTransform)canvas.transform;
            parts.Backdrop = BuildBackdrop(root);
            parts.Box = BuildDialogueBox(root, font);
            parts.MenuButton = BuildMenuButton(root, font);
            parts.Menu = BuildSettingsMenu(root, font);
            return parts;
        }

        public static ClickToAdvance BuildBackdrop(RectTransform parent)
        {
            var go = new GameObject("Backdrop", typeof(RectTransform), typeof(Image), typeof(ClickToAdvance));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            Stretch(rt);
            go.GetComponent<Image>().color = Color.clear; // invisible, but still receives clicks
            return go.GetComponent<ClickToAdvance>();
        }

        public static DialogueBoxView BuildDialogueBox(RectTransform parent, TMP_FontAsset font)
        {
            var root = new GameObject("DialogueBox", typeof(RectTransform), typeof(Image), typeof(ClickToAdvance), typeof(DialogueBoxView));
            var rt = (RectTransform)root.transform;
            if (parent) rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(1500f, 320f);
            rt.anchoredPosition = new Vector2(0f, 40f);
            var panel = root.GetComponent<Image>();

            var speaker = NewText("Speaker", rt, font, SpeakerSize, FontStyles.Bold);
            Place(speaker.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -64), new Vector2(-40, -16));
            var body = NewText("Body", rt, font, BodySize, FontStyles.Normal);
            Place(body.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(40, 28), new Vector2(-40, -72));

            // Choices stack upwards from the top edge of the box.
            var choices = new GameObject("Choices", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
            choices.SetParent(rt, false);
            choices.anchorMin = new Vector2(0, 1); choices.anchorMax = new Vector2(1, 1);
            choices.pivot = new Vector2(0.5f, 0f);
            choices.anchoredPosition = new Vector2(0, 16); choices.sizeDelta = Vector2.zero;
            var layout = choices.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 12; layout.childControlHeight = false; layout.childControlWidth = true;
            layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
            choices.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var button = NewButton("ChoiceTemplate", choices, new Vector2(1500f, 96f)); // one label line fits at the largest text scale
            var label = NewText("Label", (RectTransform)button.transform, font, ChoiceSize, FontStyles.Normal);
            Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(28, 10), new Vector2(-28, -10));
            label.alignment = TextAlignmentOptions.MidlineLeft;
            button.gameObject.SetActive(false);

            var view = root.GetComponent<DialogueBoxView>();
            view.Configure(speaker, body, choices, button, label, SpeakerSize, BodySize, ChoiceSize, (float[])TextScales.Clone());
            view.ConfigurePanel(panel);
            view.SetHighContrast(false);
            return view;
        }

        public static Button BuildMenuButton(RectTransform parent, TMP_FontAsset font)
        {
            var button = NewButton("MenuButton", parent, new Vector2(260f, 72f));
            var rt = (RectTransform)button.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-32f, -32f);
            var label = NewText("Label", rt, font, 30f, FontStyles.Normal);
            Stretch(label.rectTransform);
            label.alignment = TextAlignmentOptions.Center;
            label.text = "Settings";
            return button;
        }

        public static SettingsMenuView BuildSettingsMenu(RectTransform parent, TMP_FontAsset font)
        {
            var root = new GameObject("SettingsMenu", typeof(RectTransform), typeof(SettingsMenuView));
            var rt = (RectTransform)root.transform;
            if (parent) rt.SetParent(parent, false);
            Stretch(rt);

            // Dims the game and blocks clicks to the backdrop while the menu is open.
            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            var prt = (RectTransform)panel.transform;
            prt.SetParent(rt, false);
            Stretch(prt);
            panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.7f);

            var window = new GameObject("Window", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            var wrt = (RectTransform)window.transform;
            wrt.SetParent(prt, false);
            wrt.anchorMin = wrt.anchorMax = wrt.pivot = new Vector2(0.5f, 0.5f);
            wrt.sizeDelta = new Vector2(1000f, 0f);
            var wl = window.GetComponent<VerticalLayoutGroup>();
            wl.padding = new RectOffset(48, 48, 40, 48); wl.spacing = 16;
            wl.childControlHeight = false; wl.childControlWidth = true; wl.childForceExpandHeight = false; wl.childForceExpandWidth = true;
            window.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var title = NewText("Title", wrt, font, ChoiceSize * 1.2f, FontStyles.Bold);
            title.rectTransform.sizeDelta = new Vector2(0f, 80f);
            title.alignment = TextAlignmentOptions.MidlineLeft;

            OptionStepper Row(string name)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(SelectionOutline), typeof(OptionStepper));
                var r = (RectTransform)go.transform;
                r.SetParent(wrt, false);
                r.sizeDelta = new Vector2(0f, 84f);
                ConfigureOutline(go.GetComponent<Outline>());
                var labelText = NewText("Label", r, font, ChoiceSize, FontStyles.Normal);
                Place(labelText.rectTransform, Vector2.zero, new Vector2(0.55f, 1f), new Vector2(28, 0), Vector2.zero);
                labelText.alignment = TextAlignmentOptions.MidlineLeft;
                var valueText = NewText("Value", r, font, ChoiceSize, FontStyles.Bold);
                Place(valueText.rectTransform, new Vector2(0.55f, 0f), Vector2.one, Vector2.zero, new Vector2(-28, 0));
                valueText.alignment = TextAlignmentOptions.MidlineRight;
                var stepper = go.GetComponent<OptionStepper>();
                stepper.targetGraphic = go.GetComponent<Image>();
                stepper.transition = Selectable.Transition.None;
                stepper.Configure(labelText, valueText);
                return stepper;
            }

            var speed = Row("TextSpeed");
            var size = Row("TextSize");
            var contrast = Row("HighContrast");
            var language = Row("Language");
            var close = NewButton("Close", wrt, new Vector2(0f, 84f));
            var closeLabel = NewText("Label", (RectTransform)close.transform, font, ChoiceSize, FontStyles.Normal);
            Stretch(closeLabel.rectTransform);
            closeLabel.alignment = TextAlignmentOptions.Center;
            closeLabel.text = "Close";

            var view = root.GetComponent<SettingsMenuView>();
            view.Configure(panel, window.GetComponent<Image>(), title, speed, size, contrast, language, close);
            view.ApplyTheme(DialogueTheme.Default);
            panel.SetActive(false);
            return view;
        }

        static Button NewButton(string name, RectTransform parent, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(SelectionOutline), typeof(Button));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = size;
            ConfigureOutline(go.GetComponent<Outline>());
            var button = go.GetComponent<Button>();
            button.targetGraphic = go.GetComponent<Image>();
            button.transition = Selectable.Transition.None; // focus is shown by the outline, in every theme
            go.GetComponent<Image>().color = DialogueTheme.Default.choice;
            return button;
        }

        static void ConfigureOutline(Outline outline)
        {
            outline.effectColor = DialogueTheme.Default.focus;
            outline.effectDistance = new Vector2(5f, -5f);
            outline.enabled = false;
        }

        static TextMeshProUGUI NewText(string name, RectTransform parent, TMP_FontAsset font, float size, FontStyles style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            if (font) t.font = font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = DialogueTheme.Default.text;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.alignment = TextAlignmentOptions.TopLeft;
            t.raycastTarget = false;
            t.text = string.Empty;
            return t;
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        }

        static void Place(RectTransform r, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
        {
            r.anchorMin = min; r.anchorMax = max; r.offsetMin = offMin; r.offsetMax = offMax;
        }
    }
}
