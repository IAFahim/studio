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
        string folder;

        [SetUp]
        public void CreateFolder() => folder = Directory.CreateDirectory("Library/Studio/Test-" + Guid.NewGuid().ToString("N")).FullName;

        [TearDown]
        public void RemoveFolder() => Directory.Delete(folder, true);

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
        public IEnumerator FailedUrlKeepsTextAndPlaceholderWithoutAnError()
        {
            var attempts = 0;
            var cache = new StudioMediaCache(folder, (_, _) =>
            {
                Interlocked.Increment(ref attempts);
                throw new HttpRequestException("Offline");
            });
            var card = new StudioCard { shows = "Open the map.", media = new[] { new StudioMedia { kind = "video", url = Url } } };
            var preview = new StudioPreview(card, cache);
            Assert.That(attempts, Is.Zero);
            var window = ScriptableObject.CreateInstance<PreviewTestWindow>();
            try
            {
                window.ShowUtility();
                window.rootVisualElement.Add(preview);
                var deadline = EditorApplication.timeSinceStartup + 10;
                while (Volatile.Read(ref attempts) == 0 && EditorApplication.timeSinceStartup < deadline) yield return null;
                var settle = EditorApplication.timeSinceStartup + 0.35;
                while (EditorApplication.timeSinceStartup < settle) yield return null;
                Assert.That(attempts, Is.EqualTo(1));
                Assert.That(preview.Sheet, Is.Null);
                Assert.That(preview.Q<Label>("studio-placeholder").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(card.shows, Is.EqualTo("Open the map."));
            }
            finally { window.Close(); }
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public async Task CacheServesASecondRequestOfflineAndRejectsNonReleaseUrls()
        {
            var image = new Texture2D(2, 2);
            var data = image.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(image);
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

    public sealed class PreviewTestWindow : EditorWindow { }
}
