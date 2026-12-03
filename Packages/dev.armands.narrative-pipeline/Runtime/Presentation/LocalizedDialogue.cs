using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace NarrativePipeline
{
    /// <summary>
    /// Connects a <see cref="DialoguePresenter"/> to Unity Localization: offers the available locales in the settings
    /// menu, applies the reader's saved language, and loads the dialogue String Table asynchronously (WebGL-safe).
    /// Without Localization settings in the project, the presenter shows the Ink source text.
    /// </summary>
    [AddComponentMenu("Narrative Pipeline/Localized Dialogue")]
    public sealed class LocalizedDialogue : MonoBehaviour
    {
        [SerializeField] DialoguePresenter presenter;
        [SerializeField] string tableCollection = "Dialogue";
        [Tooltip("Optional String Table collection for menu texts (keys such as settings.title).")]
        [SerializeField] string uiTableCollection = "UI";

        UnityEngine.Localization.Tables.StringTable uiTable;

        public void Configure(DialoguePresenter dialoguePresenter, string dialogueTable, string uiTable)
        {
            presenter = dialoguePresenter; tableCollection = dialogueTable; uiTableCollection = uiTable;
        }

        IEnumerator Start()
        {
            if (presenter == null || !LocalizationSettings.HasSettings) yield break;
            yield return LocalizationSettings.InitializationOperation;

            presenter.Locales = LocalizationSettings.AvailableLocales.Locales
                .Select(l => new LocaleOption(l.Identifier.Code, NativeName(l))).ToList();
            string wanted = presenter.Settings.locale;
            var saved = LocalizationSettings.AvailableLocales.Locales.FirstOrDefault(l => l.Identifier.Code == wanted);
            if (saved != null && saved != LocalizationSettings.SelectedLocale) LocalizationSettings.SelectedLocale = saved;

            presenter.LocaleRequested += OnLocaleRequested;
            LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
            if (presenter.SettingsMenu) presenter.SettingsMenu.UiText = UiText;
            yield return Load();
        }

        void OnDestroy()
        {
            if (presenter) presenter.LocaleRequested -= OnLocaleRequested;
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        }

        void OnLocaleRequested(string code)
        {
            var locale = LocalizationSettings.AvailableLocales.Locales.FirstOrDefault(l => l.Identifier.Code == code);
            if (locale != null) LocalizationSettings.SelectedLocale = locale;
        }

        void OnLocaleChanged(Locale _)
        {
            if (isActiveAndEnabled) StartCoroutine(Load());
        }

        IEnumerator Load()
        {
            if (!string.IsNullOrEmpty(uiTableCollection))
            {
                var ui = LocalizationSettings.StringDatabase.GetTableAsync(uiTableCollection);
                yield return ui;
                uiTable = ui.Result;
            }
            var op = LocalizationSettings.StringDatabase.GetTableAsync(tableCollection);
            yield return op;
            var runner = presenter.Runner;
            presenter.Localizer = op.Result != null
                ? new StringTableLineLocalizer(op.Result, new System.Func<Ink.Runtime.Story>(() => runner != null && runner.Session != null ? runner.Session.Story : null))
                : (ILineLocalizer)SourceTextLocalizer.Instance;
            presenter.Settings.locale = LocalizationSettings.SelectedLocale ? LocalizationSettings.SelectedLocale.Identifier.Code : presenter.Settings.locale;
            if (presenter.SettingsMenu) presenter.SettingsMenu.Refresh();
            var menuLabel = presenter.MenuButtonLabel;
            if (menuLabel) menuLabel.text = UiText("menu.settings", "Settings");
        }

        string UiText(string key, string fallback)
        {
            var value = uiTable != null ? uiTable.GetEntry(key)?.Value : null;
            return string.IsNullOrEmpty(value) ? fallback : value;
        }

        static string NativeName(Locale l)
        {
            var culture = l.Identifier.CultureInfo;
            if (culture == null) return l.LocaleName;
            string name = culture.NativeName;
            return name.Length > 0 ? char.ToUpper(name[0], culture) + name.Substring(1) : l.LocaleName;
        }
    }
}
