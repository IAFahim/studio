using System;
using Frent.Native;
using Frent.Native.UnityBridge;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Debug = UnityEngine.Debug;
using Ecs = Unity.Entities;

namespace Studio.Frent.Probe
{
    /// <summary>1 when managed code ran the job, 2 when Burst's did.</summary>
    public struct Seen { public int By; }
    public struct SeenOnEcs : Ecs.IComponentData { public int By; public Entity Frent; }
    public struct Speed { public float Value; }

    public static class Who
    {
        public static int Runs() { int by = 2; Managed(ref by); return by; }
        [BurstDiscard] static void Managed(ref int by) => by = 1;
    }

    public struct SeeEach : IForEach<Seen> { public void Execute(ref Seen s) => s.By = Who.Runs(); }
    public struct SeeEntity : IForEachWithEntity<Seen> { public void Execute(Entity e, ref Seen s) => s.By = Who.Runs(); }
    public struct SeeRun : IChunkJob<Seen> { public void Execute(in ChunkRun<Seen> run, int i) { foreach (ref Seen s in run.Span1) s.By = Who.Runs(); } }
    public partial struct SeeJob : IJobEntity
    {
        [ReadOnly] public ComponentLookup<Speed> Speeds;
        void Execute(Entity e, [EntityIndexInQuery] int index, ref Seen s) => s.By = Speeds.HasComponent(e) && index >= 0 ? Who.Runs() : 0;
    }
    public unsafe struct SeeChunk : IChunkJob
    {
        public ComponentType Type;
        public void Execute(in ChunkView chunk, int i) { Seen* s = chunk.GetComponents<Seen>(Type); for (int row = 0; row < chunk.Count; row++) s[row].By = Who.Runs(); }
    }
    public struct Forget : IForEach<Seen> { public void Execute(ref Seen s) => s.By = 0; }

    /// <summary>Unity's own per-entity job, reading the Frent world.</summary>
    [BurstCompile]
    public partial struct SeeFromEcs : Ecs.IJobEntity
    {
        [ReadOnly, NativeDisableUnsafePtrRestriction] public ComponentLookup<Seen> Seen;
        void Execute(ref SeenOnEcs s) => s.By = Seen[s.Frent].By == 2 ? Who.Runs() : 0;
    }

    [Ecs.DisableAutoCreation]
    public partial struct FrentSideSystem : Ecs.ISystem
    {
        NativeQuery all;
        public void OnCreate(ref Ecs.SystemState state) => all = state.World.GetOrCreateFrentWorld().Query().With<Seen>().Build();
        public void OnUpdate(ref Ecs.SystemState state)
        {
            Ecs.SystemAPI.GetSingletonRW<FrentWorldSingleton>();
            state.Dependency = new SeeEach().ScheduleParallel(all, state.Dependency);
        }
    }

    [Ecs.DisableAutoCreation]
    public partial struct EcsSideSystem : Ecs.ISystem
    {
        public void OnUpdate(ref Ecs.SystemState state)
        {
            NativeWorld world = Ecs.SystemAPI.GetSingleton<FrentWorldSingleton>().World;
            state.Dependency = new SeeFromEcs { Seen = world.GetComponentLookup<Seen>(readOnly: true) }.ScheduleParallel(state.Dependency);
            world.AddDependency(ComponentAccess.Read<Seen>(), state.Dependency);
        }
    }

    /// <summary>Every kind of job through Unity's three verbs, and a Frent world inside an ECS world, in a player.</summary>
    public static class VerbProbe
    {
        const int Count = 20000;

        public static int Run()
        {
            int failures = 0;
            void Check(string name, bool ok, string detail)
            {
                failures += ok ? 0 : 1;
                Debug.Log("FRENT_PROBE " + (ok ? "ok   " : "FAIL ") + name + ": " + detail);
            }
            int expected = BurstCompiler.IsEnabled ? 2 : 1;
            NativeWorld world = FrentWorlds.Create("Verbs");
            for (int i = 0; i < Count; i++)
                world.CreateEntity(new Seen(), new Speed());
            NativeQuery all = world.Query().With<Seen>().Build();
            NativeQuery<Seen> typed = world.Query<Seen>().Build();
            void Try(string name, Action start)
            {
                try
                {
                    new Forget().Run(all);
                    start();
                    int right = 0;
                    foreach (ChunkRun<Seen> run in typed.Chunks)
                        foreach (ref Seen s in run.Span1)
                            right += s.By == expected ? 1 : 0;
                    Check(name, right == Count, right + " of " + Count + (expected == 2 ? " as Burst code" : " as managed code"));
                }
                catch (Exception e) { Check(name, false, e.ToString().Replace("\n", " | ")); }
            }
            SeeJob Job() => new SeeJob { Speeds = world.GetComponentLookup<Speed>(readOnly: true) };
            SeeChunk chunk = new SeeChunk { Type = ComponentType<Seen>.Value };
            Try("IForEach.ScheduleParallel", () => new SeeEach().ScheduleParallel(all));
            Try("IForEach.Schedule", () => new SeeEach().Schedule(all));
            Try("IForEach.Run", () => new SeeEach().Run(all));
            Try("IForEachWithEntity.ScheduleParallel", () => new SeeEntity().ScheduleParallel(all));
            Try("IForEachWithEntity.Schedule", () => new SeeEntity().Schedule(all));
            Try("IForEachWithEntity.Run", () => new SeeEntity().Run(all));
            Try("IJobEntity.ScheduleParallel", () => Job().ScheduleParallel(all));
            Try("IJobEntity.Schedule", () => Job().Schedule(all));
            Try("IJobEntity.Run", () => { SeeJob job = Job(); job.Run(all); });
            Try("IChunkJob.ScheduleParallel", () => chunk.ScheduleParallel(all));
            Try("IChunkJob.Schedule", () => chunk.Schedule(all));
            Try("IChunkJob.Run", () => chunk.Run(all));
            Try("typed IChunkJob.ScheduleParallel", () => new SeeRun().ScheduleParallel(typed));
            Try("typed IChunkJob.Schedule", () => new SeeRun().Schedule(typed));
            Try("typed IChunkJob.Run", () => new SeeRun().Run(typed));
            world.Dispose();

            try { Together(expected, Check); }
            catch (Exception e) { Check("Frent inside an ECS world", false, e.ToString().Replace("\n", " | ")); }
            return failures;
        }

        static void Together(int expected, Action<string, bool, string> check)
        {
            var ecs = new Ecs.World("Together");
            ecs.CreateSystemManaged<Ecs.InitializationSystemGroup>();
            var simulation = ecs.CreateSystemManaged<Ecs.SimulationSystemGroup>();
            NativeWorld world = ecs.GetOrCreateFrentWorld();
            simulation.AddSystemToUpdateList(ecs.CreateSystem<FrentSideSystem>());
            simulation.AddSystemToUpdateList(ecs.CreateSystem<EcsSideSystem>());
            for (int i = 0; i < Count; i++)
                ecs.EntityManager.AddComponentData(ecs.EntityManager.CreateEntity(), new SeenOnEcs { Frent = world.CreateEntity(new Seen()) });
            for (int frame = 0; frame < 3; frame++)
            {
                ecs.GetExistingSystemManaged<Ecs.InitializationSystemGroup>().Update();
                simulation.Update();
            }
            int right = 0;
            using (Ecs.EntityQuery query = ecs.EntityManager.CreateEntityQuery(typeof(SeenOnEcs)))
            using (NativeArray<SeenOnEcs> seen = query.ToComponentDataArray<SeenOnEcs>(Allocator.Temp))
                foreach (SeenOnEcs s in seen)
                    right += s.By == expected ? 1 : 0;
            check("Frent inside an ECS world", expected == 2 ? right == Count : right == 0, right + " of " + Count + " read by Unity's job after Frent's");
            ecs.Dispose();
            foreach (FrentWorldInfo info in FrentWorlds.All)
                if (info.Name == "Together")
                    check("Frent world disposed with its ECS world", false, "still listed");
        }
    }
}
