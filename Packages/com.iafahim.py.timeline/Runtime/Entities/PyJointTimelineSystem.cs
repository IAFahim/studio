using Py.Unity;
using Tl;
using global::Unity.Burst;
using global::Unity.Burst.Intrinsics;
using global::Unity.Collections;
using global::Unity.Collections.LowLevel.Unsafe;
using global::Unity.Entities;

namespace Py.Timeline
{
    [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    [UpdateAfter(typeof(TlSimulationGroup))]
    [UpdateAfter(typeof(PyBodySpawnSystem))]
    [UpdateAfter(typeof(PyVehicleSystem))]
    [UpdateBefore(typeof(PyStepSystem))]
    public unsafe partial struct PyJointTimelineSystem : ISystem
    {
        EntityQuery worlds;
        EntityQuery joints;
        ComponentTypeHandle<JointTimelineState> commands;
        ComponentTypeHandle<PyJoint> links;
        ComponentLookup<PyBody> bodies;
        ComponentLookup<Disabled> disabledEntities;

        public void OnCreate(ref SystemState state)
        {
            worlds = state.GetEntityQuery(ComponentType.ReadWrite<PyWorld>());
            joints = state.GetEntityQuery(ComponentType.ReadWrite<JointTimelineState>(), ComponentType.ReadWrite<PyJoint>());
            commands = state.GetComponentTypeHandle<JointTimelineState>();
            links = state.GetComponentTypeHandle<PyJoint>();
            bodies = state.GetComponentLookup<PyBody>(true);
            disabledEntities = state.GetComponentLookup<Disabled>(true);
            state.RequireForUpdate(worlds);
            state.RequireForUpdate(joints);
        }

        [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
        public void OnUpdate(ref SystemState state)
        {
            if (worlds.CalculateEntityCount() != 1) return;
            var world = worlds.GetSingleton<PyWorld>().Value;
            if (world == null) return;
            commands.Update(ref state);
            links.Update(ref state);
            bodies.Update(ref state);
            disabledEntities.Update(ref state);
            state.Dependency = new ApplyJoints
            {
                World = world,
                Commands = commands,
                Joints = links,
                Bodies = bodies,
                DisabledEntities = disabledEntities
            }.Schedule(joints, state.Dependency);
        }

        [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
        struct ApplyJoints : IJobChunk
        {
            [NativeDisableUnsafePtrRestriction] public World* World;
            public ComponentTypeHandle<JointTimelineState> Commands;
            public ComponentTypeHandle<PyJoint> Joints;
            [ReadOnly] public ComponentLookup<PyBody> Bodies;
            [ReadOnly] public ComponentLookup<Disabled> DisabledEntities;

            public void Execute(in ArchetypeChunk chunk, int index, bool useEnabledMask, in v128 mask)
            {
                var states = chunk.GetComponentDataPtrRW(ref Commands);
                var values = chunk.GetComponentDataPtrRW(ref Joints);
                for (int i = 0; i < chunk.Count; i++)
                {
                    ref var state = ref states[i];
                    if ((state.Captured | state.Active.Channels) == 0) continue;
                    ref var link = ref values[i];
                    if (!state.Apply(ref link.Constraint)) continue;
                    Wake(link.BodyA);
                    Wake(link.BodyB);
                }
            }

            void Wake(Entity entity)
            {
                if (Bodies.TryGetComponent(entity, out var body) && !DisabledEntities.HasComponent(entity))
                    World->Wake(body.Id);
            }
        }
    }
}
