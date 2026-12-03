using TMPro;
using UnityEngine;

namespace NarrativePipeline
{
    /// <summary>Typewriter effect on a TextMeshPro text via <c>maxVisibleCharacters</c>; rich-text tags are not counted.</summary>
    public sealed class TextReveal
    {
        TMP_Text text;
        float visible;
        float charactersPerSecond;
        bool revealing;

        public bool IsRevealing => revealing && text != null;

        /// <summary>Starts revealing the text's current content; <paramref name="charactersPerSecond"/> ≤ 0 shows it at once.</summary>
        public void Begin(TMP_Text target, float charactersPerSecond)
        {
            text = target;
            this.charactersPerSecond = charactersPerSecond;
            visible = 0f;
            revealing = text != null && charactersPerSecond > 0f && !string.IsNullOrEmpty(text.text);
            if (text != null) text.maxVisibleCharacters = revealing ? 0 : int.MaxValue;
        }

        public void Tick(float deltaTime)
        {
            if (!IsRevealing) return;
            visible += deltaTime * charactersPerSecond;
            // The character count is only known once TextMeshPro has generated the text, so it is read every frame.
            int total = text.textInfo != null ? text.textInfo.characterCount : 0;
            if (total == 0 && visible <= text.text.Length) return;
            if (visible >= total) Complete();
            else text.maxVisibleCharacters = Mathf.FloorToInt(visible);
        }

        public void Complete()
        {
            if (text != null) text.maxVisibleCharacters = int.MaxValue;
            revealing = false;
        }
    }
}
