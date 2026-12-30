using System.Collections;
using NUnit.Framework;
using Py.Character;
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
    public sealed class StudioPipsIslandTests
    {
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void NonfiniteAuthoredCourseValuesAreRejected(float value)
        {
            int count = 0;
            foreach (var field in typeof(IslandCourse).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            {
                if (field.FieldType != typeof(float)) continue;
                var course = new IslandCourse();
                field.SetValue(course, value);
                Assert.That(course.Problem(), Is.Not.Null, field.Name);
                count++;
            }
            Assert.That(count, Is.EqualTo(30));
        }

        [Test]
        public void FiniteCourseValuesKeepTheirExistingValidationRules()
        {
            Assert.That(new IslandCourse().Problem(), Is.Null);
            Assert.That(new IslandCourse { Moves = PlatformerAbilities.None, ClimbSpeed = 2, HookX = 43, Pull = 20 }.Problem(), Is.Null);
            Assert.That(new IslandCourse { SeaLevel = -1.99f, RescueHeight = -3.01f }.Problem(), Is.Null);
            Assert.That(new IslandCourse { BeachEnd = 1 }.Problem(), Is.EqualTo("Place the beach, cliff, bay rock, bay end and shore in order from left to right."));
            Assert.That(new IslandCourse { Pad = 63 }.Problem(), Is.EqualTo("Place the takeoff, hook, landing, stripes, ledge and pad in order. Leave three metres after the ledge for the flag."));
            Assert.That(new IslandCourse { SeaLevel = -2 }.Problem(), Is.EqualTo("Keep the water above -2 m and below the rocks. Put the rescue height below the lagoon floor at -3 m."));
            Assert.That(new IslandCourse { Pull = 0 }.Problem(), Is.EqualTo("Use positive values for moon radius, gravity, launch speed and rope reach."));
        }

        [Test]
        public void TwoIndependentRacesReachTheFarFlagWithTheSameBitsEveryTick()
        {
            var course = new IslandCourse();
            using var first = new IslandRun(course);
            using var replay = new IslandRun(course);
            bool passedSide = false;
            int moonSteps = 0;
            for (int step = 0; step < 750 && !first.Finished; step++)
            {
                first.TourStep();
                replay.TourStep();
                Assert.That(first.Ticks, Is.EqualTo(step + 1));
                Assert.That(first.Resets, Is.Zero, $"Fall at {first.Ticks}");
                Assert.That(replay.Feet, Is.EqualTo(first.Feet));
                Assert.That(replay.State.Up, Is.EqualTo(first.State.Up));
                Assert.That(replay.Mode, Is.EqualTo(first.Mode));
                Assert.That(replay.Digest, Is.EqualTo(first.Digest), $"Tick {first.Ticks}");
                if (!first.Landed) continue;
                moonSteps++;
                Assert.That(first.Grounded, Is.True);
                Assert.That(first.Checkpoint, Is.EqualTo(2));
                var up = first.State.Up;
                var radius = first.Feet - course.Moon;
                Assert.That(up.x * radius.x + up.y * radius.y + up.z * radius.z, Is.GreaterThan(course.MoonRadius - 0.1f));
                if (moonSteps == 1) Assert.That(up.y, Is.LessThan(-0.9f));
                passedSide |= Mathf.Abs(up.x) > 0.95f;
            }
            Assert.That(first.Finished && replay.Finished && first.Launched && first.Kicked && passedSide, Is.True);
            Assert.That(first.State.Up.y, Is.GreaterThan(0.9f));
            Assert.That(moonSteps, Is.GreaterThan(60));
            foreach (var mode in new[] { PlatformerMode.Climb, PlatformerMode.Glide, PlatformerMode.Swim,
                PlatformerMode.Rope, PlatformerMode.WallRun, PlatformerMode.LedgeHang, PlatformerMode.LedgeClimb })
                Assert.That(first.Used(mode), Is.True, mode.ToString());
            int finish = first.Ticks;
            first.Step(1, true, true);
            Assert.That(first.Ticks, Is.EqualTo(finish));
        }

        [Test]
        public void AFlagRestoresTheRunnerAndKeepsRaceTime()
        {
            using var run = new IslandRun(new IslandCourse());
            for (int i = 0; i < 120; i++) run.Step(0, false, false);
            Assert.That(run.Ticks, Is.Zero);
            for (int i = 0; i < 350; i++) run.TourStep();
            Assert.That(run.Checkpoint, Is.EqualTo(1));
            for (int i = 0; i < 160 && run.Resets == 0; i++) run.Step(1, false, false);
            Assert.That(run.Resets, Is.EqualTo(1));
            Assert.That(run.Feet, Is.EqualTo(run.Spawn));
            Assert.That(run.Ticks, Is.GreaterThan(350));
            Assert.That(run.Used(PlatformerMode.Swim), Is.True);
            Assert.That(run.Used(PlatformerMode.Rope), Is.False);
            for (int i = 0; i < 50; i++) run.Step(1, false, false);
            Assert.That(run.Feet.x, Is.GreaterThan(37));
            run.ReturnToFlag();
            Assert.That(run.Feet.x, Is.EqualTo(run.Spawn.x));
        }

        [Test]
        public void TheSameSpatialCuesWorkFromBothFlagsWithoutTourTiming()
        {
            using var run = new IslandRun(new IslandCourse());
            bool jumpedOut = false, leftRock = false, caught = false, released = false, kicked = false;
            int restored = 0;
            for (int tick = 0; tick < 900 && !run.Finished; tick++)
            {
                if (run.Checkpoint > restored)
                {
                    run.ReturnToFlag();
                    restored = run.Checkpoint;
                }
                var x = run.Feet.x;
                bool shore = run.Mode == PlatformerMode.Swim && x >= 31.4f && !jumpedOut;
                bool takeoff = x >= 37.8f && !leftRock;
                bool hook = x >= 42 && !caught;
                bool drop = run.Mode == PlatformerMode.Rope && x >= 45 && !released;
                bool kick = run.Mode == PlatformerMode.WallRun && x >= 58.9f && !kicked;
                run.Step(1, x >= 5.9f && x < 20 || shore || takeoff || drop || kick, hook);
                jumpedOut |= shore;
                leftRock |= takeoff;
                caught |= hook;
                released |= drop;
                kicked |= kick;
            }
            Assert.That(run.Resets, Is.EqualTo(2));
            Assert.That(run.Finished, Is.True);
        }

        [Test]
        public void TheCourseOwnsTheSwitchesAndSpeeds()
        {
            var course = new IslandCourse { Moves = PlatformerAbilities.None };
            using var stopped = new IslandRun(course);
            for (int i = 0; i < 60; i++) stopped.Step(1, false, false);
            Assert.That(stopped.Feet.y, Is.LessThan(0.1f));
            using var slow = new IslandRun(new IslandCourse { ClimbSpeed = 2 });
            for (int i = 0; i < 60; i++) slow.Step(1, false, false);
            Assert.That(slow.Mode, Is.EqualTo(PlatformerMode.Climb));
            Assert.That(slow.Feet.y, Is.InRange(1f, 2f));
        }

#if UNITY_EDITOR
        static WaitUntil Press(Keyboard keys, Key key)
        {
            InputSystem.QueueStateEvent(keys, new KeyboardState(key));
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
        public IEnumerator KeyboardStartsTheClockReturnsToTheFlagAndSwitchesBetweenRaceAndTour()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Pip's Island/Pip's Island.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            var demo = Object.FindAnyObjectByType<StudioPipsIsland>();
            var input = InputSystem.settings;
            var background = input.backgroundBehavior;
            var routing = input.editorInputBehaviorInPlayMode;
            Keyboard keys = null;
            try
            {
                input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                keys = InputSystem.AddDevice<Keyboard>();
                yield return null;
                Assert.That(demo.Run.Ticks, Is.Zero);
                yield return Press(keys, Key.D);
                float deadline = Time.realtimeSinceStartup + 5;
                while (demo.Run.Ticks < 3 && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(demo.Run.Ticks, Is.GreaterThanOrEqualTo(3));
                Assert.That(demo.Run.Feet.x, Is.GreaterThan(0));
                yield return Press(keys, Key.R);
                Assert.That(demo.Run.Resets, Is.EqualTo(1));
                Assert.That(demo.Run.Feet, Is.EqualTo(demo.Run.Spawn));
                yield return Press(keys, Key.Digit2);
                Assert.That(demo.Touring, Is.True);
                yield return Press(keys, Key.Digit1);
                Assert.That(demo.Touring, Is.False);
                Assert.That(demo.Run.Ticks, Is.Zero);
            }
            finally
            {
                if (demo) Object.Destroy(demo.gameObject);
                if (keys != null && keys.added) InputSystem.RemoveDevice(keys);
                input.editorInputBehaviorInPlayMode = routing;
                input.backgroundBehavior = background;
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator InvalidRestartKeepsTheLiveRunAndCanRetry()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Pip's Island/Pip's Island.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var demo = Object.FindAnyObjectByType<StudioPipsIsland>();
            var active = demo.Run;
            var course = demo.Settings.Course;
            using var neighbor = new IslandRun(new IslandCourse());
            try
            {
                active.Step(1, false, false);
                ulong digest = active.Digest;
                ulong other = neighbor.Digest;
                int ticks = active.Ticks;
                long live = Py.PyMemory.Live;
                Assert.That(digest, Is.Not.Zero);
                demo.Settings.Course = new IslandCourse { BeachEnd = float.NaN };
                Assert.Throws<System.ArgumentException>(() => demo.Restart(true));
                Assert.That(demo.Run, Is.SameAs(active));
                Assert.That(active.Digest, Is.EqualTo(digest), "Invalid restart retired the existing runner");
                Assert.That(active.Ticks, Is.EqualTo(ticks));
                Assert.That(demo.Touring, Is.False);
                Assert.That(Py.PyMemory.Live, Is.EqualTo(live));
                Assert.That(neighbor.Digest, Is.EqualTo(other));

                demo.Settings.Course = null;
                Assert.Throws<System.ArgumentNullException>(() => demo.Restart(true));
                Assert.That(active.Digest, Is.EqualTo(digest));
                Assert.That(Py.PyMemory.Live, Is.EqualTo(live));

                demo.Settings.Course = course;
                demo.Restart(true);
                Assert.That(demo.Run, Is.Not.SameAs(active));
                Assert.That(active.Digest, Is.Zero);
                Assert.That(demo.Run.Digest, Is.Not.Zero);
                Assert.That(demo.Touring, Is.True);
                Assert.That(neighbor.Digest, Is.EqualTo(other));
            }
            finally
            {
                demo.Settings.Course = course;
                demo.enabled = false;
                Object.Destroy(demo.gameObject);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator RunningSceneCanBeDestroyedAndLoadedAgain()
        {
            const string scene = "Assets/Pip's Island/Pip's Island.unity";
            for (int i = 0; i < 2; i++)
            {
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scene, new LoadSceneParameters(LoadSceneMode.Single));
                yield return null;
                var demo = Object.FindAnyObjectByType<StudioPipsIsland>();
                Assert.That(demo && demo.View && demo.Settings, Is.True);
                demo.Restart(true);
                var run = demo.Run;
                for (int tick = 0; tick < 395; tick++) run.TourStep();
                Assert.That(run.Mode, Is.EqualTo(PlatformerMode.Rope));
                var root = demo.transform.GetChild(0);
                var shared = root.GetComponentInChildren<MeshFilter>().sharedMesh;
                demo.Restart(false);
                Assert.That(demo.transform.childCount, Is.EqualTo(1));
                demo.Run.Step(1, false, false);
                demo.ResetToFlag();
                Assert.That(demo.Run.Feet, Is.EqualTo(demo.Run.Spawn));
                demo.Restart(true);
                for (int frame = 0; frame < 120 && demo.Run.Ticks < 1; frame++) yield return null;
                Assert.That(demo.Run.Ticks, Is.GreaterThan(0));
                Assert.That(run.Digest, Is.Zero);
                var active = demo.Run;
                Object.Destroy(demo);
                yield return null;
                yield return null;
                Assert.That(demo == null && root == null && shared != null, Is.True);
                Assert.That(active.Digest, Is.Zero);
            }
        }
#endif
    }
}