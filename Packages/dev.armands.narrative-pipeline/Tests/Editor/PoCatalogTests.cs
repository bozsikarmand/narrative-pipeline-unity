using System.Linq;
using NarrativePipeline.Editor;
using NUnit.Framework;

namespace NarrativePipeline.Tests.Editor
{
    public class PoCatalogTests
    {
        static PoDocument Template(params (string key, string text)[] items)
        {
            var doc = PoDocument.CreateEmpty(null);
            foreach (var (k, t) in items) doc.Entries.Add(new PoEntry { Context = k, Id = t });
            return doc;
        }

        static PoDocument Translated(params (string key, string id, string str)[] items)
        {
            var doc = PoDocument.CreateEmpty("hu");
            foreach (var (k, i, s) in items) doc.Entries.Add(new PoEntry { Context = k, Id = i, Str = s });
            return doc;
        }

        [Test]
        public void MergeKeepsTranslationsAddsNewAndMarksChangedFuzzy()
        {
            var existing = Translated(("a_001", "Hello.", "Szia."), ("a_002", "Bye.", "Viszlát."), ("a_003", "Gone.", "Eltűnt."));
            existing.Entries[0].TranslatorComments.Add("ok");
            var template = Template(("a_001", "Hello."), ("a_002", "Goodbye."), ("a_004", "New."));

            var merged = PoCatalog.Merge(existing, template, "hu", out var report);

            CollectionAssert.AreEqual(new[] { "a_004" }, report.Added);
            CollectionAssert.AreEqual(new[] { "a_002" }, report.Changed);
            CollectionAssert.AreEqual(new[] { "a_003" }, report.Removed);
            Assert.AreEqual(1, report.Unchanged);

            var a1 = merged.Find("a_001");
            Assert.AreEqual("Szia.", a1.Str);
            Assert.IsFalse(a1.IsFuzzy);
            CollectionAssert.AreEqual(new[] { "ok" }, a1.TranslatorComments);

            var a2 = merged.Find("a_002");
            Assert.AreEqual("Goodbye.", a2.Id);
            Assert.AreEqual("Viszlát.", a2.Str);
            Assert.IsTrue(a2.IsFuzzy);
            Assert.AreEqual("Bye.", a2.PreviousId);

            Assert.AreEqual("", merged.Find("a_004").Str);
            Assert.IsNull(merged.Find("a_003"), "removed keys are not active entries");
            Assert.IsTrue(merged.Entries.Single(e => e.Context == "a_003").Obsolete);
            Assert.AreEqual("hu", merged.Language);
        }

        [Test]
        public void MergeOfAnUpToDateFileIsStable()
        {
            var template = Template(("a_001", "Hello."));
            var once = PoCatalog.Merge(Translated(("a_001", "Hello.", "Szia.")), template, "hu", out _);
            var twice = PoCatalog.Merge(PoDocument.Parse(once.Write()), template, "hu", out var report);
            Assert.AreEqual(once.Write(), twice.Write());
            Assert.AreEqual(1, report.Unchanged);
        }

        [Test]
        public void TemplateCarriesContextComments()
        {
            var r = InkStringExtractor.Extract(new[] { new InkSourceFile("Assets/s.ink", "== a ==\nHi. #speaker:anna #id:a_001\n* [Go #id:a_002]\n-> END") });
            var pot = PoCatalog.BuildTemplate(r.Strings);
            var go = pot.Find("a_002");
            CollectionAssert.Contains(go.ExtractedComments, "type: choice");
            CollectionAssert.Contains(go.ExtractedComments, "previous: Hi.");
            CollectionAssert.Contains(pot.Find("a_001").ExtractedComments, "speaker: anna");
            CollectionAssert.AreEqual(new[] { "Assets/s.ink:3" }, go.References);
            Assert.IsNull(pot.Language, "a template has no language");
        }
    }
}
