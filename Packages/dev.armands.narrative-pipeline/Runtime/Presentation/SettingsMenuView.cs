using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NarrativePipeline
{
    /// <summary>A language the reader can pick: locale code and its name in that language.</summary>
    public readonly struct LocaleOption
    {
        public readonly string Code;
        public readonly string Name;
        public LocaleOption(string code, string name) { Code = code; Name = name; }
    }

    /// <summary>
    /// Reader settings: text speed (including instant), text size, high contrast and language. Every row is an
    /// <see cref="OptionStepper"/>, so the menu works the same with keyboard, controller and mouse.
    /// </summary>
    [AddComponentMenu("Narrative Pipeline/Settings Menu View")]
    public sealed class SettingsMenuView : MonoBehaviour
    {
        [SerializeField] GameObject panel;
        [SerializeField] Image background;
        [SerializeField] TMP_Text title;
        [SerializeField] OptionStepper speed;
        [SerializeField] OptionStepper size;
        [SerializeField] OptionStepper contrast;
        [SerializeField] OptionStepper language;
        [SerializeField] Button closeButton;

        ReaderSettings settings;
        float[] scales = { 1f };
        IReadOnlyList<LocaleOption> locales = Array.Empty<LocaleOption>();
        GameObject previousSelection;

        /// <summary>UI text lookup (key, English fallback). Replace it to localize the menu.</summary>
        public Func<string, string, string> UiText = (key, fallback) => fallback;

        public bool IsOpen => panel != null && panel.activeSelf;
        public OptionStepper Speed => speed;
        public OptionStepper Size => size;
        public OptionStepper Contrast => contrast;
        public OptionStepper Language => language;
        public Button CloseButton => closeButton;

        /// <summary>Raised with a copy of the settings after every change.</summary>
        public event Action<ReaderSettings> Changed;
        public event Action Closed;

        public void Configure(GameObject panelRoot, Image panelBackground, TMP_Text titleText, OptionStepper speedRow, OptionStepper sizeRow,
            OptionStepper contrastRow, OptionStepper languageRow, Button close)
        {
            panel = panelRoot; background = panelBackground; title = titleText;
            speed = speedRow; size = sizeRow; contrast = contrastRow; language = languageRow; closeButton = close;
            Wire();
        }

        bool wired;

        void Awake()
        {
            Wire();
            if (panel) panel.SetActive(false);
        }

        /// <summary>Subscribes to the rows once; runs from Awake (prefab instance) or Configure (built from code).</summary>
        void Wire()
        {
            if (wired || speed == null) return;
            wired = true;
            if (speed) speed.Changed += i => Change(s => s.textSpeedIndex = i);
            if (size) size.Changed += i => Change(s => s.textScaleIndex = i);
            if (contrast) contrast.Changed += i => Change(s => s.highContrast = i == 1);
            if (language) language.Changed += i => Change(s => s.locale = locales.Count > i ? locales[i].Code : s.locale);
            if (closeButton) closeButton.onClick.AddListener(Close);
        }

        public void Open(ReaderSettings current, float[] textScales, IReadOnlyList<LocaleOption> availableLocales)
        {
            settings = current.Clone();
            scales = textScales != null && textScales.Length > 0 ? textScales : new[] { 1f };
            locales = availableLocales ?? Array.Empty<LocaleOption>();
            Refresh();
            previousSelection = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            panel.SetActive(true);
            if (EventSystem.current && speed) EventSystem.current.SetSelectedGameObject(speed.gameObject);
        }

        public void Close()
        {
            if (!IsOpen) return;
            panel.SetActive(false);
            if (EventSystem.current)
                EventSystem.current.SetSelectedGameObject(previousSelection && previousSelection.activeInHierarchy ? previousSelection : null);
            Closed?.Invoke();
        }

        /// <summary>Re-reads labels and values, e.g. after the language changed.</summary>
        public void Refresh()
        {
            if (settings == null) return;
            if (title) title.text = UiText("settings.title", "Settings");
            speed?.SetOptions(UiText("settings.speed", "Text speed"), new[]
            {
                UiText("settings.speed.slow", "Slow"), UiText("settings.speed.normal", "Normal"),
                UiText("settings.speed.fast", "Fast"), UiText("settings.speed.instant", "Instant"),
            }, settings.textSpeedIndex);
            size?.SetOptions(UiText("settings.size", "Text size"),
                scales.Select(s => (s * 100f).ToString("0", CultureInfo.InvariantCulture) + "%").ToArray(), settings.textScaleIndex);
            contrast?.SetOptions(UiText("settings.contrast", "High contrast"),
                new[] { UiText("settings.off", "Off"), UiText("settings.on", "On") }, settings.highContrast ? 1 : 0);
            if (language)
            {
                language.gameObject.SetActive(locales.Count > 1);
                int current = Math.Max(0, locales.ToList().FindIndex(l => l.Code == settings.locale));
                language.SetOptions(UiText("settings.language", "Language"), locales.Select(l => l.Name).ToArray(), current);
            }
            if (closeButton)
            {
                var label = closeButton.GetComponentInChildren<TMP_Text>(true);
                if (label) label.text = UiText("settings.close", "Close");
            }
        }

        public void ApplyTheme(DialogueTheme theme)
        {
            if (background) background.color = theme.panel;
            if (title) title.color = theme.speaker;
            foreach (var row in new Selectable[] { speed, size, contrast, language, closeButton })
            {
                if (!row) continue;
                if (row.targetGraphic) row.targetGraphic.color = theme.choice;
                foreach (var t in row.GetComponentsInChildren<TMP_Text>(true)) t.color = theme.choiceText;
                var frame = row.GetComponent<SelectionOutline>();
                if (frame) frame.Color = theme.focus;
            }
        }

        public void ApplyTextScale(float scale, float baseSize)
        {
            foreach (var t in GetComponentsInChildren<TMP_Text>(true)) t.fontSize = baseSize * scale * (t == title ? 1.2f : 1f);
        }

        void Change(Action<ReaderSettings> change)
        {
            if (settings == null) return;
            change(settings);
            Changed?.Invoke(settings.Clone());
        }
    }
}
