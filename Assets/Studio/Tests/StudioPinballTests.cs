using System.Collections;
using System.IO;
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

        static float Lift(PinballSimulation game, int bat)
        {
            var along = game.World.BodyRef(game.Bats[bat]).Pose.rot * new V3(bat == 0 ? 1 : -1, 0, 0);
            return Mathf.Asin(along.y);
        }

        [TestCase(0.3f)]
        [TestCase(0.5f)]
        [TestCase(0.7f)]
        public void BothFlippersRiseAndFallAsFarAsTheirSwing(float swing)
        {
            using var game = new PinballSimulation(new PinballRules { Swing = swing });
            for (int i = 0; i < 60; i++) game.Step(left: true, right: true);
            Assert.That(Lift(game, 0), Is.EqualTo(swing).Within(0.02f));
            Assert.That(Lift(game, 1), Is.EqualTo(swing).Within(0.02f));
            for (int i = 0; i < 60; i++) game.Step();
            Assert.That(Lift(game, 0), Is.EqualTo(-swing).Within(0.02f));
            Assert.That(Lift(game, 1), Is.EqualTo(-swing).Within(0.02f));
        }

        static bool LiesStill(PinballSimulation game, int ball) =>
            M.Length(game.World.MotionRef(game.Balls[ball]).Linear) < 0.05f;

        [Test]
        public void RandomPlayNeverLeavesABallLyingForMoreThanFiveSeconds()
        {
            for (int seed = 0; seed < 4; seed++)
            {
                using var game = new PinballSimulation(new PinballRules());
                var random = new System.Random(seed);
                int charge = 0, flip = 0, side = 0, still = 0;
                for (int i = 0; i < 5 * 60 * 120; i++)
                {
                    if (game.Ready && charge == 0 && random.Next(60) == 0) charge = random.Next(2, 120);
                    if (flip == 0 && random.Next(60) == 0)
                    {
                        flip = random.Next(5, 60);
                        side = random.Next(3);
                    }
                    game.Step(charge > 1, flip > 0 && side != 1, flip > 0 && side != 0);
                    if (charge > 0) charge--;
                    if (flip > 0) flip--;
                    still = !game.Ready && LiesStill(game, 0) ? still + 1 : 0;
                    if (still < 6 * 120) continue;
                    var at = game.World.BodyRef(game.Balls[0]).Pose.pos;
                    Assert.Fail($"Game {seed}: the ball lies still at ({at.x}, {at.y}) after {i / 120} seconds.");
                }
                Assert.That(game.Score, Is.GreaterThan(1000));
            }
        }

        static void Launch(PinballSimulation game)
        {
            game.Step(charge: true);
            game.Step();
            Assert.That(game.Ready, Is.False);
        }

        static void PlaceTheBall(PinballSimulation game, float x, float y)
        {
            game.World.BodyRef(game.Balls[0]).Pose.pos = new V3(x, y, 0);
            game.World.MotionRef(game.Balls[0]).Linear = V3.Zero;
        }

        [Test]
        public void TheLeftRailSendsTheBallBackToTheTable()
        {
            using var game = new PinballSimulation(new PinballRules());
            Launch(game);
            PlaceTheBall(game, -3.7f, 1.1f);
            for (int i = 0; i < 3 * 120 && !game.Ready; i++)
            {
                game.Step();
                if (!game.Ready && game.World.BodyRef(game.Balls[0]).Pose.pos.y < -1f) return;
            }
            Assert.Fail("The ball never came off the left rail.");
        }

        [Test]
        public void ABallThatRestsForFiveSecondsGoesBackToTheLaunchLaneEvenAfterATilt()
        {
            using var game = new PinballSimulation(new PinballRules());
            Launch(game);
            for (int i = 0; i < 3; i++) game.Step(nudge: true);
            Assert.That(game.Tilt, Is.True);
            PlaceTheBall(game, 3.25f, 1.895f);
            for (int i = 0; i < 4 * 120; i++) game.Step(left: true);
            Assert.That(game.Ready, Is.False);
            Assert.That(LiesStill(game, 0), Is.True);
            for (int i = 0; i < 2 * 120; i++) game.Step(left: true);
            Assert.That(game.Ready, Is.True);
            Assert.That(game.Tilt, Is.False);
            Assert.That(game.Count, Is.EqualTo(1));
        }

        [Test]
        public void ARaisedFlipperMayHoldTheBallForAsLongAsThePlayerWants()
        {
            using var game = new PinballSimulation(new PinballRules());
            Launch(game);
            for (int i = 0; i < 60; i++) game.Step(right: true);
            PlaceTheBall(game, 1.1f, -2f);
            for (int i = 0; i < 12 * 120; i++) game.Step(right: true);
            Assert.That(game.Ready, Is.False);
            Assert.That(LiesStill(game, 0), Is.True);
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
            float timeScale = Time.timeScale;
            Keyboard keyboard = null;
            Gamepad pad = null;
            InputAction shared = null;
            bool alreadyEnabled = false;
            InputAction[] buttons = null;
            InputBinding[] original = null;
            try
            {
                input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                keyboard = InputSystem.AddDevice<Keyboard>();
                pad = InputSystem.AddDevice<Gamepad>();
                PinballSimulation previous = null;
                Transform oldView = null;
                for (int round = 0; round < 3; round++)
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
                    if (round == 0)
                    {
                        shared = demo.Settings.Launch.action;
                        alreadyEnabled = shared.enabled;
                        shared.Enable();
                        Time.timeScale = 0;
                        yield return null;
                        InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
                        InputSystem.QueueStateEvent(pad, new GamepadState());
                        float deadline = Time.realtimeSinceStartup + 5;
                        yield return new WaitUntil(() => shared.WasPressedThisFrame() || Time.realtimeSinceStartup >= deadline);
                        Assert.That(shared.WasPressedThisFrame(), Is.True);
                        Assert.That(shared.WasReleasedThisFrame(), Is.True);
                        Assert.That(shared.IsPressed(), Is.False);
                        float step = demo.Table.World.FixedDelta;
                        demo.Advance(step);
                        Assert.That(demo.Table.Charge, Is.Positive);
                        yield return null;
                        demo.Advance(step);
                        Assert.That(demo.Table.Ready, Is.False);
                        Time.timeScale = timeScale;
                        previous = demo.Table;
                        oldView = demo.transform.GetChild(0);
                        continue;
                    }
                    var settings = demo.Settings;
                    var launch = Key.Space;
                    var left = Key.LeftArrow;
                    var right = Key.RightArrow;
                    var nudge = Key.UpArrow;
                    var multiball = Key.M;
                    if (round == 2)
                    {
                        Assert.That(shared.enabled, Is.True);
                        demo.enabled = false;
                        launch = Key.Q;
                        left = Key.A;
                        right = Key.D;
                        nudge = Key.W;
                        multiball = Key.B;
                        buttons = new[] { settings.Launch.action, settings.Left.action, settings.Right.action,
                            settings.Nudge.action, settings.Multiball.action };
                        original = new InputBinding[buttons.Length];
                        for (int i = 0; i < buttons.Length; i++) original[i] = buttons[i].bindings[0];
                        buttons[0].ApplyBindingOverride(0, "<Keyboard>/q");
                        buttons[1].ApplyBindingOverride(0, "<Keyboard>/a");
                        buttons[2].ApplyBindingOverride(0, "<Keyboard>/d");
                        buttons[3].ApplyBindingOverride(0, "<Keyboard>/w");
                        buttons[4].ApplyBindingOverride(0, "<Keyboard>/b");
                        demo.enabled = true;
                        yield return ChangeKeys(keyboard, Key.Space, true, Key.LeftArrow, Key.RightArrow, Key.UpArrow, Key.M);
                        yield return Advance(demo.Table, 2);
                        Assert.That(demo.Table.Ready, Is.True);
                        Assert.That(demo.Table.Charge, Is.Zero);
                        Assert.That(demo.Table.Nudges, Is.Zero);
                        Assert.That(demo.Table.World.Joints[0].MotorSpeed, Is.Negative);
                        Assert.That(demo.Table.World.Joints[1].MotorSpeed, Is.Positive);
                        yield return ChangeKeys(keyboard, Key.Space, false);
                    }
                    yield return ChangeKeys(keyboard, launch, true, left, right);
                    Assert.That(shared.IsPressed(), Is.True);
                    yield return Advance(demo.Table, 3);
                    Assert.That(demo.Table.Charge, Is.Positive);
                    Assert.That(demo.Table.World.Joints[0].MotorSpeed, Is.Positive);
                    Assert.That(demo.Table.World.Joints[1].MotorSpeed, Is.Negative);
                    yield return ChangeKeys(keyboard, launch, false);
                    yield return Advance(demo.Table, 1);
                    Assert.That(demo.Table.Ready, Is.False);
                    Assert.That(demo.Table.Charge, Is.Zero);
                    Assert.That(demo.Table.World.Joints[0].MotorSpeed, Is.Negative);
                    Assert.That(demo.Table.World.Joints[1].MotorSpeed, Is.Positive);
                    yield return ChangeKeys(keyboard, multiball, true, nudge);
                    yield return Advance(demo.Table, 1);
                    Assert.That(demo.Table.Count, Is.EqualTo(3));
                    Assert.That(demo.Table.Nudges, Is.EqualTo(1));
                    yield return ChangeKeys(keyboard, multiball, false);
                    yield return Advance(demo.Table, 1);
                    Assert.That(demo.Table.Nudges, Is.EqualTo(1));
                    Time.timeScale = 0;
                    yield return null;
                    int beforeTap = demo.Table.Tick;
                    yield return ChangeKeys(keyboard, left, true, right, nudge);
                    demo.Advance(0);
                    yield return ChangeKeys(keyboard, left, false);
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
                    Time.timeScale = timeScale;
                    previous = demo.Table;
                    oldView = demo.transform.GetChild(0);
                    if (round == 1) continue;
                    Object.Destroy(demo);
                    yield return null;
                    yield return null;
                    Assert.That(previous.World.Bodies.IsCreated, Is.False);
                    Assert.That(oldView == null, Is.True);
                    Assert.That(Object.FindAnyObjectByType<StudioPinball>() == null, Is.True);
                    Assert.That(shared.enabled, Is.True);
                    yield return ChangeKeys(keyboard, launch, true);
                    Assert.That(shared.WasPressedThisFrame(), Is.True);
                    yield return ChangeKeys(keyboard, launch, false);
                }
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                Time.timeScale = timeScale;
                if (buttons != null)
                    for (int i = 0; i < buttons.Length; i++)
                        buttons[i].ApplyBindingOverride(0, original[i]);
                if (shared != null && !alreadyEnabled) shared.Disable();
                if (pad != null && pad.added) InputSystem.RemoveDevice(pad);
                if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
                input.editorInputBehaviorInPlayMode = routing;
                input.backgroundBehavior = background;
            }
        }
#endif
    }
}
