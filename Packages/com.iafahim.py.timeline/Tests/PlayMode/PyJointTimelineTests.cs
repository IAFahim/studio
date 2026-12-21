using System;
using NUnit.Framework;
using Py.Unity;
using Tl;
using UnityEngine;
using global::Unity.Entities;
using global::Unity.Mathematics;
using global::Unity.Transforms;
using EcsWorld = global::Unity.Entities.World;
using Object = UnityEngine.Object;

namespace Py.Timeline
{
    public sealed unsafe class PyJointTimelineTests
    {
        static TlFrame<T> FrameOf<T>(T clip, FrameFlags flags = 0) where T : unmanaged =>
            new TlFrame<T>(new Frame<TlNoSettings<T>, T>(default, clip, 2, 4, 2, 0, flags));

        static JointCommand Motor(float speed) =>
            JointMotorTrack.Evaluate(FrameOf(new JointMotorClip { Speed = speed, MaxEffort = 100 }));

        static JointCommand Target(float position) =>
            JointServoTrack.Evaluate(FrameOf(new JointServoClip { Target = position, Stiffness = 180, Damping = 8, MaxEffort = 100 }));

        static JointCommand Limits(float low, float high) =>
            JointLimitsTrack.Evaluate(FrameOf(new JointLimitsClip { Minimum = low, Maximum = high }));

        [Test]
        public void MotorAndServoShareOneDriveChannelWhileLimitsRestoreIndependently()
        {
            var joint = Joint.Hinge(6, Pose.Identity, 12, Pose.Identity, -1, 1);
            joint.EnableMotor = 1;
            joint.MotorSpeed = 0.75f;
            joint.MaxMotorTorque = 3;
            joint.MotorImpulse = 4;
            joint.LowerImpulse = 0.5f;
            joint.LinearImpulse = V3.Up;
            joint.BreakImpulse = 10;
            var state = new JointTimelineState();
            var command = JointMotorTrack.Evaluate(FrameOf(new JointMotorClip
            {
                Speed = 360, MaxEffort = 100, UseCurve = true, Strength = TlCurve.Constant(0.25f)
            }));
            JointTimelineKind.Combine(ref command, Limits(45, -30));
            JointTimelineKind.Apply(command, ref state);
            Assert.IsTrue(state.Apply(ref joint));
            Assert.AreEqual(M.Pi / 2, joint.MotorSpeed, 1e-6f);
            Assert.AreEqual(-M.Pi / 6, joint.LowerAngle, 1e-6f);
            Assert.AreEqual(M.Pi / 4, joint.UpperAngle, 1e-6f);
            Assert.AreEqual(0, joint.MotorImpulse);
            Assert.AreEqual(0, joint.LowerImpulse);
            joint.MotorImpulse = 3;
            Assert.IsFalse(state.Apply(ref joint));
            Assert.AreEqual(3, joint.MotorImpulse);
            JointTimelineKind.Apply(Target(30), ref state);
            state.Apply(ref joint);
            Assert.AreEqual(0, joint.MotorImpulse);
            Assert.AreEqual(0, joint.EnableMotor);
            Assert.AreEqual(1, joint.EnableDrive);
            Assert.AreEqual(M.Pi / 6, joint.Drive.TargetPosition, 1e-6f);
            Assert.AreEqual(-1, joint.LowerAngle);
            Assert.AreEqual(1, joint.UpperAngle);
            joint.LowerAngle = -0.8f;
            joint.AxialImpulse = 4;
            JointTimelineKind.Idle(ref state);
            state.Apply(ref joint);
            Assert.AreEqual(0, joint.AxialImpulse);
            Assert.AreEqual(1, joint.EnableMotor);
            Assert.AreEqual(0, joint.EnableDrive);
            Assert.AreEqual(0.75f, joint.MotorSpeed);
            Assert.AreEqual(3, joint.MaxMotorTorque);
            Assert.AreEqual(-0.8f, joint.LowerAngle);
            Assert.AreEqual(6, joint.BodyA);
            Assert.AreEqual(12, joint.BodyB);
            Assert.AreEqual(V3.Up, joint.LinearImpulse);
            Assert.AreEqual(10, joint.BreakImpulse);
        }

        [Test]
        public void UnsupportedOrNonfiniteCommandsCannotChangeConstraintsOrRepairBreaks()
        {
            var state = new JointTimelineState();
            var joint = Joint.Fixed(3, Pose.Identity, 8, Pose.Identity);
            var command = Motor(45);
            JointTimelineKind.Combine(ref command, Limits(-45, 45));
            JointTimelineKind.Apply(command, ref state);
            Assert.IsFalse(state.Apply(ref joint));
            joint = Joint.Hinge(3, Pose.Identity, 8, Pose.Identity);
            command = Target(float.NaN);
            JointTimelineKind.Combine(ref command, Limits(0, float.PositiveInfinity));
            JointTimelineKind.Apply(command, ref state);
            Assert.IsFalse(state.Apply(ref joint));
            Assert.AreEqual(0, joint.EnableDrive);
            Assert.AreEqual(0, joint.EnableLimit);
            var toggle = JointEnabledTrack.Evaluate(FrameOf(new JointEnabledClip { Enabled = true, Hold = true }));
            JointTimelineKind.Apply(toggle, ref state);
            state.Apply(ref joint);
            joint.Broken = 1;
            joint.Enabled = 0;
            Assert.IsFalse(state.Apply(ref joint));
            JointTimelineKind.Apply(JointResetTrack.Fire(FrameOf(new JointResetClip())), ref state);
            state.Apply(ref joint);
            Assert.AreEqual(1, joint.Broken);
            Assert.AreEqual(0, joint.Enabled);
        }

        [Test]
        public void RopeLengthsClampAtZeroAndReturnToTheOriginalRange()
        {
            var joint = Joint.Rope(0, default, 1, default, 3);
            joint.AxialImpulse = 1;
            var state = new JointTimelineState();
            JointTimelineKind.Apply(Limits(1.5f, -2), ref state);
            state.Apply(ref joint);
            Assert.AreEqual(0, joint.MinDistance);
            Assert.AreEqual(1.5f, joint.MaxDistance);
            Assert.AreEqual(0, joint.AxialImpulse);
            JointTimelineKind.Idle(ref state);
            state.Apply(ref joint);
            Assert.AreEqual(3, joint.MaxDistance);
        }

        sealed class Rig : IDisposable
        {
            readonly EcsWorld ecs = new EcsWorld("Py joint clips");
            readonly SystemHandle[] systems;
            readonly Entity driven;
            PyWorld world = PyWorld.Create(16, 2);
            int ticks;
            EntityManager Entities => ecs.EntityManager;
            int Id => Entities.GetComponentData<PyBody>(driven).Id;
            public PyJoint Link => Entities.GetComponentData<PyJoint>(driven);
            public Pose PoseOfBody => world.Value->BodyRef(Id).Pose;
            public Motion Velocity => world.Value->MotionRef(Id);
            public bool Sleeping => (world.Value->BodyRef(Id).Flags & BodyFlags.Sleeping) != 0;
            public void Launch() => world.Value->MotionRef(Id).Linear = V3.Up * 3;

            public Rig(PyJointKind kind)
            {
                world.Value->Gravity = V3.Zero;
                Entities.AddComponentData(Entities.CreateEntity(), world);
                var anchor = Body(false);
                driven = Body(true);
                var source = new GameObject("Joint");
                try
                {
                    var settings = source.AddComponent<PyJointAuthoring>();
                    settings.Kind = kind;
                    settings.Order = 7;
                    settings.AxisA = settings.AxisB = Vector3.right;
                    Entities.AddComponentData(driven, settings.ToDefinition(anchor, driven, Vector3.one, Vector3.one));
                }
                finally { Object.DestroyImmediate(source); }
                Entities.AddComponentData(driven, new JointTimelineState());
                systems = new[]
                {
                    ecs.CreateSystem<PyBodySpawnSystem>(),
                    ecs.CreateSystem<PyJointTimelineSystem>(),
                    ecs.CreateSystem<PyStepSystem>()
                };
            }

            Entity Body(bool dynamic)
            {
                var entity = Entities.CreateEntity();
                if (dynamic) Entities.AddComponentData(entity, LocalTransform.FromPositionRotation(float3.zero, quaternion.identity));
                Entities.AddComponentData(entity, new PyBodyDefinition
                {
                    Mode = dynamic ? PyBodyMode.Dynamic : PyBodyMode.Static,
                    Shape = PyShapeKind.Sphere,
                    Size = new V3(0.5f, 0, 0),
                    Pose = Pose.Identity,
                    Filter = Filter.Zero,
                    Material = Material.Default,
                    Mass = 1
                });
                return entity;
            }

            public void Run(int count, JointCommand command = default)
            {
                for (int i = 0; i < count; i++)
                {
                    var state = Entities.GetComponentData<JointTimelineState>(driven);
                    JointTimelineKind.Apply(command, ref state);
                    Entities.SetComponentData(driven, state);
                    ecs.SetTime(new global::Unity.Core.TimeData(++ticks / 60d, 1f / 60f));
                    foreach (var system in systems) system.Update(ecs.Unmanaged);
                    Entities.CompleteAllTrackedJobs();
                }
                Assert.AreEqual(0, world.Value->Joints.Length);
            }

            public void Dispose()
            {
                ecs.Dispose();
                world.Dispose();
            }
        }

        [TestCase(PyJointKind.Hinge)]
        [TestCase(PyJointKind.Prismatic)]
        public void SleepingBodyWakesDrivesAgainstAStopThenTracksAServo(PyJointKind kind)
        {
            using var rig = new Rig(kind);
            bool hinge = kind == PyJointKind.Hinge;
            rig.Run(91);
            Assert.IsTrue(rig.Sleeping);
            var speed = Motor(hinge ? 180 : 2);
            rig.Run(5, speed);
            Assert.IsFalse(rig.Sleeping);
            Assert.AreEqual(hinge ? M.Pi : 2f, hinge ? rig.Velocity.Angular.x : rig.Velocity.Linear.x, 0.02f);
            JointTimelineKind.Combine(ref speed, hinge ? Limits(-20, 30) : Limits(0, 0.7f));
            rig.Run(75, speed);
            float Position() => hinge ? Joint.SwingTwist(Q.Identity, rig.PoseOfBody.rot).x : rig.PoseOfBody.pos.x;
            Assert.AreEqual(hinge ? M.Pi / 6 : 0.7f, Position(), 0.02f);
            rig.Run(135, Target(hinge ? -45f : -1.5f));
            Assert.AreEqual(hinge ? -M.Pi / 4 : -1.5f, Position(), 0.02f);
            Assert.AreEqual(0, rig.Link.Constraint.EnableLimit);
            Assert.AreEqual(1, rig.Link.Constraint.EnableDrive);
            rig.Run(1);
            Assert.AreEqual(0, rig.Link.Constraint.EnableDrive);
            Assert.AreEqual(7, rig.Link.Order);
        }

        [Test]
        public void HeldReleaseLetsTheBodyMoveFreelyUntilResetReattachesIt()
        {
            using var rig = new Rig(PyJointKind.Fixed);
            var release = JointEnabledTrack.Evaluate(FrameOf(new JointEnabledClip { Enabled = false, Hold = true }));
            rig.Run(1);
            rig.Run(1, release);
            rig.Launch();
            rig.Run(12);
            Assert.Greater(rig.PoseOfBody.pos.y, 0.5f);
            rig.Run(1, JointResetTrack.Fire(FrameOf(new JointResetClip(), FrameFlags.Reverse)));
            Assert.AreEqual(0, rig.Link.Constraint.Enabled);
            rig.Run(1, JointResetTrack.Fire(FrameOf(new JointResetClip())));
            Assert.AreEqual(1, rig.Link.Constraint.Enabled);
            rig.Run(95);
            Assert.AreEqual(0, rig.PoseOfBody.pos.y, 0.002f);
        }
    }
}
