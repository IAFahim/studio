using Py.Unity;
using Tl;
using Unity.Burst;
using Unity.Burst.Intrinsics;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace Py.Timeline
{
    [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    [UpdateAfter(typeof(TlSimulationGroup))]
    [UpdateBefore(typeof(PyBodySpawnSystem))]
    public partial struct PyTimelineMotionSystem : ISystem
    {
        EntityQuery targets;
        ComponentTypeHandle<PyBodyDefinition> bodies;
        ComponentTypeHandle<PlatformMotionState> values;
        ComponentTypeHandle<LocalTransform> transforms;

        public void OnCreate(ref SystemState state)
        {
            targets = state.GetEntityQuery(ComponentType.ReadOnly<PyBodyDefinition>(),
                ComponentType.ReadWrite<PlatformMotionState>(), ComponentType.ReadWrite<LocalTransform>());
            bodies = state.GetComponentTypeHandle<PyBodyDefinition>(true);
            values = state.GetComponentTypeHandle<PlatformMotionState>();
            transforms = state.GetComponentTypeHandle<LocalTransform>();
        }

        [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
        public void OnUpdate(ref SystemState state)
        {
            if (targets.IsEmptyIgnoreFilter) return;
            bodies.Update(ref state);
            values.Update(ref state);
            transforms.Update(ref state);
            state.Dependency = new ApplyMotion
            {
                Bodies = bodies,
                Values = values,
                Transforms = transforms
            }.ScheduleParallel(targets, state.Dependency);
        }

        [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
        unsafe struct ApplyMotion : IJobChunk
        {
            [ReadOnly] public ComponentTypeHandle<PyBodyDefinition> Bodies;
            public ComponentTypeHandle<PlatformMotionState> Values;
            public ComponentTypeHandle<LocalTransform> Transforms;

            public void Execute(in ArchetypeChunk chunk, int index, bool useEnabledMask, in v128 mask)
            {
                var bodies = chunk.GetComponentDataPtrRO(ref Bodies);
                var values = chunk.GetComponentDataPtrRW(ref Values);
                var transforms = chunk.GetComponentDataPtrRW(ref Transforms);
                for (int i = 0; i < chunk.Count; i++)
                {
                    if (bodies[i].Mode != PyBodyMode.Kinematic) continue;
                    ref var transform = ref transforms[i];
                    var target = PyBodies.PoseOf(transform);
                    if (!values[i].Apply(bodies[i].Pose, ref target)) continue;
                    transform.Position = target.pos.ToUnity();
                    transform.Rotation = target.rot.ToUnity();
                }
            }
        }
    }
}
