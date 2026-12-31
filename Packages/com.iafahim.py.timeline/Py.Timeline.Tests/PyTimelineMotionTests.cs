using NUnit.Framework;
using Py.Unity;
using Tl;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Jobs;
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

    public sealed unsafe class PyMaterialCapacityTests
    {
        const int Capacity = ushort.MaxValue + 1;

        static Material Surface(int response)
        {
            var material = Material.Default;
            material.Friction = .125f;
            material.Restitution = .75f;
            material.CustomTags = 233;
            material.Response = (CollisionResponse)response;
            return material;
        }

        static Material Filler(int index)
        {
            var material = Material.Default;
            material.Friction = 2f + index / 65536f;
            material.CustomTags = 112;
            return material;
        }

        struct Result
        {
            public ColliderPreset Preset;
            public int Accepted;
            public int RanInBurst;
        }

        [BurstCompile(FloatMode = FloatMode.Strict, CompileSynchronously = true)]
        struct Prepare : IJob
        {
            [NativeDisableUnsafePtrRestriction] public World* World;
            public int Shape;
            public Filter Filter;
            public Material Surface;
            public NativeArray<Result> Output;

            public void Execute()
            {
                int ranInBurst = 1;
                Managed(ref ranInBurst);
                bool accepted = ColliderPreset.TryCreate(ref *World, Shape, Filter, Surface, out var preset);
                Output[0] = new Result { Preset = preset, Accepted = accepted ? 1 : 0, RanInBurst = ranInBurst };
            }

            [BurstDiscard]
            static void Managed(ref int ranInBurst) => ranInBurst = 0;
        }

        [TestCase(4, 0, true, false)]
        [TestCase(4, 0, true, true)]
        [TestCase(0, 15, true, false)]
        [TestCase(0, 15, true, true)]
        [TestCase(1, 7, true, false)]
        [TestCase(1, 7, true, true)]
        [TestCase(2, 3, true, true)]
        [TestCase(3, 1, true, true)]
        [TestCase(0, 7, false, true)]
        [TestCase(1, 3, false, true)]
        [TestCase(2, 1, false, false)]
        public void CapacityDependsOnMissingResponseVariants(int free, int mask, bool expected, bool burst)
        {
            long live = PyMemory.Live;
            var owner = PyWorld.Create(4, 1);
            try
            {
                ref var world = ref *owner.Value;
                int shape = world.Shapes.AddSphere(default, .5f);
                var filter = new Filter(7, 19, -1);
                int matching = 0;
                int[] ids = { -1, -1, -1, -1 };
                for (int i = 0; i < ids.Length; i++) if ((mask & (1 << i)) != 0) matching++;
                int length = Capacity - free;
                while (world.Materials.Length < length - matching)
                    world.AddMaterial(Filler(world.Materials.Length));
                for (int i = 0; i < ids.Length; i++)
                    if ((mask & (1 << i)) != 0) ids[i] = world.AddMaterial(Surface(i));
                ColliderPreset preset;
                bool accepted;
                if (burst)
                {
                    using var output = new NativeArray<Result>(1, Allocator.TempJob);
                    new Prepare { World = owner.Value, Shape = shape, Filter = filter, Surface = Surface(3), Output = output }.Schedule().Complete();
                    Assert.AreEqual(1, output[0].RanInBurst, "The actual material preparation job must run in Burst.");
                    accepted = output[0].Accepted != 0;
                    preset = output[0].Preset;
                }
                else accepted = ColliderPreset.TryCreate(ref world, shape, filter, Surface(3), out preset);
                Assert.AreEqual(expected, accepted);
                Assert.AreEqual(length + (expected ? 4 - matching : 0), world.Materials.Length);
                if (!accepted)
                {
                    Assert.AreEqual(default(ColliderPreset), preset);
                }
                else
                {
                    Assert.AreEqual(shape, preset.Shape);
                    Assert.AreEqual(filter, preset.Filter);
                    int next = length;
                    for (int i = 0; i < ids.Length; i++)
                    {
                        int id = ids[i] < 0 ? next++ : ids[i];
                        Assert.AreEqual(id, preset.WithResponse((CollisionResponse)i));
                        Assert.AreEqual(Surface(i), world.Materials[id]);
                    }
                    Assert.AreEqual(preset.Ghost, preset.Surface);
                    int count = world.Materials.Length;
                    Assert.IsTrue(ColliderPreset.TryCreate(ref world, shape, filter, Surface(0), out var again));
                    Assert.AreEqual(preset.Solid, again.Surface);
                    Assert.AreEqual(count, world.Materials.Length);
                }
            }
            finally { owner.Dispose(); }
            Assert.AreEqual(live, PyMemory.Live);
        }

        [Test]
        public void ReusedBodyCanCaptureFullTableAndFailedCaptureKeepsThePriorOwner()
        {
            long live = PyMemory.Live;
            var owner = PyWorld.Create(4, 1);
            try
            {
                ref var world = ref *owner.Value;
                int shape = world.Shapes.AddSphere(default, .5f);
                int otherShape = world.Shapes.AddSphere(default, .75f);
                var filter = new Filter(7, 19, -1);
                ushort[] first = new ushort[4], last = new ushort[4];
                for (int i = 0; i < first.Length; i++)
                {
                    var close = Surface(i);
                    close.CustomTags++;
                    world.AddMaterial(close);
                    close = Surface(i);
                    close.FrictionCombine = CombinePolicy.Minimum;
                    world.AddMaterial(close);
                    close = Surface(i);
                    close.RestitutionCombine = CombinePolicy.ArithmeticMean;
                    world.AddMaterial(close);
                    first[i] = world.AddMaterial(Surface(i));
                }
                while (world.Materials.Length < Capacity - 5) world.AddMaterial(Filler(world.Materials.Length));
                for (int i = 0; i < last.Length; i++) last[i] = world.AddMaterial(Surface(i));
                var novel = Material.Default;
                novel.Friction = 1.125f;
                novel.CustomTags = 31;
                ushort novelId = world.AddMaterial(novel);
                Assert.AreEqual(ushort.MaxValue, novelId);
                var pose = new Pose(Q.Identity, new V3(0, 2, 0));
                int neighbor = world.AddDynamic(otherShape, new Pose(Q.Identity, new V3(4, 2, 0)), 1, Filter.Default, novelId);
                int previous = -1;
                BodyCommands commands = default;
                for (int cycle = 0; cycle < 2; cycle++)
                {
                    int body = world.AddDynamic(shape, pose, 1, filter, last[3]);
                    if (previous >= 0) Assert.AreEqual(previous, body);
                    previous = body;
                    ref var motion = ref world.MotionRef(body);
                    motion.GravityFactor = .75f + cycle;
                    motion.LinearDamping = .125f + cycle;
                    motion.AngularDamping = .25f + cycle;
                    Assert.IsTrue(commands.Capture(ref world, body));
                    var baseline = commands.Original;
                    Assert.AreEqual(last[3], baseline.Surface);
                    for (int i = 0; i < first.Length; i++) Assert.AreEqual(first[i], baseline.WithResponse((CollisionResponse)i));
                    var options = new Options
                    {
                        Channels = BodyChannel.Response | BodyChannel.Gravity | BodyChannel.Damping,
                        Response = CollisionResponse.CollideRaiseEvents
                    };
                    Assert.IsTrue(commands.Apply(ref world, body, options, baseline, baseline, baseline, out _));
                    Assert.AreEqual(first[1], world.Bodies[body].Material);
                    Assert.AreEqual(0, motion.GravityFactor);
                    Assert.IsFalse(commands.Capture(ref world, neighbor));
                    Assert.AreEqual(baseline, commands.Original);
                    Assert.AreEqual(options.Channels, commands.Active);
                    Assert.AreEqual(shape, commands.CurrentShape);
                    Assert.IsTrue(commands.Apply(ref world, body, default, baseline, baseline, baseline, out _));
                    Assert.AreEqual(last[3], world.Bodies[body].Material);
                    Assert.AreEqual(.75f + cycle, motion.GravityFactor);
                    Assert.AreEqual(.125f + cycle, motion.LinearDamping);
                    Assert.AreEqual(.25f + cycle, motion.AngularDamping);
                    Assert.AreEqual(filter, world.Bodies[body].BaseFilter);
                    Assert.AreEqual(novelId, world.Bodies[neighbor].Material);
                    Assert.AreEqual(otherShape, world.Bodies[neighbor].Shape);
                    Assert.AreEqual(Capacity, world.Materials.Length);
                    world.Remove(body);
                }
            }
            finally { owner.Dispose(); }
            Assert.AreEqual(live, PyMemory.Live);
        }
    }
}
