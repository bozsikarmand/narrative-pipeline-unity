using System.IO;
using System.Linq;
using NarrativePipeline.Editor;
using NUnit.Framework;

namespace NarrativePipeline.Tests.Editor
{
    /// <summary>One PO catalog per story: an INCLUDEd file belongs to its master story's catalog.</summary>
    public class StoryCatalogTests
    {
        string root;

        [SetUp]
        public void CreateStories()
        {
            root = Path.Combine(Path.GetTempPath(), "np-catalogs-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(root, "parts"));
            File.WriteAllText(Path.Combine(root, "caller.ink"), "INCLUDE parts/hall.ink\nThe phone rings. #id:ring_001\n-> hall\n");
            File.WriteAllText(Path.Combine(root, "parts", "hall.ink"), "== hall ==\nYou lift the receiver. #id:hall_001\n-> END\n");
            File.WriteAllText(Path.Combine(root, "ferry.ink"), "The engine stops. #id:ferry_001\n-> END\n");
        }

        [TearDown]
        public void Remove() => Directory.Delete(root, true);

        LocalizationCommands.Catalog[] StoryCatalogs(bool perStory)
        {
            var o = new LocalizationOptions { InkRoot = root, PoDirectory = "loc", UiCollection = "", CatalogPerStory = perStory };
            var files = Directory.GetFiles(root, "*.ink", SearchOption.AllDirectories).OrderBy(f => f, System.StringComparer.Ordinal)
                .Select(f => new InkSourceFile(f, File.ReadAllText(f))).ToList();
            var strings = InkStringExtractor.Extract(files).Strings;
            return LocalizationCommands.Catalogs(o, strings).ToArray();
        }

        [Test]
        public void EachStoryHasItsOwnCatalogInTheSameCollection()
        {
            var catalogs = StoryCatalogs(perStory: true);
            Assert.AreEqual(new[] { "loc/caller/caller.pot", "loc/ferry/ferry.pot" }, catalogs.Select(c => c.TemplatePath).ToArray());
            Assert.AreEqual(new[] { "loc/caller", "loc/ferry" }, catalogs.Select(c => c.PoDirectory).ToArray());
            Assert.AreEqual(new[] { "hall_001", "ring_001" }, catalogs[0].Strings.Select(s => s.Key).OrderBy(k => k).ToArray(),
                "the INCLUDEd file's lines belong to its master story");
            Assert.AreEqual(new[] { "ferry_001" }, catalogs[1].Strings.Select(s => s.Key).ToArray());
            Assert.That(catalogs.All(c => c.Collection == "Dialogue"));
        }

        [Test]
        public void ASingleCatalogHoldsEveryStoryWhenAskedFor()
        {
            var catalog = StoryCatalogs(perStory: false).Single();
            Assert.AreEqual("loc/dialogue.pot", catalog.TemplatePath);
            Assert.AreEqual(3, catalog.Strings.Count);
        }
    }
}
