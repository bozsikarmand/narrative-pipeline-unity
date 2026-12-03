using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NarrativePipeline
{
    /// <summary>
    /// The text boxes a dialogue UI renders into. The render check measures every translated line in exactly
    /// these components, at every text scale listed in <see cref="TextScaleSteps"/>.
    /// </summary>
    [AddComponentMenu("Narrative Pipeline/Dialogue Box View")]
    public sealed class DialogueBoxView : MonoBehaviour
    {
        [SerializeField] TMP_Text speakerText;
        [SerializeField] TMP_Text bodyText;
        [Tooltip("Parent for spawned choice buttons.")]
        [SerializeField] RectTransform choicesRoot;
        [Tooltip("Inactive button used as the template for choices; its label is measured for choice texts.")]
        [SerializeField] Button choiceTemplate;
        [SerializeField] TMP_Text choiceLabel;

        [Tooltip("Font sizes at text scale 1.")]
        [SerializeField] float speakerFontSize = 34f;
        [SerializeField] float bodyFontSize = 38f;
        [SerializeField] float choiceFontSize = 34f;

        [Tooltip("Text scales the player can choose; every line must fit at each of them.")]
        [SerializeField] float[] textScaleSteps = { 1f, 1.25f, 1.5f };

        public TMP_Text SpeakerText => speakerText;
        public TMP_Text BodyText => bodyText;
        public RectTransform ChoicesRoot => choicesRoot;
        public Button ChoiceTemplate => choiceTemplate;
        public TMP_Text ChoiceLabel => choiceLabel;
        public float[] TextScaleSteps => textScaleSteps;
        public float BodyFontSize => bodyFontSize;
        public float ChoiceFontSize => choiceFontSize;

        public void Configure(TMP_Text speaker, TMP_Text body, RectTransform choices, Button template, TMP_Text label,
            float speakerSize, float bodySize, float choiceSize, float[] scales)
        {
            speakerText = speaker; bodyText = body; choicesRoot = choices; choiceTemplate = template; choiceLabel = label;
            speakerFontSize = speakerSize; bodyFontSize = bodySize; choiceFontSize = choiceSize;
            textScaleSteps = scales;
        }

        readonly List<Button> spawnedChoices = new List<Button>();

        /// <summary>Shows a line and its choices (pass null or empty for none). Already localized text.</summary>
        public void Show(string speaker, string body, IReadOnlyList<string> choices = null)
        {
            if (speakerText)
            {
                speakerText.text = speaker ?? string.Empty;
                speakerText.gameObject.SetActive(!string.IsNullOrEmpty(speaker));
            }
            if (bodyText) bodyText.text = body ?? string.Empty;
            foreach (var b in spawnedChoices) if (b) DestroyNow(b.gameObject);
            spawnedChoices.Clear();
            if (choices == null || !choiceTemplate || !choicesRoot) return;
            foreach (var text in choices)
            {
                var button = Instantiate(choiceTemplate, choicesRoot);
                button.gameObject.SetActive(true);
                var label = button.GetComponentInChildren<TMP_Text>(true);
                if (label) label.text = text;
                spawnedChoices.Add(button);
            }
        }

        public IReadOnlyList<Button> ChoiceButtons => spawnedChoices;

        static void DestroyNow(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }

        /// <summary>Applies a text scale to the speaker, body and choice template.</summary>
        public void ApplyTextScale(float scale)
        {
            if (speakerText) speakerText.fontSize = speakerFontSize * scale;
            if (bodyText) bodyText.fontSize = bodyFontSize * scale;
            if (choiceLabel) choiceLabel.fontSize = choiceFontSize * scale;
        }
    }
}
