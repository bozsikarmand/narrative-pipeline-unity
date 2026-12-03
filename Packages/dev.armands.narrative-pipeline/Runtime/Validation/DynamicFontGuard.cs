using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace NarrativePipeline
{
    /// <summary>
    /// Measuring or drawing text adds glyphs to dynamic font assets, and in the Editor that data is saved into the asset.
    /// Dynamic fonts whose data is disposable (empty before, or marked "Clear Dynamic Data On Build") are cleared afterwards.
    /// </summary>
    internal sealed class DynamicFontGuard : IDisposable
    {
        readonly List<TMP_FontAsset> fonts = new List<TMP_FontAsset>();

        public DynamicFontGuard(params TMP_FontAsset[] roots)
        {
            if (!Application.isEditor) return;
            var all = new HashSet<TMP_FontAsset>();
            void Add(TMP_FontAsset f)
            {
                if (f == null || !all.Add(f)) return;
                if (f.fallbackFontAssetTable != null) foreach (var fb in f.fallbackFontAssetTable) Add(fb);
            }
            foreach (var r in roots) Add(r);
            if (TMP_Settings.instance != null && TMP_Settings.fallbackFontAssets != null) foreach (var fb in TMP_Settings.fallbackFontAssets) Add(fb);
            fonts.AddRange(all.Where(f => f.atlasPopulationMode == AtlasPopulationMode.Dynamic && (f.characterTable.Count == 0 || ClearsOnBuild(f))));
        }

        // The setting is internal in TextMesh Pro; read its serialized field.
        static readonly System.Reflection.FieldInfo ClearOnBuildField =
            typeof(TMP_FontAsset).GetField("m_ClearDynamicDataOnBuild", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        static bool ClearsOnBuild(TMP_FontAsset f) => ClearOnBuildField?.GetValue(f) is bool b && b;

        public void Dispose()
        {
            foreach (var f in fonts) if (f != null && f.characterTable.Count > 0) f.ClearFontAssetData();
        }
    }
}
