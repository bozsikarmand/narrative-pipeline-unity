using System.Linq;
using NarrativePipeline.Editor;
using NUnit.Framework;

namespace NarrativePipeline.Tests.Editor
{
    public class PoDocumentTests
    {
        [Test]
        public void WriteThenParseRoundTripsEverything()
        {
            var doc = PoDocument.CreateEmpty("hu");
            var e = new PoEntry { Context = "intro_001", Id = "Say \"hi\"\\ now\n{name}", Str = "Mondd: „szia” – ő, ű\tkész" };
            e.TranslatorComments.Add("checked by AB");
            e.ExtractedComments.Add("speaker: anna");
            e.References.Add("Assets/Story/story.ink:12");
            e.Flags.Add("fuzzy");
            e.PreviousId = "Say hi";
            doc.Entries.Add(e);
            doc.Entries.Add(new PoEntry { Context = "old_001", Id = "Gone", Str = "Eltűnt", Obsolete = true });

            var back = PoDocument.Parse(doc.Write());

            Assert.AreEqual("hu", back.Language);
            Assert.AreEqual("text/plain; charset=UTF-8", back.GetHeader("Content-Type"));
            Assert.AreEqual(2, back.Entries.Count);
            var b = back.Entries[0];
            Assert.AreEqual(e.Context, b.Context);
            Assert.AreEqual(e.Id, b.Id);
            Assert.AreEqual(e.Str, b.Str);
            CollectionAssert.AreEqual(e.TranslatorComments, b.TranslatorComments);
            CollectionAssert.AreEqual(e.ExtractedComments, b.ExtractedComments);
            CollectionAssert.AreEqual(e.References, b.References);
            Assert.IsTrue(b.IsFuzzy);
            Assert.AreEqual("Say hi", b.PreviousId);
            Assert.IsTrue(back.Entries[1].Obsolete);
            Assert.AreEqual("Eltűnt", back.Entries[1].Str);
        }

        [Test]
        public void ParsesMultiLineStringsWrittenByOtherTools()
        {
            const string po = "msgid \"\"\nmsgstr \"\"\n\"Language: hu\\n\"\n\n" +
                              "#, fuzzy, c-format\nmsgctxt \"k_001\"\nmsgid \"\"\n\"Hello \"\n\"world\"\nmsgstr \"\"\n\"Szia \"\n\"világ\"\n";
            var doc = PoDocument.Parse(po);
            var e = doc.Entries.Single();
            Assert.AreEqual("Hello world", e.Id);
            Assert.AreEqual("Szia világ", e.Str);
            CollectionAssert.AreEquivalent(new[] { "fuzzy", "c-format" }, e.Flags);
        }

        [Test]
        public void PluralFormsAreRejectedClearly()
        {
            var ex = Assert.Throws<System.FormatException>(() =>
                PoDocument.Parse("msgid \"a\"\nmsgid_plural \"as\"\nmsgstr[0] \"x\"\n"));
            StringAssert.Contains("plural", ex.Message);
        }
    }
}
