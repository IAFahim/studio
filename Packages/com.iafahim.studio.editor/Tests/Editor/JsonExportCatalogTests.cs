using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using NUnit.Framework;

namespace Studio.Authoring.Tests
{
    public sealed class JsonExportCatalogTests
    {
        const string Id = "com.tools.scene-2";
        string parent;

        internal sealed class Writer : IJsonExport
        {
            public string Id { get; set; } = JsonExportCatalogTests.Id;
            public string DisplayName { get; set; } = "Scene";
            public bool CanExport { get; set; } = true;
            public int Writes { get; private set; }
            public Action<string> Save { get; set; } = folder => File.WriteAllText(Path.Combine(folder, "scene.json"), "{}");

            public void Write(string directory)
            {
                Writes++;
                Save(directory);
            }
        }

        [SetUp]
        public void SetUp()
        {
            parent = Directory.CreateTempSubdirectory("studio-tests-").FullName;
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(parent, true);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(".com.tools")]
        [TestCase("com.tools.")]
        [TestCase("com..tools")]
        [TestCase("com.Tools")]
        [TestCase("com.tools_2")]
        [TestCase("com.café")]
        [TestCase("com.tools\n")]
        [TestCase("../escape")]
        [TestCase("com\\tools")]
        [TestCase("com:tools")]
        public void InvalidIdentitiesAreExcluded(string id)
        {
            var catalog = new JsonExportCatalog(new[] { new Writer { Id = id } });
            Assert.That(catalog.Exporters, Is.Empty);
            Assert.That(catalog.Issues, Has.Count.EqualTo(1));
        }

        [Test]
        public void DuplicateIdsDisableEveryClaimantAndKeepIndependentChoicesSorted()
        {
            var first = new Writer { Id = "com.a" };
            var last = new Writer { Id = "com.z" };
            var catalog = new JsonExportCatalog(new[] { last, new Writer(), first, new Writer(), new Writer() });

            Assert.That(catalog.Exporters, Is.EqualTo(new[] { first, last }));
            Assert.That(catalog.Issues.First(), Does.Contain(Id));
            Assert.That(catalog.TryGet(Id, out _), Is.False);
            Assert.Throws<ArgumentException>(() => catalog.Export(Id, parent));
            Assert.That(Directory.GetFileSystemEntries(parent), Is.Empty);
        }

        [Test]
        public void LookupReusesTheWriterAndReadsTheCurrentContextWithoutWriting()
        {
            var writer = new Writer();
            var catalog = new JsonExportCatalog(new[] { writer });
            for (int i = 0; i < 100; i++)
            {
                writer.CanExport = i % 2 == 0;
                Assert.That(catalog.TryGet(Id, out var current), Is.True);
                Assert.That(current, Is.SameAs(writer));
                Assert.That(current.CanExport, Is.EqualTo(writer.CanExport));
            }
            Assert.That(catalog.TryGet("COM.tools.scene-2", out _), Is.False);
            Assert.That(writer.Writes, Is.Zero);
            Assert.That(Directory.GetFileSystemEntries(parent), Is.Empty);
        }

        [Test]
        public void MissingNamesAndChangedIdsCannotPublish()
        {
            var writer = new Writer { DisplayName = " " };
            var unnamed = new JsonExportCatalog(new[] { writer });
            Assert.That(unnamed.Exporters, Is.Empty);
            Assert.That(unnamed.Issues, Has.Count.EqualTo(1));
            writer.DisplayName = "Scene";
            var catalog = new JsonExportCatalog(new[] { writer });
            writer.Id = "../outside";
            Assert.Throws<InvalidOperationException>(() => catalog.Export(Id, parent));
            Assert.That(writer.Writes, Is.Zero);
            Assert.That(Directory.GetFileSystemEntries(parent), Is.Empty);
        }

        [Test]
        public void WarmLookupAndEligibilityChecksAllocateNothing()
        {
            var writer = new Writer();
            var catalog = new JsonExportCatalog(new[] { writer });
            int warm = MeasureEligibility(catalog, out _);
            int ready = MeasureEligibility(catalog, out long bytes);
            Assert.That(warm, Is.EqualTo(1000));
            Assert.That(ready, Is.EqualTo(1000));
            Assert.That(bytes, Is.Zero);
            Assert.That(writer.Writes, Is.Zero);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static int MeasureEligibility(JsonExportCatalog catalog, out long bytes)
        {
            int ready = 0;
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
                if (catalog.TryGet(Id, out var choice) && choice.CanExport)
                    ready++;
            bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            return ready;
        }

        [Test]
        public void CancellingOrLosingTheSelectionNeverCallsWrite()
        {
            var writer = new Writer();
            var catalog = new JsonExportCatalog(new[] { writer });
            Assert.That(catalog.Export(Id, ""), Is.Null);
            writer.CanExport = false;
            Assert.Throws<InvalidOperationException>(() => catalog.Export(Id, parent));
            Assert.That(writer.Writes, Is.Zero);
            Assert.That(Directory.GetFileSystemEntries(parent), Is.Empty);
        }

        [Test]
        public void ExistingFileAndEmptyFolderBothRefusePublication()
        {
            var writer = new Writer();
            var catalog = new JsonExportCatalog(new[] { writer });
            string destination = Path.Combine(parent, Id);
            File.WriteAllText(destination, "original");
            Assert.Throws<IOException>(() => catalog.Export(Id, parent));
            Assert.That(File.ReadAllText(destination), Is.EqualTo("original"));
            File.Delete(destination);
            Directory.CreateDirectory(destination);
            Assert.Throws<IOException>(() => catalog.Export(Id, parent));
            Assert.That(Directory.GetFileSystemEntries(destination), Is.Empty);
            Assert.That(writer.Writes, Is.Zero);
        }

        [Test]
        public void OnlyAnExistingAbsoluteParentIsAccepted()
        {
            var writer = new Writer();
            var catalog = new JsonExportCatalog(new[] { writer });
            Assert.Throws<DirectoryNotFoundException>(() => catalog.Export(Id, "."));
            Assert.Throws<DirectoryNotFoundException>(() => catalog.Export(Id, Path.Combine(parent, "missing")));
            Assert.That(writer.Writes, Is.Zero);
            Assert.That(Directory.GetFileSystemEntries(parent), Is.Empty);
        }

        [Test]
        public void AnEmptyExportIsRemoved()
        {
            var writer = new Writer { Save = folder => { } };
            var catalog = new JsonExportCatalog(new[] { writer });
            Assert.Throws<InvalidDataException>(() => catalog.Export(Id, parent));
            Assert.That(Directory.GetFileSystemEntries(parent), Is.Empty);
        }

        [Test]
        public void AFailedWriterLeavesNoPartialExport()
        {
            var writer = new Writer
            {
                Save = folder =>
                {
                    File.WriteAllText(Path.Combine(folder, "first.json"), "{}");
                    throw new InvalidOperationException("Missing track");
                }
            };
            var catalog = new JsonExportCatalog(new[] { writer });
            var error = Assert.Throws<InvalidOperationException>(() => catalog.Export(Id, parent));
            Assert.That(error.Message, Is.EqualTo("Missing track"));
            Assert.That(Directory.GetFileSystemEntries(parent), Is.Empty);
        }

        [TestCase("notes.txt", "{}")]
        [TestCase("scene.json", "")]
        [TestCase("scene.json", "{")]
        [TestCase("scene.json", "{} {}")]
        public void OutputRequiresRealJson(string file, string contents)
        {
            var writer = new Writer { Save = folder => File.WriteAllText(Path.Combine(folder, file), contents) };
            var catalog = new JsonExportCatalog(new[] { writer });
            Assert.Throws<InvalidDataException>(() => catalog.Export(Id, parent));
            Assert.That(Directory.GetFileSystemEntries(parent), Is.Empty);
        }

        [Test]
        public void AValidUtf8PreambleIsPreserved()
        {
            var contents = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("[1,2,3]")).ToArray();
            var writer = new Writer { Save = folder => File.WriteAllBytes(Path.Combine(folder, "values.json"), contents) };
            var catalog = new JsonExportCatalog(new[] { writer });
            string destination = catalog.Export(Id, parent);
            Assert.That(File.ReadAllBytes(Path.Combine(destination, "values.json")), Is.EqualTo(contents));
        }

        [TestCase("22C08022")]
        [TestCase("7B22FF223A307D")]
        [TestCase("EFBBBF")]
        [TestCase("EFBBBFEFBBBF7B7D")]
        public void InvalidUtf8InStringsOrKeysAndBadPreamblesAreRejected(string hex)
        {
            var writer = new Writer
            {
                Save = folder => File.WriteAllBytes(Path.Combine(folder, "values.json"), Convert.FromHexString(hex))
            };
            var catalog = new JsonExportCatalog(new[] { writer });
            Assert.Throws<InvalidDataException>(() => catalog.Export(Id, parent));
            Assert.That(Directory.GetFileSystemEntries(parent), Is.Empty);
        }

        [Test]
        public void OneWrongEncodingRejectsTheEntireBatch()
        {
            var writer = new Writer
            {
                Save = folder =>
                {
                    File.WriteAllText(Path.Combine(folder, "one.json"), "{}");
                    File.WriteAllText(Path.Combine(folder, "two.json"), "[]", Encoding.Unicode);
                }
            };
            var catalog = new JsonExportCatalog(new[] { writer });
            Assert.Throws<InvalidDataException>(() => catalog.Export(Id, parent));
            Assert.That(Directory.GetFileSystemEntries(parent), Is.Empty);
        }

        [Test]
        public void ACompetingDestinationSurvivesTheFinalMove()
        {
            string destination = Path.Combine(parent, Id);
            var writer = new Writer
            {
                Save = folder =>
                {
                    File.WriteAllText(Path.Combine(folder, "new.json"), "{}");
                    Directory.CreateDirectory(destination);
                    File.WriteAllText(Path.Combine(destination, "existing.txt"), "keep");
                }
            };
            var catalog = new JsonExportCatalog(new[] { writer });
            Assert.Throws<IOException>(() => catalog.Export(Id, parent));
            Assert.That(Directory.GetDirectories(parent), Is.EqualTo(new[] { destination }));
            Assert.That(File.ReadAllText(Path.Combine(destination, "existing.txt")), Is.EqualTo("keep"));
            Assert.That(File.Exists(Path.Combine(destination, "new.json")), Is.False);
        }

        [Test]
        public void TheWriterGetsAnEmptyAbsoluteFolderAndPublishesOnce()
        {
            string destination = Path.Combine(parent, Id);
            var writer = new Writer
            {
                Save = folder =>
                {
                    Assert.That(Path.IsPathFullyQualified(folder), Is.True);
                    Assert.That(Directory.GetFileSystemEntries(folder), Is.Empty);
                    File.WriteAllText(Path.Combine(folder, "scene.json"), @"{""name"":""café""}");
                    string subfolder = Directory.CreateDirectory(Path.Combine(folder, "tracks")).FullName;
                    File.WriteAllText(Path.Combine(subfolder, "events.json"), "[]", Encoding.UTF8);
                    Assert.That(Directory.Exists(destination), Is.False);
                }
            };
            var catalog = new JsonExportCatalog(new[] { writer });
            Assert.That(catalog.Export(Id, parent), Is.EqualTo(destination));
            Assert.That(Directory.GetFileSystemEntries(parent), Is.EqualTo(new[] { destination }));
            Assert.That(File.ReadAllText(Path.Combine(destination, "scene.json")), Does.Contain("café"));
            Assert.That(File.ReadAllText(Path.Combine(destination, "tracks", "events.json")), Is.EqualTo("[]"));
            Assert.Throws<IOException>(() => catalog.Export(Id, parent));
            Assert.That(writer.Writes, Is.EqualTo(1));
        }
    }
}
