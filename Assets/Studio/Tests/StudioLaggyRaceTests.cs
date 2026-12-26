using System.Collections;
using NUnit.Framework;
using Py;
using Studio.PyDemo;
#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
#endif

namespace Studio.Showcase.Tests
{
    public sealed class StudioLaggyRaceTests
    {
        [Test]
        public void DelaySeparatesTheKartsAndClearingItLetsTheClockRecover()
        {
            using var clean = new LaggyRace(new RaceCourse());
            using var slow = new LaggyRace(new RaceCourse { Seed = 6047 });
            using var replay = new LaggyRace(new RaceCourse { Seed = 6047 });
            float cleanPeak = 0;
            float delayedPeak = 0;
            float correction = 0;
            int localStart = 0;
            int authorityStart = 0;
            int confirmedStart = 0;
            var start = slow.Ghost.pos;
            var rival = slow.Rival.pos;
            for (int i = 0; i < 1100; i++)
            {
                float steer = i > 310 && i < 345 ? -1 : 0;
                int delay = i < 580 ? 300 : 0;
                int loss = i < 580 ? 30 : 0;
                clean.Step(steer, 1, 0, 0);
                slow.Step(steer, 1, delay, loss);
                replay.Predict = i < 290 || i >= 395;
                replay.Step(steer, 1, delay, loss);
                cleanPeak = System.MathF.Max(cleanPeak, clean.Gap);
                if (i < 580) delayedPeak = System.MathF.Max(delayedPeak, slow.Gap);
                correction = System.MathF.Max(correction, slow.Correction);
                if (localStart == 0 && M.Distance(start, slow.Player.pos) > 0.2f) localStart = i + 1;
                if (authorityStart == 0 && M.Distance(start, slow.Ghost.pos) > 0.2f) authorityStart = i + 1;
                if (confirmedStart == 0 && M.Distance(start, slow.Confirmed.pos) > 0.2f) confirmedStart = i + 1;
                if (i == 299)
                {
                    Assert.That(slow.ReceivedTick, Is.LessThan(slow.Tick - 14));
                    Assert.That(slow.PredictedTick, Is.GreaterThan(slow.Tick + 12));
                    Assert.That(M.Distance(rival, slow.Rival.pos), Is.GreaterThan(20));
                    Assert.That(slow.Gap, Is.GreaterThan(5));
                    var predicted = slow.Player;
                    slow.Predict = false;
                    Assert.That(slow.Player, Is.EqualTo(slow.Confirmed));
                    Assert.That(M.Distance(predicted.pos, slow.Player.pos), Is.GreaterThan(7));
                    Assert.That(slow.Player, Is.Not.EqualTo(slow.Ghost));
                    slow.Predict = true;
                    Assert.That(slow.Player, Is.EqualTo(predicted));
                }
                Assert.That(replay.ServerDigest, Is.EqualTo(slow.ServerDigest));
                Assert.That(replay.ClientDigest, Is.EqualTo(slow.ClientDigest));
                Assert.That(replay.Predicted, Is.EqualTo(slow.Predicted));
                Assert.That(replay.Confirmed, Is.EqualTo(slow.Confirmed));
                Assert.That(replay.Player, Is.EqualTo(replay.Predict ? slow.Predicted : slow.Confirmed));
                Assert.That(replay.Rival, Is.EqualTo(slow.Rival));
                Assert.That(replay.Correction, Is.EqualTo(slow.Correction));
                Assert.That(replay.Lost, Is.EqualTo(slow.Lost));
                Assert.That(replay.Place, Is.EqualTo(slow.Place));
                Assert.That(replay.Lap, Is.EqualTo(slow.Lap));
            }
            Assert.That(localStart, Is.Positive);
            Assert.That(authorityStart, Is.GreaterThan(localStart + 10));
            Assert.That(confirmedStart, Is.GreaterThan(authorityStart + 10));
            Assert.That(cleanPeak, Is.LessThan(2));
            Assert.That(delayedPeak, Is.GreaterThan(cleanPeak + 4));
            Assert.That(slow.Gap, Is.LessThan(2));
            Assert.That(slow.ReceivedTick, Is.EqualTo(slow.Tick));
            Assert.That(slow.PredictedTick - slow.Tick, Is.LessThan(7));
            Assert.That(slow.Replayed, Is.GreaterThan(clean.Replayed));
            Assert.That(correction, Is.Positive);
            Assert.That(slow.Lost, Is.Positive);
            Assert.That(clean.Lost, Is.Zero);
            Assert.That(slow.Bytes, Is.Positive.And.LessThan(slow.OriginalBytes));
            Assert.That(slow.Packets, Is.GreaterThan(100));
        }

        [Test]
        public void ThreeLapsFinishThroughTheGatesAtMaximumLossAndDelay()
        {
            using var race = new LaggyRace(new RaceCourse());
            bool second = false;
            bool overtook = false;
            int laps = 0;
            for (int i = 0; i < 3900 && !race.Finished; i++)
            {
                race.Step(0, 1, 300, 30);
                if (race.Place == 2) second = true;
                if (second && race.Place == 1) overtook = true;
                if (race.Lap > laps)
                {
                    Assert.That(race.Lap, Is.EqualTo(laps + 1));
                    laps = race.Lap;
                }
            }
            Assert.That(laps, Is.EqualTo(3));
            Assert.That(overtook, Is.True);
            Assert.That(race.Finished, Is.True);
            Assert.That(race.Lost, Is.GreaterThan(500));
            Assert.That(race.FinishTick, Is.EqualTo(race.Tick));
            var final = race.ServerDigest;
            race.Step(1, 1, 0, 0);
            Assert.That(race.ServerDigest, Is.EqualTo(final));
        }

        [Test]
        public void SteeringChangesTheLineAndTheTrackSettingsReachTheWheels()
        {
            using var inside = new LaggyRace(new RaceCourse { Speed = 10 });
            using var outside = new LaggyRace(new RaceCourse());
            for (int i = 0; i < 300; i++)
            {
                inside.Step(1, 1, 0, 0);
                outside.Step(-1, 1, 0, 0);
            }
            Assert.That(M.Length(inside.Ghost.pos), Is.LessThan(M.Length(outside.Ghost.pos) - 3));
            Assert.That(inside.Speed, Is.LessThan(outside.Speed - 2));
            Assert.That(outside.Throttle, Is.GreaterThan(0.8f));
            float speed = outside.Speed;
            for (int i = 0; i < 20; i++) outside.Step(0, -1, 0, 0);
            Assert.That(outside.Brake, Is.GreaterThan(0.9f));
            Assert.That(outside.Speed, Is.LessThan(speed - 1));
            Assert.That(inside.Steer, Is.GreaterThan(0));
            Assert.That(LaggyRace.DelayTicks(300), Is.EqualTo(18));
            Assert.That(LaggyRace.DelayTicks(100), Is.EqualTo(6));
            Assert.That(LaggyRace.DelayTicks(0), Is.Zero);
        }

        [Test]
        public void GrassGripChangesOnlyAfterAWheelLeavesTheNarrowRoad()
        {
            using var race = new LaggyRace(new RaceCourse { RoadWidth = 10, GrassGrip = 0.61f });
            for (int tick = 0; tick < 400; tick++)
            {
                race.Step(1, 1, tick < 129 ? 0 : 300, 0);
                if (tick == 99) Assert.That(race.Grip, Is.EqualTo(1));
            }
            Assert.That(race.Grip, Is.EqualTo(0.61f).Within(0.001f));
            Assert.That(M.Length(race.Ghost.pos), Is.GreaterThan(41));
        }

#if UNITY_EDITOR
        const string Scene = "Assets/Laggy Race/Laggy Race.unity";

        [UnityTest]
        public IEnumerator ArrowKeysStartTheRaceAndPredictionUsesTheLatestSnapshotWhenOff()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
            var demo = Object.FindAnyObjectByType<StudioLaggyRace>();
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
                var first = demo.Run;
                Assert.That(first.Tick, Is.Zero);
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.UpArrow, Key.L));
                float deadline = Time.realtimeSinceStartup + 5;
                while (first.Tick < 4 && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(first.Tick, Is.GreaterThanOrEqualTo(4));
                Assert.That(demo.DelayMs, Is.EqualTo(300));
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.UpArrow, Key.P));
                deadline = Time.realtimeSinceStartup + 5;
                while (first.Predict && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(first.Predict, Is.False);
                Assert.That(first.Player, Is.EqualTo(first.Confirmed));
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.R));
                deadline = Time.realtimeSinceStartup + 5;
                while (!first.Disposed && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(first.Disposed, Is.True);
                Assert.That(demo.Run.Tick, Is.Zero);
            }
            finally
            {
                if (keys != null && keys.added) InputSystem.RemoveDevice(keys);
                input.editorInputBehaviorInPlayMode = routing;
                input.backgroundBehavior = background;
                if (demo) Object.Destroy(demo.gameObject);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator DestroyingAndReloadingTheRaceReleasesBothWorldsMeshesAndPaint()
        {
            for (int i = 0; i < 2; i++)
            {
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
                yield return null;
                var demo = Object.FindAnyObjectByType<StudioLaggyRace>();
                Assert.That(demo && demo.View && demo.Settings && demo.Settings.Paint, Is.True);
                var track = demo.transform.GetChild(0);
                var mesh = track.GetComponentInChildren<MeshFilter>().sharedMesh;
                var paint = track.GetComponentInChildren<MeshRenderer>().sharedMaterial;
                var old = demo.Run;
                Assert.That(old.HasStorage, Is.True);
                for (int n = 0; n < 60; n++) old.Step(0, 1, 300, 30);
                demo.Restart();
                Assert.That(old.Disposed, Is.True);
                Assert.That(demo.transform.childCount, Is.EqualTo(1));
                var active = demo.Run;
                active.Step(0, 1, 100, 20);
                Object.Destroy(demo);
                yield return null;
                yield return null;
                Assert.That(active.Disposed, Is.True);
                Assert.That(active.HasStorage || old.HasStorage, Is.False);
                Assert.That(track == null && mesh == null && paint == null, Is.True);
                Assert.That(demo == null, Is.True);
                active.Dispose();
            }
        }
#endif
    }
}
