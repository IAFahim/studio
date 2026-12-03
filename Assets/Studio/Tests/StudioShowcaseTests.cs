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
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Studio.Showcase.Tests
{
    public sealed class StudioShowcaseTests
    {
        const string ScenePath = "Assets/Showcase/Studio Showcase.unity";
        const float GameSecondsPerRealSecond = 4f;

        [UnityTest]
        public IEnumerator EveryLibraryRunsTogether()
        {
            yield return PlayTheShowcase(6f, null);
        }

        [UnityTest]
        public IEnumerator ThePanelDrawsTheLiveNumbers()
        {
            yield return PlayTheShowcase(2f, panel =>
            {
                var numbers = panel.Root.Query<Label>(className: "number").ToList();
                Assert.That(numbers.Count, Is.GreaterThanOrEqualTo(7), "the panel has its number labels");
                Assert.That(numbers.All(label => !string.IsNullOrEmpty(label.text)), Is.True, "every number on the panel has text");
                Assert.That(panel.Root.Q<Label>(className: "title").text, Is.EqualTo("Every library, one scene"));
            });
        }

        static IEnumerator PlayTheShowcase(float realSeconds, System.Action<TlUiPanel> panelChecks)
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

                if (panelChecks != null)
                {
                    var loadedBy = Time.realtimeSinceStartup + 30f;
                    while (panel.Root == null && Time.realtimeSinceStartup < loadedBy)
                        yield return null;
                    Assert.That(panel.Root, Is.Not.Null, "the panel loaded its UXML");
                    panelChecks(panel);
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
