using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace NarrativePipeline.Editor
{
    /// <summary>Finds or creates the Localization assets the pipeline writes into.</summary>
    public static class LocalizationProject
    {
        public static LocalizationSettings EnsureSettings(string directory)
        {
            var settings = LocalizationEditorSettings.ActiveLocalizationSettings;
            if (settings != null) return settings;
            EnsureFolder(directory);
            settings = UnityEngine.ScriptableObject.CreateInstance<LocalizationSettings>();
            AssetDatabase.CreateAsset(settings, directory + "/LocalizationSettings.asset");
            LocalizationEditorSettings.ActiveLocalizationSettings = settings;
            return settings;
        }

        public static Locale EnsureLocale(string code, string directory)
        {
            var existing = LocalizationEditorSettings.GetLocales().FirstOrDefault(l => l.Identifier.Code == code);
            if (existing != null) return existing;
            EnsureFolder(directory);
            var locale = Locale.CreateLocale(new LocaleIdentifier(code));
            string display = string.IsNullOrWhiteSpace(locale.LocaleName) ? code : locale.LocaleName;
            locale.name = $"{display} ({code})";
            AssetDatabase.CreateAsset(locale, $"{directory}/{locale.name}.asset");
            LocalizationEditorSettings.AddLocale(locale);
            return locale;
        }

        public static StringTableCollection EnsureCollection(string name, string directory)
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection(name);
            if (collection != null) return collection;
            EnsureFolder(directory);
            return LocalizationEditorSettings.CreateStringTableCollection(name, directory, new System.Collections.Generic.List<Locale>());
        }

        public static StringTable EnsureTable(StringTableCollection collection, Locale locale)
        {
            return (collection.GetTable(locale.Identifier) ?? collection.AddNewTable(locale.Identifier)) as StringTable;
        }

        public static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
