using System;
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

    [DisableAutoCreation, BurstCompile]
    public partial struct FrentSideSystem : ISystem
    {
        NativeQuery all;
        public int RanAs;
        public void OnCreate(ref SystemState state) => all = state.World.GetOrCreateFrentWorld().Query().With<Seen>().Build();
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            RanAs = Who.Runs();
            SystemAPI.GetSingletonRW<FrentWorldSingleton>();
            var commands = SystemAPI.GetSingleton<EndSimulationFrentCommandBufferSystem.Singleton>().CreateCommandBuffer();
            commands.AddComponent(commands.CreateEntity(all.World.EmptyArchetype), new Extra());
            state.Dependency = new SeeEach().ScheduleParallel(all, state.Dependency);
        }
    }

    [DisableAutoCreation, BurstCompile]
    public partial struct EcsSideSystem : ISystem
    {
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            NativeWorld world = SystemAPI.GetSingleton<FrentWorldSingleton>().World;
            state.Dependency = new SeeFromEcs { Seen = world.GetComponentLookup<Seen>(readOnly: true) }.ScheduleParallel(state.Dependency);
            world.AddDependency(ComponentAccess.Read<Seen>(), state.Dependency);
        }
    }

    [BurstCompile]
    public partial struct EcsOne : IJobEntity { void Execute(ref SeenOnEcs s) => s.By = Who.Runs(); }

    [DisableAutoCreation]
    public partial struct EcsOneSystem : ISystem
    {
        public void OnUpdate(ref SystemState state)
        {
            state.Dependency = new EcsOne().Schedule(state.Dependency);
            state.Dependency.Complete();
        }
    }

    [DisableAutoCreation, BurstCompile]
    public partial struct EcsOneBurstSystem : ISystem
    {
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.Dependency = new EcsOne().Schedule(state.Dependency);
            state.Dependency.Complete();
        }
    }

    /// <summary>A Frent world inside an ECS world, with a system of each library per frame.</summary>
    public static class TogetherProbe
    {
        const int Count = 20000;

        public static void Run(int expected, Action<string, bool, string> check)
        {
            var ecs = new World("Together");
            ecs.CreateSystemManaged<InitializationSystemGroup>();
            var simulation = ecs.CreateSystemManaged<SimulationSystemGroup>();
            NativeWorld world = ecs.GetOrCreateFrentWorld();
            SystemHandle frentSide = ecs.CreateSystem<FrentSideSystem>();
            simulation.AddSystemToUpdateList(frentSide);
            simulation.AddSystemToUpdateList(ecs.CreateSystem<EcsSideSystem>());
            for (int i = 0; i < Count; i++)
                ecs.EntityManager.AddComponentData(ecs.EntityManager.CreateEntity(), new SeenOnEcs { Frent = world.CreateEntity(new Seen()) });
            for (int frame = 0; frame < 3; frame++)
            {
                ecs.GetExistingSystemManaged<InitializationSystemGroup>().Update();
                simulation.Update();
            }
            int right = 0;
            using (EntityQuery query = ecs.EntityManager.CreateEntityQuery(typeof(SeenOnEcs)))
            using (NativeArray<SeenOnEcs> seen = query.ToComponentDataArray<SeenOnEcs>(Allocator.Temp))
                foreach (SeenOnEcs s in seen)
                    right += s.By == expected ? 1 : 0;
            check("Frent inside an ECS world", expected == 2 ? right == Count : right == 0, right + " of " + Count + " read by Unity's job after Frent's");
            int ranAs = ecs.Unmanaged.GetUnsafeSystemRef<FrentSideSystem>(frentSide).RanAs;
            int commands = world.Query().With<Extra>().Build().CalculateEntityCount();
            check("a [BurstCompile] ISystem.OnUpdate that starts a Frent job", ranAs == expected && commands == 3,
                (ranAs == 2 ? "as Burst code" : "as managed code") + ", " + commands + " of 3 entities made through its command buffer");
            ecs.Dispose();
            foreach (FrentWorldInfo info in FrentWorlds.All)
                if (info.Name == "Together")
                    check("Frent world disposed with its ECS world", false, "still listed");
        }

        public static string ScheduleCost(bool burst = false)
        {
            var ecs = new World("Cost");
            for (int i = 0; i < 4; i++)
                ecs.EntityManager.CreateEntity(typeof(SeenOnEcs));
            SystemHandle system = burst ? ecs.CreateSystem<EcsOneBurstSystem>() : ecs.CreateSystem<EcsOneSystem>();
            string cost = VerbProbe.Best(() => system.Update(ecs.Unmanaged));
            ecs.Dispose();
            return cost;
        }
    }
}
