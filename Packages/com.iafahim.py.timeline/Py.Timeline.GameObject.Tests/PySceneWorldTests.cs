using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Tl;
using Tl.Generated;
using Tl.Unity;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using UnityEngine;
using Object = UnityEngine.Object;
using Float3 = Tl.Mathematics.float3;

namespace Py.Timeline.Tests
{
    public sealed class PySceneWorldTests
    {
        GameObject root;
        PySceneWorld host;
        FieldInfo authoringRateField;
        object savedAuthoringRate;

        [SetUp]
        public void Open()
        {
            authoringRateField = typeof(TlPreviewHook).GetField("AuthoringRate", BindingFlags.NonPublic | BindingFlags.Static);
            savedAuthoringRate = authoringRateField?.GetValue(null);
            authoringRateField?.SetValue(null, 60u);
            root = new GameObject("Actors");
            host = root.AddComponent<PySceneWorld>();
        }

        [TearDown]
        public void Close()
        {
            Object.DestroyImmediate(root);
            if (authoringRateField != null && savedAuthoringRate != null)
                authoringRateField.SetValue(null, savedAuthoringRate);
        }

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

#if UNITY_EDITOR
        [Test]
        public void InstalledTlMenuOffersMovementAndJumpWithoutBaking()
        {
            var found = new System.Collections.Generic.HashSet<Type>();
            foreach (var type in UnityEditor.TypeCache.GetTypesDerivedFrom<TlMenuTrack>())
            {
                if (type.IsAbstract) continue;
                var menu = (System.ComponentModel.DisplayNameAttribute)Attribute.GetCustomAttribute(
                    type, typeof(System.ComponentModel.DisplayNameAttribute));
                if (menu?.DisplayName != "Physics/Movement" && menu?.DisplayName != "Physics/Jump") continue;
                var entry = (TlMenuTrack)ScriptableObject.CreateInstance(type);
                try
                {
                    var template = entry.CreateTemplate();
                    Assert.AreEqual(menu.DisplayName, template.MenuName);
                    found.Add(template.ClipType);
                }
                finally
                {
                    Object.DestroyImmediate(entry);
                }
            }
            CollectionAssert.AreEquivalent(new[] { typeof(MovementClip), typeof(JumpClip) }, found);
        }
#endif

        TlTrack Author(PlayableDirector director, Component target, TlClipData data, double start, double duration)
        {
            var asset = (TimelineAsset)director.playableAsset;
            var track = asset.CreateTrack<TlTrack>(null, data.MenuName);
            track.Template = data.CreateDefault();
            var clip = track.CreateClip<TlClip>();
            ((TlClip)clip.asset).Data = data;
            clip.start = start;
            clip.duration = duration;
            director.SetGenericBinding(track, target.gameObject);
            return track;
        }

        [Test]
        public void VehicleControlsRejectOrdinaryBoxesAndInvalidWheelSettings()
        {
            var chassis = Body(PhysicsRole.Dynamic, Vector3.up, Vector3.one);
            var receiver = chassis.gameObject.AddComponent<PyAccelerationBinding>();
            Assert.Throws<InvalidOperationException>(() => _ = receiver.TickEnd);
            var setup = chassis.gameObject.AddComponent<PySceneVehicle>();
            setup.ApplyCarPreset();
            Assert.AreSame(host, receiver.TickEnd);
            setup.Settings.Wheels[0].Radius = 0;
            Assert.Throws<InvalidOperationException>(() => _ = receiver.TickEnd);
            Assert.Throws<ArgumentException>(() => host.StartManual(60));
            Assert.IsFalse(host.Running);
            setup.ApplyCarPreset();
            chassis.Role = PhysicsRole.Kinematic;
            Assert.Throws<InvalidOperationException>(() => _ = receiver.TickEnd);
            chassis.Role = PhysicsRole.Dynamic;
            setup.enabled = false;
            Assert.Throws<InvalidOperationException>(() => _ = receiver.TickEnd);
        }

        [Test]
        public void VehicleDirectorTargetsTwoCarsAndReplaysAfterInputGapsBackwardSeeksAndDisable()
        {
            Body(PhysicsRole.Static, Vector3.down * 0.5f, new Vector3(100, 1, 120));
            var left = Car(-6);
            var right = Car(6);
            var leftBody = left.GetComponent<PySceneBody>();
            var rightBody = right.GetComponent<PySceneBody>();
            var player = root.AddComponent<PlayableDirector>();
            player.playOnAwake = false;
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            try
            {
                timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
                timeline.fixedDuration = 3;
                player.playableAsset = timeline;
                Author(player, left, new Py_Timeline_AccelerationClip_TlData { Throttle = 1 }, 6 / 60d, 80 / 60d);
                Author(player, left, new Py_Timeline_SteeringClip_TlData { Turn = 0.35f }, 45 / 60d, 23 / 60d);
                Author(player, left, new Py_Timeline_BrakeClip_TlData { Pressure = 0.7f }, 110 / 60d, 16 / 60d);
                Author(player, left, new Py_Timeline_HandbrakeClip_TlData { Pressure = 1 }, 132 / 60d, 14 / 60d);
                Author(player, right, new Py_Timeline_AccelerationClip_TlData { Throttle = 0.8f }, 94 / 60d, 47 / 60d);
                Author(player, right, new Py_Timeline_SteeringClip_TlData { Turn = -0.2f }, 118 / 60d, 19 / 60d);
                var expected = new ulong[180];
                using (var reader = new CharacterTimeline(host, player, 60))
                {
                    for (int tick = 0; tick < expected.Length; tick++)
                    {
                        Assert.IsTrue(reader.Seek(tick));
                        expected[tick] = host.Digest;
                        if (tick == 60)
                        {
                            Assert.Greater(left.transform.position.z, 0.1f);
                            Assert.Greater(left.Steering, 0.05f);
                            Assert.Greater(left.ForwardSpeed, 0.1f);
                            Assert.Greater(left.Gear, 0);
                            Assert.Less(Mathf.Abs(right.transform.position.z), 0.01f);
                            Assert.Zero(right.Steering);
                        }
                        if (tick == 103) Assert.Zero(host.Playback.TelemetryAt(leftBody.Index).ThrottlePosition);
                        if (tick == 116) Assert.Greater(host.Playback.TelemetryAt(leftBody.Index).BrakePosition, 0);
                        if (tick == 129) Assert.Less(right.Steering, -0.05f);
                        if (tick == 138)
                        {
                            Assert.Greater(host.Playback.ContactsAt(leftBody.Index)[2].BrakeTorque, 0);
                            Assert.Greater(right.transform.position.z, 0.1f);
                        }
                        if (tick == 172) Assert.Zero(host.Playback.TelemetryAt(rightBody.Index).ThrottlePosition);
                    }
                    Assert.IsTrue(reader.Seek(0));
                    long start = GC.GetAllocatedBytesForCurrentThread();
                    bool valid = true;
                    for (int tick = 1; tick < expected.Length; tick++)
                        valid &= reader.Seek(tick) && expected[tick] == host.Digest;
                    long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
                    Assert.IsTrue(valid);
                    Assert.AreEqual(0, bytes);
                }
                var clock = root.AddComponent<TlDirector>();
                foreach (int tick in new[] { 0, 8, 60, 89, 115, 125, 137, 166, 113, 42, 0, 134, 134, 167 })
                {
                    clock.Seek(tick / 60d);
                    Assert.IsNull(clock.BindingError);
                    Assert.AreEqual(expected[clock.Tick], host.Digest, "Vehicle tick " + tick);
                }
                left.enabled = false;
                Assert.IsFalse(host.Running);
                Assert.AreEqual(0, left.Gear);
                Assert.AreEqual(0, right.ForwardSpeed);
                clock.Stop();
                Assert.Throws<ArgumentException>(() => new CharacterTimeline(host, player, 60));
                left.enabled = true;
                using var bound = new CharacterTimeline(host, player, 60);
                Assert.IsTrue(bound.Seek(60));
                Assert.AreEqual(expected[60], host.Digest);
                Object.DestroyImmediate(right);
                Assert.IsFalse(bound.Active);
                Assert.IsFalse(host.Running);
            }
            finally
            {
                player.playableAsset = null;
                Object.DestroyImmediate(timeline);
            }

            PySceneVehicle Car(float x)
            {
                var body = Body(PhysicsRole.Dynamic, new Vector3(x, 0.8f, 0), Vector3.one);
                var car = body.gameObject.AddComponent<PySceneVehicle>();
                car.ApplyCarPreset();
                body.gameObject.AddComponent<PyAccelerationBinding>();
                body.gameObject.AddComponent<PyBrakeBinding>();
                body.gameObject.AddComponent<PySteeringBinding>();
                body.gameObject.AddComponent<PyHandbrakeBinding>();
                return car;
            }
        }

        [Test]
        public void PlatformerRequiresAnOptedInCharacterAndInteractRequiresAnAnchor()
        {
            var target = Body(PhysicsRole.Character, Vector3.zero, new Vector3(1, 2, 1));
            var interact = target.gameObject.AddComponent<PyInteractBinding>();
            Assert.Throws<InvalidOperationException>(() => _ = interact.TickEnd);
            target.Platformer = true;
            Assert.Throws<InvalidOperationException>(() => _ = interact.TickEnd);
            target.UseAnchor = true;
            target.Anchor = Vector3.up * 4;
            Assert.AreSame(host, interact.TickEnd);
            target.Role = PhysicsRole.Dynamic;
            Assert.Throws<InvalidOperationException>(() => _ = interact.TickEnd);
            Assert.IsFalse(host.Running);
        }

        [Test]
        public void PlatformerDirectorAndManualReplayAgreeAcrossRewindsMixedActorsAndSilentTicks()
        {
            Body(PhysicsRole.Static, Vector3.down * 0.5f, new Vector3(80, 1, 80));
            var ordinary = Body(PhysicsRole.Character, Vector3.left * 5, new Vector3(1, 2, 1));
            var runner = Body(PhysicsRole.Character, Vector3.zero, new Vector3(1, 2, 1));
            runner.Platformer = true;
            runner.UseAnchor = true;
            runner.Anchor = Vector3.up * 7;
            var player = root.AddComponent<PlayableDirector>();
            player.playOnAwake = false;
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            try
            {
                timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
                timeline.fixedDuration = 2;
                player.playableAsset = timeline;
                Author(player, runner, new Py_Timeline_LookClip_TlData { Right = 1 }, 0 / 60d, 25 / 60d);
                Author(player, runner, new Py_Timeline_CrouchClip_TlData(), 4 / 60d, 8 / 60d);
                Author(player, runner, new Py_Timeline_RollClip_TlData(), 16 / 60d, 3 / 60d);
                Author(player, runner, new Py_Timeline_HoldJumpClip_TlData(), 50 / 60d, 12 / 60d);
                Author(player, runner, new Py_Timeline_ToggleFlightClip_TlData(), 69 / 60d, 1 / 60d);
                Author(player, runner, new Py_Timeline_InteractClip_TlData(), 77 / 60d, 4 / 60d);
                Author(player, runner, new Py_Timeline_DashClip_TlData(), 89 / 60d, 4 / 60d);
                runner.gameObject.AddComponent<PyDashBinding>();
                runner.gameObject.AddComponent<PyRollBinding>();
                runner.gameObject.AddComponent<PyInteractBinding>();
                runner.gameObject.AddComponent<PyToggleFlightBinding>();
                runner.gameObject.AddComponent<PyHoldJumpBinding>();
                runner.gameObject.AddComponent<PyCrouchBinding>();
                runner.gameObject.AddComponent<PyLookBinding>();
                var expected = new ulong[120];
                using (var pass = new CharacterTimeline(host, player, 60))
                {
                    for (int tick = 0; tick < expected.Length; tick++)
                    {
                        Assert.IsTrue(pass.Seek(tick));
                        expected[tick] = host.Digest;
                        if (tick == 12) Assert.Greater(Mathf.Abs(runner.transform.rotation.y), 0.1f);
                        if (tick == 55) Assert.Greater(runner.transform.position.y, 0.1f);
                    }
                    Assert.IsTrue(pass.Seek(0));
                    long start = GC.GetAllocatedBytesForCurrentThread();
                    bool valid = true;
                    for (int tick = 1; tick < expected.Length; tick++)
                        valid &= pass.Seek(tick) && expected[tick] == host.Digest;
                    long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
                    Assert.IsTrue(valid);
                    Assert.AreEqual(0, bytes);
                }
                var clock = root.AddComponent<TlDirector>();
                foreach (int tick in new[] { 0, 8, 18, 49, 57, 73, 80, 90, 118, 12, 55, 55, 118, 0, 80 })
                {
                    clock.Seek(tick / 60d);
                    Assert.IsNull(clock.BindingError);
                    Assert.AreEqual(expected[clock.Tick], host.Digest, "Platformer tick " + tick);
                    Assert.AreEqual(-5, ordinary.transform.position.x);
                }
                runner.Platformer = false;
                clock.Seek(1.8);
                Assert.IsFalse(host.Running);
                clock.Stop();
                Assert.AreEqual(Vector3.zero, runner.transform.position);
                Assert.Throws<ArgumentException>(() => new CharacterTimeline(host, player, 60));
                runner.Platformer = true;
                using var replacement = new CharacterTimeline(host, player, 60);
                Assert.IsTrue(replacement.Seek(57));
                Assert.AreEqual(expected[57], host.Digest);
                runner.UseAnchor = false;
                Assert.IsFalse(replacement.Seek(58));
                Assert.IsFalse(host.Running);
            }
            finally
            {
                player.playableAsset = null;
                Object.DestroyImmediate(timeline);
            }
        }

        [Test]
        public void JointEndpointsMustBeDistinctAndRewiringRetiresOnlyTheActiveSession()
        {
            var first = Body(PhysicsRole.Static, Vector3.up * 4, Vector3.one);
            var second = Body(PhysicsRole.Dynamic, Vector3.up * 2, Vector3.one);
            var link = root.AddComponent<PySceneJoint>();
            link.BodyA = first;
            Assert.Throws<ArgumentException>(() => host.StartManual(60));
            Assert.IsFalse(host.Running);
            link.BodyB = first;
            Assert.Throws<ArgumentException>(() => host.StartManual(60));
            link.BodyB = second;
            using var old = host.StartManual(60);
            Assert.IsTrue(old.Step());
            link.BodyB = null;
            Assert.IsFalse(old.Step());
            Assert.IsFalse(host.Running);
            link.BodyB = second;
            using var next = host.StartManual(60);
            Assert.IsTrue(next.Step());
            Assert.IsFalse(old.Step());
            Assert.IsTrue(next.Active);
            Object.DestroyImmediate(second);
            Assert.IsFalse(next.Active);
        }

        [Test]
        public void JointDirectorDrivesTwoIndependentTargetsAndReplaysHeldChannelsBeforeRebinding()
        {
            var pin = Body(PhysicsRole.Static, Vector3.up * 4, Vector3.one);
            var first = Body(PhysicsRole.Dynamic, Vector3.up * 2, Vector3.one);
            var second = Body(PhysicsRole.Dynamic, Vector3.up * 2 + Vector3.right * 5, Vector3.one);
            var hinge = Link(first);
            var other = Link(second);
            var player = root.AddComponent<PlayableDirector>();
            player.playOnAwake = false;
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            try
            {
                timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
                timeline.fixedDuration = 2;
                player.playableAsset = timeline;
                Author(player, hinge, new Py_Timeline_JointMotorClip_TlData { Speed = 100, MaxEffort = 120 }, 0, 0.5);
                Author(player, hinge, new Py_Timeline_JointLimitsClip_TlData { Minimum = -60, Maximum = 60, Disable = false, Hold = true }, 0, 0.25);
                Author(player, hinge, new Py_Timeline_JointServoClip_TlData { Target = -35, Stiffness = 200, Damping = 18, MaxEffort = 110 }, 0.5, 0.5);
                Author(player, hinge, new Py_Timeline_JointEnabledClip_TlData { Enabled = false, Hold = true }, 1, 0.1);
                Author(player, hinge, new Py_Timeline_JointResetClip_TlData(), 1.25, 0.25);
                Author(player, other, new Py_Timeline_JointMotorClip_TlData { Speed = -100, MaxEffort = 120 }, 0, 0.5);
                var digest = new ulong[108];
                using (var pass = new CharacterTimeline(host, player, 60))
                {
                    for (int tick = 0; tick < digest.Length; tick++)
                    {
                        Assert.IsTrue(pass.Seek(tick));
                        digest[tick] = host.Digest;
                    }
                }
                var clock = root.AddComponent<TlDirector>();
                clock.Seek(0.4);
                Assert.IsNull(clock.BindingError);
                Assert.AreEqual(digest[clock.Tick], host.Digest);
                Assert.AreEqual(1, host.JointAt(0).EnableMotor);
                Assert.AreEqual(1, host.JointAt(0).EnableLimit);
                Assert.AreEqual(0, host.JointAt(1).EnableLimit);
                Assert.Greater(Mathf.Abs(first.transform.position.z), 0.05f);
                Assert.Less(first.transform.position.z * second.transform.position.z, 0f);
                clock.Seek(0.8);
                Assert.AreEqual(1, host.JointAt(0).EnableDrive);
                Assert.AreEqual(0, host.JointAt(0).EnableMotor);
                Assert.AreEqual(digest[clock.Tick], host.Digest);
                clock.Seek(1.2);
                Assert.AreEqual(0, host.JointAt(0).Enabled);
                Assert.AreEqual(1, host.JointAt(1).Enabled);
                clock.Seek(1.6);
                Assert.AreEqual(1, host.JointAt(0).Enabled);
                Assert.AreEqual(0, host.JointAt(0).EnableLimit);
                Assert.AreEqual(digest[clock.Tick], host.Digest);
                clock.Seek(0.4);
                Assert.AreEqual(digest[clock.Tick], host.Digest);
                hinge.enabled = false;
                Assert.IsFalse(host.Running);
                Assert.AreEqual(Vector3.up * 2, first.transform.position);
                clock.Stop();
                hinge.enabled = true;
                other.BodyB = first;
                hinge.BodyB = second;
                clock.Seek(0.4);
                Assert.IsNull(clock.BindingError);
                Assert.AreEqual(second.Index, host.JointAt(hinge.Index).BodyB);
                Assert.AreEqual(first.Index, host.JointAt(other.Index).BodyB);
                Object.DestroyImmediate(other);
                Assert.IsFalse(host.Running);
                clock.Stop();
            }
            finally
            {
                player.playableAsset = null;
                Object.DestroyImmediate(timeline);
            }

            PySceneJoint Link(PySceneBody body)
            {
                var target = new GameObject("Pivot");
                target.transform.SetParent(root.transform, false);
                target.transform.position = body.transform.position + Vector3.up * 2;
                var joint = target.AddComponent<PySceneJoint>();
                joint.BodyA = pin;
                joint.BodyB = body;
                target.AddComponent<PyJointEnabledBinding>();
                target.AddComponent<PyJointMotorBinding>();
                target.AddComponent<PyJointServoBinding>();
                target.AddComponent<PyJointLimitsBinding>();
                target.AddComponent<PyJointResetBinding>();
                return joint;
            }
        }

        [Test]
        public void DirectorOwnershipRejectsASecondWriterAndRetiresInvalidActorsBeforeAnyNewSession()
        {
            var first = Body(PhysicsRole.Dynamic, Vector3.up * 3, Vector3.one);
            var other = Body(PhysicsRole.Dynamic, Vector3.up * 3 + Vector3.forward * 4, Vector3.one);
            var player = root.AddComponent<PlayableDirector>();
            player.playOnAwake = false;
            var second = new GameObject("Other");
            second.transform.SetParent(root.transform, false);
            var rival = second.AddComponent<PlayableDirector>();
            rival.playOnAwake = false;
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            try
            {
                player.playableAsset = timeline;
                rival.playableAsset = timeline;
                var track = Author(player, first, new Py_Timeline_ImpulseClip_TlData { NewtonSeconds = new Float3(2, 0, 0) }, 0, 1);
                rival.SetGenericBinding(track, other.gameObject);
                first.gameObject.AddComponent<PyImpulseBinding>();
                other.gameObject.AddComponent<PyImpulseBinding>();
                var clock = player.gameObject.AddComponent<TlDirector>();
                var challenger = rival.gameObject.AddComponent<TlDirector>();
                clock.Seek(0.25);
                Assert.IsNull(clock.BindingError);
                Assert.Greater(first.transform.position.x, 0f);
                Assert.AreEqual(0f, other.transform.position.x);
                var prior = host.Digest;
                var steps = host.Steps;
                Assert.Throws<InvalidOperationException>(() => host.StartManual(60));
                UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("^Tl: tick receiver unavailable"));
                challenger.Seek(0.25);
                Assert.IsNotNull(challenger.BindingError);
                challenger.Stop();
                Assert.AreEqual(steps, host.Steps);
                Assert.AreEqual(prior, host.Digest);
                clock.Seek(0.5);
                Assert.AreEqual(0f, other.transform.position.x);
                Assert.IsTrue(host.Running);
                first.enabled = false;
                Assert.IsFalse(host.Running);
                Assert.AreEqual(Vector3.up * 3, first.transform.position);
                first.enabled = true;
                clock.Seek(0.7);
                Assert.IsFalse(host.Running);
                clock.Stop();
                challenger.Seek(0.25);
                Assert.IsNull(challenger.BindingError);
                Assert.AreEqual(0f, first.transform.position.x);
                Assert.Greater(other.transform.position.x, 0f);
                challenger.enabled = false;
                Assert.IsFalse(host.Running);
                Assert.AreEqual(0f, other.transform.position.x);
                using var manual = host.StartManual(60);
                Assert.IsTrue(manual.Step());
                clock.Stop();
                Assert.IsTrue(manual.Active);
            }
            finally
            {
                player.playableAsset = null;
                rival.playableAsset = null;
                Object.DestroyImmediate(timeline);
            }
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator DirectorPlaybackAndSeeksMatchTheCharacterSolverThroughAWallAndSilentTail()
        {
            var runner = Body(PhysicsRole.Character, Vector3.zero, new Vector3(1, 2, 1));
            var partner = Body(PhysicsRole.Character, Vector3.forward * 2, new Vector3(1, 2, 1));
            Body(PhysicsRole.Static, Vector3.down * 0.5f, new Vector3(30, 1, 20));
            Body(PhysicsRole.Static, new Vector3(4, 4, 0), new Vector3(1, 8, 8));
            var player = root.AddComponent<PlayableDirector>();
            player.playOnAwake = false;
            player.timeUpdateMode = DirectorUpdateMode.GameTime;
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            try
            {
                timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
                timeline.fixedDuration = 4;
                player.playableAsset = timeline;
                Author(player, runner, new Py_Timeline_MovementClip_TlData { Right = 1 }, 0, 2);
                Author(player, runner, new Py_Timeline_JumpClip_TlData(), 0.2, 1);
                Author(player, partner, new Py_Timeline_MovementClip_TlData { Right = -0.1f }, 0, 2);
                runner.gameObject.AddComponent<PyMovementBinding>();
                runner.gameObject.AddComponent<PyJumpBinding>();
                partner.gameObject.AddComponent<PyMovementBinding>();
                var digest = new ulong[180];
                using (var reference = new CharacterTimeline(host, player, 60))
                {
                    for (int i = 0; i < digest.Length; i++)
                    {
                        Assert.IsTrue(reference.Seek(i));
                        digest[i] = host.Digest;
                    }
                }
                var clock = root.AddComponent<TlDirector>();
                clock.Play();
                double deadline = Time.realtimeSinceStartupAsDouble + 5;
                while (clock.Tick < 6 && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                Assert.IsNull(clock.BindingError);
                Assert.AreEqual(PlayState.Playing, player.state);
                Assert.IsTrue(host.Running);
                Assert.That(clock.Tick, Is.InRange(6, digest.Length - 1));
                Assert.AreEqual(clock.Tick + 1, host.Steps);
                Assert.AreEqual(digest[clock.Tick], host.Digest);
                Assert.Greater(runner.transform.position.x, 0f);
                Assert.Less(partner.transform.position.x, 0f);
                clock.Pause();
                long paused = host.Steps;
                ulong pose = host.Digest;
                yield return null;
                Assert.AreEqual(paused, host.Steps);
                Assert.AreEqual(pose, host.Digest);
                clock.Stop();
                Assert.IsFalse(host.Running);
                Assert.AreEqual(Vector3.zero, runner.transform.position);
                Assert.AreEqual(Vector3.forward * 2, partner.transform.position);
                player.timeUpdateMode = DirectorUpdateMode.Manual;
                clock.Play();
                player.time = 0;
                player.Evaluate();
                Assert.IsTrue(host.Running);
                Assert.AreEqual(digest[0], host.Digest);
                Assert.AreEqual(1, host.Steps);
                for (int i = 0; i < digest.Length; i++)
                {
                    player.time = i / 60d;
                    player.Evaluate();
                    Assert.AreEqual(i, clock.Tick);
                    Assert.AreEqual(i + 1, host.Steps);
                    Assert.AreEqual(digest[i], host.Digest, "Director tick " + i);
                    if (i == 30)
                    {
                        Assert.Greater(runner.transform.position.y, 0.4f);
                        Assert.IsTrue(partner.Grounded);
                    }
                }
                Assert.That(runner.transform.position.x, Is.InRange(2.8f, 3.01f));
                Assert.Less(partner.transform.position.x, -1);
                Assert.IsTrue(runner.Grounded);
                clock.Seek(3d / 60);
                Assert.AreEqual(digest[3], host.Digest);
                clock.Seek(179d / 60);
                Assert.AreEqual(digest[179], host.Digest);
                clock.Seek(179d / 60);
                Assert.AreEqual(180, host.Steps);
                var before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < digest.Length; i++) clock.Seek(i / 60d);
                long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
                Assert.AreEqual(0, bytes);
                Assert.AreEqual(digest[179], host.Digest);
                clock.Stop();
                Assert.IsFalse(host.Running);
                Assert.AreEqual(Vector3.zero, runner.transform.position);
                Assert.AreEqual(Vector3.forward * 2, partner.transform.position);
            }
            finally
            {
                player.playableAsset = null;
                Object.DestroyImmediate(timeline);
            }
        }

        [TestCase(37)]
        [TestCase(50)]
        [TestCase(60)]
        [TestCase(120)]
        public void AuthoredTracksDriveTwoBoundCharactersAcrossSilenceAndBackwardSeeks(int rate)
        {
            var first = Body(PhysicsRole.Character, Vector3.zero, new Vector3(1, 2, 1));
            var second = Body(PhysicsRole.Character, Vector3.forward * 2, new Vector3(1, 2, 1));
            Body(PhysicsRole.Static, Vector3.down * 0.5f, new Vector3(20, 1, 10));
            Body(PhysicsRole.Static, new Vector3(4, 4, 0), new Vector3(1, 8, 8));
            var director = root.AddComponent<PlayableDirector>();
            director.playOnAwake = false;
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            try
            {
                director.playableAsset = timeline;
                director.time = 0.25;
                var jump = new Py_Timeline_JumpClip_TlData();
                var run = new Py_Timeline_MovementClip_TlData { Right = 1 };
                Assert.AreEqual("Physics/Movement", run.MenuName);
                Assert.AreEqual("Physics/Jump", jump.MenuName);
                Assert.IsTrue(typeof(MovementClip).Assembly.IsDefined(typeof(TlMenuEntriesAttribute), false));
                Author(director, first, jump, 12d / rate, 2);
                var movement = Author(director, first, run, 0, 1);
                Author(director, second, new Py_Timeline_MovementClip_TlData { Right = -0.1f }, 0, 3);
                using (var timelinePlayer = new CharacterTimeline(host, director, (uint)rate))
                {
                    Assert.AreEqual(rate, timelinePlayer.Rate);
                    Assert.IsTrue(timelinePlayer.Seek(11));
                    Assert.IsTrue(first.Grounded);
                    Assert.IsTrue(timelinePlayer.Seek(12));
                    Assert.IsFalse(first.Grounded);
                    Assert.IsTrue(timelinePlayer.Seek(rate / 2));
                    Assert.Greater(first.transform.position.y, 0.4f);
                    Assert.IsTrue(second.Grounded);
                    Assert.IsTrue(timelinePlayer.Seek(rate * 3 - 1));
                    Assert.That(first.transform.position.x, Is.InRange(2.8f, 3.01f));
                    Assert.IsTrue(first.Grounded);
                    Assert.Less(second.transform.position.x, -2);
                    var endA = first.transform.position;
                    var endB = second.transform.position;
                    Assert.IsTrue(timelinePlayer.Seek(rate * 3 - 1));
                    Assert.AreEqual(rate * 3, host.Steps);
                    Assert.IsTrue(timelinePlayer.Seek(0));
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    bool active = true;
                    for (int tick = 1; tick < rate * 3; tick++) active &= timelinePlayer.Seek(tick);
                    long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
                    Assert.IsTrue(active);
                    Assert.AreEqual(0, bytes);
                    Assert.IsTrue(endA.Equals(first.transform.position));
                    Assert.IsTrue(endB.Equals(second.transform.position));
                    Assert.AreEqual(0.25, director.time);
                    director.SetGenericBinding(movement, second.gameObject);
                    Assert.IsFalse(timelinePlayer.Seek(0));
                    Assert.IsFalse(host.Running);
                }
                Assert.AreEqual(Vector3.zero, first.transform.position);
                Assert.AreEqual(Vector3.forward * 2, second.transform.position);
            }
            finally
            {
                director.playableAsset = null;
                Object.DestroyImmediate(timeline);
            }
        }

        [TestCase(37)]
        [TestCase(50)]
        [TestCase(60)]
        [TestCase(120)]
        public void AuthoredBodiesMatchManualLoadsPulsesOptionsAndPlatformChannels(int rate)
        {
            var origin = new Vector3(0, 2, 0);
            var block = Body(PhysicsRole.Dynamic, origin, Vector3.one);
            block.Mass = 2;
            Body(PhysicsRole.Static, new Vector3(0, -0.5f, 0), new Vector3(20, 1, 20));
            var platform = Body(PhysicsRole.Kinematic, Vector3.right * 15, Vector3.one);
            var director = root.AddComponent<PlayableDirector>();
            director.playOnAwake = false;
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            try
            {
                director.playableAsset = timeline;
                timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
                timeline.fixedDuration = 2;
                var load = Author(director, block, new Py_Timeline_ForceClip_TlData { Newtons = new Float3(3, 0, 0) }, 0, 1);
                Author(director, block, new Py_Timeline_TorqueClip_TlData { NewtonMetres = new Float3(0, 0.1f, 0) }, 0, 1);
                Author(director, block, new Py_Timeline_ImpulseClip_TlData { NewtonSeconds = new Float3(2, 0, 0) }, 2d / rate, 0.5);
                Author(director, block, new Py_Timeline_AngularImpulseClip_TlData { NewtonMetreSeconds = new Float3(0, 0, 0.2f) }, 2d / rate, 0.5);
                Author(director, block, new Py_Timeline_VelocityChangeClip_TlData { MetresPerSecond = new Float3(0, -8, 1) }, 2d / rate, 0.5);
                Author(director, block, new Py_Timeline_CollisionClip_TlData { Response = CollisionResponse.None }, 0, 1);
                Author(director, block, new Py_Timeline_GravityClip_TlData { Factor = 0.25f }, 0, 1);
                Author(director, block, new Py_Timeline_DampingClip_TlData { Linear = 0.4f, Angular = 0.6f }, 0, 1);
                Author(director, platform, new Py_Timeline_PlatformMoveClip_TlData { ToOffset = new Float3(2, 0, 0), Hold = true }, 0, 1);
                Author(director, platform, new Py_Timeline_PlatformRotateClip_TlData { ToDegrees = new Float3(0, 90, 0) }, 0, 1);
                int length = 2 * rate;
                var positions = new Vector3[length];
                var rotations = new Quaternion[length];
                using (var manual = host.StartManual((uint)rate))
                {
                    for (int tick = 0; tick < length; tick++)
                    {
                        PhysicsInput command = default;
                        if (tick < rate)
                        {
                            command.Load.Force = new Float3(3, 0, 0);
                            command.Load.Torque = new Float3(0, 0.1f, 0);
                            command.Options = new Options
                            {
                                Channels = BodyChannel.Response | BodyChannel.Gravity | BodyChannel.Damping,
                                Response = CollisionResponse.None, Gravity = 0.25f, Linear = 0.4f, Angular = 0.6f
                            };
                        }
                        if (tick == 2)
                        {
                            command.Forces.Impulse = new Float3(2, 0, 0);
                            command.Forces.AngularImpulse = new Float3(0, 0, 0.2f);
                            command.Forces.VelocityChange = new Float3(0, -8, 1);
                        }
                        Assert.IsTrue(manual.SetInput(block, command) && manual.Step());
                        positions[tick] = block.transform.position;
                        rotations[tick] = block.transform.rotation;
                    }
                }
                Assert.Less(positions[rate - 1].y, -1);
                using (var playback = new CharacterTimeline(host, director, (uint)rate))
                {
                    Assert.AreEqual(length, playback.Duration);
                    for (int tick = 0; tick < length; tick++)
                    {
                        Assert.IsTrue(playback.Seek(tick));
                        Assert.AreEqual(positions[tick], block.transform.position, "Position at " + tick);
                        Assert.AreEqual(rotations[tick], block.transform.rotation, "Rotation at " + tick);
                        if (tick == rate - 1)
                        {
                            Assert.AreEqual(Vector3.right * 17, platform.transform.position);
                            Assert.Less(Quaternion.Angle(Quaternion.Euler(0, 90, 0), platform.transform.rotation), 0.1f);
                        }
                    }
                    Assert.AreEqual(Vector3.right * 17, platform.transform.position);
                    Assert.AreEqual(Quaternion.identity, platform.transform.rotation);
                    Assert.IsTrue(playback.Seek(2) && playback.Seek(2));
                    Assert.AreEqual(positions[2], block.transform.position);
                    Assert.AreEqual(3, host.Steps);
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    bool active = true;
                    for (int tick = 0; tick < length; tick++) active &= playback.Seek(tick);
                    long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                    Assert.IsTrue(active);
                    Assert.AreEqual(0, allocated);
                    Assert.AreEqual(length, host.Steps);
                    Assert.AreEqual(positions[length - 1], block.transform.position);
                    Assert.AreEqual(rotations[length - 1], block.transform.rotation);
                    director.SetGenericBinding(load, platform.gameObject);
                    Assert.IsFalse(playback.Seek(0));
                }
                Assert.IsFalse(host.Running);
                Assert.AreEqual(origin, block.transform.position);
                Assert.AreEqual(Vector3.right * 15, platform.transform.position);
            }
            finally
            {
                director.playableAsset = null;
                Object.DestroyImmediate(timeline);
            }
        }

        [Test]
        public void SharingTracksUsesEachSceneBodysOwnShapeSlotsAndRetriesBlockedStanding()
        {
            var runner = Body(PhysicsRole.Character, Vector3.zero, new Vector3(1, 2, 1));
            var partner = Body(PhysicsRole.Character, Vector3.forward * 5, runner.Size);
            var low = new PhysicsPreset { Size = new V3(1, 1, 1) };
            runner.Presets = new[] { low };
            partner.Presets = new[] { new PhysicsPreset { Size = new V3(1, 1.55f, 1) } };
            Body(PhysicsRole.Static, Vector3.down * 0.5f, new Vector3(40, 1, 30));
            Body(PhysicsRole.Static, new Vector3(3, 1.75f, 2.5f), new Vector3(1, 1, 10));
            Body(PhysicsRole.Static, new Vector3(7, 1.75f, 2.5f), new Vector3(1, 1, 10));
            var director = root.AddComponent<PlayableDirector>();
            director.playOnAwake = false;
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            try
            {
                director.playableAsset = timeline;
                var move = Author(director, runner, new Py_Timeline_MovementClip_TlData { Right = 1 }, 0.1, 2);
                var shape = Author(director, runner, new Py_Timeline_ShapeClip_TlData { Preset = 1 }, 4d / 60, 24d / 60);
                float idleHeight;
                using (var pass = new CharacterTimeline(host, director, 60))
                {
                    low.Size = new V3(1, 2, 1);
                    Assert.IsTrue(pass.Seek(27));
                    Assert.That(runner.transform.position.x, Is.InRange(2.5f, 3.5f));
                    Assert.IsTrue(pass.Seek(120));
                    Assert.That(runner.transform.position.x, Is.InRange(5.8f, 6.01f));
                    Assert.AreEqual(0, partner.transform.position.x);
                    Assert.AreEqual(5, partner.transform.position.z);
                    idleHeight = partner.transform.position.y;
                    Assert.That(idleHeight, Is.EqualTo(0.01f).Within(0.001f));
                    var stopped = runner.transform.position;
                    Assert.IsTrue(pass.Seek(0) && pass.Seek(120));
                    Assert.AreEqual(stopped, runner.transform.position);
                    director.SetGenericBinding(shape, partner.gameObject);
                    Assert.IsFalse(pass.Seek(120));
                }
                Assert.AreEqual(Vector3.zero, runner.transform.position);
                director.SetGenericBinding(move, partner.gameObject);
                using (var pass = new CharacterTimeline(host, director, 60))
                {
                    Assert.IsTrue(pass.Seek(120));
                    var position = partner.transform.position;
                    var size = partner.Presets[0].Size;
                    float radius = size.x * 0.5f;
                    var cap = new Vector2(position.x, position.y + size.y - radius);
                    var nearCorner = new Vector2(2.5f, 1.25f);
                    Assert.Less(cap.x, nearCorner.x);
                    Assert.That(Vector2.Distance(cap, nearCorner) - radius, Is.EqualTo(0.01f).Within(0.001f),
                        "The upper cap stops one collision offset from the underside of the first gate.");
                    Assert.IsTrue(pass.Seek(0) && pass.Seek(120));
                    Assert.AreEqual(position, partner.transform.position);
                    Assert.AreEqual(Vector3.up * idleHeight, runner.transform.position,
                        "Both idle actors settle against the same ground without receiving the movement track.");
                }
                Assert.AreEqual(Vector3.zero, runner.transform.position);
                Assert.AreEqual(Vector3.forward * 5, partner.transform.position);
            }
            finally
            {
                director.playableAsset = null;
                Object.DestroyImmediate(timeline);
            }
        }

        [Test]
        public void BoxChannelsSelectLocalSlotsAndRestoreOnEmptyTicks()
        {
            Body(PhysicsRole.Static, Vector3.down * 0.5f, new Vector3(40, 1, 20));
            var tall = Body(PhysicsRole.Dynamic, Vector3.up * 1.01f, Vector3.one);
            var filtered = Body(PhysicsRole.Dynamic, Vector3.up * 3 + Vector3.left * 4, Vector3.one);
            var ghost = Body(PhysicsRole.Dynamic, Vector3.up * 3 + Vector3.right * 4, Vector3.one);
            var surface = Py.Material.Default;
            surface.Response = CollisionResponse.None;
            tall.Presets = new[] { new PhysicsPreset { Size = new V3(1, 2, 1), Surface = surface, Layers = Filter.Zero } };
            filtered.Presets = new[] { new PhysicsPreset { Layers = Filter.Zero } };
            ghost.Presets = new[] { new PhysicsPreset { Surface = surface } };
            var director = root.AddComponent<PlayableDirector>();
            director.playOnAwake = false;
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            try
            {
                director.playableAsset = timeline;
                timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
                timeline.fixedDuration = 2;
                Author(director, tall, new Py_Timeline_ColliderClip_TlData { Preset = 1 }, 0, 1);
                Author(director, tall, new Py_Timeline_SurfaceClip_TlData { Preset = 0 }, 0, 1);
                Author(director, tall, new Py_Timeline_LayersClip_TlData { Preset = 0 }, 0, 1);
                Author(director, filtered, new Py_Timeline_LayersClip_TlData { Preset = 1 }, 0, 1);
                Author(director, ghost, new Py_Timeline_SurfaceClip_TlData { Preset = 1 }, 0, 1);
                using var pass = new CharacterTimeline(host, director, 60);
                Assert.IsTrue(pass.Seek(59));
                Assert.That(tall.transform.position.y, Is.InRange(0.95f, 1.05f));
                Assert.Less(filtered.transform.position.y, -1);
                Assert.Less(ghost.transform.position.y, -1);
                Assert.IsTrue(pass.Seek(119));
                Assert.That(tall.transform.position.y, Is.InRange(0.45f, 0.55f));
                var final = tall.transform.position;
                Assert.IsTrue(pass.Seek(10) && pass.Seek(119));
                Assert.AreEqual(final, tall.transform.position);
            }
            finally
            {
                director.playableAsset = null;
                Object.DestroyImmediate(timeline);
            }
        }

        [Test]
        public void SceneBodyRowsRoundTripSizeResponseAndBothLayerMasks()
        {
            var surface = Py.Material.Default;
            surface.Friction = 0.8f;
            surface.Response = CollisionResponse.None;
            var original = new PhysicsPreset { Size = new V3(2, 3, 4), Surface = surface, Layers = new Filter(0x80000000, 17, -2) };
            var copy = JsonUtility.FromJson<PhysicsPreset>(JsonUtility.ToJson(original));
            Assert.AreEqual(original.Size, copy.Size);
            Assert.AreEqual(original.Surface, copy.Surface);
            Assert.AreEqual(original.Layers, copy.Layers);
        }

        [Test]
        public void WrongRolesAndMissingPresetTablesFailBeforeTheFirstStep()
        {
            var box = Body(PhysicsRole.Dynamic, Vector3.up * 2, Vector3.one);
            var lift = Body(PhysicsRole.Kinematic, Vector3.right * 5, Vector3.one);
            var floor = Body(PhysicsRole.Static, Vector3.down, Vector3.one);
            var director = root.AddComponent<PlayableDirector>();
            director.playOnAwake = false;
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            try
            {
                director.playableAsset = timeline;
                Reject(box, new Py_Timeline_PlatformMoveClip_TlData());
                Reject(lift, new Py_Timeline_ImpulseClip_TlData());
                Reject(floor, new Py_Timeline_DampingClip_TlData());
                Reject(box, new Py_Timeline_ColliderClip_TlData { Preset = 1 });
                Reject(box, new Py_Timeline_ShapeClip_TlData { Preset = -1 });
                var runner = Body(PhysicsRole.Character, Vector3.left * 5, new Vector3(1, 2, 1));
                runner.Presets = new[] { new PhysicsPreset() };
                Reject(runner, new Py_Timeline_ColliderClip_TlData { Preset = 1 });
                Reject(runner, new Py_Timeline_SurfaceClip_TlData { Preset = 1 });
                Reject(runner, new Py_Timeline_LayersClip_TlData { Preset = 1 });
                Reject(runner, new Py_Timeline_ShapeClip_TlData { Preset = 2 });
                Reject(box, new Py_Timeline_ShapeClip_TlData { Preset = 1 });
                Reject(box, new Py_Timeline_SurfaceClip_TlData { Preset = 1 });
                Reject(box, new Py_Timeline_LayersClip_TlData { Preset = 1 });
                using var replacement = host.StartManual(50);
                Assert.IsTrue(replacement.Step());

                void Reject(PySceneBody actor, TlClipData clip)
                {
                    var track = Author(director, actor, clip, 0, 1);
                    var error = Assert.Throws<ArgumentException>(() => new CharacterTimeline(host, director, 50));
                    StringAssert.Contains(clip.MenuName, error.Message);
                    Assert.IsFalse(host.Running);
                    timeline.DeleteTrack(track);
                }
            }
            finally
            {
                director.playableAsset = null;
                Object.DestroyImmediate(timeline);
            }
        }

        [Test]
        public void AuthoredCharactersRejectForeignTargetsDuplicateInputsAndUnsupportedClipsBeforeOwnership()
        {
            var body = Body(PhysicsRole.Character, Vector3.zero, new Vector3(1, 2, 1));
            var foreign = Body(PhysicsRole.Character, Vector3.right * 10, new Vector3(1, 2, 1));
            foreign.transform.SetParent(null);
            var director = root.AddComponent<PlayableDirector>();
            director.playOnAwake = false;
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            try
            {
                director.playableAsset = timeline;
                var track = Author(director, foreign, new Py_Timeline_MovementClip_TlData { Right = 1 }, 0, 1);
                Assert.Throws<ArgumentException>(() => new CharacterTimeline(host, director, 50));
                Assert.IsFalse(host.Running);
                director.SetGenericBinding(track, body.gameObject);
                var duplicate = Author(director, body, new Py_Timeline_MovementClip_TlData { Forward = 1 }, 0, 1);
                Assert.Throws<ArgumentException>(() => new CharacterTimeline(host, director, 50));
                Assert.IsFalse(host.Running);
                timeline.DeleteTrack(duplicate);
                var force = Author(director, body, new Py_Timeline_ForceClip_TlData(), 0, 1);
                var error = Assert.Throws<ArgumentException>(() => new CharacterTimeline(host, director, 50));
                StringAssert.Contains("Physics/Force", error.Message);
                Assert.IsFalse(host.Running);
                timeline.DeleteTrack(force);
                using (var playback = new CharacterTimeline(host, director, 50))
                {
                    Assert.IsTrue(playback.Seek(5));
                    Object.DestroyImmediate(body.gameObject);
                    Assert.IsFalse(playback.Seek(6));
                }
                Assert.IsFalse(host.Running);
            }
            finally
            {
                director.playableAsset = null;
                Object.DestroyImmediate(timeline);
                Object.DestroyImmediate(foreign.gameObject);
            }
        }

        [Test]
        public void MutingOrLosingAnActorEndsTheReadBeforeAReusedBindingCanMove()
        {
            var first = Body(PhysicsRole.Character, Vector3.zero, new Vector3(1, 2, 1));
            var other = Body(PhysicsRole.Character, Vector3.forward * 2, new Vector3(1, 2, 1));
            Body(PhysicsRole.Static, Vector3.down * 0.5f, new Vector3(20, 1, 10));
            var director = root.AddComponent<PlayableDirector>();
            director.playOnAwake = false;
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            try
            {
                director.playableAsset = timeline;
                var track = Author(director, first, new Py_Timeline_MovementClip_TlData { Right = 1 }, 0, 1);
                var muted = Author(director, other, new Py_Timeline_MovementClip_TlData { Right = 1 }, 0, 1);
                muted.muted = true;
                using (var run = new CharacterTimeline(host, director, 60))
                {
                    Assert.IsTrue(run.Seek(24));
                    Assert.Greater(first.transform.position.x, 1);
                    Assert.AreEqual(0, other.transform.position.x);
                    track.muted = true;
                    Assert.IsFalse(run.Seek(25));
                    Assert.AreEqual(Vector3.zero, first.transform.position);
                }
                track.muted = false;
                var old = new CharacterTimeline(host, director, 60);
                Assert.IsTrue(old.Seek(12));
                director.ClearGenericBinding(track);
                Assert.IsFalse(old.Seek(13));
                Assert.IsFalse(host.Running);
                Assert.AreEqual(Vector3.zero, first.transform.position);
                director.SetGenericBinding(track, other.gameObject);
                using (var replacement = new CharacterTimeline(host, director, 60))
                {
                    Assert.IsFalse(old.Seek(14));
                    old.Dispose();
                    Assert.IsTrue(replacement.Seek(24));
                    Assert.AreEqual(0, first.transform.position.x);
                    Assert.Greater(other.transform.position.x, 1);
                    Object.DestroyImmediate(other.gameObject);
                    Assert.IsFalse(replacement.Seek(25));
                }
                Assert.IsFalse(host.Running);
            }
            finally
            {
                director.playableAsset = null;
                Object.DestroyImmediate(timeline);
            }
        }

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


        [TestCase(PhysicsRole.Character, PhysicsRole.Static)]
        [TestCase(PhysicsRole.Character, PhysicsRole.Dynamic)]
        [TestCase(PhysicsRole.Character, PhysicsRole.Kinematic)]
        [TestCase(PhysicsRole.Static, PhysicsRole.Character)]
        [TestCase(PhysicsRole.Static, PhysicsRole.Dynamic)]
        [TestCase(PhysicsRole.Static, PhysicsRole.Kinematic)]
        [TestCase(PhysicsRole.Dynamic, PhysicsRole.Character)]
        [TestCase(PhysicsRole.Dynamic, PhysicsRole.Static)]
        [TestCase(PhysicsRole.Dynamic, PhysicsRole.Kinematic)]
        [TestCase(PhysicsRole.Kinematic, PhysicsRole.Character)]
        [TestCase(PhysicsRole.Kinematic, PhysicsRole.Static)]
        [TestCase(PhysicsRole.Kinematic, PhysicsRole.Dynamic)]
        public void OrdinaryRoleChangeRetiresTheManualOwnerAndRequiresAFreshRole(
            PhysicsRole before, PhysicsRole after)
        {
            long live = PyMemory.Live;
            var origin = Vector3.up * 5;
            var actor = Body(before, origin, new Vector3(1, 2, 1));
            var neighborRoot = new GameObject("Independent", typeof(PySceneWorld));
            bool retired = false, restored = false;
            try
            {
                var neighbor = neighborRoot.GetComponent<PySceneWorld>();
                var other = new GameObject("Other");
                other.transform.SetParent(neighborRoot.transform, false);
                other.transform.position = origin + Vector3.right * 5;
                var neighborBody = other.AddComponent<PySceneBody>();
                neighborBody.Role = PhysicsRole.Dynamic;
                neighborBody.Size = new Vector3(1, 2, 1);
                using var control = neighbor.StartManual(60);
                using var original = host.StartManual(60);
                Assert.IsTrue(original.Step());
                Assert.IsTrue(control.Step());
                Assert.AreEqual(before, actor.BoundRole);
                var digest = neighbor.Digest;
                long tick = neighbor.Steps;

                actor.Role = after;
                retired = !original.Step() && !original.Active && !host.Running;
                restored = actor.transform.position == origin;
                Assert.IsTrue(control.Active);
                Assert.AreEqual(digest, neighbor.Digest);
                Assert.AreEqual(tick, neighbor.Steps);

                original.Dispose();
                Assert.AreEqual(origin, actor.transform.position);
                using (var replacement = host.StartManual(60))
                {
                    Assert.AreEqual(after, actor.BoundRole);
                    Assert.IsFalse(original.SetInput(actor, default));
                    Assert.IsFalse(original.Rewind());
                    Assert.IsFalse(original.Step());
                    Assert.IsTrue(replacement.Step());
                    if (after == PhysicsRole.Dynamic || after == PhysicsRole.Character)
                        Assert.Less(actor.transform.position.y, origin.y);
                    else
                        Assert.AreEqual(origin, actor.transform.position);
                    Assert.AreEqual(tick, neighbor.Steps);
                    Assert.AreEqual(digest, neighbor.Digest);
                    Assert.IsTrue(control.Step());
                }
                Assert.AreEqual(origin, actor.transform.position);
            }
            finally { Object.DestroyImmediate(neighborRoot); }
            Assert.AreEqual(live, PyMemory.Live);
            Assert.IsTrue(retired && restored,
                $"Ordinary role {before} -> {after}: old session retired={retired}, authored pose restored={restored}.");
        }

        [Test]
        public void DirectorAndCharacterReaderRetireAnOrdinaryBodyAfterItsRoleChanges()
        {
            long live = PyMemory.Live;
            var origin = Vector3.up * 3;
            var body = Body(PhysicsRole.Dynamic, origin, Vector3.one);
            var player = root.AddComponent<PlayableDirector>();
            player.playOnAwake = false;
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            try
            {
                player.playableAsset = timeline;
                Author(player, body, new Py_Timeline_ImpulseClip_TlData { NewtonSeconds = new Float3(2, 0, 0) }, 0, 1);
                body.gameObject.AddComponent<PyImpulseBinding>();
                using (var reader = new CharacterTimeline(host, player, 60))
                {
                    Assert.IsTrue(reader.Seek(15));
                    Assert.Greater(body.transform.position.x, 0);
                    body.Role = PhysicsRole.Static;
                    Assert.IsFalse(reader.Seek(16));
                    Assert.IsFalse(host.Running);
                    Assert.AreEqual(origin, body.transform.position);
                }
                body.Role = PhysicsRole.Dynamic;

                var clock = root.AddComponent<TlDirector>();
                clock.Seek(0.25);
                Assert.IsNull(clock.BindingError);
                Assert.IsTrue(host.Running);
                Assert.Greater(body.transform.position.x, 0);
                body.Role = PhysicsRole.Static;
                clock.Seek(0.5);
                bool retired = !host.Running;
                bool restored = body.transform.position == origin;
                clock.Stop();
                using (var replacement = host.StartManual(60))
                {
                    Assert.AreEqual(PhysicsRole.Static, body.BoundRole);
                    Assert.IsTrue(replacement.Step());
                    Assert.AreEqual(origin, body.transform.position);
                }
                Assert.AreEqual(live, PyMemory.Live);
                Assert.IsTrue(retired && restored,
                    $"Ordinary director role changed: old session retired={retired}, authored pose restored={restored}.");
            }
            finally
            {
                player.playableAsset = null;
                Object.DestroyImmediate(timeline);
            }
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

        [Test]
        public void PublicCastRayAndDigestWorkOnPySceneWorld()
        {
            var floor = Body(PhysicsRole.Static, Vector3.down * 0.5f, new Vector3(20, 1, 20));
            var wall = Body(PhysicsRole.Static, new Vector3(3, 1, 0), new Vector3(1, 2, 1));
            Assert.AreEqual(0UL, host.Digest);
            Assert.IsFalse(host.CastRay(new Ray(Vector3.up * 5, Vector3.down), 10f, Filter.Default, out _, out _));

            host.Load(60);
            Assert.AreEqual(2, host.BodyCount);
            Assert.AreSame(floor, host.BodyAt(0));
            Assert.AreSame(wall, host.BodyAt(1));
            Assert.AreNotEqual(0UL, host.Digest);

            Assert.IsTrue(host.CastRay(new Ray(new Vector3(0, 5, 0), Vector3.down), 10f, Filter.Default, out var floorHit, out var floorBody));
            Assert.AreSame(floor, floorBody);
            Assert.That(floorHit.Position.y, Is.EqualTo(0f).Within(0.01f));

            Assert.IsTrue(host.CastRay(new Ray(new Vector3(0, 1, 0), Vector3.right), 10f, Filter.Default, out var wallHit, out var wallBody));
            Assert.AreSame(wall, wallBody);
            Assert.That(wallHit.Position.x, Is.EqualTo(2.5f).Within(0.01f));
        }

        [Test]
        public void SceneContactCueReceivesSolidCollisionSignalsAndDrainsCleanly()
        {
            Body(PhysicsRole.Static, Vector3.down * 0.5f, new Vector3(20, 1, 20));
            var ball = Body(PhysicsRole.Dynamic, new Vector3(0, 0.55f, 0), Vector3.one);
            var cue = ball.gameObject.AddComponent<PySceneContactCue>();
            cue.Rules = new[]
            {
                new PySceneContactRule
                {
                    Action = PyContactAction.Signal,
                    SignalId = 42,
                    When = PyContactMoment.Enter,
                    Contacts = PyContactType.Collision
                }
            };

            var observed = new List<ContactSignal>();
            cue.OnSignal.AddListener(observed.Add);

            host.Load(60);
            for (int tick = 0; tick < 30; tick++) host.Advance(tick);

            Assert.GreaterOrEqual(observed.Count, 1);
            Assert.AreEqual(42, observed[0].Id);
            Assert.AreEqual(PyContactType.Collision, observed[0].Type);
            Assert.AreEqual(PyContactMoment.Enter, observed[0].When);

            var drained = new List<ContactSignal>();
            Assert.AreEqual(observed.Count, cue.DrainSignals(drained));
            Assert.AreEqual(0, cue.PendingSignalCount);
        }
    }
}
