using System.Collections;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using Py.Timeline;
using Py.Unity;
using Unity.Burst;
using Unity.Entities;
#if PY_TIMELINE_GRAPHICS
using Unity.Rendering;
#endif
using Unity.Transforms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using EcsWorld = Unity.Entities.World;

namespace Studio.TimelineTests
{
    [InternalBufferCapacity(0)]
    public struct PyRelaySample : IBufferElementData
    {
        public long Tick;
        public ulong Digest;
        public int Poses;
        public int ActiveShape;
        public int Linked;
        public int Renderers;
        public int Mismatches;
        public float PositionError;
        public float RotationError;
    }

    [DisableAutoCreation]
    [BurstCompile(FloatMode = FloatMode.Strict)]
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup), OrderLast = true)]
    [UpdateAfter(typeof(PyStepSystem))]
    public unsafe partial struct PyRelayObserver : ISystem
    {
        EntityQuery physics;
        EntityQuery output;

        public void OnCreate(ref SystemState state)
        {
            physics = state.GetEntityQuery(ComponentType.ReadOnly<PyWorld>());
            output = state.GetEntityQuery(ComponentType.ReadWrite<PyRelaySample>());
            state.RequireForUpdate(physics);
            state.RequireForUpdate(output);
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        public void OnUpdate(ref SystemState state)
        {
            var samples = output.GetSingletonBuffer<PyRelaySample>();
            if (samples.Length >= PyRelayProof.Ticks) return;
            physics.CompleteDependency();
            var data = physics.GetSingleton<PyWorld>().Value;
            if (data == null || data->Tick <= 0) return;
            var sample = new PyRelaySample { Tick = data->Tick, Digest = data->Digest() };
            foreach (var (id, transform) in SystemAPI.Query<RefRO<PyBody>, RefRO<LocalTransform>>())
            {
                var pose = data->Bodies[id.ValueRO.Id].Pose;
                var expected = pose.pos;
                var actual = transform.ValueRO.Position;
                var difference = actual - new Unity.Mathematics.float3(expected.x, expected.y, expected.z);
                sample.PositionError = Mathf.Max(sample.PositionError, Unity.Mathematics.math.length(difference));
                var rotation = new Unity.Mathematics.float4(pose.rot.x, pose.rot.y, pose.rot.z, pose.rot.w);
                float differenceQ = Unity.Mathematics.math.length(transform.ValueRO.Rotation.value - rotation);
                sample.RotationError = Mathf.Max(sample.RotationError, differenceQ);
                sample.Poses++;
            }
#if PY_TIMELINE_GRAPHICS
            var renderers = SystemAPI.GetComponentLookup<MaterialMeshInfo>(true);
#endif
            foreach (var (binding, parts) in SystemAPI.Query<RefRO<PyTimelineBinding>, DynamicBuffer<PyPresetRenderer>>())
            {
                sample.ActiveShape = binding.ValueRO.ActiveShape;
                sample.Linked += parts.Length;
#if PY_TIMELINE_GRAPHICS
                foreach (var part in parts)
                {
                    if (!renderers.HasComponent(part.Target)) continue;
                    sample.Renderers++;
                    if (renderers.IsComponentEnabled(part.Target) != (part.Slot == sample.ActiveShape))
                        sample.Mismatches++;
                }
#endif
            }
            samples.Add(sample);
        }
    }

    public class PyRelayPlayTests
    {
        [UnityTearDown]
        public IEnumerator Finish()
        {
            if (EditorApplication.isPlaying) yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [UnityTest]
        public IEnumerator SubScenePlaysEveryPreviewTick()
        {
            PyRelayProof.Run();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Observe(PyTimelineDemo.Stage, "Relay", 8);
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator PendulumPlaysEveryPreviewTick()
        {
            PyJointProof.Run();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Observe(PyJointDemo.Stage, "Joint", PyJointDemo.TileCount + 1);
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator SlalomPlaysEveryPreviewTick()
        {
            PyDriveProof.Run();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Observe(PyDriveDemo.Stage, "Slalom", 7);
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator SwitchbackPlaysEveryPreviewTick()
        {
            PyRunnerProof.Run();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Observe(PyRunnerDemo.Stage, "Switchback", 3);
            yield return new ExitPlayMode();
        }

        [UnityTest]
        public IEnumerator PuffPostPlaysEveryPreviewTickAndShowsTheActiveShape()
        {
            PyPostProof.Run();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Observe(PyPostDemo.Stage, "Post", 3, PyPostDemo.Ticks);
            yield return new ExitPlayMode();
        }

        static IEnumerator Observe(string stage, string sampleName, int transforms, int ticks = PyRelayProof.Ticks)
        {
            var world = EcsWorld.DefaultGameObjectInjectionWorld;
            var destination = world.EntityManager.CreateEntity();
            world.EntityManager.AddBuffer<PyRelaySample>(destination).EnsureCapacity(PyRelayProof.Ticks);
            var group = world.GetExistingSystemManaged<FixedStepSimulationSystemGroup>();
            group.AddSystemToUpdateList(world.GetOrCreateSystem<PyRelayObserver>());
            group.SortSystems();
            EditorSceneManager.LoadSceneInPlayMode(stage, new LoadSceneParameters(LoadSceneMode.Additive));
            double limit = Time.realtimeSinceStartupAsDouble + 100d;
            while (world.EntityManager.GetBuffer<PyRelaySample>(destination).Length < ticks &&
                Time.realtimeSinceStartupAsDouble < limit) yield return null;
            Verify(world, destination, sampleName, transforms, ticks);
        }

        static void Verify(EcsWorld world, Entity destination, string sampleName, int transforms, int ticks)
        {
            var actual = world.EntityManager.GetBuffer<PyRelaySample>(destination);
            Assert.GreaterOrEqual(actual.Length, ticks, "SubScene did not deliver all fixed steps.");
            var expected = File.ReadAllLines("Library/Py Timeline/" + sampleName + ".csv");
            int poses = 0;
            float error = 0;
            float rotation = 0;
            for (int i = 0; i < ticks; i++)
            {
                var sample = actual[i];
                var columns = expected[i + 1].Split(',');
                Assert.AreEqual(long.Parse(columns[0], CultureInfo.InvariantCulture), sample.Tick);
                Assert.AreEqual(columns[1], sample.Digest.ToString("X16"), "Digest at tick " + sample.Tick);
                Assert.AreEqual(transforms, sample.Poses);
                if (sampleName == "Post")
                {
                    bool folded = i >= PyPostDemo.Squeeze && i < PyPostDemo.Squeeze + PyPostDemo.Span;
                    Assert.AreEqual(folded ? 1 : 0, sample.ActiveShape, "Shape at tick " + sample.Tick);
                    Assert.GreaterOrEqual(sample.Linked, 2);
#if PY_TIMELINE_GRAPHICS
                    if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                        Assert.AreEqual(sample.Linked, sample.Renderers, "Renderer count at tick " + sample.Tick);
                    Assert.Zero(sample.Mismatches, "Visibility at tick " + sample.Tick);
#endif
                }
                poses += sample.Poses;
                error = Mathf.Max(error, sample.PositionError);
                rotation = Mathf.Max(rotation, sample.RotationError);
            }
            Debug.Log($"PY_TL {sampleName}_play ticks={ticks} poses={poses} max_error={error:R} rotation={rotation:R} renderers={actual[0].Renderers} final={actual[ticks - 1].Digest:X16}");
            Assert.That(error, Is.LessThan(0.000001f));
            Assert.That(rotation, Is.LessThan(0.000001f));
        }
    }
}
