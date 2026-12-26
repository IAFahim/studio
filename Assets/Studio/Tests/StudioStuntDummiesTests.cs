using System.Collections;
using System.IO;
using NUnit.Framework;
using Py;
using Studio.PyDemo;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
#endif

namespace Studio.Showcase.Tests
{
    public sealed class StudioStuntDummiesTests
    {
        static void Advance(StuntSimulation show, int ticks)
        {
            for (int i = 0; i < ticks; i++) show.Step();
        }

        [Test]
        public void DefaultShotHitsTheArmSinksIntoTheNetAndBouncesBack()
        {
            var rules = new StuntRules();
            using var show = new StuntSimulation(rules);
            Assert.That(show.Net.Length, Is.EqualTo(1600));
            show.Fire(1, rules.Elevation, rules.Speed);
            Advance(show, 140);
            var hip = show.World.BodyRef(show.Flyers[0]).Pose.pos;
            Assert.That(show.Hits, Is.EqualTo(1));
            Assert.That(show.Catches, Is.EqualTo(1));
            Assert.That(show.Score, Is.EqualTo(350));
            Assert.That(hip.y, Is.InRange(0.5f, rules.NetHeight));
            Assert.That(show.Net.Position(820).y, Is.LessThan(1.6f));
            Advance(show, 40);
            Assert.That(show.World.BodyRef(show.Flyers[0]).Pose.pos.y, Is.GreaterThan(3));
            Advance(show, 180);
            hip = show.World.BodyRef(show.Flyers[0]).Pose.pos;
            Assert.That(hip.x, Is.InRange(rules.NetX - 3, rules.NetX + 3));
            Assert.That(hip.y, Is.InRange(0.6f, rules.NetHeight + 1));
            Assert.That(Mathf.Abs(hip.z), Is.LessThan(3));
            Assert.That(show.Score, Is.EqualTo(350));
        }

        [Test]
        public void TwoIndependentShowsReplayTheSameInputAtEveryTick()
        {
            var rules = new StuntRules();
            using var first = new StuntSimulation(rules);
            using var replay = new StuntSimulation(rules);
            first.Fire(1, rules.Elevation, rules.Speed);
            replay.Fire(1, rules.Elevation, rules.Speed);
            for (int i = 0; i < 180; i++)
            {
                if (i == 12)
                {
                    first.Strike();
                    replay.Strike();
                }
                first.Step();
                replay.Step();
                Assert.That(replay.Digest, Is.EqualTo(first.Digest), "World and cloth tick " + i);
                Assert.That(replay.Score, Is.EqualTo(first.Score));
            }
            var saved = replay.Digest;
            first.Dispose();
            Assert.That(first.Disposed, Is.True);
            Assert.That(replay.Digest, Is.EqualTo(saved));
            replay.Step();
            Assert.That(replay.Digest, Is.Not.EqualTo(saved));
        }

        [Test]
        public void TheMovingArmTowsAFreeWeightAndTheRookieRecovers()
        {
            using var show = new StuntSimulation(new StuntRules());
            int weight = show.Chain[StuntSimulation.Links];
            int head = show.Standing[Ragdoll.Head];
            var start = show.World.BodyRef(weight).Pose.pos;
            var upright = show.World.BodyRef(head).Pose.pos;
            show.Strike();
            Advance(show, 15);
            Assert.That(M.Length(show.World.BodyRef(head).Pose.pos - upright), Is.GreaterThan(0.12f));
            Advance(show, 45);
            var end = show.World.BodyRef(weight).Pose.pos;
            Assert.That(end.y, Is.GreaterThan(start.y + 2));
            Assert.That(M.Length(end - show.Hub), Is.LessThan(6));
            Assert.That(M.Length(show.World.BodyRef(head).Pose.pos - upright), Is.LessThan(0.09f));
            show.Strike();
            Advance(show, 15);
            Assert.That(M.Length(show.World.BodyRef(head).Pose.pos - upright), Is.GreaterThan(0.1f));
        }

        [Test]
        public void AVolleyUsesFiveSeparateRagdollsAndTheAuthoredScore()
        {
            var rules = new StuntRules { CatchPoints = 13, ArmPoints = 29 };
            using var show = new StuntSimulation(rules);
            int initial = show.World.BodyCount;
            show.Fire(5, rules.Elevation, rules.Speed);
            Assert.That(show.World.BodyCount, Is.EqualTo(initial + 60));
            Advance(show, 220);
            Assert.That(show.Catches, Is.GreaterThan(0));
            Assert.That(show.Score, Is.EqualTo(13 * show.Catches + 29 * show.Hits));
        }

#if UNITY_EDITOR
        static WaitUntil Press(Keyboard keys, Key key, params Key[] held)
        {
            var state = new KeyboardState(held);
            state.Set(key, true);
            InputSystem.QueueStateEvent(keys, state);
            float deadline = Time.realtimeSinceStartup + 5;
            return new WaitUntil(() =>
            {
                if (Time.realtimeSinceStartup >= deadline)
                    Assert.Fail($"No gameplay input update for {key}");
                if (!keys[key].wasPressedThisFrame) return false;
                Assert.That(Keyboard.current, Is.SameAs(keys));
                return true;
            });
        }

        [UnityTest]
        public IEnumerator DeletingThePierFirstReleasesOnlyItsOwnRound()
        {
            const string path = "Assets/Stunt Dummies/Stunt Dummies.unity";
            Assert.That(File.Exists(path), Is.True, "Build Stunt Dummies from the Studio menu before running Play Mode.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var neighbor = Object.FindAnyObjectByType<StudioStuntDummies>();
            var survivor = neighbor.Show;
            var otherMesh = neighbor.transform.Find("Sunset Pier/Catch net").GetComponent<MeshFilter>().sharedMesh;
            var owner = new GameObject("Second fairground");
            try
            {
                var demo = owner.AddComponent<StudioStuntDummies>();
                demo.Settings = neighbor.Settings;
                demo.View = owner.AddComponent<Camera>();
                demo.View.enabled = false;
                yield return null;
                var pier = owner.transform.Find("Sunset Pier");
                var mesh = pier.Find("Catch net").GetComponent<MeshFilter>().sharedMesh;
                Assert.That(mesh == otherMesh, Is.False);
                demo.Launch(2);
                var active = demo.Show;
                demo.enabled = false;
                Object.Destroy(pier.gameObject);
                yield return null;
                Assert.That(pier == null, Is.True);
                demo.enabled = true;
                demo.Step(2);
                yield return null;
                demo.enabled = false;
                Object.Destroy(demo);
                yield return null;
                yield return null;
                Assert.That(demo == null, Is.True);
                Assert.That(active.Disposed, Is.True);
                Assert.That(active.Net.Length, Is.Zero);
                Assert.That(active.World.Bodies.Length, Is.Zero);
                Assert.That(mesh == null, Is.True);
                Assert.That(neighbor.Show, Is.SameAs(survivor));
                Assert.That(survivor.Disposed, Is.False);
                Assert.That(otherMesh != null, Is.True);
                neighbor.Launch(1);
                neighbor.Step(140);
                Assert.That(neighbor.Show.Catches, Is.EqualTo(1));
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                Object.Destroy(owner);
            }
        }

        [UnityTest]
        public IEnumerator LaunchControlsAndReloadDuringAVolley()
        {
            const string path = "Assets/Stunt Dummies/Stunt Dummies.unity";
            Assert.That(File.Exists(path), Is.True, "Build Stunt Dummies from the Studio menu before running Play Mode.");
            var original = InputSystem.settings;
            var input = Object.Instantiate(original);
            input.hideFlags = HideFlags.HideAndDontSave;
            input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            if (original.hideFlags == HideFlags.HideAndDontSave)
            {
                original = Object.Instantiate(original);
                original.hideFlags = HideFlags.HideAndDontSave;
            }
            Keyboard keys = null;
            try
            {
                InputSystem.settings = input;
                keys = InputSystem.AddDevice<Keyboard>();
                for (int round = 0; round < 2; round++)
                {
                    yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
                    yield return null;
                    var demo = Object.FindAnyObjectByType<StudioStuntDummies>();
                    Assert.That(demo, Is.Not.Null);
                    Assert.That(demo.Settings.Paint && demo.Settings.Point && demo.Settings.Press, Is.True);
                    var root = demo.transform.GetChild(0);
                    demo.Launch(1);
                    var flight = demo.Show;
                    demo.Step(140);
                    Assert.That(flight.Catches, Is.EqualTo(1));
                    demo.ResetRound();
                    Assert.That(flight.Disposed, Is.True);
                    var start = new Vector2(Screen.width * 0.1f, Screen.height * 0.4f);
                    demo.Aim(start, true, false);
                    demo.Aim(start + new Vector2(0.3f, 0.15f) * Screen.height, false, false);
                    Assert.That(demo.Show.Count, Is.Zero);
                    demo.Aim(start + new Vector2(0.3f, 0.15f) * Screen.height, false, true);
                    Assert.That(demo.Show.Count, Is.EqualTo(1));
                    Assert.That(demo.Degrees, Is.LessThan(demo.Settings.Physics.Elevation));
                    Assert.That(demo.Speed, Is.GreaterThan(demo.Settings.Physics.Speed));
                    demo.Aim(demo.View.WorldToScreenPoint(new Vector3(-6, 1, -3)), true, true);
                    Assert.That(demo.Show.Ball, Is.GreaterThan(0));
                    float rate = demo.Show.Rate;
                    yield return Press(keys, Key.LeftArrow, Key.Space);
                    Assert.That(demo.Slow, Is.True);
                    Assert.That(demo.Show.Rate, Is.LessThan(rate));
                    yield return Press(keys, Key.RightArrow);
                    Assert.That(demo.Slow, Is.False);
                    Assert.That(demo.Show.Rate, Is.EqualTo(rate).Within(0.0001f));
                    yield return Press(keys, Key.R);
                    Assert.That(demo.Show.Count, Is.Zero);
                    for (int i = 0; i < 5; i++)
                    {
                        var previous = demo.Show;
                        yield return Press(keys, Key.Digit1 + i);
                        Assert.That(previous.Disposed, Is.True);
                        Assert.That(demo.Show.Count, Is.EqualTo(i + 1));
                    }
                    var active = demo.Show;
                    long tick = active.World.Tick;
                    float deadline = Time.realtimeSinceStartup + 5;
                    do
                    {
                        yield return null;
                        Assert.That(demo.Show, Is.SameAs(active));
                    } while (active.World.Tick == tick && Time.realtimeSinceStartup < deadline);
                    Assert.That(active.World.Tick, Is.GreaterThan(tick));
                    demo.Step(5);
                    Assert.That(active.World.Tick, Is.GreaterThanOrEqualTo(tick + 5));
                    Object.Destroy(demo);
                    yield return null;
                    yield return null;
                    Assert.That(active.Disposed, Is.True);
                    Assert.That(root == null, Is.True);
                    Assert.That(Object.FindAnyObjectByType<StudioStuntDummies>() == null, Is.True);
                }
            }
            finally
            {
                if (keys != null && keys.added) InputSystem.RemoveDevice(keys);
                InputSystem.settings = original;
            }
        }
#endif
    }
}
