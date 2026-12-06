#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using Bond.Influence.Playground;
using NUnit.Framework;
using TlUi;
using Unity.Entities;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Studio.Showcase.Tests
{
    public sealed class StudioShowcaseTests
    {
        const string ScenePath = "Assets/Showcase/Studio Showcase.unity";
        const float GameSecondsPerRealSecond = 4f;
        const string CameraImagePath = "Logs/showcase-camera.png";

        [UnityTest]
        public IEnumerator EveryLibraryRunsTogether()
        {
            yield return PlayTheShowcase(6f, null);
        }

        [UnityTest]
        public IEnumerator ThePanelDrawsTheLiveNumbers()
        {
            yield return PlayTheShowcase(2f, PanelNumbers);
        }

        [UnityTest]
        public IEnumerator TheCameraSeesTheLeaderAndTheCrowd()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("Drawing needs a graphics device. Run the PlayMode tests without -nographics to check it.");
            yield return PlayTheShowcase(1f, CameraPixels);
        }

        static IEnumerator PanelNumbers(TlUiPanel panel)
        {
            var loadedBy = Time.realtimeSinceStartup + 30f;
            while (panel.Root == null && Time.realtimeSinceStartup < loadedBy)
                yield return null;
            Assert.That(panel.Root, Is.Not.Null, "the panel loaded its UXML");
            var numbers = panel.Root.Query<Label>(className: "number").ToList();
            Assert.That(numbers.Count, Is.GreaterThanOrEqualTo(7), "the panel has its number labels");
            Assert.That(numbers.All(label => !string.IsNullOrEmpty(label.text)), Is.True, "every number on the panel has text");
            Assert.That(panel.Root.Q<Label>(className: "title").text, Is.EqualTo("Studio Showcase: timelines, influence, crowds, and stats"));
        }

        static IEnumerator CameraPixels(TlUiPanel panel)
        {
            var camera = Camera.main;
            Assert.That(camera, Is.Not.Null, "the scene has a main camera");
            var target = new RenderTexture(960, 540, 24);
            camera.targetTexture = target;
            try
            {
                for (var frame = 0; frame < 5; frame++)
                    yield return null;
                var previous = RenderTexture.active;
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                RenderTexture.active = previous;
                Directory.CreateDirectory("Logs");
                File.WriteAllBytes(CameraImagePath, image.EncodeToPNG());
                var pixels = image.GetPixels32();
                Object.Destroy(image);
                var orange = pixels.Count(pixel => pixel.r > 100 && pixel.r > pixel.g + 40 && pixel.g > pixel.b + 20);
                var blue = pixels.Count(pixel => pixel.b > 100 && pixel.b > pixel.r + 60);
                Assert.That(orange, Is.GreaterThan(0), "the orange Leader is drawn (" + CameraImagePath + ")");
                Assert.That(blue, Is.GreaterThan(50), "the blue followers are drawn (" + CameraImagePath + ")");
            }
            finally
            {
                camera.targetTexture = null;
                target.Release();
                Object.Destroy(target);
            }
        }

        static IEnumerator PlayTheShowcase(float realSeconds, System.Func<TlUiPanel, IEnumerator> after)
        {
            if (!File.Exists(ScenePath)) Assert.Ignore("Run Studio > Build Showcase first (./s d builds it).");

            var world = World.DefaultGameObjectInjectionWorld;
            var followers = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<BondFollower>());
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            try
            {
                var showcase = Object.FindAnyObjectByType<StudioShowcase>();
                var view = Object.FindAnyObjectByType<StudioShowcaseView>();
                var panel = Object.FindAnyObjectByType<TlUiPanel>();
                Assert.That(showcase, Is.Not.Null, "the scene has the Showcase object");
                Assert.That(view, Is.Not.Null, "the panel has its data view");
                Assert.That(panel, Is.Not.Null, "the panel has Tl UI Panel");

                var streamedBy = Time.realtimeSinceStartup + 90f;
                while ((showcase.Shown.Followers == 0 || showcase.Shown.LeaderTick == 0) && Time.realtimeSinceStartup < streamedBy)
                    yield return null;
                Assert.That(showcase.Shown.Followers, Is.GreaterThan(0), "bond's followers streamed in from the SubScene");
                Assert.That(showcase.Shown.LeaderTick, Is.GreaterThan(0), "a tl timeline plays the Leader");
                Assert.That(showcase.PackRule, Is.EqualTo(1), "the named rule resolves to the original default pack row");
                Assert.That(showcase.Shown.PowerRuleFailed, Is.False, "the rule armed successfully");

                var first = showcase.Shown;
                var lowestHealth = first.Health;
                var sawBoost = false;
                var sawField = false;
                Time.timeScale = GameSecondsPerRealSecond;
                var until = Time.realtimeSinceStartup + realSeconds;
                while (Time.realtimeSinceStartup < until)
                {
                    yield return null;
                    lowestHealth = Mathf.Min(lowestHealth, showcase.Shown.Health);
                    sawBoost |= showcase.Shown.Boosted;
                    sawField |= showcase.Shown.Sensed > 0;
                }

                if (after != null)
                {
                    yield return after(panel);
                    yield break;
                }

                var last = showcase.Shown;
                Assert.That(last.LeaderTick, Is.Not.EqualTo(first.LeaderTick), "the Leader's timeline moved on");
                Assert.That(sawField, Is.True, "Gi's sensors read the field");
                Assert.That(last.Frame, Is.GreaterThan(first.Frame), "bond stepped sv");
                Assert.That(lowestHealth, Is.LessThan(first.MaxHealth), "sv took the hits");
                Assert.That(last.RulesFired, Is.GreaterThan(first.RulesFired), "the pack rule fired when health ran low");
                Assert.That(sawBoost, Is.True, "the rule's Power boost showed");
                Assert.That(view.Shown.Frame, Is.GreaterThan(0), "tl.unity.ui copied the live value");
            }
            finally
            {
                Time.timeScale = 1f;
                world.EntityManager.DestroyEntity(followers);
            }
        }
    }
}
#endif
