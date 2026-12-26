using System.Collections;
using NUnit.Framework;
using Py;
using Studio.PyDemo;
using UnityEngine;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
#endif

namespace Studio.Showcase.Tests
{
    public sealed class StudioStampedeTests
    {
        [Test]
        public void FrontRowSlidesAlongTheWallWithoutStackingInOneSpot()
        {
            using var run = new StampedeRun(new ParkRules(),100);
            var goal = new V3(25,0,15);
            for (int i = 0; i < 80; i++) run.Step(goal,false,false);
            float start = run.Fan(12).Pose.pos.z;
            for (int i = 0; i < 80; i++) run.Step(goal,false,false);
            Assert.That(run.Fan(12).Pose.pos.x,Is.EqualTo(13.3f).Within(0.1f));
            Assert.That(run.Fan(12).Pose.pos.z,Is.GreaterThan(start + 1));
            Assert.That(M.Distance(run.Fan(11).Pose.pos,run.Fan(12).Pose.pos),Is.GreaterThan(0.79f));
        }

        [Test]
        public void OneAndEightRangesReplayTheSameChase()
        {
            using var solo = new StampedeRun(new ParkRules { Workers = 1 },100);
            using var team = new StampedeRun(new ParkRules { Workers = 8 },100);
            for (int tick = 0; tick < 240; tick++)
            {
                var goal = new V3(tick > 170 ? -23 : 0,0,36);
                solo.Step(goal,tick == 160,tick > 145);
                team.Step(goal,tick == 160,tick > 145);
                Assert.That(team.Bench,Is.EqualTo(solo.Bench));
                for (int i = 0; i < solo.Count; i++)
                {
                    var a = solo.Fan(i);
                    var b = team.Fan(i);
                    if (!a.Pose.Equals(b.Pose) || !a.Velocity.Equals(b.Velocity) || a.IsGrounded != b.IsGrounded)
                        Assert.Fail($"Pip {i} diverged at step {tick}.");
                }
                if (tick == 59)
                {
                    Assert.That(team.Fan(0).Pose.pos.y,Is.GreaterThan(1));
                    Assert.That(team.Bench.pos.z,Is.GreaterThan(16));
                }
                if (tick == 149) Assert.That(team.Fan(5).Pose.pos.y,Is.EqualTo(team.Park.Rise * StampedeRun.Steps).Within(0.04f));
                if (tick == 179) Assert.That(team.Fan(5).Pose.pos.y,Is.GreaterThan(2));
            }
            Assert.That(team.Fan(5).Pose.pos.x,Is.LessThan(-5));
        }

        [Test]
        public void FarRunnersTakeTurnsAndJumpTogether()
        {
            using var run = new StampedeRun(new ParkRules { Near = 8, Far = 15 },10000);
            var goal = new V3(0,0,15);
            for (int i = 0; i < 8; i++) run.Step(goal,false,true);
            Assert.That(run.Resting,Is.GreaterThan(9000));
            Assert.That(run.Interval(63),Is.EqualTo(1));
            Assert.That(run.Interval(9999),Is.EqualTo(4));
            run.Step(goal,true,true);
            Assert.That(run.Resting,Is.Zero);
            for (int i = 0; i < run.Count; i++)
                if (run.Fan(i).Velocity.y <= 0) Assert.Fail($"Pip {i} missed the jump.");
            run.Step(goal,false,false);
            Assert.That(run.Interval(9999),Is.EqualTo(1));
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator ControlsSurviveResizeTeardownAndSceneReload()
        {
            const string path = "Assets/Stampede/Stampede.unity";
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path,new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var demo = Object.FindAnyObjectByType<StudioStampede>();
            Assert.That(demo.Run.Count,Is.EqualTo(demo.Settings.Park.Fans));
            Assert.That(demo.View.enabled,Is.True);
            var first = demo.Run;
            var settings = demo.Settings;
            var camera = demo.View;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                demo.SetCount(100);
                Assert.That(first.Disposed,Is.True);
                Assert.That(demo.Run.Count,Is.EqualTo(100));
                for (int i = 0; i < 8; i++) demo.Step();
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.L,Key.J));
                yield return null;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                Assert.That(demo.Rest,Is.True);
                demo.Step();
                Assert.That(demo.Run.Fan(0).Velocity.y,Is.GreaterThan(0));
                var pixel = new Vector2(Screen.width * 0.32f,Screen.height * 0.46f);
                InputSystem.QueueStateEvent(mouse,new MouseState { position = pixel }.WithButton(MouseButton.Left));
                yield return null;
                var before = demo.Target;
                InputSystem.QueueStateEvent(mouse,new MouseState { position = pixel + Vector2.right * 80 }.WithButton(MouseButton.Left));
                yield return null;
                Assert.That(Vector3.Distance(before,demo.Target),Is.GreaterThan(0.1f));
                var active = demo.Run;
                var owner = demo.gameObject;
                Object.Destroy(demo);
                yield return null;
                Assert.That(active.Disposed,Is.True);
                yield return null;
                Assert.That(owner.transform.childCount,Is.Zero);
                var next = owner.AddComponent<StudioStampede>();
                next.View = camera;
                next.Settings = settings;
                yield return null;
                Assert.That(next.Run.Count,Is.EqualTo(settings.Park.Fans));
                var second = next.Run;
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path,new LoadSceneParameters(LoadSceneMode.Single));
                yield return null;
                Assert.That(second.Disposed,Is.True);
                var last = Object.FindAnyObjectByType<StudioStampede>();
                Assert.That(last.Run,Is.Not.SameAs(second));
                Assert.That(last.transform.childCount,Is.EqualTo(1));
                Object.Destroy(last.gameObject);
                yield return null;
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
            }
        }
#endif
    }
}
