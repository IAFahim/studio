using Py.Unity;
using Tl;
using global::Unity.Burst;
using global::Unity.Burst.Intrinsics;
using global::Unity.Entities;
using global::Unity.Mathematics;

namespace Py.Timeline
{
    [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
    unsafe struct AbilityInputs : IJobChunk
    {
        public ComponentTypeHandle<AbilityState> Commands;
        public ComponentTypeHandle<PyPlatformerInput> Inputs;
        public bool Restore;

        public EntityQuery Create(ref SystemState state, bool restore)
        {
            var query = state.GetEntityQuery(ComponentType.ReadWrite<AbilityState>(),
                ComponentType.ReadWrite<PyPlatformerInput>(), ComponentType.ReadOnly<PyPlatformerDefinition>());
            Commands = state.GetComponentTypeHandle<AbilityState>();
            Inputs = state.GetComponentTypeHandle<PyPlatformerInput>();
            Restore = restore;
            state.RequireForUpdate(query);
            return query;
        }

        public void Run(ref SystemState state, EntityQuery query)
        {
            Commands.Update(ref state);
            Inputs.Update(ref state);
            state.Dependency = this.ScheduleParallel(query, state.Dependency);
        }

        public void Execute(in ArchetypeChunk chunk, int index, bool useEnabledMask, in v128 mask)
        {
            var commands = chunk.GetComponentDataPtrRW(ref Commands);
            var inputs = chunk.GetComponentDataPtrRW(ref Inputs);
            for (int i = 0; i < chunk.Count; i++)
            {
                ref var command = ref commands[i];
                if (!(Restore ? command.Saved.Any : command.Active.Any)) continue;
                ref var input = ref inputs[i];
                var sample = new AbilityInput
                {
                    Held = input.Held,
                    Pressed = input.Pressed,
                    Look = new Tl.Mathematics.float3(input.Look.x, input.Look.y, input.Look.z)
                };
                if (Restore) command.AfterController(ref sample);
                else command.BeforeController(ref sample);
                input.Held = sample.Held;
                input.Pressed = sample.Pressed;
                input.Look = new float3(sample.Look.x, sample.Look.y, sample.Look.z);
            }
        }
    }

    [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    [UpdateAfter(typeof(TlSimulationGroup))]
    [UpdateAfter(typeof(PyDrivingSystem))]
    [UpdateBefore(typeof(PyCharacterSystem))]
    public unsafe partial struct PyAbilitySystem : ISystem
    {
        EntityQuery inputs;
        AbilityInputs job;
        EntityQuery worlds;

        public void OnCreate(ref SystemState state)
        {
            inputs = job.Create(ref state, false);
            worlds = state.GetEntityQuery(ComponentType.ReadOnly<PyWorld>());
            state.RequireForUpdate(worlds);
        }

        [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
        public void OnUpdate(ref SystemState state)
        {
            if (worlds.CalculateEntityCount() != 1 || worlds.GetSingleton<PyWorld>().Value == null) return;
            job.Run(ref state, inputs);
        }
    }

    [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    [UpdateAfter(typeof(PyCharacterSystem))]
    [UpdateBefore(typeof(PyVehicleSystem))]
    public partial struct PyAbilityRestoreSystem : ISystem
    {
        EntityQuery inputs;
        AbilityInputs job;

        public void OnCreate(ref SystemState state) => inputs = job.Create(ref state, true);

        [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
        public void OnUpdate(ref SystemState state) => job.Run(ref state, inputs);
    }
}
