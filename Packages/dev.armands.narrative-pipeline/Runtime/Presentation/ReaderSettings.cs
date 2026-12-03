using System;
using UnityEngine;

namespace NarrativePipeline
{
    /// <summary>The reader's accessibility and language choices. Stored in PlayerPrefs as JSON.</summary>
    [Serializable]
    public sealed class ReaderSettings
    {
        public const string PrefsKey = "NarrativePipeline.ReaderSettings";

        /// <summary>Characters per second for each text speed step; 0 shows the whole line at once.</summary>
        public static readonly float[] SpeedSteps = { 25f, 50f, 100f, 0f };

        public int textSpeedIndex = 1;
        /// <summary>Index into the dialogue box's text scale steps.</summary>
        public int textScaleIndex;
        public bool highContrast;
        /// <summary>Locale code such as <c>hu</c>; empty means the project default.</summary>
        public string locale = string.Empty;

        public float CharactersPerSecond => SpeedSteps[Mathf.Clamp(textSpeedIndex, 0, SpeedSteps.Length - 1)];
        public bool InstantText => CharactersPerSecond <= 0f;

        public ReaderSettings Clone() => (ReaderSettings)MemberwiseClone();

        public static ReaderSettings Load()
        {
            string json = PlayerPrefs.GetString(PrefsKey, null);
            if (string.IsNullOrEmpty(json)) return new ReaderSettings();
            try { return JsonUtility.FromJson<ReaderSettings>(json) ?? new ReaderSettings(); }
            catch (ArgumentException) { return new ReaderSettings(); }
        }

        public void Save()
        {
            PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }
    }
}
