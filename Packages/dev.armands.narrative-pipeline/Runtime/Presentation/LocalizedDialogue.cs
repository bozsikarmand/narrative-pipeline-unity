using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace NarrativePipeline
{
    /// <summary>
    /// Connects a <see cref="DialoguePresenter"/> to Unity Localization: offers the available locales in the settings
    /// menu, applies the reader's saved language, and follows the dialogue and UI String Tables through
    /// <see cref="LocalizedStringTable"/> (loaded asynchronously, WebGL-safe, reloaded on every locale change).
    /// Without Localization settings in the project, the presenter shows the Ink source text.
    /// </summary>
    [AddComponentMenu("Narrative Pipeline/Localized Dialogue")]
    public sealed class LocalizedDialogue : MonoBehaviour
    {
        [SerializeField] DialoguePresenter presenter;
        [SerializeField] string tableCollection = "Dialogue";
        [Tooltip("Optional String Table collection for menu texts and speaker names (keys such as settings.title).")]
        [SerializeField] string uiTableCollection = "UI";

        LocalizedStringTable dialogueTable, uiStrings;
        StringTable uiTable;
        bool uiPending;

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
            var saved = LocalizationSettings.AvailableLocales.Locales.FirstOrDefault(l => l.Identifier.Code == presenter.Settings.locale);
            if (saved != null && saved != LocalizationSettings.SelectedLocale) LocalizationSettings.SelectedLocale = saved;
            presenter.Settings.locale = LocalizationSettings.SelectedLocale ? LocalizationSettings.SelectedLocale.Identifier.Code : presenter.Settings.locale;

            presenter.LocaleRequested += OnLocaleRequested;
            if (presenter.SettingsMenu) presenter.SettingsMenu.UiText = UiText;

            if (!string.IsNullOrEmpty(uiTableCollection))
            {
                uiStrings = new LocalizedStringTable(uiTableCollection);
                uiStrings.TableChanged += OnUiTableChanged;
            }
            dialogueTable = new LocalizedStringTable(tableCollection);
            dialogueTable.TableChanged += OnDialogueTableChanged;
        }

        void OnDestroy()
        {
            if (presenter) presenter.LocaleRequested -= OnLocaleRequested;
            if (dialogueTable != null) dialogueTable.TableChanged -= OnDialogueTableChanged;
            if (uiStrings != null) uiStrings.TableChanged -= OnUiTableChanged;
        }

        void OnLocaleRequested(string code)
        {
            var locale = LocalizationSettings.AvailableLocales.Locales.FirstOrDefault(l => l.Identifier.Code == code);
            if (locale != null) LocalizationSettings.SelectedLocale = locale;
        }

        void OnDialogueTableChanged(StringTable table)
        {
            if (table == null)
            {
                Debug.LogWarning($"[NarrativePipeline] String table '{tableCollection}' is missing for '{LocalizationSettings.SelectedLocale?.Identifier.Code}'; showing the source text.");
                presenter.Localizer = SourceTextLocalizer.Instance;
                return;
            }
            var runner = presenter.Runner;
            presenter.Localizer = new StringTableLineLocalizer(table,
                new System.Func<Ink.Runtime.Story>(() => runner != null && runner.Session != null ? runner.Session.Story : null));
            presenter.Settings.locale = table.LocaleIdentifier.Code;
            if (uiPending) ApplyUiTable();
        }

        void OnUiTableChanged(StringTable table)
        {
            uiTable = table;
            // After a locale change the UI table often arrives first. Redrawing now would show the line in the
            // source language (the old dialogue table is already unloaded), so wait for the dialogue table and
            // switch both at once.
            uiPending = table != null && presenter.Localizer is StringTableLineLocalizer current &&
                        (!current.IsAlive || current.Table.LocaleIdentifier != table.LocaleIdentifier);
            if (!uiPending) ApplyUiTable();
        }

        void ApplyUiTable()
        {
            uiPending = false;
            if (presenter.SettingsMenu) presenter.SettingsMenu.Refresh();
            presenter.UiText = UiText; // redraws speaker names and the end screen
            var menuLabel = presenter.MenuButtonLabel;
            if (menuLabel) menuLabel.text = UiText("menu.settings", NarrativePipeline.UiText.Default("menu.settings"));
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
