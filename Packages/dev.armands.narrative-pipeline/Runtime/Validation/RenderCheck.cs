using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

namespace NarrativePipeline
{
    public enum RenderIssueKind { Overflow, MissingGlyphs, EmptyText }

    /// <summary>One string to render: a dialogue line (body box) or a choice (choice label).</summary>
    public readonly struct RenderItem
    {
        public readonly string Locale;
        public readonly string Key;
        public readonly string Text;
        public readonly bool IsChoice;

        public RenderItem(string locale, string key, string text, bool isChoice)
        {
            Locale = locale; Key = key; Text = text; IsChoice = isChoice;
        }
    }

    public sealed class RenderIssue
    {
        public string Locale { get; }
        public string Key { get; }
        public float Scale { get; }
        public RenderIssueKind Kind { get; }
        public string Detail { get; }

        public RenderIssue(string locale, string key, float scale, RenderIssueKind kind, string detail)
        {
            Locale = locale; Key = key; Scale = scale; Kind = kind; Detail = detail;
        }

        public override string ToString() =>
            $"{Locale}/{Key} @x{Scale.ToString("0.##", CultureInfo.InvariantCulture)}: error: {Kind}: {Detail}";
    }

    /// <summary>
    /// Lays out every string in the real TextMeshPro components of a <see cref="DialogueBoxView"/>, at every
    /// text scale the player can pick, and reports text that does not fit and characters the font cannot draw.
    /// Placeholders such as <c>{name}</c> are measured with a deliberately wide sample value.
    /// </summary>
    public static class RenderCheck
    {
        public const string DefaultPlaceholderSample = "WWWWWWWWWW";
        static readonly Regex PlaceholderRegex = new Regex(@"\{[^{}]*\}", RegexOptions.Compiled);
        static readonly Regex TagRegex = new Regex(@"<[^<>]+>", RegexOptions.Compiled);

        public static List<RenderIssue> Check(DialogueBoxView viewPrefab, IEnumerable<RenderItem> items, string placeholderSample = DefaultPlaceholderSample)
        {
            if (viewPrefab == null) throw new ArgumentNullException(nameof(viewPrefab));
            var issues = new List<RenderIssue>();
            var view = UnityEngine.Object.Instantiate(viewPrefab);
            view.gameObject.hideFlags = HideFlags.HideAndDontSave;
            using (new DynamicFontGuard(view.SpeakerText ? view.SpeakerText.font : null, view.BodyText ? view.BodyText.font : null,
                       view.ChoiceLabel ? view.ChoiceLabel.font : null))
            try
            {
                var scales = view.TextScaleSteps != null && view.TextScaleSteps.Length > 0 ? view.TextScaleSteps : new[] { 1f };
                foreach (var item in items)
                {
                    string text = PlaceholderRegex.Replace(item.Text ?? string.Empty, placeholderSample);
                    if (string.IsNullOrWhiteSpace(TagRegex.Replace(text, string.Empty)))
                    {
                        issues.Add(new RenderIssue(item.Locale, item.Key, 1f, RenderIssueKind.EmptyText, "the text is empty"));
                        continue;
                    }
                    TMP_Text target = item.IsChoice ? view.ChoiceLabel : view.BodyText;
                    if (target == null) throw new InvalidOperationException($"The dialogue view has no {(item.IsChoice ? "choice label" : "body text")}.");

                    var missing = MissingGlyphsCore(target.font, TagRegex.Replace(text, string.Empty));
                    if (missing.Length > 0)
                        issues.Add(new RenderIssue(item.Locale, item.Key, 1f, RenderIssueKind.MissingGlyphs, $"font '{target.font.name}' cannot draw {missing}"));

                    foreach (float scale in scales)
                    {
                        view.ApplyTextScale(scale);
                        var rect = target.rectTransform.rect;
                        Vector2 preferred = target.GetPreferredValues(text, rect.width, Mathf.Infinity);
                        if (preferred.y > rect.height + 0.5f)
                        {
                            issues.Add(new RenderIssue(item.Locale, item.Key, scale, RenderIssueKind.Overflow,
                                $"needs {preferred.y:0} px height, box has {rect.height:0} px ({(item.IsChoice ? "choice" : "line")}: \"{Shorten(item.Text)}\")"));
                            break; // larger scales overflow too
                        }
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(view.gameObject);
            }
            return issues;
        }

        /// <summary>Characters (printable, non-space) that neither the font nor its fallbacks contain.</summary>
        /// <summary>Characters of <paramref name="text"/> that neither the font nor its fallbacks can draw, or "".</summary>
        public static string MissingGlyphs(TMP_FontAsset font, string text)
        {
            using (new DynamicFontGuard(font)) return MissingGlyphsCore(font, text);
        }

        static string MissingGlyphsCore(TMP_FontAsset font, string text)
        {
            if (font == null) return text;
            font.HasCharacters(text, out uint[] missing, searchFallbacks: true, tryAddCharacter: true);
            if (missing == null || missing.Length == 0) return string.Empty;
            var sb = new StringBuilder();
            foreach (uint cp in missing.Distinct())
            {
                if (cp < 0x20 || char.IsWhiteSpace((char)cp)) continue;
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(char.ConvertFromUtf32((int)cp)).Append(" (U+").Append(cp.ToString("X4", CultureInfo.InvariantCulture)).Append(')');
            }
            return sb.ToString();
        }

        static string Shorten(string s) => s.Length <= 60 ? s : s.Substring(0, 57) + "...";
    }
}
