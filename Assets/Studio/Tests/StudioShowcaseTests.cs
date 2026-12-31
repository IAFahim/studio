#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using Bond.Influence.Playground;
using NUnit.Framework;
using Gi.Entities;
using Tl.Pack.Influence;
using Tl.Unity;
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
        public IEnumerator TheLeaderPullsWithHealthAndReturnsToTheClipWhenDisconnected()
        {
            Assert.That(File.Exists(ScenePath), Is.True, "Run Studio > Build Showcase first.");
            yield return PlayTheShowcase(0f, CheckPull);
        }

        static IEnumerator CheckPull(TlUiPanel panel)
        {
            var showcase = Object.FindAnyObjectByType<StudioShowcase>();
            var session = showcase.Session;
            var manager = World.DefaultGameObjectInjectionWorld.EntityManager;
            using var actors = manager.CreateEntityQuery(ComponentType.ReadOnly<Emission>(), ComponentType.ReadOnly<TimelineParamRow>());
            using var publishers = manager.CreateEntityQuery(ComponentType.ReadOnly<TimelineParams>());
            Assert.That(showcase.LeaderPull, Is.Not.Null);
            StringAssert.Contains("self.Health", showcase.LeaderPull.Timelines.text);
            var until = Time.realtimeSinceStartup + 45f;
            while ((actors.IsEmpty || showcase.Shown.LeaderTick < 250 || showcase.Shown.LeaderTick > 1650 ||
                session.Health(0) < 50 || session.Health(0) > 90) && Time.realtimeSinceStartup < until)
                yield return null;
            Assert.That(actors.CalculateEntityCount(), Is.EqualTo(1));
            var leader = actors.GetSingletonEntity();
            Assert.That(manager.GetComponentData<TimelineParamRow>(leader).Value, Is.EqualTo(session.Units[0].Slot));
            session.Driver.Paused = true;
            showcase.SecondsBetweenCommands = 10000f;
            Time.timeScale = 1f;
            session.Step();
            var start = session.Health(0);
            var initial = Mathf.RoundToInt(start * 0.16f);
            yield return CheckGain(initial);
            session.Say("hit", 0, 20, 0, Bond.Unity.SvLego.BondSvLegoSession.Designer, 10000);
            session.Step();
            Assert.That(session.Health(0), Is.EqualTo(start - 20));
            yield return CheckGain(Mathf.RoundToInt((start - 20) * 0.16f));
            Assert.That(session.GoBack(1), Is.True);
            Assert.That(session.Health(0), Is.EqualTo(start));
            yield return CheckGain(initial);
            showcase.enabled = false;
            Assert.That(publishers.IsEmpty, Is.True);
            Assert.That(manager.HasComponent<TimelineParamRow>(leader), Is.False);
            yield return CheckGain(16);
            showcase.enabled = true;
            yield return CheckGain(initial);
            Assert.That(actors.GetSingletonEntity(), Is.EqualTo(leader));
            Assert.That(publishers.CalculateEntityCount(), Is.EqualTo(1));
            var sources = showcase.LeaderPull;
            showcase.LeaderPull = null;
            yield return CheckGain(16);
            Assert.That(actors.IsEmpty, Is.True);
            Assert.That(publishers.IsEmpty, Is.True);
            showcase.LeaderPull = sources;
            yield return CheckGain(initial);

            IEnumerator CheckGain(int expected)
            {
                var deadline = Time.realtimeSinceStartup + 3f;
                do
                {
                    yield return null;
                    if (manager.GetComponentData<Emission>(leader).AuraGain == expected &&
                        manager.GetComponentData<GiEmitter>(leader).Gain == expected) break;
                }
                while (Time.realtimeSinceStartup < deadline);
                Assert.That(manager.GetComponentData<Emission>(leader).AuraGain, Is.EqualTo(expected), "Timeline Aura output");
                Assert.That((int)manager.GetComponentData<GiEmitter>(leader).Gain, Is.EqualTo(expected), "Bond forwarded the authored gain to Gi");
            }
        }

        [UnityTest]
        public IEnumerator DestroyingTheShowcaseReleasesItsQueriesInTheSurvivingWorld()
        {
            Assert.That(File.Exists(ScenePath), Is.True, "Run Studio > Build Showcase first.");
            yield return PlayTheShowcase(0f, CheckQueryLifetimes);
        }

        static IEnumerator CheckQueryLifetimes(TlUiPanel panel)
        {
            var showcase = Object.FindAnyObjectByType<StudioShowcase>();
            var world = World.DefaultGameObjectInjectionWorld;
            var manager = world.EntityManager;
            using var neighbor = manager.CreateEntityQuery(ComponentType.ReadOnly<BondFollower>());
            Assert.That(neighbor.CalculateEntityCount(), Is.GreaterThan(0));

            const System.Reflection.BindingFlags fields =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var names = new[] { "playbacks", "followers", "fieldStats", "leaders", "libraries", "publishers" };
            EntityQuery Query(StudioShowcase owner, string field) =>
                (EntityQuery)typeof(StudioShowcase).GetField(field, fields).GetValue(owner);
            var data = (Entity)typeof(StudioShowcase).GetField("data", fields).GetValue(showcase);
            var old = names.Select(name => Query(showcase, name)).ToArray();

            Assert.That(old.All(query => manager.IsQueryValid(query)), Is.True);
            Assert.That(manager.Exists(data), Is.True);
            showcase.enabled = false;
            Assert.That(old.All(query => manager.IsQueryValid(query)), Is.True,
                "disable keeps queries needed by the same owner on re-enable");
            showcase.enabled = true;

            var owner = showcase.gameObject;
            var settings = showcase.SvWorld;
            var rule = showcase.PackRuleName;
            var pull = showcase.LeaderPull;
            var timeline = showcase.LeaderTimeline;
            Object.Destroy(showcase);
            yield return null;
            Assert.That(showcase == null, Is.True);
            Assert.That(World.DefaultGameObjectInjectionWorld, Is.SameAs(world));
            Assert.That(world.IsCreated, Is.True);
            Assert.That(manager.Exists(data), Is.False);
            var retained = names.Where((name, i) => manager.IsQueryValid(old[i])).ToArray();
            foreach (var query in old)
                if (manager.IsQueryValid(query)) query.Dispose(); // Restore the stock world after recording the failure.
            Assert.That(retained, Is.Empty, "queries retained after destroying their owner");
            Assert.That(manager.IsQueryValid(neighbor), Is.True);
            Assert.That(neighbor.CalculateEntityCount(), Is.GreaterThan(0));

            var replacement = owner.AddComponent<StudioShowcase>();
            replacement.SvWorld = settings;
            replacement.PackRuleName = rule;
            replacement.LeaderPull = pull;
            replacement.LeaderTimeline = timeline;
            try
            {
                var until = Time.realtimeSinceStartup + 5f;
                while ((replacement.Session == null || names.Any(name => !manager.IsQueryValid(Query(replacement, name)))) &&
                    Time.realtimeSinceStartup < until)
                    yield return null;
                Assert.That(replacement.Session, Is.Not.Null);
                Assert.That(names.All(name => manager.IsQueryValid(Query(replacement, name))), Is.True);
                Assert.That(old.Any(query => manager.IsQueryValid(query)), Is.False,
                    "new query allocations must not revive old handles");
                Assert.That(manager.IsQueryValid(neighbor), Is.True);
            }
            finally { if (replacement) Object.Destroy(replacement); }
        }

        [UnityTest]
        public IEnumerator RejectingAnEmptyCastDoesNotRetainASession()
        {
            Assert.That(File.Exists(ScenePath), Is.True, "Run Studio > Build Showcase first.");
            yield return PlayTheShowcase(0f, CheckRejectedSession);
        }

        static IEnumerator CheckRejectedSession(TlUiPanel panel)
        {
            var neighbor = Object.FindAnyObjectByType<StudioShowcase>();
            var live = neighbor.Session;
            int liveCount = live.Units.Count;
            var manager = World.DefaultGameObjectInjectionWorld.EntityManager;
            using var query = manager.CreateEntityQuery(ComponentType.ReadOnly<BondFollower>());
            int followerCount = query.CalculateEntityCount();
            int bondWorlds = BondWorlds();
            Assert.That(bondWorlds, Is.GreaterThan(0), "The integrated scene has the live Bond TL bridge");
            var settings = ScriptableObject.CreateInstance<Bond.Unity.SvLego.BondSvLegoWorldSettings>();
            settings.Cast.Clear();
            settings.HistoryFrames = Bond.Unity.SvLego.BondSvLegoWorldSettings.MinHistoryFrames;
            var invalidHost = new GameObject("Rejected Showcase");
            invalidHost.SetActive(false);
            var invalid = invalidHost.AddComponent<StudioShowcase>();
            invalid.SvWorld = settings;
            try
            {
                LogAssert.Expect(LogType.Error, "Studio Showcase: the sv Lego world has no unit, or no hit and heal verbs.");
                invalidHost.SetActive(true);
                yield return null;
                yield return null;
                Assert.That(invalid.enabled, Is.False);
                Assert.That(neighbor.Session, Is.SameAs(live));
                Assert.That(live.Units.Count, Is.EqualTo(liveCount));
                Assert.That(manager.IsQueryValid(query), Is.True);
                Assert.That(query.CalculateEntityCount(), Is.EqualTo(followerCount));
                CollectionAssert.AreEqual(new[] { 0, 0 },
                    new[] { invalid.Session == null ? 0 : 1, BondWorlds() - bondWorlds },
                    "Failed Start retained its session and private Bond TL worlds");
            }
            finally
            {
                Object.Destroy(invalidHost);
                Object.Destroy(settings);
            }
            yield return null;
            Assert.That(BondWorlds(), Is.EqualTo(bondWorlds));

            static int BondWorlds()
            {
                int count = 0;
                foreach (var world in World.All)
                    if (world.IsCreated && world.Name == "bond-tl-world") count++;
                return count;
            }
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
            using var followers = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<BondFollower>());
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
