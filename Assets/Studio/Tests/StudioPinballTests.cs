using System.Collections;
using System.IO;
using NUnit.Framework;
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
    public sealed class StudioPinballTests
    {
        static void CheckPlane(PinballSimulation game)
        {
            for (int j = 0; j < game.Count; j++)
            {
                var at = game.World.BodyRef(game.Balls[j]).Pose.pos;
                if (Mathf.Abs(at.z) > 0.001f || Mathf.Abs(at.x) > 3.91f || at.y > 3.91f || float.IsNaN(at.z + at.x + at.y))
                    Assert.Fail($"Ball {j} left the table at tick {game.Tick} ({at.x}, {at.y}, {at.z}).");
            }
        }

        [Test]
        public void ThePreviewHitsAllThreeAndTheLeftBatReturnsTheBall()
        {
            using var game = new PinballSimulation(new PinballRules());
            for (int i = 0; i < 480; i++)
            {
                game.Step(i < 36, i >= 366 && i < 396);
                CheckPlane(game);
                if (i == 365)
                {
                    Assert.That(game.Score, Is.EqualTo(300));
                    Assert.That(game.LastHit, Has.All.GreaterThan(0));
                }
            }
            Assert.That(game.Saves, Is.Positive);
            Assert.That(game.Score, Is.GreaterThan(300));
            Assert.That(game.Ready, Is.False);
        }

        [Test]
        public void EveryTickReplaysThroughMultiballDrainsAndNewServes()
        {
            using var game = new PinballSimulation(new PinballRules());
            using var replay = new PinballSimulation(new PinballRules());
            int drains = 0;
            for (int i = 0; i < 6500; i++)
            {
                bool waiting = game.Ready;
                bool launch = i < 36 || i > 480 && waiting;
                bool left = i >= 366 && i < 396 || i > 480 && i % 92 < 28;
                bool right = i > 480 && i % 130 < 54;
                bool nudge = i > 480 && i % 200 == 110;
                bool multi = i > 480 && i % 450 == 30;
                game.Step(launch, left, right, nudge, multi);
                replay.Step(launch, left, right, nudge, multi);
                CheckPlane(game);
                if (!waiting && game.Ready) drains++;
                if (game.World.Digest() != replay.World.Digest() || game.Score != replay.Score ||
                    game.Nudges != replay.Nudges || game.Count != replay.Count || game.Charge != replay.Charge ||
                    game.Ready != replay.Ready || game.Saves != replay.Saves)
                    Assert.Fail($"Replay diverged at tick {i}.");
            }
            Assert.That(drains, Is.Positive);
            Assert.That(game.World.Joints.Length, Is.EqualTo(5));
        }

        [Test]
        public void ReleaseSpeedDependsOnTheSpringAndTheThirdNudgeTilts()
        {
            using var light = new PinballSimulation(new PinballRules());
            using var full = new PinballSimulation(new PinballRules());
            for (int i = 0; i < 120; i++)
            {
                light.Step(i == 119);
                full.Step(true);
            }
            Assert.That(full.Charge, Is.EqualTo(1));
            light.Step();
            full.Step();
            Assert.That(full.World.MotionRef(full.Balls[0]).Linear.y,
                Is.GreaterThan(light.World.MotionRef(light.Balls[0]).Linear.y + 4));
            full.Step(multi: true);
            Assert.That(full.Count, Is.EqualTo(3));
            var speeds = new float[3];
            for (int i = 0; i < 3; i++) speeds[i] = full.World.MotionRef(full.Balls[i]).Linear.y;
            full.Step(nudge: true);
            for (int i = 0; i < 3; i++)
                Assert.That(full.World.MotionRef(full.Balls[i]).Linear.y, Is.GreaterThan(speeds[i] + 2));
            full.Step(nudge: true);
            Assert.That(full.Tilt, Is.False);
            full.Step(nudge: true);
            Assert.That(full.Tilt, Is.True);
            full.Step(left: true, right: true, nudge: true);
            Assert.That(full.Nudges, Is.EqualTo(3));
            Assert.That(full.World.Joints[0].MotorSpeed, Is.Negative);
            Assert.That(full.World.Joints[1].MotorSpeed, Is.Positive);
            Assert.That(light.Tilt, Is.False);
        }

#if UNITY_EDITOR
        static WaitUntil ChangeKeys(Keyboard keyboard, Key key, bool pressed, params Key[] held)
        {
            var state = new KeyboardState(held);
            state.Set(key, pressed);
            InputSystem.QueueStateEvent(keyboard, state);
            float deadline = Time.realtimeSinceStartup + 5;
            return new WaitUntil(() =>
            {
                var button = keyboard[key];
                if (pressed ? button.wasPressedThisFrame : button.wasReleasedThisFrame)
                {
                    Assert.That(Keyboard.current, Is.SameAs(keyboard));
                    Assert.That(button.isPressed, Is.EqualTo(pressed));
                    return true;
                }
                if (Time.realtimeSinceStartup >= deadline)
                    Assert.Fail($"No gameplay input update for {key} (pressed = {pressed}).");
                return false;
            });
        }

        static IEnumerator Advance(PinballSimulation table, int ticks)
        {
            int target = table.Tick + ticks;
            float deadline = Time.realtimeSinceStartup + 5;
            while (table.Tick < target && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(table.Tick, Is.GreaterThanOrEqualTo(target));
        }

        [UnityTest]
        public IEnumerator HeldFlippersAndOneShotKeysSurviveReloadWithoutLeavingATable()
        {
            const string scene = "Assets/Pinball/Pinball.unity";
            if (!File.Exists(scene)) Assert.Ignore("Build Pinball with Studio > Build Pinball or ./s d.");
            var input = InputSystem.settings;
            var background = input.backgroundBehavior;
            var routing = input.editorInputBehaviorInPlayMode;
            Keyboard keyboard = null;
            try
            {
                input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                keyboard = InputSystem.AddDevice<Keyboard>();
                PinballSimulation previous = null;
                Transform oldView = null;
                for (int round = 0; round < 2; round++)
                {
                    yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scene, new LoadSceneParameters(LoadSceneMode.Single));
                    yield return null;
                    if (previous != null)
                    {
                        Assert.That(previous.World.Bodies.IsCreated, Is.False);
                        Assert.That(oldView == null, Is.True);
                    }
                    var demo = Object.FindAnyObjectByType<StudioPinball>();
                    Assert.That(demo, Is.Not.Null);
                    demo.Begin();
                    Assert.That(demo.transform.childCount, Is.EqualTo(1));
                    Assert.That(demo.Table.Ready, Is.True);
                    var settings = demo.Settings;
                    yield return ChangeKeys(keyboard, settings.Launch, true, settings.Left, settings.Right);
                    yield return Advance(demo.Table, 3);
                    Assert.That(demo.Table.Charge, Is.Positive);
                    Assert.That(demo.Table.World.Joints[0].MotorSpeed, Is.Positive);
                    Assert.That(demo.Table.World.Joints[1].MotorSpeed, Is.Negative);
                    yield return ChangeKeys(keyboard, settings.Launch, false);
                    yield return Advance(demo.Table, 1);
                    Assert.That(demo.Table.Ready, Is.False);
                    Assert.That(demo.Table.Charge, Is.Zero);
                    Assert.That(demo.Table.World.Joints[0].MotorSpeed, Is.Negative);
                    Assert.That(demo.Table.World.Joints[1].MotorSpeed, Is.Positive);
                    yield return ChangeKeys(keyboard, settings.Multiball, true, settings.Nudge);
                    yield return Advance(demo.Table, 1);
                    Assert.That(demo.Table.Count, Is.EqualTo(3));
                    Assert.That(demo.Table.Nudges, Is.EqualTo(1));
                    yield return ChangeKeys(keyboard, settings.Multiball, false);
                    yield return Advance(demo.Table, 1);
                    Assert.That(demo.Table.Nudges, Is.EqualTo(1));
                    demo.enabled = false;
                    int beforeTap = demo.Table.Tick;
                    yield return ChangeKeys(keyboard, settings.Left, true, settings.Right, settings.Nudge);
                    demo.Advance(0);
                    yield return ChangeKeys(keyboard, settings.Left, false);
                    Assert.That(demo.Table.Tick, Is.EqualTo(beforeTap));
                    float delta = demo.Table.World.FixedDelta;
                    demo.Advance(delta);
                    Assert.That(demo.Table.Tick, Is.EqualTo(beforeTap + 1));
                    Assert.That(demo.Table.World.Joints[0].MotorSpeed, Is.Positive);
                    Assert.That(demo.Table.World.Joints[1].MotorSpeed, Is.Negative);
                    Assert.That(demo.Table.Nudges, Is.EqualTo(2));
                    demo.Advance(2 * delta);
                    Assert.That(demo.Table.World.Joints[0].MotorSpeed, Is.Negative);
                    Assert.That(demo.Table.World.Joints[1].MotorSpeed, Is.Positive);
                    Assert.That(demo.Table.Nudges, Is.EqualTo(2));
                    demo.enabled = true;
                    previous = demo.Table;
                    oldView = demo.transform.GetChild(0);
                    if (round == 0) continue;
                    Object.Destroy(demo);
                    yield return null;
                    yield return null;
                    Assert.That(previous.World.Bodies.IsCreated, Is.False);
                    Assert.That(oldView == null, Is.True);
                    Assert.That(Object.FindAnyObjectByType<StudioPinball>() == null, Is.True);
                }
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
                input.editorInputBehaviorInPlayMode = routing;
                input.backgroundBehavior = background;
            }
        }
#endif
    }
}
