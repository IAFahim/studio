using System.Collections.Generic;
using NUnit.Framework;
using Studio.PyDemo;
#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
#endif

namespace Studio.Showcase.Tests
{
    public sealed class StudioTimeLabTests
    {
        static void Advance(TimeLabSimulation lab, int count)
        {
            for (int i = 0; i < count; i++) lab.Step();
        }

        [Test]
        public void AFreezeStopsAnAirborneRockAndReleasesAllFiveHitsOnce()
        {
            using var lab = new TimeLabSimulation(new TimeLabRules());
            int id = lab.Rock;
            Advance(lab, 9);
            var start = lab.PoseOf(id);
            Assert.That(lab.World.Motions[id].Linear.y, Is.LessThan(0));
            lab.Freeze(id);
            for (int i = 0; i < 120; i++)
            {
                if (i % 24 == 0) lab.Hit(id);
                lab.Step();
                Assert.That(lab.PoseOf(id), Is.EqualTo(start));
                Assert.That(lab.Hits(id), Is.EqualTo(1 + i / 24));
            }
            Assert.That(lab.Remaining(id), Is.Zero);
            lab.Step();
            Assert.That(lab.Hits(id), Is.Zero);
            Assert.That(lab.World.Motions[id].Linear.x, Is.EqualTo(16).Within(0.02f));
            lab.Step();
            Assert.That(lab.World.Motions[id].Linear.x, Is.LessThan(16.01f));
            Advance(lab, 70);
            Assert.That(lab.Broken, Is.True);
            Assert.That(lab.PoseOf(lab.Gate).pos.x, Is.GreaterThan(6));
            Assert.That(lab.PoseOf(id).pos.x, Is.GreaterThan(3));
        }

        [TestCase(1, 0)]
        [TestCase(4, 1)]
        [TestCase(5, 2)]
        public void RefreezingAtExpiryReleasesTheOldChargeBeforeStartingAnIndependentWindow(int earlierHits, int laterHits)
        {
            var rules = new TimeLabRules { FreezeTicks = 4, HitImpulse = 100 };
            using var lab = new TimeLabSimulation(rules);
            using var control = new TimeLabSimulation(rules);
            int id = lab.Rock;
            int other = control.Rock;
            Advance(lab, 9);
            Advance(control, 9);
            lab.Freeze(id);
            control.Freeze(other);
            for (int i = 0; i < earlierHits; i++)
            {
                lab.Hit(id);
                control.Hit(other);
            }
            Advance(lab, rules.FreezeTicks);
            Advance(control, rules.FreezeTicks);
            Assert.That(lab.Remaining(id), Is.Zero);
            Assert.That(lab.Hits(id), Is.EqualTo(earlierHits));

            // Same caller order as StudioTimeLab.Update: F before the next simulation step.
            lab.Freeze(id);
            lab.Freeze(id);
            lab.Hit(id);
            Assert.That(lab.Remaining(id), Is.Zero, "The expired window must not restart before its impulse is released.");
            Assert.That(lab.Hits(id), Is.EqualTo(earlierHits), "A hit outside either active window must not join the old charge.");
            lab.Step();
            control.Step();
            Assert.That(lab.Hits(id), Is.Zero);
            Assert.That(lab.Remaining(id), Is.EqualTo(rules.FreezeTicks), "The queued F press must start a full new window.");
            Assert.That(lab.PoseOf(id), Is.EqualTo(control.PoseOf(other)));
            Assert.That(lab.World.Motions[id].Linear, Is.EqualTo(control.World.Motions[other].Linear));
            Assert.That(lab.World.Motions[id].Linear.x, Is.EqualTo(earlierHits).Within(0.02f));

            // Independently issue F after the release in the control, then compare both real physics runs.
            control.Freeze(other);
            for (int i = 0; i < laterHits; i++)
            {
                lab.Hit(id);
                control.Hit(other);
            }
            for (int i = 0; i < rules.FreezeTicks; i++)
            {
                Assert.That(lab.Hits(id), Is.EqualTo(laterHits));
                Assert.That(lab.Remaining(id), Is.EqualTo(control.Remaining(other)));
                lab.Step();
                control.Step();
                Assert.That(lab.PoseOf(id), Is.EqualTo(control.PoseOf(other)));
                Assert.That(lab.World.Motions[id].Linear, Is.EqualTo(control.World.Motions[other].Linear));
            }
            Assert.That(lab.Remaining(id), Is.Zero);
            lab.Step();
            control.Step();
            Assert.That(lab.Hits(id), Is.Zero);
            Assert.That(lab.PoseOf(id), Is.EqualTo(control.PoseOf(other)));
            Assert.That(lab.World.Motions[id].Linear, Is.EqualTo(control.World.Motions[other].Linear));
        }

        [Test]
        public void RefreezingAtAnEmptyExpiryStillStartsImmediately()
        {
            var rules = new TimeLabRules { FreezeTicks = 4 };
            using var lab = new TimeLabSimulation(rules);
            int id = lab.Rock;
            lab.Freeze(id);
            Advance(lab, rules.FreezeTicks);
            Assert.That(lab.Remaining(id), Is.Zero);
            Assert.That(lab.Hits(id), Is.Zero);
            lab.Freeze(id);
            Assert.That(lab.Remaining(id), Is.EqualTo(rules.FreezeTicks));
            lab.Hit(id);
            Assert.That(lab.Hits(id), Is.EqualTo(1));
        }

        [TestCase(4, false)]
        [TestCase(5, true)]
        public void AChargeAtTheClosedDoorStillNeedsFiveHits(int hits, bool opens)
        {
            using var lab = new TimeLabSimulation(new TimeLabRules());
            Advance(lab, 300);
            Assert.That(lab.Broken, Is.False);
            lab.Freeze(lab.Rock);
            for (int i = 0; i < hits; i++) lab.Hit(lab.Rock);
            Advance(lab, 160);
            Assert.That(lab.Broken, Is.EqualTo(opens));
            Assert.That(lab.PoseOf(lab.Gate).pos.x > 6, Is.EqualTo(opens));
        }

        [Test]
        public void AShortChargeLeavesTheDoorLockedAndTheRoomReplaysEveryTick()
        {
            using var lab = new TimeLabSimulation(new TimeLabRules());
            Advance(lab, 9);
            lab.Freeze(lab.Rock);
            for (int i = 0; i < 4; i++) lab.Hit(lab.Rock);
            Advance(lab, 80);
            lab.Ghost();
            var digest = new ulong[180];
            for (int i = 0; i < digest.Length; i++)
            {
                digest[i] = lab.World.Digest();
                lab.Step(-1, 1);
            }
            Assert.That(lab.Broken, Is.False);
            Assert.That(lab.PoseOf(lab.Gate).pos.x, Is.EqualTo(4));
            for (int i = 0; i < digest.Length; i++) Assert.That(lab.Back(), Is.True);
            Assert.That(lab.Hits(lab.Rock), Is.EqualTo(4));
            Assert.That(lab.Ghosting, Is.True);
            for (int i = 0; i < digest.Length; i++)
            {
                Assert.That(lab.World.Digest(), Is.EqualTo(digest[i]));
                lab.Step(-1, 1);
            }
            for (int i = 0; i < digest.Length; i++) lab.Back();
            lab.Hit(lab.Rock);
            Advance(lab, 120);
            Assert.That(lab.Broken, Is.True);
            for (int i = 0; i < 120; i++) lab.Back();
            Assert.That(lab.Broken, Is.False);
            Assert.That(lab.PoseOf(lab.Gate).pos.x, Is.EqualTo(4));
        }

        [Test]
        public void OneBodyFollowsItsHistoryAndItsNeighboursKeepMoving()
        {
            using var lab = new TimeLabSimulation(new TimeLabRules());
            int id = lab.Rock;
            Advance(lab, 30);
            var start = lab.PoseOf(id);
            Advance(lab, 30);
            var neighbour = lab.PoseOf(lab.Player);
            for (int i = 0; i < 30; i++) lab.Step(id, 1);
            Assert.That(lab.PoseOf(id).pos.y, Is.EqualTo(start.pos.y).Within(0.001f));
            Assert.That(lab.PoseOf(id).pos.x, Is.EqualTo(start.pos.x).Within(0.001f));
            Assert.That(lab.PoseOf(lab.Player).pos.x, Is.GreaterThan(neighbour.pos.x + 1));
            Assert.That(lab.World.Tick, Is.EqualTo(90));
        }

        [TestCase(2)]
        [TestCase(8)]
        [TestCase(12)]
        public void HoldingOneBodyRewindKeepsAReachablePoseAsHistoryWraps(int capacity)
        {
            using var lab = new TimeLabSimulation(new TimeLabRules { HistoryTicks = capacity });
            int id = lab.Rock;
            var poses = new Dictionary<long, Py.Pose>();
            for (int tick = 0; tick < capacity; tick++)
            {
                poses.Add(lab.World.Tick, lab.PoseOf(id));
                lab.Step();
            }
            long cursor = lab.World.Tick;
            var neighbor = lab.PoseOf(lab.Player);
            int saturations = 0;
            for (int tick = 0; tick < capacity + 4; tick++)
            {
                long before = lab.World.Tick;
                long oldest = System.Math.Max(lab.Oldest, before - capacity + 1);
                cursor = System.Math.Max(oldest, cursor - 1);
                poses.Add(before, lab.PoseOf(id));
                if (cursor == oldest) saturations++;
                lab.Step(id, 1);
                Assert.That(lab.World.Tick, Is.EqualTo(before + 1));
                Assert.That(lab.Oldest, Is.EqualTo(oldest));
                Assert.That(lab.Following, Is.EqualTo(id));
                Assert.That(lab.Past(id, 0, out var target), Is.True,
                    $"Lost selected pose at tick {before + 1}, oldest {oldest}, capacity {capacity}");
                Assert.That(target, Is.EqualTo(poses[cursor]));
                Assert.That(Py.M.Distance(lab.PoseOf(id).pos, target.pos), Is.LessThan(0.001f),
                    $"Selected airborne body lost its rewind target at tick {before + 1}");
            }
            Assert.That(saturations, Is.GreaterThan(1));
            Assert.That(lab.PoseOf(lab.Player).pos.x, Is.GreaterThan(neighbor.pos.x + 0.2f));
        }

        [Test]
        public void TheBallCanCrossOnlyTheWallAndOnlyForOneSecond()
        {
            using var lab = new TimeLabSimulation(new TimeLabRules());
            int id = lab.Player;
            for (int i = 0; i < 110; i++) lab.Step(-1, 1);
            Assert.That(lab.PoseOf(id).pos.x, Is.LessThan(3.25f));
            var filter = lab.World.Bodies[id].Filter;
            lab.Ghost();
            for (int i = 0; i < 59; i++)
            {
                lab.Step(-1, 1);
                Assert.That(lab.World.Bodies[id].Filter.CollidesWith, Is.EqualTo(filter.CollidesWith & ~TimeLabSimulation.Walls));
                Assert.That(lab.PoseOf(id).pos.y, Is.GreaterThan(0.5f));
            }
            Assert.That(lab.PoseOf(id).pos.x, Is.GreaterThan(5));
            lab.Step();
            Assert.That(lab.World.Bodies[id].Filter, Is.EqualTo(filter));
            Assert.That(lab.Broken, Is.False);
        }

        [Test]
        public void AShortClockWrapsAndTwoRoomsStayIndependent()
        {
            var rules = new TimeLabRules { HistoryTicks = 12, FreezeTicks = 4, HitImpulse = 100 };
            using var lab = new TimeLabSimulation(rules);
            using var neighbour = new TimeLabSimulation(rules);
            Advance(lab, 16);
            lab.Freeze(lab.Rock);
            lab.Hit(lab.Rock);
            Advance(lab, 4);
            Assert.That(lab.Remaining(lab.Rock), Is.Zero);
            lab.Step();
            Assert.That(lab.World.Motions[lab.Rock].Linear.x, Is.EqualTo(1).Within(0.01f));
            for (int i = 0; i < 12; i++) Assert.That(lab.Back(), Is.True);
            Assert.That(lab.Back(), Is.False);
            Assert.That(lab.World.Tick, Is.EqualTo(9));
            lab.Dispose();
            neighbour.Step();
            Assert.That(neighbour.World.Tick, Is.EqualTo(1));
        }

        [Test]
        public void RetiredTimeLabRejectsCommandsAndKeepsItsNeighbourLive()
        {
            var rules = new TimeLabRules { HistoryTicks = 12, FreezeTicks = 8 };
            using var lab = new TimeLabSimulation(rules);
            using var neighbour = new TimeLabSimulation(rules);
            using var control = new TimeLabSimulation(rules);
            lab.Freeze(lab.Rock);
            lab.Hit(lab.Rock);
            lab.Step();
            int before = lab.Hits(lab.Rock);
            long tick = lab.World.Tick;
            Assert.That(before, Is.EqualTo(1));
            Assert.That(lab.Remaining(lab.Rock), Is.GreaterThan(0));
            lab.Dispose();
            Assert.That(lab.Disposed, Is.True);

            System.Exception error = null;
            try { lab.Hit(lab.Rock); }
            catch (System.Exception caught) { error = caught; }
            Assert.That(error, Is.TypeOf<System.ObjectDisposedException>(),
                $"Retired charge changed from {before} to {lab.Hits(lab.Rock)}");
            Assert.That(lab.Hits(lab.Rock), Is.EqualTo(before));
            Assert.Throws<System.ObjectDisposedException>(() => lab.Freeze(lab.Rock));
            Assert.Throws<System.ObjectDisposedException>(() => lab.Ghost());
            Assert.Throws<System.ObjectDisposedException>(() => lab.Back());
            Assert.Throws<System.ObjectDisposedException>(() => lab.PoseOf(lab.Rock));
            Assert.Throws<System.ObjectDisposedException>(() => lab.Past(lab.Rock, 0, out _));
            Assert.Throws<System.ObjectDisposedException>(() => lab.Step());
            Assert.That(lab.World.Tick, Is.EqualTo(tick));
            lab.Dispose();
            Assert.That(neighbour.World.Digest(), Is.EqualTo(control.World.Digest()));
            neighbour.Step();
            control.Step();
            Assert.That(neighbour.World.Digest(), Is.EqualTo(control.World.Digest()));
            Assert.That(neighbour.World.Tick, Is.EqualTo(1));
        }

        [Test]
        public void RoomReadbackMatchesPublicQueriesAcrossHistoryAndRetirement()
        {
            var rules = new TimeLabRules { HistoryTicks = 32 };
            using var lab = new TimeLabSimulation(rules);
            using var neighbor = new TimeLabSimulation(rules);
            var bodyPoses = new Py.Pose[lab.Last - lab.Rock + 1];
            var trail = new Py.Pose[TimeLabSimulation.RoomEchoCount];
            int Check(bool back)
            {
                uint visible = lab.CopyRoomFrame(back, bodyPoses, trail);
                for (int i = 0; i < bodyPoses.Length; i++)
                    Assert.AreEqual(lab.PoseOf(lab.Rock + i), bodyPoses[i]);
                int target = back ? lab.Rock : lab.Following;
                int count = 0;
                for (int i = 0; i < trail.Length; i++)
                {
                    var expected = default(Py.Pose);
                    bool present = target >= 0 && lab.Past(target, 2 + 2 * i, out expected);
                    Assert.AreEqual(present, (visible & (1u << i)) != 0);
                    if (!present) continue;
                    Assert.AreEqual(expected, trail[i]);
                    count++;
                }
                return count;
            }

            Assert.AreEqual(0, Check(false));
            Advance(lab, 7);
            Assert.That(Check(true), Is.InRange(1, trail.Length - 1));
            Advance(lab, 45);
            Assert.AreEqual(trail.Length, Check(true));
            lab.Step(lab.Player, 1f);
            Assert.AreEqual(lab.Player, lab.Following);
            Assert.AreEqual(trail.Length, Check(false));
            Assert.IsTrue(lab.Back());
            Assert.AreEqual(trail.Length, Check(true));
            var otherDigest = neighbor.World.Digest();
            lab.Dispose();
            Assert.Throws<System.ObjectDisposedException>(() => lab.CopyRoomFrame(true, bodyPoses, trail));
            Assert.Throws<System.ObjectDisposedException>(() => lab.PoseOf(lab.Rock));
            Assert.Throws<System.ObjectDisposedException>(() => lab.Past(lab.Rock, 2, out _));
            Assert.AreEqual(otherDigest, neighbor.World.Digest());
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator PointerKeysDisableAndReloadDuringAFreeze()
        {
            const string path = "Assets/Time Lab/Time Lab.unity";
            Assert.That(File.Exists(path), Is.True, "Build Time Lab from the Studio menu before running Play Mode.");
            int rate = Time.captureFramerate;
            Time.captureFramerate = 60;
            var original = InputSystem.settings;
            var active = Object.Instantiate(original);
            active.hideFlags = HideFlags.HideAndDontSave;
            active.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            active.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            if (original.hideFlags == HideFlags.HideAndDontSave)
            {
                original = Object.Instantiate(original);
                original.hideFlags = HideFlags.HideAndDontSave;
            }
            InputSystem.settings = active;
            var keyboard = InputSystem.AddDevice<Keyboard>("Time Lab keyboard");
            var mouse = InputSystem.AddDevice<Mouse>("Time Lab mouse");
            try
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
                    yield return null;
                    var demo = Object.FindAnyObjectByType<StudioTimeLab>();
                    Assert.That(demo, Is.Not.Null);
                    Assert.That(demo.Settings.Paint && demo.Settings.Point && demo.Settings.Press && demo.Settings.Move, Is.True);
                    var lab = demo.Lab;
                    var root = demo.transform.GetChild(0);
                    var at = new Vector2(0.1765f * Screen.width, 0.68f * Screen.height);
                    Assert.That(demo.Pick(at), Is.EqualTo(lab.Rock));
                    var pointer = new MouseState { position = at };
                    InputSystem.QueueStateEvent(mouse, pointer.WithButton(MouseButton.Left, false));
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F));
                    yield return null;
                    Assert.That(mouse.leftButton.isPressed, Is.False);
                    Assert.That(lab.Remaining(lab.Rock), Is.Positive);
                    InputSystem.QueueStateEvent(mouse, pointer.WithButton(MouseButton.Left, true));
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.G, Key.D));
                    yield return null;
                    Assert.That(mouse.leftButton.isPressed, Is.True);
                    Assert.That(lab.Hits(lab.Rock), Is.EqualTo(1));
                    Assert.That(lab.Ghosting, Is.True);
                    InputSystem.QueueStateEvent(mouse, pointer.WithButton(MouseButton.Left, false));
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return null;
                    Assert.That(mouse.leftButton.isPressed, Is.False);
                    var before = lab.World.Tick;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R));
                    yield return null;
                    Assert.That(lab.Following, Is.EqualTo(lab.Rock));
                    Assert.That(lab.World.Tick, Is.GreaterThan(before));
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R, Key.LeftShift));
                    yield return null;
                    Assert.That(lab.World.Tick, Is.EqualTo(before));
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                    yield return null;
                    Assert.That(lab.Disposed, Is.True);
                    lab = demo.Lab;
                    Assert.That(lab.Hits(lab.Rock), Is.Zero);
                    Assert.That(lab.Ghosting, Is.False);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    lab.Freeze(lab.Player);
                    demo.enabled = false;
                    yield return null;
                    Assert.That(lab.Disposed, Is.True);
                    Assert.That(root == null, Is.True);
                    demo.enabled = true;
                    yield return null;
                    Assert.That(demo.transform.childCount, Is.EqualTo(1));
                    var next = demo.Lab;
                    next.Freeze(next.Player);
                    Object.Destroy(demo);
                    yield return null;
                    yield return null;
                    Assert.That(next.Disposed, Is.True);
                    Assert.That(Object.FindAnyObjectByType<StudioTimeLab>() == null, Is.True);
                    Assert.That(GameObject.Find("Meridian chamber") == null, Is.True);
                }
            }
            finally
            {
                Time.captureFramerate = rate;
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = original;
            }
        }

#endif
    }
}
