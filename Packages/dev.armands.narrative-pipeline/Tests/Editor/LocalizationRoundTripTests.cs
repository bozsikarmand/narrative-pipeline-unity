using System.Collections.Generic;
using System.Linq;
using NarrativePipeline.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace NarrativePipeline.Tests.Editor
{
    /// <summary>Source → .pot → translated .po → string tables → localized runtime output, all in memory.</summary>
    public class LocalizationRoundTripTests
    {
        readonly List<Object> created = new List<Object>();

        [TearDown]
        public void Cleanup()
        {
            foreach (var o in created) if (o) Object.DestroyImmediate(o);
            created.Clear();
        }

        (StringTable en, StringTable hu) NewTables()
        {
            var shared = ScriptableObject.CreateInstance<SharedTableData>();
            var en = ScriptableObject.CreateInstance<StringTable>();
            var hu = ScriptableObject.CreateInstance<StringTable>();
            en.SharedData = shared;
            hu.SharedData = shared;
            created.AddRange(new Object[] { shared, en, hu });
            return (en, hu);
        }

        const string Source = @"VAR name = ""Bea""
-> intro
== intro ==
Hello, {name}. #speaker:anna
* [Tea, please.]
  She pours.
* [Coffee.]
  She frowns.
- Bye.
-> END
";

        static readonly Dictionary<string, string> Hungarian = new Dictionary<string, string>
        {
            ["Hello, {name}."] = "Szia, {name}.",
            ["Tea, please."] = "Teát kérek.",
            ["Coffee."] = "Kávét.",
            ["She pours."] = "Tölt.",
            ["She frowns."] = "Elhúzza a száját.",
            ["Bye."] = "Szia.",
        };

        [Test]
        public void TranslatedStoryRunsInHungarian()
        {
            // 1. Tag and extract.
            var tagged = InkLineTagger.Run(new InkSourceFile("Assets/s.ink", Source), apply: true).Files[0].Text;
            var extract = InkStringExtractor.Extract(new[] { new InkSourceFile("Assets/s.ink", tagged) });
            Assert.IsFalse(extract.HasErrors, string.Join("\n", extract.Diagnostics));

            // 2. Template → .po, "translated" by text, written and read back as a file would be.
            var pot = PoCatalog.BuildTemplate(extract.Strings);
            var po = PoCatalog.Merge(null, PoDocument.Parse(pot.Write()), "hu", out _);
            foreach (var e in po.Entries) e.Str = Hungarian[e.Id];
            po = PoDocument.Parse(po.Write());

            // 3. Into string tables.
            var (en, hu) = NewTables();
            var srcReport = StringTableSync.ApplySource(extract.Strings, en);
            var huReport = StringTableSync.ApplyTranslations(po, hu);
            Assert.AreEqual(6, srcReport.Written);
            Assert.AreEqual(6, huReport.Written, huReport.ToString());

            // 4. Run the story and localize every line on one path.
            var session = InkTestUtil.Session(tagged);
            var loc = new StringTableLineLocalizer(hu, session.Story);
            var missing = new List<string>();
            loc.MissingEntry += missing.Add;

            Assert.AreEqual("Szia, Bea.", loc.Localize(session.ContinueToText()));
            CollectionAssert.AreEqual(new[] { "Teát kérek.", "Kávét." }, session.Choices.Select(loc.Localize));
            session.Choose(1);
            Assert.AreEqual("Elhúzza a száját.", loc.Localize(session.ContinueToText()));
            Assert.AreEqual("Szia.", loc.Localize(session.ContinueToText()));
            Assert.IsEmpty(missing);

            // The source table reproduces the source text, with placeholders filled.
            session.Reset();
            Assert.AreEqual("Hello, Bea.", new StringTableLineLocalizer(en, session.Story).Localize(session.ContinueToText()));
        }

        [Test]
        public void FuzzyAndEmptyTranslationsFallBackToTheSourceText()
        {
            var (en, hu) = NewTables();
            var strings = InkStringExtractor.Extract(new[] { new InkSourceFile("Assets/s.ink", "== a ==\nOne. #id:a_001\nTwo. #id:a_002\n-> END") }).Strings;
            StringTableSync.ApplySource(strings, en);

            var po = PoDocument.CreateEmpty("hu");
            po.Entries.Add(new PoEntry { Context = "a_001", Id = "One.", Str = "Egy." });
            po.Entries[0].Flags.Add("fuzzy");
            po.Entries.Add(new PoEntry { Context = "a_002", Id = "Two.", Str = "" });
            po.Entries.Add(new PoEntry { Context = "zz_001", Id = "?", Str = "?" });
            var report = StringTableSync.ApplyTranslations(po, hu);

            CollectionAssert.AreEqual(new[] { "a_001" }, report.SkippedFuzzy);
            CollectionAssert.AreEqual(new[] { "a_002" }, report.SkippedEmpty);
            CollectionAssert.AreEqual(new[] { "zz_001" }, report.Unknown);

            var loc = new StringTableLineLocalizer(hu);
            var missing = new List<string>();
            loc.MissingEntry += missing.Add;
            Assert.AreEqual("One.", loc.Localize("a_001", "One."));
            CollectionAssert.AreEqual(new[] { "a_001" }, missing);
        }

        [Test]
        public void AnUnloadedTableFallsBackToTheSourceTextInsteadOfThrowing()
        {
            // A locale change releases the previous table; in a player build it is unloaded before the new one arrives.
            var (en, hu) = NewTables();
            StringTableSync.ApplySource(InkStringExtractor.Extract(new[] { new InkSourceFile("Assets/s.ink", "== a ==\nOne. #id:a_001\n-> END") }).Strings, en);
            var po = PoDocument.CreateEmpty("hu");
            po.Entries.Add(new PoEntry { Context = "a_001", Id = "One.", Str = "Egy." });
            StringTableSync.ApplyTranslations(po, hu);
            var loc = new StringTableLineLocalizer(hu);
            Assert.AreEqual("Egy.", loc.Localize("a_001", "One."));

            Object.DestroyImmediate(hu);

            Assert.IsFalse(loc.IsAlive);
            Assert.AreEqual("One.", loc.Localize("a_001", "One."));
        }

        [Test]
        public void ApplySourceRemovesKeysGoneFromTheSourceAndWritesContextComments()
        {
            var (en, _) = NewTables();
            StringTableSync.ApplySource(InkStringExtractor.Extract(new[] { new InkSourceFile("s.ink", "== a ==\nOld. #id:a_001\nKeep. #speaker:anna #id:a_002\n-> END") }).Strings, en);
            var report = StringTableSync.ApplySource(InkStringExtractor.Extract(new[] { new InkSourceFile("s.ink", "== a ==\nKeep. #speaker:anna #id:a_002\n-> END") }).Strings, en);

            CollectionAssert.AreEqual(new[] { "a_001" }, report.Removed);
            Assert.IsNull(en.SharedData.GetEntry("a_001"));
            var comment = en.SharedData.GetEntry("a_002").Metadata.GetMetadata<UnityEngine.Localization.Metadata.Comment>();
            Assert.AreEqual("speaker: anna; scene: a", comment.CommentText);
        }

        [Test]
        public void RemovedKeysLeaveNoValuesBehindInAnyTable()
        {
            var (en, hu) = NewTables();
            StringTableSync.ApplySource(InkStringExtractor.Extract(new[] { new InkSourceFile("s.ink", "== a ==\nOld. #id:a_001\nKeep. #id:a_002\n-> END") }).Strings, en);
            var po = PoDocument.CreateEmpty("hu");
            po.Entries.Add(new PoEntry { Context = "a_001", Id = "Old.", Str = "Régi." });
            po.Entries.Add(new PoEntry { Context = "a_002", Id = "Keep.", Str = "Marad." });
            StringTableSync.ApplyTranslations(po, hu);

            StringTableSync.ApplySource(InkStringExtractor.Extract(new[] { new InkSourceFile("s.ink", "== a ==\nKeep. #id:a_002\n-> END") }).Strings, en);
            po.Entries.RemoveAt(0); // what Export does: the removed key becomes obsolete
            var report = StringTableSync.ApplyTranslations(po, hu);

            Assert.AreEqual(1, en.Count, "source table");
            Assert.AreEqual(1, hu.Count, "translation table");
            Assert.AreEqual(1, report.Removed.Count);
            Assert.AreEqual("Marad.", hu.GetEntry("a_002").Value);
        }
    }
}
