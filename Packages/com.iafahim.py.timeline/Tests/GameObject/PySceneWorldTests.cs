using System;
using NUnit.Framework;
using Tl;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Py.Timeline.Tests
{
    public sealed class PySceneWorldTests
    {
        GameObject root;
        PySceneWorld host;

        [SetUp]
        public void Open()
        {
            root = new GameObject("Actors");
            host = root.AddComponent<PySceneWorld>();
        }

        [TearDown]
        public void Close() => Object.DestroyImmediate(root);

        PySceneBody Body(PhysicsRole role, Vector3 origin, Vector3 size)
        {
            var go = new GameObject(role.ToString());
            go.transform.SetParent(root.transform, false);
            go.transform.position = origin;
            var actor = go.AddComponent<PySceneBody>();
            actor.Role = role;
            actor.Size = size;
            return actor;
        }

        [Test]
        public void ACharacterLandsAndASecondActorDoesNotReceiveTheJump()
        {
            var first = Body(PhysicsRole.Character, Vector3.zero, new Vector3(1, 2, 1));
            var second = Body(PhysicsRole.Character, Vector3.right * 3f, new Vector3(1, 2, 1));
            Body(PhysicsRole.Static, Vector3.down * 0.5f, new Vector3(60, 1, 60));
            host.Load(60);
            for (int i = 0; i < 12; i++) host.Advance(i);
            Assert.IsTrue(first.Grounded);
            Assert.IsTrue(second.Grounded);
            host.Commands(first.Index).Driving.Channels = DrivingChannels.Jump;
            for (int i = 12; i < 32; i++) host.Advance(i);
            var top = first.transform.position;
            Assert.Greater(top.y, 1);
            Assert.Less(second.transform.position.y, 0.02f);
            for (int i = 32; i < 180; i++) host.Advance(i);
            Assert.IsTrue(first.Grounded);
            host.Rewind();
            Assert.AreEqual(Vector3.zero, first.transform.position);
            for (int i = 0; i < 32; i++)
            {
                if (i == 12) host.Commands(first.Index).Driving.Channels = DrivingChannels.Jump;
                host.Advance(i);
            }
            Assert.AreEqual(top, first.transform.position);
            host.enabled = false;
            Assert.IsFalse(host.Running);
            Assert.AreEqual(Vector3.zero, first.transform.position);
        }

#if UNITY_EDITOR
        [Test]
        public void TheEditorSampleBuildsTwoPyCharactersAndAWall()
        {
            var sample = PySceneWorld.NewCharacterSample();
            try
            {
                var world = sample.GetComponent<PySceneWorld>();
                var first = sample.transform.Find("Runner").GetComponent<PySceneBody>();
                var second = sample.transform.Find("Partner").GetComponent<PySceneBody>();
                Assert.AreEqual(4, sample.GetComponentsInChildren<PySceneBody>().Length);
                Assert.IsNull(sample.GetComponentInChildren<Collider>());
                using (var session = world.StartManual(60))
                {
                    for (int tick = 0; tick < 180; tick++)
                        Assert.IsTrue(Drive(session, first, second, tick));
                    Assert.That(first.transform.position.x, Is.InRange(2.8f, 3.01f));
                    Assert.Less(second.transform.position.x, -2);
                    Assert.IsTrue(first.Grounded && second.Grounded);
                }
            }
            finally
            {
                Object.DestroyImmediate(sample);
            }
        }
#endif

        static bool Drive(PySceneWorld.ManualSession session, PySceneBody first, PySceneBody second, int tick)
        {
            var walk = new TlFrame<MovementClip>(new Frame<TlNoSettings<MovementClip>, MovementClip>(
                default, new MovementClip { Right = 1 }, (ushort)tick, 360, (ushort)tick, 0, default));
            var input = new PhysicsInput { Driving = MovementTrack.Evaluate(walk) };
            if (tick == 12)
            {
                var jump = new TlFrame<JumpClip>(new Frame<TlNoSettings<JumpClip>, JumpClip>(
                    default, default, 12, 1, 0, 0, default));
                DrivingKind.Combine(ref input.Driving, JumpTrack.Fire(jump));
            }
            var partner = new PhysicsInput { Driving = input.Driving };
            partner.Driving.Channels = DrivingChannels.Movement;
            partner.Driving.Input.Move.x = -0.1f;
            return session.SetInput(first, input) && session.SetInput(second, partner) && session.Step();
        }

        [TestCase(37)]
        [TestCase(50)]
        [TestCase(60)]
        [TestCase(120)]
        public void ManualStepsBlockAtTheWallAndReplayBothCharactersWithoutAllocating(int rate)
        {
            var first = Body(PhysicsRole.Character, Vector3.zero, new Vector3(1, 2, 1));
            var second = Body(PhysicsRole.Character, Vector3.forward * 2, new Vector3(1, 2, 1));
            Body(PhysicsRole.Static, Vector3.down * 0.5f, new Vector3(20, 1, 10));
            Body(PhysicsRole.Static, new Vector3(4, 4, 0), new Vector3(1, 8, 8));
            int length = rate * 3;
            var poses = new Vector3[length * 2];
            using (var session = host.StartManual((uint)rate))
            {
                Assert.Throws<InvalidOperationException>(() => host.StartManual(50));
                float peak = 0;
                for (int i = 0; i < length; i++)
                {
                    Assert.IsTrue(Drive(session, first, second, i));
                    poses[i] = first.transform.position;
                    poses[length + i] = second.transform.position;
                    peak = Mathf.Max(peak, poses[i].y);
                    Assert.LessOrEqual(poses[i].x, 3.01f);
                    Assert.Less(poses[length + i].y, 0.02f);
                }
                Assert.Greater(peak, 1);
                Assert.Greater(first.transform.position.x, 2.8f);
                Assert.Less(second.transform.position.x, -2);
                Assert.IsTrue(first.Grounded && second.Grounded);
                Assert.AreEqual(length, host.Steps);
                Assert.IsTrue(session.Rewind());
                for (int i = 0; i < length; i++)
                {
                    Assert.IsTrue(Drive(session, first, second, i));
                    Assert.IsTrue(poses[i].Equals(first.transform.position));
                    Assert.IsTrue(poses[length + i].Equals(second.transform.position));
                }
                Assert.IsTrue(session.Rewind());
                bool ok = true;
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < length; i++) ok &= Drive(session, first, second, i);
                long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                Assert.IsTrue(ok);
                Assert.AreEqual(0, allocated);
            }
            Assert.IsFalse(host.Running);
            Assert.AreEqual(Vector3.zero, first.transform.position);
            Assert.AreEqual(Vector3.forward * 2, second.transform.position);
        }

        [Test]
        public void AFailedBindAndDisplacedOwnerCannotDriveAReplacement()
        {
            var body = Body(PhysicsRole.Character, Vector3.zero, new Vector3(1, 2, 1));
            var floor = Body(PhysicsRole.Static, Vector3.down * 0.5f, new Vector3(20, 1, 10));
            floor.Size = Vector3.zero;
            long live = PyMemory.Live;
            Assert.Throws<ArgumentException>(() => host.StartManual(60));
            Assert.AreEqual(live, PyMemory.Live);
            Assert.IsFalse(host.Running);
            floor.Size = new Vector3(20, 1, 10);
            var original = host.StartManual(60);
            Assert.IsTrue(original.SetInput(body, new PhysicsInput { Driving = new DrivingCommand { Channels = DrivingChannels.Jump } }));
            Assert.IsTrue(original.Rewind());
            Assert.IsTrue(original.Step());
            body.enabled = false;
            Assert.IsFalse(original.Active);
            body.enabled = true;
            var resumed = host.StartManual(50);
            Assert.IsFalse(original.SetInput(body, default));
            Assert.IsFalse(original.Step());
            Assert.IsFalse(original.Rewind());
            original.Dispose();
            Assert.IsTrue(resumed.Step());
            Object.DestroyImmediate(body.gameObject);
            Assert.IsFalse(resumed.Active);
            var replacement = Body(PhysicsRole.Character, Vector3.left, new Vector3(1, 2, 1));
            using (var current = host.StartManual(37))
            {
                Assert.IsFalse(resumed.SetInput(replacement, default));
                resumed.Dispose();
                Assert.IsTrue(current.Step());
                Assert.IsFalse(current.SetInput(body, default));
                Assert.IsFalse(current.Step());
                Assert.IsFalse(host.Running);
            }
            host.enabled = false;
            host.enabled = true;
            using (var next = host.StartManual(120))
            {
                Assert.IsTrue(next.Step());
                host.enabled = false;
                Assert.IsFalse(next.Active);
            }
            Assert.AreEqual(Vector3.left, replacement.transform.position);
            Assert.AreEqual(live, PyMemory.Live);
        }

        [Test]
        public void TeardownReleasesOnlyOwnedBodiesAndTheNextSessionGetsNewSlots()
        {
            var first = Body(PhysicsRole.Dynamic, Vector3.up * 3, Vector3.one);
            var other = Body(PhysicsRole.Dynamic, Vector3.left * 2, Vector3.one);
            host.Load(60);
            Assert.Throws<InvalidOperationException>(() => host.Load(30));
            host.Advance(0);
            Assert.Less(first.transform.position.y, 3);
            Object.DestroyImmediate(first.gameObject);
            Assert.IsFalse(host.Running);
            Assert.AreEqual(Vector3.left * 2, other.transform.position);
            var next = Body(PhysicsRole.Dynamic, Vector3.forward, Vector3.one);
            host.Load(37);
            Assert.AreEqual(Vector3.forward, next.transform.position);
            host.Advance(0);
            Assert.Less(next.transform.position.y, 0);
            host.Unload();
            host.Unload();
            Assert.AreEqual(Vector3.forward, next.transform.position);
        }
    }
}
