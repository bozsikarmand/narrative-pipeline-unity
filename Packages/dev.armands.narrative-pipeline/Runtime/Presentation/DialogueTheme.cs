using System;
using UnityEngine;

namespace NarrativePipeline
{
    /// <summary>Colours of the dialogue UI. <see cref="HighContrast"/> is pure black and white with a yellow focus frame.</summary>
    [Serializable]
    public struct DialogueTheme
    {
        public Color panel;
        public Color text;
        public Color speaker;
        public Color choice;
        public Color choiceText;
        public Color focus;

        public static DialogueTheme Default => new DialogueTheme
        {
            panel = new Color(0.07f, 0.07f, 0.09f, 0.92f),
            text = new Color(0.96f, 0.96f, 0.94f, 1f),
            speaker = new Color(1f, 0.84f, 0.45f, 1f),
            choice = new Color(0.16f, 0.17f, 0.21f, 1f),
            choiceText = new Color(0.96f, 0.96f, 0.94f, 1f),
            focus = new Color(1f, 0.84f, 0.45f, 1f),
        };

        public static DialogueTheme HighContrast => new DialogueTheme
        {
            panel = Color.black,
            text = Color.white,
            speaker = new Color(1f, 1f, 0f, 1f),
            choice = Color.black,
            choiceText = Color.white,
            focus = new Color(1f, 1f, 0f, 1f),
        };
    }
}
