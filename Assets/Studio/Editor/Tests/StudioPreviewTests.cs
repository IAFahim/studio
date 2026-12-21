using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Studio.Editor.Tests
{
    public sealed class StudioPreviewTests
    {
        const string Url = "https://github.com/example/library/releases/download/media/menu-v1.jpg";
        static byte[] Still()
        {
            var image = new Texture2D(2, 2, TextureFormat.RGB24, false);
            try
            {
                image.Apply();
                return image.EncodeToPNG();
            }
            finally { UnityEngine.Object.DestroyImmediate(image); }
        }

        string folder;

        [SetUp]
        public void CreateFolder() => folder = Directory.CreateDirectory("Library/Studio/Test-" + Guid.NewGuid().ToString("N")).FullName;

        [TearDown]
        public void RemoveFolder() => Directory.Delete(folder, true);

        [Test]
        public void FindAMechanicAcrossLibrariesAndRestoreTheCatalog()
        {
            var page = new ScrollView();
            var physics = new Label("py") { name = "studio-library" };
            var runner = new VisualElement { name = "studio-card", userData = "Switchback  Jump onto a ferry" };
            var joint = new VisualElement { name = "studio-card", userData = "Swing the hinge" };
            var other = new Label("tl") { name = "studio-library" };
            var jump = new VisualElement { name = "studio-card", userData = "Jump to marker" };
            var info = new Label("Info") { name = "studio-library-info" };
            page.Add(physics);
            page.Add(runner);
            page.Add(joint);
            page.Add(other);
            page.Add(jump);
            page.Add(info);
            Assert.That(StudioWindow.Filter(page, " jump   Py "), Is.EqualTo(1));
            Assert.That(physics.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(runner.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            foreach (var hidden in new VisualElement[] { joint, other, jump, info })
                Assert.That(hidden.style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(StudioWindow.Filter(page, "jump"), Is.EqualTo(2));
            Assert.That(StudioWindow.Filter(page, "missing"), Is.Zero);
            Assert.That(StudioWindow.Filter(page, string.Empty), Is.EqualTo(3));
            foreach (var child in page.Children())
                Assert.That(child.style.display.value, Is.EqualTo(DisplayStyle.Flex));
        }

        [Test]
        public void PhysicsTimelinesHaveOneCardAndCanOpenBeforeSetup()
        {
            var demos = StudioDemos.All(StudioSettings.LoadOrCreate()).Where(d => d.OpenTimeline != null).ToArray();
            var manifest = StudioManifest.Load(".");
            Assert.AreEqual(5, demos.Length);
            foreach (var demo in demos)
            {
                var card = manifest.Find(demo.Title).Single();
                Assert.AreEqual("py", demo.Library);
                Assert.IsTrue(card.Playlist().First().IsVideo);
                Assert.That(card.Playlist().Count(m => m.kind == "image"), Is.GreaterThanOrEqualTo(2));
                if (demo.Scenes.Count > 0) Assert.AreSame(card, manifest.Match(demo.Title, demo.Scenes.Single()));
            }
        }

        [Test]
        public void CopyOfAPhysicsSceneKeepsItsOwnCardBesideTheOriginal()
        {
            var original = StudioDemos.Timelines().FirstOrDefault(t => t.exists);
            if (!original.exists) Assert.Ignore("Build a physics Timeline demo first.");
            var copy = AssetDatabase.GenerateUniqueAssetPath(original.stage);
            Assert.AreNotEqual(original.stage, copy);
            Assert.IsTrue(AssetDatabase.CopyAsset(original.stage, copy));
            try
            {
                var demos = StudioDemos.All(StudioSettings.LoadOrCreate());
                var builtIn = demos.Single(d => d.Scenes.Contains(original.stage));
                Assert.IsNotNull(builtIn.OpenTimeline);
                CollectionAssert.AreEqual(new[] { original.stage }, builtIn.Scenes);
                Assert.IsFalse(demos.Any(d => d.Scenes.Contains(original.actors)));
                var custom = demos.Single(d => d.Scenes.Contains(copy));
                Assert.IsNull(custom.OpenTimeline);
                Assert.AreEqual("py", custom.Library);
                if (custom.Scenes.Count == 1) Assert.AreEqual(Path.GetFileNameWithoutExtension(copy), custom.Title);
            }
            finally
            {
                AssetDatabase.DeleteAsset(copy);
            }
        }

        [Test]
        public void AnimationStageKeepsTheOriginalRecordingAndSampleAccessible()
        {
            const string stage = "Assets/Samples/Studio Animation/Showcase.unity";
            if (!File.Exists(stage)) Assert.Ignore("Run Studio > Set Up All Demos first.");
            var demos = StudioDemos.All(StudioSettings.LoadOrCreate());
            var showcase = demos.Single(d => d.Package == "com.sa.unity" && d.Title == "Showcase and Crowd");
            Assert.That(showcase.Scenes, Is.EqualTo(new[] { stage }));
            Assert.IsTrue(File.Exists(showcase.SampleScene));
            Assert.AreNotEqual(stage, showcase.SampleScene);
            var scenes = demos.SelectMany(d => d.Scenes).ToList();
            Assert.IsFalse(scenes.Contains("Assets/Phone/Launcher.unity"));
            if (demos.Any(d => d.Package == "com.sa.unity.reactions" && d.Imported && d.Scenes.Count > 0))
                Assert.LessOrEqual(scenes.Count(s => Path.GetFileName(s) == "ReactionsDemoUAL.unity"), 1);
            var window = ScriptableObject.CreateInstance<StudioWindow>();
            try
            {
                window.Rebuild();
                var card = window.rootVisualElement.Query<VisualElement>("studio-card").ToList()
                    .Single(c => c.Q<Label>("studio-title").text == showcase.Title);
                var labels = card.Query<Label>().ToList().Select(label => label.text).ToList();
                Assert.IsNotNull(card.Q<StudioPreview>());
                Assert.IsTrue(labels.Any(text => text != null && text.Contains("Move step")));
                Assert.IsTrue(labels.Any(text => text != null && text.Contains("original sample")));
                CollectionAssert.IsSubsetOf(new[] { "Open", "Play", "Open sample" },
                    card.Query<Button>().ToList().Select(button => button.text).ToArray());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(window);
            }
        }

        [Test]
        public void AbsentOrBrokenManifestKeepsPlaceholder()
        {
            Assert.That(StudioManifest.Load(folder), Is.Null);
            File.WriteAllText(Path.Combine(folder, "studio-demos.json"), "{");
            Assert.That(StudioManifest.Load(folder), Is.Null);
            var preview = new StudioPreview(null);
            Assert.That(preview.Sheet, Is.Null);
            Assert.That(preview.Q<Label>("studio-placeholder").text, Is.EqualTo("No preview"));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void SameSampleMatchesBySceneAndFirstVideoPlaysBeforeOtherItems()
        {
            File.WriteAllText(Path.Combine(folder, "studio-demos.json"),
                @"{""demos"":[{""sample"":""Force"",""scene"":""A""},{""sample"":""Force"",""scene"":""B"",
                  ""media"":[{""kind"":""image""},{""kind"":""video"",""seconds"":6,""captions"":[
                    {""start"":0,""end"":3,""text"":""Before""},{""start"":3,""end"":6,""text"":""After""}]},{""kind"":""video""}]}]}");
            var manifest = StudioManifest.Load(folder);
            var card = manifest.Match("Force", "Assets/Samples/B.unity");
            Assert.That(manifest.Match("Other", "B"), Is.Null);
            Assert.That(card.Playlist(), Is.EqualTo(new[] { card.media[1], card.media[0], card.media[2] }));
            Assert.That(card.media[1].Duration, Is.EqualTo(6));
            Assert.That(card.media[1].CaptionAt(2.9f), Is.EqualTo("Before"));
            Assert.That(card.media[1].CaptionAt(3), Is.EqualTo("After"));
            Assert.That(card.media[1].CaptionAt(6), Is.Empty);
        }

        [UnityTest]
        public IEnumerator FailedUrlKeepsThePlaceholderWithoutRepeatingRequests()
        {
            var attempts = 0;
            var cache = new StudioMediaCache(folder, (_, _) =>
            {
                Interlocked.Increment(ref attempts);
                throw new HttpRequestException("Offline");
            });
            var card = new StudioCard { media = new[] { new StudioMedia { kind = "video", url = Url } } };
            var preview = new StudioPreview(card, cache);
            var deadline = EditorApplication.timeSinceStartup + 10;
            while (Volatile.Read(ref attempts) == 0 && EditorApplication.timeSinceStartup < deadline)
            {
                preview.UpdatePreview(true);
                yield return null;
            }
            var settle = EditorApplication.timeSinceStartup + 0.35;
            while (EditorApplication.timeSinceStartup < settle)
            {
                preview.UpdatePreview(true);
                yield return null;
            }
            Assert.That(attempts, Is.EqualTo(1));
            Assert.That(preview.Sheet, Is.Null);
            Assert.That(preview.Q<Label>("studio-placeholder").style.display.value, Is.EqualTo(DisplayStyle.Flex));
            preview.UpdatePreview(false);
            deadline = EditorApplication.timeSinceStartup + 10;
            while (Volatile.Read(ref attempts) < 2 && EditorApplication.timeSinceStartup < deadline)
            {
                preview.UpdatePreview(true);
                yield return null;
            }
            Assert.That(attempts, Is.EqualTo(2), "Reopening the card retries a failed download.");
            preview.UpdatePreview(false);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator OffscreenPreviewWaitsAndReleasesItsDecodedTexture()
        {
            var data = Still();
            var attempts = 0;
            var cache = new StudioMediaCache(folder, (_, _) =>
            {
                Interlocked.Increment(ref attempts);
                return Task.FromResult(data);
            });
            var card = new StudioCard { media = new[] { new StudioMedia { kind = "image", url = Url } } };
            var preview = new StudioPreview(card, cache);
            preview.UpdatePreview(false);
            Assert.That(attempts, Is.Zero);
            try
            {
                var deadline = EditorApplication.timeSinceStartup + 10;
                while (preview.Sheet == null && EditorApplication.timeSinceStartup < deadline)
                {
                    preview.UpdatePreview(true);
                    yield return null;
                }
                Assert.That(attempts, Is.EqualTo(1));
                Assert.That(preview.Sheet, Is.Not.Null);
                Assert.That(preview.Q<Label>("studio-placeholder").style.display.value, Is.EqualTo(DisplayStyle.None));
                var decoded = preview.Sheet;
                preview.UpdatePreview(false);
                Assert.That(preview.Sheet, Is.Null);
                Assert.That(decoded == null, Is.True, "Leaving the viewport should destroy the decoded texture.");
            }
            finally { preview.UpdatePreview(false); }
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public async Task OversizedOrTruncatedDownloadsDoNotEnterTheCache()
        {
            var data = Still();
            data[16] = 1;
            var cache = new StudioMediaCache(folder, (_, _) => Task.FromResult(data));
            Assert.That(await cache.Read(Url, CancellationToken.None), Is.Null);
            data = data.Take(24).ToArray();
            Assert.That(await cache.Read(Url, CancellationToken.None), Is.Null);
            Assert.That(Directory.GetFiles(folder), Is.Empty);
        }

        [Test]
        public async Task CacheServesASecondRequestOfflineAndRejectsNonReleaseUrls()
        {
            var data = Still();
            var attempts = 0;
            var cache = new StudioMediaCache(folder, (_, _) =>
            {
                attempts++;
                return Task.FromResult(data);
            });
            var token = CancellationToken.None;
            Assert.That(await cache.Read(null, token), Is.Null);
            Assert.That(await cache.Read("file:///example.png", token), Is.Null);
            Assert.That(await cache.Read("https://github.com/example/library/blob/main/test.jpg", token), Is.Null);
            Assert.That(await cache.Read(Url, token), Is.EqualTo(data));
            Assert.That(attempts, Is.EqualTo(1));
            var offline = new StudioMediaCache(folder, (_, _) => throw new HttpRequestException());
            Assert.That(await offline.Read(Url, token), Is.EqualTo(data));
            Assert.That(await offline.Read(Url + "2", token), Is.Null);
        }
    }
}
