using System;
using System.Diagnostics;
using System.Globalization;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs.LowLevel.Unsafe;
using Unity.Mathematics;
using Debug = UnityEngine.Debug;

namespace Studio.Frent.Probe
{
    public struct EcsPosition : IComponentData { public float3 Value; }
    public struct EcsVelocity : IComponentData { public float3 Value; }

    [BurstCompile]
    public partial struct EcsInitJob : IJobEntity
    {
        void Execute([EntityIndexInQuery] int index, ref EcsPosition p, ref EcsVelocity v)
        {
            p.Value = index % 1000 * 0.004f - 1f;
            v.Value = 1f;
        }
    }

    [BurstCompile]
    public partial struct EcsMoveJob : IJobEntity
    {
        public float Dt;
        void Execute(ref EcsPosition p, ref EcsVelocity v) => p.Value += v.Value * Dt;
    }

    [BurstCompile]
    public partial struct EcsGravityJob : IJobEntity
    {
        public float Dt;
        void Execute(ref EcsPosition p, ref EcsVelocity v)
        {
            v.Value += new float3(0f, -9.81f, 0f) * Dt;
            p.Value += v.Value * Dt;
            if (p.Value.y < 0f)
            {
                p.Value.y = 0f;
                v.Value.y = -v.Value.y * 0.5f;
            }
        }
    }

    [DisableAutoCreation]
    public partial struct EcsInitSystem : ISystem
    {
        public void OnUpdate(ref SystemState state)
        {
            state.Dependency = new EcsInitJob().ScheduleParallel(state.Dependency);
            state.Dependency.Complete();
        }
    }

    [DisableAutoCreation]
    public partial struct EcsMoveSystem : ISystem
    {
        public void OnUpdate(ref SystemState state)
        {
            state.Dependency = new EcsMoveJob { Dt = 0.001f }.ScheduleParallel(state.Dependency);
            state.Dependency.Complete();
        }
    }

    [DisableAutoCreation]
    public partial struct EcsGravitySystem : ISystem
    {
        public void OnUpdate(ref SystemState state)
        {
            state.Dependency = new EcsGravityJob { Dt = 0.001f }.ScheduleParallel(state.Dependency);
            state.Dependency.Complete();
        }
    }

    /// <summary>The same jobs in Unity's own Entities, timed like <see cref="LoopReal"/>.</summary>
    public static class LoopEntities
    {
        public static void Run(string where)
        {
            Debug.Log("FRENT_PROBE entities where=" + where + " columns=job entities | one thread | all workers (median ns per entity)");
            foreach (int count in new[] { 10000, 100000, 1000000 })
            {
                Measure<EcsMoveSystem>("Move", count);
                Measure<EcsGravitySystem>("Gravity", count);
            }
        }

        static void Measure<TSystem>(string name, int count) where TSystem : unmanaged, ISystem
        {
            World world = new World("loops");
            try
            {
                EntityManager manager = world.EntityManager;
                EntityArchetype archetype = manager.CreateArchetype(typeof(EcsPosition), typeof(EcsVelocity));
                manager.CreateEntity(archetype, count, Allocator.Temp).Dispose();
                world.CreateSystem<EcsInitSystem>().Update(world.Unmanaged);
                SystemHandle system = world.CreateSystem<TSystem>();
                int workers = JobsUtility.JobWorkerCount;
                JobsUtility.JobWorkerCount = 0;
                double one = Time(system, world, count);
                JobsUtility.JobWorkerCount = workers;
                double all = Time(system, world, count);
                Debug.Log("FRENT_PROBE entities " + name.PadRight(9) + count.ToString().PadLeft(8) + " | " + one.ToString("F3", CultureInfo.InvariantCulture) + " | " + all.ToString("F3", CultureInfo.InvariantCulture));
            }
            finally
            {
                world.Dispose();
            }
        }

        static double Time(SystemHandle system, World world, int count)
        {
            int repeat = Math.Max(1, 1000000 / count);
            double[] times = new double[9];
            for (int i = 0; i < 3; i++)
                system.Update(world.Unmanaged);
            for (int r = 0; r < times.Length; r++)
            {
                long start = Stopwatch.GetTimestamp();
                for (int i = 0; i < repeat; i++)
                    system.Update(world.Unmanaged);
                times[r] = (Stopwatch.GetTimestamp() - start) * 1e9 / Stopwatch.Frequency / ((double)repeat * count);
            }
            Array.Sort(times);
            return times[times.Length / 2];
        }
    }
}
