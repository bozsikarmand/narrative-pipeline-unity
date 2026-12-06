using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace NarrativePipeline
{
    /// <summary>
    /// Scene-level map of a story as the explorer played it: scenes (key prefixes), the moves between them with the
    /// choice that led there, and the endings. Built from what was reached, so it never goes stale against the script.
    /// </summary>
    public sealed class StoryMap
    {
        public sealed class Transition
        {
            /// <summary>Scene left; null for the start of the story.</summary>
            public string From { get; }
            /// <summary>Scene entered, or the ending's name when <see cref="IsEnding"/>.</summary>
            public string To { get; }
            public bool IsEnding { get; }
            /// <summary>Key and text of the last choice made before this move; null when no choice led here.</summary>
            public string ChoiceKey { get; }
            public string ChoiceText { get; }
            /// <summary>
            /// Variable values that tell this move apart from the others leaving the same scene after the same choice
            /// (for example <c>played_along = true</c> for one ending and <c>false</c> for the other); empty if none.
            /// </summary>
            public IReadOnlyList<string> Conditions { get; internal set; } = Array.Empty<string>();
            // Variable values seen every time this move was taken.
            internal Dictionary<string, string> Always;

            internal Transition(string from, string to, bool isEnding, string choiceKey, string choiceText)
            {
                From = from; To = to; IsEnding = isEnding; ChoiceKey = choiceKey; ChoiceText = choiceText;
            }
        }

        readonly List<string> scenes = new List<string>();
        readonly List<string> endings = new List<string>();
        readonly List<Transition> transitions = new List<Transition>();

        /// <summary>Scenes in the order they were first reached.</summary>
        public IReadOnlyList<string> Scenes => scenes;
        public IReadOnlyList<string> Endings => endings;
        public IReadOnlyList<Transition> Transitions => transitions;

        internal void AddMove(string from, string to, string choiceKey, string choiceText, IDictionary<string, string> variables) =>
            Add(from, to, false, choiceKey, choiceText, variables);

        internal void AddEnding(string from, string ending, string choiceKey, string choiceText, IDictionary<string, string> variables) =>
            Add(from, ending, true, choiceKey, choiceText, variables);

        void Add(string from, string to, bool isEnding, string choiceKey, string choiceText, IDictionary<string, string> variables)
        {
            if (!isEnding && from == to) return;
            var list = isEnding ? endings : scenes;
            if (!list.Contains(to)) list.Add(to);
            if (from != null && !scenes.Contains(from)) scenes.Add(from);
            var t = transitions.FirstOrDefault(x => x.From == from && x.To == to && x.IsEnding == isEnding && x.ChoiceKey == choiceKey);
            if (t == null)
            {
                transitions.Add(t = new Transition(from, to, isEnding, choiceKey, choiceText));
                t.Always = new Dictionary<string, string>(variables ?? new Dictionary<string, string>(), StringComparer.Ordinal);
            }
            else foreach (var k in t.Always.Keys.ToList())
                if (variables == null || !variables.TryGetValue(k, out var v) || v != t.Always[k]) t.Always.Remove(k);
        }

        /// <summary>Fills <see cref="Transition.Conditions"/> once exploration is complete.</summary>
        internal void ResolveConditions()
        {
            foreach (var group in transitions.GroupBy(t => (t.From, t.ChoiceKey)).Where(g => g.Count() > 1))
                foreach (var t in group)
                    t.Conditions = t.Always
                        .Where(kv => group.Any(o => o != t && o.Always.TryGetValue(kv.Key, out var v) && v != kv.Value))
                        .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                        .Select(kv => $"{kv.Key} = {kv.Value}")
                        .ToList();
        }

        /// <summary>The map as a Mermaid flowchart (GitHub and GitLab render it in Markdown).</summary>
        public string ToMermaid()
        {
            var sb = new StringBuilder("flowchart TD\n");
            sb.Append("    start((Start))\n");
            foreach (var s in scenes) sb.Append($"    {SceneId(s)}[\"{Escape(s)}\"]\n");
            foreach (var e in endings) sb.Append($"    {EndingId(e)}([\"ending: {Escape(e)}\"])\n");
            foreach (var t in transitions)
            {
                string from = t.From == null ? "start" : SceneId(t.From);
                string to = t.IsEnding ? EndingId(t.To) : SceneId(t.To);
                var parts = new List<string>();
                if (!string.IsNullOrEmpty(t.ChoiceText)) parts.Add(t.ChoiceText);
                if (t.Conditions.Count > 0) parts.Add("if " + string.Join(" and ", t.Conditions));
                string label = parts.Count == 0 ? "" : $"|\"{Escape(string.Join(", ", parts))}\"|";
                sb.Append($"    {from} -->{label} {to}\n");
            }
            return sb.ToString();
        }

        static string SceneId(string scene) => "s_" + Id(scene);
        static string EndingId(string ending) => "e_" + Id(ending);

        static string Id(string name)
        {
            var sb = new StringBuilder(name.Length);
            foreach (char c in name) sb.Append(c < 128 && char.IsLetterOrDigit(c) ? c : '_');
            return sb.ToString();
        }

        static string Escape(string text) => text.Replace("\"", "#quot;").Replace("\n", " ");
    }
}
