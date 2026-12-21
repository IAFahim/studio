using Py.Unity;
using Tl;
using global::Unity.Burst;
using global::Unity.Burst.Intrinsics;
using global::Unity.Entities;
using global::Unity.Mathematics;

namespace Py.Timeline
{
    [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
    unsafe struct DrivingInputs : IJobChunk
    {
        public ComponentTypeHandle<DrivingState> Commands;
        public ComponentTypeHandle<PyVehicleInput> Cars;
        public ComponentTypeHandle<PyCharacterInput> Characters;
        public bool Restore;

        public EntityQuery Create(ref SystemState state, bool restore)
        {
            var query = state.GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadWrite<DrivingState>() },
                Any = new[] { ComponentType.ReadWrite<PyVehicleInput>(), ComponentType.ReadWrite<PyCharacterInput>() }
            });
            Commands = state.GetComponentTypeHandle<DrivingState>();
            Cars = state.GetComponentTypeHandle<PyVehicleInput>();
            Characters = state.GetComponentTypeHandle<PyCharacterInput>();
            Restore = restore;
            state.RequireForUpdate(query);
            return query;
        }

        public void Run(ref SystemState state, EntityQuery query)
        {
            Commands.Update(ref state);
            Cars.Update(ref state);
            Characters.Update(ref state);
            state.Dependency = this.ScheduleParallel(query, state.Dependency);
        }

        public void Execute(in ArchetypeChunk chunk, int index, bool useEnabledMask, in v128 mask)
        {
            var commands = chunk.GetComponentDataPtrRW(ref Commands);
            var cars = chunk.Has(ref Cars) ? chunk.GetComponentDataPtrRW(ref Cars) : null;
            var characters = chunk.Has(ref Characters) ? chunk.GetComponentDataPtrRW(ref Characters) : null;
            for (int i = 0; i < chunk.Count; i++)
            {
                ref var state = ref commands[i];
                if ((Restore ? state.Saved.Channels : state.Active.Channels) == 0) continue;
                var input = default(DrivingInput);
                if (cars != null)
                {
                    input.Throttle = cars[i].Throttle;
                    input.Brake = cars[i].Brake;
                    input.Handbrake = cars[i].Handbrake;
                    input.Steering = cars[i].Steering;
                }
                if (characters != null)
                {
                    var move = characters[i].Move;
                    input.Move = new Tl.Mathematics.float3(move.x, move.y, move.z);
                    input.Jump = characters[i].Jump;
                }
                if (Restore) state.AfterController(ref input);
                else state.BeforeController(ref input);
                if (cars != null)
                {
                    cars[i].Throttle = input.Throttle;
                    cars[i].Brake = input.Brake;
                    cars[i].Handbrake = input.Handbrake;
                    cars[i].Steering = input.Steering;
                }
                if (characters != null)
                {
                    characters[i].Move = new float3(input.Move.x, input.Move.y, input.Move.z);
                    characters[i].Jump = input.Jump;
                }
            }
        }
    }

    [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    [UpdateAfter(typeof(TlSimulationGroup))]
    [UpdateAfter(typeof(PyBodySpawnSystem))]
    [UpdateBefore(typeof(PyCharacterSystem))]
    public unsafe partial struct PyDrivingSystem : ISystem
    {
        EntityQuery inputs;
        DrivingInputs job;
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
    [UpdateAfter(typeof(PyVehicleSystem))]
    [UpdateBefore(typeof(PyStepSystem))]
    public partial struct PyDrivingRestoreSystem : ISystem
    {
        EntityQuery inputs;
        DrivingInputs job;

        public void OnCreate(ref SystemState state) => inputs = job.Create(ref state, true);

        [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
        public void OnUpdate(ref SystemState state) => job.Run(ref state, inputs);
    }
}
