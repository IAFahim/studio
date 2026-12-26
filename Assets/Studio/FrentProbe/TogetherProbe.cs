using Frent.Native.UnityBridge;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using ComponentAccess = global::Frent.Native.ComponentAccess;
using FrentEntity = global::Frent.Native.Entity;
using NativeQuery = global::Frent.Native.NativeQuery;
using NativeWorld = global::Frent.Native.NativeWorld;

namespace Studio.Frent.Probe
{
    public struct SeenOnEcs : IComponentData { public int By; public FrentEntity Frent; }

    /// <summary>Unity's own per-entity job, reading the Frent world.</summary>
    [BurstCompile]
    public partial struct SeeFromEcs : IJobEntity
    {
        [ReadOnly, NativeDisableUnsafePtrRestriction] public global::Frent.Native.ComponentLookup<Seen> Seen;
        void Execute(ref SeenOnEcs s) => s.By = Seen[s.Frent].By == 2 ? Who.Runs() : 0;
    }

    [DisableAutoCreation]
    public partial struct FrentSideSystem : ISystem
    {
        NativeQuery all;
        public void OnCreate(ref SystemState state) => all = state.World.GetOrCreateFrentWorld().Query().With<Seen>().Build();
        public void OnUpdate(ref SystemState state)
        {
            SystemAPI.GetSingletonRW<FrentWorldSingleton>();
            state.Dependency = new SeeEach().ScheduleParallel(all, state.Dependency);
        }
    }

    [DisableAutoCreation]
    public partial struct EcsSideSystem : ISystem
    {
        public void OnUpdate(ref SystemState state)
        {
            NativeWorld world = SystemAPI.GetSingleton<FrentWorldSingleton>().World;
            state.Dependency = new SeeFromEcs { Seen = world.GetComponentLookup<Seen>(readOnly: true) }.ScheduleParallel(state.Dependency);
            world.AddDependency(ComponentAccess.Read<Seen>(), state.Dependency);
        }
    }
}
