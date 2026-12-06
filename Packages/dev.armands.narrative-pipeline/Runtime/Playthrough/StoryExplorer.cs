using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Ink;
using Ink.Runtime;

namespace NarrativePipeline
{
    public enum PlaythroughIssueKind
    {
        /// <summary>The story stopped with no choices and without reaching <c>-> END</c> or <c>-> DONE</c>.</summary>
        DeadEnd,
        /// <summary>Any other Ink runtime error.</summary>
        StoryError,
        StoryWarning,
        /// <summary>A keyed line or choice whose text is empty.</summary>
        EmptyText,
        /// <summary>A line or choice with no key, or with more than one.</summary>
        KeyIssue,
        /// <summary>Exploration stopped at <see cref="ExplorationOptions.MaxChoiceDepth"/> on this path.</summary>
        DepthLimit,
        /// <summary>Exploration stopped at <see cref="ExplorationOptions.MaxStates"/>.</summary>
        StateLimit,
        /// <summary>A key that exists in the source but no playthrough reaches.</summary>
        Unreached,
        /// <summary>A choice point from which no choice ever leads to an ending (a loop with no way out).</summary>
        NoEnding,
    }

    public sealed class PlaythroughIssue
    {
        public PlaythroughIssueKind Kind { get; }
        public string Key { get; }
        public string Message { get; }
        /// <summary>The choices taken to get here, e.g. <c>intro_004 &gt; cafe_002</c>.</summary>
        public string Path { get; }
        public bool IsError => Kind != PlaythroughIssueKind.StoryWarning;

        public PlaythroughIssue(PlaythroughIssueKind kind, string key, string message, string path)
        {
            Kind = kind; Key = key; Message = message; Path = path;
        }

        public override string ToString() =>
            $"{(IsError ? "error" : "warning")}: {Kind}{(Key != null ? $" [{Key}]" : "")}: {Message}" +
            (string.IsNullOrEmpty(Path) ? "" : $" (path: {Path})");
    }

    /// <summary>A distinct way the story ends: the <c>#ending:</c> tag on the path, or else the last line's key.</summary>
    public sealed class StoryEnding
    {
        public string Name { get; }
        public int Playthroughs { get; internal set; }
        /// <summary>The shortest choice path that reaches this ending.</summary>
        public string ExamplePath { get; internal set; }

        internal StoryEnding(string name, string path) { Name = name; ExamplePath = path; }
    }

    /// <summary>What the explorer passes to observers: the story is live at this point (variables are current).</summary>
    public sealed class PlaythroughContext
    {
        internal readonly List<string> path = new List<string>();
        public Story Story { get; internal set; }
        public IReadOnlyList<string> Path => path;
        public string PathString => string.Join(" > ", path);
    }

    public sealed class ExplorationOptions
    {
        /// <summary>Longest choice path explored; a deeper path is reported as <see cref="PlaythroughIssueKind.DepthLimit"/>.</summary>
        public int MaxChoiceDepth = 100;
        /// <summary>Upper bound on distinct choice points, against combinatorial blow-up.</summary>
        public int MaxStates = 20000;
        /// <summary>
        /// Identifies a choice point for loop detection: two points with the same key are explored once.
        /// Default: the offered choices plus every global variable. Visit counts are not part of it, so a loop
        /// that only changes visit counts is explored once; supply your own key if content depends on them.
        /// </summary>
        public Func<Story, string> StateKey;
        /// <summary>Called for every line, before the explorer moves on.</summary>
        public Action<DialogueLine, PlaythroughContext> OnLine;
        /// <summary>Called once for every distinct choice point.</summary>
        public Action<IReadOnlyList<DialogueChoice>, PlaythroughContext> OnChoices;
    }

    public sealed class ExplorationReport
    {
        public List<PlaythroughIssue> Issues { get; } = new List<PlaythroughIssue>();
        public List<StoryEnding> Endings { get; } = new List<StoryEnding>();
        public HashSet<string> VisitedLineKeys { get; } = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<string> VisitedChoiceKeys { get; } = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>Scenes, the choices between them and the endings, as reached.</summary>
        public StoryMap Map { get; } = new StoryMap();
        /// <summary>Complete playthroughs (start to an ending).</summary>
        public int Playthroughs { get; internal set; }
        public int ChoicePoints { get; internal set; }

        public IEnumerable<PlaythroughIssue> Errors => Issues.Where(i => i.IsError);

        /// <summary>Reports every key from the source that no playthrough reached, and returns them.</summary>
        public List<string> AddUnreached(IEnumerable<string> lineKeys, IEnumerable<string> choiceKeys)
        {
            var missing = new List<string>();
            foreach (var k in lineKeys.Where(k => !VisitedLineKeys.Contains(k) && !VisitedChoiceKeys.Contains(k))) missing.Add(k);
            foreach (var k in choiceKeys.Where(k => !VisitedChoiceKeys.Contains(k) && !VisitedLineKeys.Contains(k))) missing.Add(k);
            foreach (var k in missing.Distinct()) Issues.Add(new PlaythroughIssue(PlaythroughIssueKind.Unreached, k, "no playthrough reaches this line or choice", null));
            return missing;
        }

        public string Summary()
        {
            var sb = new StringBuilder();
            sb.Append($"{Playthroughs} playthrough(s), {ChoicePoints} choice point(s), {Endings.Count} ending(s), ")
              .Append($"{VisitedLineKeys.Count} line key(s), {VisitedChoiceKeys.Count} choice key(s); ")
              .Append($"{Errors.Count()} error(s), {Issues.Count - Errors.Count()} warning(s).");
            foreach (var e in Endings) sb.Append($"\n  ending '{e.Name}': {e.Playthroughs} playthrough(s), e.g. {(e.ExamplePath.Length == 0 ? "(no choices)" : e.ExamplePath)}");
            foreach (var i in Issues) sb.Append("\n  ").Append(i);
            return sb.ToString();
        }
    }

    /// <summary>
    /// Plays every branch of a story: depth-first, saving the Ink state at each choice point and restoring it for
    /// the next option. Reports dead ends, Ink runtime errors, empty or unkeyed text, and the endings reached.
    /// Engine-independent, so it runs in EditMode and PlayMode tests alike.
    /// </summary>
    public static class StoryExplorer
    {
        public const string EndingTag = "ending";

        public static ExplorationReport Explore(DialogueSession session, ExplorationOptions options = null)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            options = options ?? new ExplorationOptions();
            var run = new Run(session, options);
            var story = session.Story;
            story.onError += run.OnInkError;
            try
            {
                run.Visit(0, null, null, default);
                run.ReportChoicePointsWithoutEnding();
                run.Report.Map.ResolveConditions();
            }
            finally { story.onError -= run.OnInkError; }
            run.Report.Endings.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            return run.Report;
        }

        /// <summary>Default <see cref="ExplorationOptions.StateKey"/>: offered choices + global variables.</summary>
        public static string DefaultStateKey(Story story)
        {
            var sb = new StringBuilder();
            foreach (var c in story.currentChoices) sb.Append(c.text).Append('|').Append(string.Join(",", c.tags ?? new List<string>())).Append('\n');
            sb.Append("--\n");
            foreach (string name in story.variablesState) sb.Append(name).Append('=').Append(story.variablesState[name]).Append('\n');
            return sb.ToString();
        }

        sealed class Run
        {
            readonly DialogueSession session;
            readonly ExplorationOptions o;
            const string EndNode = "\u0001end", DeadNode = "\u0001dead";
            // Choice-point graph: state key -> state keys (or EndNode/DeadNode) one choice away.
            readonly Dictionary<string, HashSet<string>> edges = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            readonly Dictionary<string, (string path, string key)> firstSeen = new Dictionary<string, (string, string)>(StringComparer.Ordinal);
            readonly List<(string message, ErrorType type)> inkErrors = new List<(string, ErrorType)>();
            readonly PlaythroughContext ctx = new PlaythroughContext();
            bool stopped;
            public readonly ExplorationReport Report = new ExplorationReport();

            public Run(DialogueSession session, ExplorationOptions options)
            {
                this.session = session; o = options; ctx.Story = session.Story;
            }

            public void OnInkError(string message, ErrorType type) => inkErrors.Add((message, type));

            void Issue(PlaythroughIssueKind kind, string key, string message) =>
                Report.Issues.Add(new PlaythroughIssue(kind, key, message, ctx.PathString));

            /// <summary>
            /// Plays from the current state to the next choice point or the end, then branches. Returns the graph node
            /// reached: a state key, <see cref="EndNode"/>, <see cref="DeadNode"/>, or null when exploration stopped.
            /// <paramref name="via"/> is the last choice made that has not yet led to another scene or an ending.
            /// </summary>
            public string Visit(int depth, string lastKey, string endingName, (string key, string text) via)
            {
                bool failed = false;
                while (session.CanContinue)
                {
                    DialogueLine line;
                    try { line = session.Continue(); }
                    catch (Exception e) { Issue(PlaythroughIssueKind.StoryError, lastKey, e.Message); failed = true; break; }
                    Process(line, ref lastKey, ref endingName, ref via);
                    // Errors raised while producing this line (e.g. running out of content right after it) belong to it.
                    if (FlushInkErrors(lastKey)) { failed = true; break; }
                }
                if (failed) return DeadNode;

                if (!session.HasChoices)
                {
                    // Ink reports a story that runs out of content without -> END / -> DONE as an error here.
                    if (FlushInkErrors(lastKey)) return DeadNode;
                    Report.Playthroughs++;
                    string name = endingName ?? lastKey ?? "(start)";
                    Report.Map.AddEnding(LineTags.SceneOf(lastKey), name, via.key, via.text, Variables());
                    var ending = Report.Endings.FirstOrDefault(e => e.Name == name);
                    if (ending == null) Report.Endings.Add(ending = new StoryEnding(name, ctx.PathString));
                    else if (ctx.path.Count < CountSteps(ending.ExamplePath)) ending.ExamplePath = ctx.PathString;
                    ending.Playthroughs++;
                    return EndNode;
                }

                if (stopped) return null;
                if (depth >= o.MaxChoiceDepth)
                {
                    Issue(PlaythroughIssueKind.DepthLimit, lastKey, $"more than {o.MaxChoiceDepth} choices on one path; does a loop keep changing a variable?");
                    return null;
                }
                string node = (o.StateKey ?? DefaultStateKey)(session.Story);
                if (edges.ContainsKey(node)) return node; // explored from an equivalent state
                if (edges.Count >= o.MaxStates)
                {
                    Issue(PlaythroughIssueKind.StateLimit, lastKey, $"more than {o.MaxStates} distinct choice points; exploration stopped");
                    stopped = true;
                    return null;
                }
                var next = new HashSet<string>(StringComparer.Ordinal);
                edges.Add(node, next);
                firstSeen.Add(node, (ctx.PathString, lastKey));

                Report.ChoicePoints++;
                var choices = session.Choices.ToList();
                foreach (var c in choices)
                {
                    if (c.IsEmptyText()) Issue(PlaythroughIssueKind.EmptyText, c.Key, "choice has no text");
                    if (c.KeyIssue != NarrativePipeline.KeyIssue.None) Issue(PlaythroughIssueKind.KeyIssue, c.Key, $"{c.KeyIssue} key on choice \"{c.Text}\"");
                    if (c.Key != null) Report.VisitedChoiceKeys.Add(c.Key);
                }
                o.OnChoices?.Invoke(choices, ctx);

                string saved = session.SaveState();
                foreach (var c in choices)
                {
                    if (stopped) return node;
                    session.LoadState(saved);
                    ctx.path.Add(c.Key ?? $"#{c.Index}:{c.Text}");
                    session.Choose(c.Index);
                    string reached = Visit(depth + 1, lastKey, endingName, (c.Key, c.Text));
                    ctx.path.RemoveAt(ctx.path.Count - 1);
                    next.Add(reached ?? EndNode); // unknown (limit hit) is not blamed on this choice point
                }
                return node;
            }

            /// <summary>Every explored choice point must have some way to an ending; loops without an exit do not.</summary>
            public void ReportChoicePointsWithoutEnding()
            {
                if (stopped) return;
                var reverse = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                foreach (var e in edges)
                    foreach (var to in e.Value)
                    {
                        if (!reverse.TryGetValue(to, out var list)) reverse.Add(to, list = new List<string>());
                        list.Add(e.Key);
                    }
                var good = new HashSet<string>(StringComparer.Ordinal) { EndNode };
                var queue = new Queue<string>(good);
                while (queue.Count > 0)
                    if (reverse.TryGetValue(queue.Dequeue(), out var from))
                        foreach (var f in from) if (good.Add(f)) queue.Enqueue(f);
                foreach (var e in edges.Where(e => !good.Contains(e.Key) && !e.Value.Contains(DeadNode)))
                {
                    var (path, key) = firstSeen[e.Key];
                    Report.Issues.Add(new PlaythroughIssue(PlaythroughIssueKind.NoEnding, key, "no choice from here ever reaches an ending (a loop with no exit?)", path));
                }
            }

            void Process(DialogueLine line, ref string lastKey, ref string endingName, ref (string key, string text) via)
            {
                if (line.IsEmpty && line.Tags.Raw.Count == 0) return; // blank output, e.g. after a choice
                if (line.Tags.Has(EndingTag)) endingName = line.Tags.Get(EndingTag);
                if (line.IsEmpty)
                {
                    Issue(PlaythroughIssueKind.EmptyText, line.Key, "line has tags but no text");
                    return;
                }
                if (line.KeyIssue != NarrativePipeline.KeyIssue.None)
                    Issue(PlaythroughIssueKind.KeyIssue, line.Key, $"{line.KeyIssue} key on \"{line.Text}\"");
                if (line.Key != null)
                {
                    Report.VisitedLineKeys.Add(line.Key);
                    string from = LineTags.SceneOf(lastKey);
                    if (lastKey == null || from != line.Scene)
                    {
                        Report.Map.AddMove(from, line.Scene, via.key, via.text, Variables());
                        via = default;
                    }
                    lastKey = line.Key;
                }
                o.OnLine?.Invoke(line, ctx);
            }

            bool FlushInkErrors(string key)
            {
                bool error = false;
                foreach (var (message, type) in inkErrors)
                {
                    if (type == ErrorType.Error)
                    {
                        error = true;
                        bool deadEnd = message.Contains("ran out of content") || message.Contains("unexpectedly reached end of content");
                        Issue(deadEnd ? PlaythroughIssueKind.DeadEnd : PlaythroughIssueKind.StoryError, key,
                            deadEnd ? "the story stops here without -> END or a choice (" + message + ")" : message);
                    }
                    else Issue(PlaythroughIssueKind.StoryWarning, key, message);
                }
                inkErrors.Clear();
                return error;
            }

            Dictionary<string, string> Variables()
            {
                var vars = new Dictionary<string, string>(StringComparer.Ordinal);
                var state = session.Story.variablesState;
                foreach (string name in state) vars[name] = FormatValue(state[name]);
                return vars;
            }

            static string FormatValue(object value)
            {
                switch (value)
                {
                    case null: return "null";
                    case bool b: return b ? "true" : "false";
                    case string s: return "\"" + s + "\"";
                    case IFormattable f: return f.ToString(null, System.Globalization.CultureInfo.InvariantCulture);
                    default: return value.ToString();
                }
            }

            static int CountSteps(string path) => path.Length == 0 ? 0 : path.Split(new[] { " > " }, StringSplitOptions.None).Length;
        }

        static bool IsEmptyText(this DialogueChoice c) => string.IsNullOrWhiteSpace(c.Text);
    }
}
