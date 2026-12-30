using System.Collections;
using NUnit.Framework;
using Py;
using Py.Vehicles;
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
        static float Turn(Py.Pose visible, float radius)
        {
            float angle = System.MathF.Atan2(visible.pos.z, -visible.pos.x) + 10 / radius;
            var ahead = new V3(-radius * System.MathF.Cos(angle), 0, radius * System.MathF.Sin(angle));
            return visible.InverseApply(ahead).x > 1.1f ? 1 : 0;
        }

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
                float steer = Turn(clean.Player, 36);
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
                race.Step(Turn(race.Player, 36), 1, 300, 30);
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
                race.Step(tick < 280 ? Turn(race.Player, 36) : -1, 1, tick < 129 ? 0 : 300, 0);
                if (tick == 99) Assert.That(race.Grip, Is.EqualTo(1));
            }
            Assert.That(race.Grip, Is.EqualTo(0.61f).Within(0.001f));
            Assert.That(M.Length(race.Ghost.pos), Is.GreaterThan(41));
        }

        [Test]
        public void FullLockReachesBothVergesAndTheRailReturnsAStalledKartToTheCourse()
        {
            using var inside = new LaggyRace(new RaceCourse());
            using var outside = new LaggyRace(new RaceCourse());
            using var straight = new LaggyRace(new RaceCourse());
            for (int tick = 0; tick < 180; tick++)
            {
                inside.Step(1, 1, 0, 0);
                outside.Step(-1, 1, 0, 0);
                straight.Step(0, 1, 0, 0);
            }
            Assert.That(straight.Steer, Is.Zero);
            Assert.That(straight.Ghost.pos.x, Is.EqualTo(-38).Within(0.1f));
            Assert.That(inside.Grip, Is.EqualTo(0.55f).Within(0.001f));
            Assert.That(outside.Grip, Is.EqualTo(0.7f).Within(0.001f));
            Assert.That(inside.Speed, Is.LessThan(straight.Speed));
            Assert.That(outside.Speed, Is.LessThan(straight.Speed - 2));
            for (int i = 0; i < 120; i++)
            {
                outside.Step(-1, 1, 0, 0);
                Assert.That(M.Length(outside.Ghost.pos), Is.LessThan(46));
            }
            Assert.That(outside.Grip, Is.EqualTo(1));
            Assert.That(outside.Speed, Is.GreaterThan(2));
            Assert.That(outside.Lap, Is.EqualTo(1));
        }

        [TestCase(0.5f)]
        [TestCase(1f)]
        [TestCase(1.25f)]
        [TestCase(2f)]
        public void HoldingGasAgainstTheOuterRailReturnsTheKartEvenWithItsCentreOnAsphalt(float width)
        {
            var course = new RaceCourse { MudWidth = width };
            using var race = new LaggyRace(course);
            float edge = course.Radius + course.RoadWidth / 2;
            for (int tick = 0; tick < 210; tick++)
            {
                race.Step(-1, 1, 0, 0);
                Assert.That(M.Length(race.Ghost.pos), Is.LessThan(edge + width + 1));
            }
            Assert.That(M.Length(race.Ghost.pos), Is.GreaterThan(edge - 1));
            Assert.That(System.MathF.Abs(race.Speed), Is.LessThan(1));
            var gate = new V3(-course.Radius, 0.75f, 0);
            for (int tick = 0; tick < 90; tick++)
            {
                race.Step(-1, 1, 0, 0);
                if (M.Distance(race.Ghost.pos, gate) < 0.1f) break;
            }
            Assert.That(M.Distance(race.Ghost.pos, gate), Is.LessThan(0.1f));
            for (int tick = 0; tick < 60; tick++) race.Step(0, 1, 0, 0);
            Assert.That(race.Speed, Is.GreaterThan(2));
        }

        [TestCase(70f, 0.5f, 0.55f, 120)]
        [TestCase(70f, 1f, 0.55f, 170)]
        [TestCase(70f, 2f, 0.55f, 135)]
        [TestCase(36f, 4f, 0.01f, 50)]
        public void HoldingGasAfterStallingInsideTheBendReturnsTheKartToAsphalt(float radius, float width, float grip, int straightTicks)
        {
            var course = new RaceCourse { Radius = radius, MudWidth = width, MudGrip = grip };
            using var race = new LaggyRace(course);
            float inside = radius - course.RoadWidth / 2;
            int slowTicks = 0;
            for (int tick = 0; tick < 600; tick++)
            {
                var previous = race.Ghost.pos;
                race.Step(tick < straightTicks ? 0 : 1, 1, 0, 0);
                var position = race.Ghost.pos;
                float distance = System.MathF.Sqrt(position.x * position.x + position.z * position.z);
                Assert.That(distance, Is.GreaterThan(inside - width - 1));
                if (slowTicks >= 45 && M.Distance(previous, position) > 4)
                {
                    float before = System.MathF.Sqrt(previous.x * previous.x + previous.z * previous.z);
                    if (width < 2) Assert.That(before, Is.InRange(inside, inside + 1.25f));
                    else Assert.That(before, Is.LessThan(inside));
                    Assert.That(distance, Is.InRange(inside, inside + course.RoadWidth));
                    for (int i = 0; i < 60; i++) race.Step(0, 1, 0, 0);
                    Assert.That(race.Speed, Is.GreaterThan(2));
                    return;
                }
                slowTicks = distance < radius && System.MathF.Abs(race.Speed) < 1 ? slowTicks + 1 : 0;
            }
            Assert.Fail("The kart did not return to the road after stalling on the inside of the bend.");
        }

        [Test]
        public void CreepingAlongTheStartingGridDoesNotTriggerRailRecovery()
        {
            using var race = new LaggyRace(new RaceCourse { MudWidth = 0.5f });
            for (int tick = 0; tick < 180; tick++)
            {
                var previous = race.Ghost.pos;
                race.Step(0, 0.02f, 0, 0);
                Assert.That(M.Distance(previous, race.Ghost.pos), Is.LessThan(0.2f));
            }
            Assert.That(race.Throttle, Is.Positive);
            Assert.That(race.Speed, Is.LessThan(1));
        }

        [Test]
        public void SteeringMovesThePredictedKartBeforeTheServerAndTheUnpredictedKartLast()
        {
            using var straight = new LaggyRace(new RaceCourse());
            using var turning = new LaggyRace(new RaceCourse()) { Predict = false };
            for (int i = 0; i < 120; i++)
            {
                straight.Step(0, 1, 300, 0);
                turning.Step(0, 1, 300, 0);
            }
            for (int i = 1; i <= 75; i++)
            {
                straight.Step(0, 1, 300, 0);
                turning.Step(1, 1, 300, 0);
                if (i == 15)
                {
                    Assert.That(turning.Ghost, Is.EqualTo(straight.Ghost));
                    Assert.That(M.Distance(turning.Predicted.pos, straight.Predicted.pos), Is.GreaterThan(0.01f));
                }
                if (i == 35)
                {
                    Assert.That(turning.Ghost, Is.Not.EqualTo(straight.Ghost));
                    Assert.That(turning.Player, Is.EqualTo(straight.Confirmed));
                }
            }
            Assert.That(M.Distance(turning.Player.pos, straight.Confirmed.pos), Is.GreaterThan(0.1f));
            Assert.That(turning.Player, Is.EqualTo(turning.Confirmed));
        }

        [Test]
        public void ASlowerDriverFinishesSecond()
        {
            using var race = new LaggyRace(new RaceCourse { Speed = 10 });
            for (int i = 0; i < 4600 && !race.Finished; i++)
                race.Step(Turn(race.Player, 36), 1, 300, 30);
            Assert.That(race.Finished, Is.True);
            Assert.That(race.Place, Is.EqualTo(2));
        }

        static void CheckDisposed(LaggyRace race)
        {
            Assert.That(race.Disposed, Is.True);
            Assert.That(race.HasStorage, Is.False);
            race.Dispose();
            Assert.Throws<System.ObjectDisposedException>(() => _ = race.Ghost);
            Assert.Throws<System.ObjectDisposedException>(() => _ = race.Player);
            race.Predict = false;
            Assert.Throws<System.ObjectDisposedException>(() => _ = race.Player);
            Assert.Throws<System.ObjectDisposedException>(() => _ = race.Predicted);
            Assert.Throws<System.ObjectDisposedException>(() => _ = race.Gap);
            Assert.Throws<System.ObjectDisposedException>(() => _ = race.Grip);
            Assert.Throws<System.ObjectDisposedException>(() => _ = race.Steer);
            Assert.Throws<System.ObjectDisposedException>(() => _ = race.Brake);
            Assert.Throws<System.ObjectDisposedException>(() => _ = race.Throttle);
            Assert.Throws<System.ObjectDisposedException>(() => _ = race.Speed);
            Assert.Throws<System.ObjectDisposedException>(() => _ = race.ServerDigest);
            Assert.Throws<System.ObjectDisposedException>(() => _ = race.ClientDigest);
            Assert.Throws<System.ObjectDisposedException>(() => race.Step(0, 1, 0, 0));
        }

        [Test]
        public void RejectedClientCreationReleasesTheRaceOwnedSimulation()
        {
            long initial = PyMemory.Live;
            using (var neighbor = new LaggyRace(new RaceCourse()))
            {
                long baseline = PyMemory.Live;
                ulong digest = neighbor.ServerDigest;
                var source = new RaceCourse().Build();
                bool retained = false;
                long remaining = -1;
                System.Exception observed = null;
                try
                {
                    var settings = VehicleNetSettings.Production(32 * 1024 * 1024, LaggyRace.Delta, 50, 500);
                    using var unexpected = LaggyRace.TakeClient(ref source, settings);
                }
                catch (System.ArgumentOutOfRangeException error) { observed = error; }
                finally
                {
                    retained = source.BodyIds.IsCreated;
                    remaining = PyMemory.Live - baseline;
                    if (retained) source.Dispose();
                }
                Assert.That(PyMemory.Live, Is.EqualTo(baseline));
                Assert.That(neighbor.HasStorage, Is.True);
                Assert.That(neighbor.ServerDigest, Is.EqualTo(digest));
                Assert.That(observed, Is.TypeOf<System.ArgumentOutOfRangeException>());
                CollectionAssert.AreEqual(new long[] { 0, 0 }, new[] { retained ? 1L : 0L, remaining },
                    "Rejected transfer must retire its source simulation");
            }
            Assert.That(PyMemory.Live, Is.EqualTo(initial));
        }

        [Test]
        public void SuccessfulClientCreationTransfersOwnershipAndCleansItOnce()
        {
            long initial = PyMemory.Live;
            var course = new RaceCourse();
            using (var neighbor = new LaggyRace(course))
            {
                long baseline = PyMemory.Live;
                ulong digest = neighbor.ServerDigest;
                var source = course.Build();
                var client = default(VehicleNetClient);
                try
                {
                    var settings = VehicleNetSettings.Production(128 * 1024, LaggyRace.Delta, course.Radius * 4, 1200);
                    client = LaggyRace.TakeClient(ref source, settings);
                    Assert.That(source.BodyIds.IsCreated, Is.False);
                    Assert.That(client.Sim.BodyIds.IsCreated, Is.True);
                }
                finally
                {
                    if (source.BodyIds.IsCreated) source.Dispose();
                    client.Dispose();
                }
                Assert.That(PyMemory.Live, Is.EqualTo(baseline));
                Assert.That(neighbor.HasStorage, Is.True);
                Assert.That(neighbor.ServerDigest, Is.EqualTo(digest));
            }
            Assert.That(PyMemory.Live, Is.EqualTo(initial));
        }

        [Test]
        public void WarmStepsAllocateNothingAndDisposingOneRaceLeavesAnotherLive()
        {
            long baseline = PyMemory.Live;
            using (var live = new LaggyRace(new RaceCourse()))
            {
                long one = PyMemory.Live;
                using var stale = new LaggyRace(new RaceCourse());
                stale.Step(1, 1, 100, 20);
                stale.Dispose();
                CheckDisposed(stale);
                Assert.That(PyMemory.Live, Is.EqualTo(one));
                for (int tick = 0; tick < 120; tick++) live.Step(0, 1, 300, 30);
                long before = System.GC.GetAllocatedBytesForCurrentThread();
                for (int tick = 0; tick < 60; tick++) live.Step(1, 1, 300, 30);
                long bytes = System.GC.GetAllocatedBytesForCurrentThread() - before;
                Assert.That(bytes, Is.Zero);
                Assert.That(live.Tick, Is.EqualTo(180));
                Assert.That(live.Steer, Is.Positive);
            }
            Assert.That(PyMemory.Live, Is.EqualTo(baseline));
        }

#if UNITY_EDITOR
        const string Scene = "Assets/Laggy Race/Laggy Race.unity";

        [UnityTest]
        public IEnumerator SwitchingToFullDelayAtSpeedKeepsTheServerOutlineAboveTheControls()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var demo = Object.FindAnyObjectByType<StudioLaggyRace>();
            var view = demo.View;
            const float width = 640, height = 360, controlsHeight = 60;
            float previousAspect = view.aspect;
            try
            {
                view.aspect = width / height;
                foreach (int loss in new[] { 0, 30 })
                {
                    demo.Restart();
                    var race = demo.Run;
                    float peak = 0;
                    for (int tick = 0; tick < 600; tick++)
                    {
                        float steer = tick >= 114 && (tick - 114) % 60 < 40 ? 1 : 0;
                        race.Step(steer, 1, tick < 189 ? 0 : 300, loss);
                        if (tick < 189 || tick % 6 != 0) continue;
                        yield return null;
                        peak = Mathf.Max(peak, race.Gap);
                        var pose = race.Ghost;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            for (int end = -1; end <= 1; end += 2)
                            {
                                var p = pose.Apply(new V3(side * 1.43f, -0.545f, end * 2.21f));
                                var point = view.WorldToViewportPoint(new Vector3(p.x, p.y, p.z));
                                Assert.That(point.y, Is.GreaterThan(controlsHeight / height), $"Tick {tick}, loss {loss}%");
                                Assert.That(point.y, Is.LessThanOrEqualTo(1f));
                                Assert.That(point.x, Is.InRange(0f, 1f));
                                Assert.That(point.z, Is.InRange(view.nearClipPlane, view.farClipPlane));
                            }
                        }
                    }
                    Assert.That(peak, Is.GreaterThan(9));
                }
            }
            finally
            {
                view.aspect = previousAspect;
                Object.Destroy(demo.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator ArrowKeysStartTheRaceAndPredictionUsesTheLatestSnapshotWhenOff()
        {
            Assert.That(System.IO.File.Exists(Scene), Is.True);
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
        public IEnumerator DraggingBothSlidersAndTappingThePredictionButtonWhileParked()
        {
            Assert.That(System.IO.File.Exists(Scene), Is.True);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var demo = Object.FindAnyObjectByType<StudioLaggyRace>();
            var input = InputSystem.settings;
            var background = input.backgroundBehavior;
            var routing = input.editorInputBehaviorInPlayMode;
            Mouse mouse = null;
            try
            {
                input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                mouse = InputSystem.AddDevice<Mouse>();
                float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
                var centre = new Vector2(Screen.width, Screen.height) / 2;
                void Point(float x, bool press)
                {
                    var at = centre + new Vector2(x - 640, 360 - 640) * scale;
                    InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left, press));
                }
                demo.SetNetwork(0, 0);
                Point(80, true);
                yield return null;
                yield return null;
                Point(330, true);
                yield return null;
                yield return null;
                Assert.That(demo.DelayMs, Is.EqualTo(300));
                Point(330, false);
                yield return null;
                Point(620, true);
                yield return null;
                yield return null;
                Assert.That(demo.LossPercent, Is.EqualTo(30));
                Point(620, false);
                yield return null;
                Point(760, true);
                yield return null;
                yield return null;
                Assert.That(demo.Run.Predict, Is.False);
                Assert.That(demo.Run.Tick, Is.Zero);
                var old = demo.Run;
                Point(760, false);
                yield return null;
                Point(1150, true);
                yield return null;
                yield return null;
                CheckDisposed(old);
                Assert.That(demo.DelayMs, Is.EqualTo(300));
                Assert.That(demo.LossPercent, Is.EqualTo(30));
                Assert.That(demo.Run.Predict, Is.False);
            }
            finally
            {
                if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
                input.editorInputBehaviorInPlayMode = routing;
                input.backgroundBehavior = background;
                if (demo) Object.Destroy(demo.gameObject);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator ReenablingAndRestartingReadTheCurrentBindingsWithoutDisablingSharedActions()
        {
            Assert.That(System.IO.File.Exists(Scene), Is.True);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var demo = Object.FindAnyObjectByType<StudioLaggyRace>();
            var settings = demo.Settings;
            var button = settings.Prediction.action;
            var drive = settings.Move.action;
            var shared = settings.Click.action;
            Assert.That(drive.actionMap.name, Is.EqualTo("LaggyRace"));
            Assert.That(drive.actionMap.asset.FindAction("Player/LaggyPrediction"), Is.Null);
            var input = InputSystem.settings;
            var background = input.backgroundBehavior;
            var routing = input.editorInputBehaviorInPlayMode;
            bool enabled = shared.enabled;
            Keyboard keys = null;
            Gamepad pad = null;
            string previous = button.bindings[0].overridePath;
            int gas = drive.bindings.IndexOf(binding => binding.path == "<Keyboard>/upArrow");
            Assert.That(gas, Is.GreaterThanOrEqualTo(0));
            string oldGas = drive.bindings[gas].overridePath;
            try
            {
                input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                keys = InputSystem.AddDevice<Keyboard>();
                pad = InputSystem.AddDevice<Gamepad>();
                shared.Enable();
                var first = demo.Run;
                demo.enabled = false;
                CheckDisposed(first);
                demo.Restart();
                demo.SetNetwork(100, 20);
                Assert.That(demo.Run, Is.Null);
                Assert.That(shared.enabled, Is.True);
                yield return null;
                yield return null;
                Assert.That(demo.transform.childCount, Is.Zero);
                button.ApplyBindingOverride(0, "<Keyboard>/o");
                drive.ApplyBindingOverride(gas, "<Keyboard>/i");
                demo.enabled = true;
                yield return null;
                var race = demo.Run;
                Assert.That(demo.StartLabel, Does.Contain(drive.bindings[gas].ToDisplayString()));
                Assert.That(demo.PredictionLabel, Does.Contain(button.bindings[0].ToDisplayString()));
                Assert.That(demo.ControlsLabel, Does.Contain(button.bindings[1].ToDisplayString()));
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.P, Key.UpArrow));
                yield return null;
                yield return null;
                Assert.That(keys.pKey.isPressed, Is.True);
                Assert.That(race.Predict, Is.True);
                Assert.That(race.Tick, Is.Zero);
                InputSystem.QueueStateEvent(keys, new KeyboardState(Key.I, Key.RightArrow, Key.O));
                float deadline = Time.realtimeSinceStartup + 5;
                while (race.Tick < 12 && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(race.Predict, Is.False);
                Assert.That(race.Throttle, Is.GreaterThan(0.99f));
                Assert.That(race.Steer, Is.EqualTo(settings.Course.SteeringLock).Within(0.001f));
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                yield return null;
                button.ApplyBindingOverride(0, "<Keyboard>/k");
                demo.Restart();
                CheckDisposed(race);
                Assert.That(demo.PredictionLabel, Does.Contain(button.bindings[0].ToDisplayString()));
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.West));
                deadline = Time.realtimeSinceStartup + 5;
                while (!demo.Run.Predict && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(demo.Run.Predict, Is.True);
                var disposed = demo.Run;
                var original = settings.Course;
                try
                {
                    settings.Course = null;
                    demo.Restart();
                    Assert.That(demo.Run, Is.SameAs(disposed));
                    Assert.That(disposed.HasStorage, Is.True);
                }
                finally
                {
                    settings.Course = original;
                }
                disposed.Dispose();
                demo.SetNetwork(0, 0);
                yield return null;
                demo.Restart();
                Assert.That(demo.Run.HasStorage, Is.True);
                Assert.That(shared.enabled, Is.True);
            }
            finally
            {
                if (demo) demo.enabled = false;
                button.ApplyBindingOverride(0, new InputBinding { overridePath = previous });
                drive.ApplyBindingOverride(gas, new InputBinding { overridePath = oldGas });
                if (!enabled) shared.Disable();
                if (keys != null && keys.added) InputSystem.RemoveDevice(keys);
                if (pad != null && pad.added) InputSystem.RemoveDevice(pad);
                input.editorInputBehaviorInPlayMode = routing;
                input.backgroundBehavior = background;
                if (demo) Object.Destroy(demo.gameObject);
            }
            yield return null;
        }

        [Test]
        public void UnassignedButtonsHaveAnExplicitLabel()
        {
            using var button = new InputAction();
            button.AddBinding("<Keyboard>/p");
            button.ApplyBindingOverride(0, "");
            Assert.That(StudioLaggyRace.Names(button), Is.EqualTo("Unbound"));
        }

        [UnityTest]
        public IEnumerator DestroyingAndReloadingTheRaceReleasesBothWorldsMeshesAndPaint()
        {
            for (int i = 0; i < 2; i++)
            {
                Assert.That(System.IO.File.Exists(Scene), Is.True);
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
                yield return null;
                var demo = Object.FindAnyObjectByType<StudioLaggyRace>();
                Assert.That(demo && demo.View && demo.Settings && demo.Settings.Paint, Is.True);
                demo.enabled = false;
                long baseline = PyMemory.Live;
                yield return null;
                yield return null;
                demo.enabled = true;
                var track = demo.transform.GetChild(0);
                var mesh = track.GetComponentInChildren<MeshFilter>().sharedMesh;
                var paint = track.GetComponentInChildren<MeshRenderer>().sharedMaterial;
                var old = demo.Run;
                Assert.That(old.HasStorage, Is.True);
                for (int n = 0; n < 60; n++) old.Step(0, 1, 300, 30);
                demo.Restart();
                CheckDisposed(old);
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
                CheckDisposed(active);
                Assert.That(PyMemory.Live, Is.EqualTo(baseline));
            }
        }
#endif
    }
}
