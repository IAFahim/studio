using NUnit.Framework;
using Py.Unity;
using Tl;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using EcsWorld = global::Unity.Entities.World;
using ClipVector = Tl.Mathematics.float3;
using Object = UnityEngine.Object;
using ScriptableObject = UnityEngine.ScriptableObject;

namespace Py.Timeline
{
    public sealed unsafe class PyTimelineMotionTests
    {
        static TlFrame<T> FrameOf<T>(T clip, ushort tick, ushort length, FrameFlags flags = 0) where T : unmanaged =>
            new TlFrame<T>(new Frame<TlNoSettings<T>, T>(default, clip, tick, length, tick, 0, flags));

        static void Near(V3 expected, V3 actual, float epsilon = 0.0001f) =>
            Assert.LessOrEqual(M.Length(expected - actual), epsilon);

        [Test]
        public void EndpointsEasingAndReverseUseTheSameAbsoluteSample()
        {
            var clip = new PlatformMoveClip { FromOffset = new ClipVector(2, 4, 0), ToOffset = new ClipVector(8, 0, -2) };
            Assert.AreEqual(2f, PlatformMoveTrack.Evaluate(FrameOf(clip, 0, 5)).Offset.x);
            Assert.AreEqual(5f, PlatformMoveTrack.Evaluate(FrameOf(clip, 2, 5, FrameFlags.Reverse)).Offset.x);
            Assert.AreEqual(8f, PlatformMoveTrack.Evaluate(FrameOf(clip, 4, 5)).Offset.x);
            Assert.AreEqual(8f, PlatformMoveTrack.Evaluate(FrameOf(clip, 0, 1)).Offset.x);
            clip.UseCurve = true;
            clip.Ease = TlCurve.Constant(0.25f);
            var eased = PlatformMoveTrack.Evaluate(FrameOf(clip, 2, 5));
            Assert.AreEqual(3.5f, eased.Offset.x);
            Assert.AreEqual(3f, eased.Offset.y);
            Assert.AreEqual(-0.5f, eased.Offset.z);
            var spin = new PlatformRotateClip { ToDegrees = new ClipVector(0, 720, 0), UseCurve = true, Ease = clip.Ease };
            var state = default(PlatformMotionState);
            PlatformMotionKind.Apply(PlatformRotateTrack.Evaluate(FrameOf(spin, 2, 5)), ref state);
            var target = Pose.Identity;
            state.Apply(Pose.Identity, ref target);
            Near(-V3.Forward, target.rot * V3.Forward);
        }

        [Test]
        public void OverlapHoldAndRestoreAreIndependentAndDoNotAccumulate()
        {
            var authored = new Pose(M.AxisAngle(V3.Up, 0.5f), new V3(10, 3, -5));
            var target = authored;
            var move = new PlatformMoveClip { ToOffset = new ClipVector(4, -1, 2), Hold = true };
            var spin = new PlatformRotateClip { ToDegrees = new ClipVector(30, 60, 90) };
            var total = PlatformMoveTrack.Evaluate(FrameOf(move, 2, 3));
            PlatformMotionKind.Combine(ref total, PlatformRotateTrack.Evaluate(FrameOf(spin, 2, 3)));
            var state = default(PlatformMotionState);
            PlatformMotionKind.Apply(total, ref state);
            Assert.IsTrue(state.Apply(authored, ref target));
            var expected = authored.rot * M.AxisAngle(V3.Up, M.Pi / 3f) * M.AxisAngle(V3.Right, M.Pi / 6f) * M.AxisAngle(V3.Forward, M.Pi / 2f);
            Near(expected * V3.Up, target.rot * V3.Up);
            Near(expected * V3.Forward, target.rot * V3.Forward);
            var first = target;
            PlatformMotionKind.Apply(total, ref state);
            state.Apply(authored, ref target);
            Assert.AreEqual(first.pos, target.pos);
            Assert.AreEqual(first.rot, target.rot);
            PlatformMotionKind.Idle(ref state);
            PlatformMotionKind.Idle(ref state);
            state.Apply(authored, ref target);
            Assert.AreEqual(authored.rot, target.rot);
            Near(new V3(14, 2, -3), target.pos);
            target.rot = Q.Identity;
            state.Apply(authored, ref target);
            Assert.AreEqual(Q.Identity, target.rot);
            var later = new PlatformMoveClip { ToOffset = new ClipVector(0, 2, 0) };
            PlatformMotionKind.Combine(ref total, PlatformMoveTrack.Evaluate(FrameOf(later, 1, 2)));
            PlatformMotionKind.Apply(total, ref state);
            state.Apply(authored, ref target);
            Near(new V3(10, 5, -5), target.pos);
            PlatformMotionKind.Apply(PlatformRotateTrack.Evaluate(FrameOf(spin, 1, 3)), ref state);
            state.Apply(authored, ref target);
            Assert.AreEqual(authored.pos, target.pos);
            PlatformMotionKind.Idle(ref state);
            state.Apply(authored, ref target);
            Assert.AreEqual(authored.rot, target.rot);
            Assert.IsFalse(state.Apply(authored, ref target));
        }

        [TestCase(PyBodyMode.Dynamic)]
        [TestCase(PyBodyMode.Static)]
        public void PhysicsClipsOnlyDriveKinematicTransforms(PyBodyMode mode)
        {
            using var ecs = new EcsWorld("py motion owners");
            var entities = ecs.EntityManager;
            var entity = entities.CreateEntity();
            var before = LocalTransform.FromPositionRotation(new float3(3f, 2f, 1f), quaternion.identity);
            var move = new PlatformMoveClip { ToOffset = new ClipVector(10f, 1f, 0f) };
            var state = default(PlatformMotionState);
            PlatformMotionKind.Apply(PlatformMoveTrack.Evaluate(FrameOf(move, 1, 2)), ref state);
            entities.AddComponentData(entity, before);
            entities.AddComponentData(entity, new PyBodyDefinition { Mode = mode, Pose = Pose.Identity });
            entities.AddComponentData(entity, state);
            ecs.CreateSystem<PyTimelineMotionSystem>().Update(ecs.Unmanaged);
            entities.CompleteAllTrackedJobs();
            Assert.AreEqual(before.Position, entities.GetComponentData<LocalTransform>(entity).Position);
        }

        [Test]
        public void MoveAndRotateDriveTheBodyAndItsOffsetRiderOnTheSameTick()
        {
            var py = PyWorld.Create(32, 1);
            var player = ScriptableObject.CreateInstance<PyCharacterAsset>();
            try
            {
                using var ecs = new EcsWorld("py timeline deck");
                var entities = ecs.EntityManager;
                entities.AddComponentData(entities.CreateEntity(), py);
                var authored = new Pose(M.AxisAngle(V3.Up, 0.3f), new V3(10f, 2f, -3f));
                var deck = entities.CreateEntity();
                var initial = LocalTransform.FromPositionRotation(authored.pos.ToUnity(), authored.rot.ToUnity());
                initial.Scale = 1.5f;
                entities.AddComponentData(deck, initial);
                entities.AddComponentData(deck, new PyBodyDefinition
                {
                    Mode = PyBodyMode.Kinematic, Pose = authored, Center = new V3(0, -0.25f, 0),
                    Size = new V3(4f, 0.25f, 4f), Material = Material.Default, Filter = Filter.Default
                });
                entities.AddComponentData(deck, default(PlatformMotionState));
                var rider = entities.CreateEntity();
                var offset = V3.Right * 2f;
                entities.AddComponentData(rider, LocalTransform.FromPosition((authored.Apply(offset) + V3.Up * 0.05f).ToUnity()));
                entities.AddComponentData(rider, player.ToDefinition());
                entities.AddComponentData(rider, player.ToControl());
                entities.AddComponentData(rider, new PyCharacterInput());
                entities.AddComponentData(rider, new PyCharacterState());
                var systems = new[]
                {
                    ecs.CreateSystem<PyTimelineMotionSystem>(), ecs.CreateSystem<PyBodySpawnSystem>(),
                    ecs.CreateSystem<PyCharacterSystem>(), ecs.CreateSystem<PyStepSystem>()
                };
                var move = new PlatformMoveClip { ToOffset = new ClipVector(3f, 0f, -2f), Hold = true };
                var spin = new PlatformRotateClip { ToDegrees = new ClipVector(0, 90, 0), Hold = true };
                for (int tick = -20; tick <= 64; tick++)
                {
                    var state = entities.GetComponentData<PlatformMotionState>(deck);
                    if (tick >= 0 && tick <= 60)
                    {
                        var total = PlatformMoveTrack.Evaluate(FrameOf(move, (ushort)tick, 61));
                        PlatformMotionKind.Combine(ref total, PlatformRotateTrack.Evaluate(FrameOf(spin, (ushort)tick, 61)));
                        PlatformMotionKind.Apply(total, ref state);
                    }
                    else PlatformMotionKind.Idle(ref state);
                    entities.SetComponentData(deck, state);
                    ecs.SetTime(new global::Unity.Core.TimeData((tick + 21) / 60d, 1f / 60f));
                    foreach (var system in systems) system.Update(ecs.Unmanaged);
                    entities.CompleteAllTrackedJobs();
                    if (tick < 0) continue;
                    float progress = tick > 60 ? 1f : tick / 60f;
                    var expected = new Pose(authored.rot * M.AxisAngle(V3.Up, progress * M.Pi * 0.5f),
                        authored.pos + new V3(3f, 0f, -2f) * progress);
                    int id = entities.GetComponentData<PyBody>(deck).Id;
                    var actual = py.Value->BodyRef(id).Pose;
                    Near(expected.pos, actual.pos);
                    Near(expected.rot * V3.Forward, actual.rot * V3.Forward);
                    Assert.AreEqual(1.5f, entities.GetComponentData<LocalTransform>(deck).Scale);
                    Assert.IsTrue(entities.GetComponentData<PyCharacterState>(rider).IsGrounded);
                    var at = entities.GetComponentData<LocalTransform>(rider).Position;
                    var point = expected.Apply(offset);
                    Assert.AreEqual(point.x, at.x, 0.003f);
                    Assert.AreEqual(point.z, at.z, 0.003f);
                }
            }
            finally
            {
                py.Dispose();
                Object.DestroyImmediate(player);
            }
        }
    }
}
