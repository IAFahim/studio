using System;
using NUnit.Framework;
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
