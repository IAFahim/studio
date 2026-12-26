using System;
using Frent.Native;
using Frent.Native.UnityBridge;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Debug = UnityEngine.Debug;

namespace Studio.Frent.Probe
{
    /// <summary>1 when managed code ran the job, 2 when Burst's did.</summary>
    public struct Seen { public int By; }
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
    public partial struct SeeOne : IJobEntity { void Execute(ref Seen s) => s.By = Who.Runs(); }
    public unsafe struct SeeChunk : IChunkJob
    {
        public ComponentType Type;
        public void Execute(in ChunkView chunk, int i) { Seen* s = chunk.GetComponents<Seen>(Type); for (int row = 0; row < chunk.Count; row++) s[row].By = Who.Runs(); }
    }
    public struct Forget : IForEach<Seen> { public void Execute(ref Seen s) => s.By = 0; }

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
            ScheduleCost();

            try { MainThreadProbe.Run(expected, Check); }
            catch (Exception e) { Check("Burst code on the main thread", false, e.ToString().Replace("\n", " | ")); }
            try { TogetherProbe.Run(expected, Check); }
            catch (Exception e) { Check("Frent inside an ECS world", false, e.ToString().Replace("\n", " | ")); }
            return failures;
        }

        /// <summary>What one schedule and complete costs on the main thread, over a query with one chunk.</summary>
        static void ScheduleCost()
        {
            NativeWorld world = FrentWorlds.Create("Cost");
            for (int i = 0; i < 4; i++)
                world.CreateEntity(new Seen(), new Speed());
            NativeQuery all = world.Query().With<Seen>().Build();
            NativeQuery changed = SeeOne.CreateQuery(world);
            string line = "FRENT_PROBE schedule cost, ns for one schedule and complete:";
            line += " IForEach " + Best(() => new SeeEach().Schedule(all).Complete());
            line += ", IJobEntity " + Best(() => new SeeOne().Schedule(changed).Complete());
            line += ", IForEach parallel " + Best(() => new SeeEach().ScheduleParallel(all).Complete());
            line += ", ten in a row " + Best(() =>
            {
                global::Unity.Jobs.JobHandle h = default;
                for (int i = 0; i < 10; i++)
                    h = new SeeEach().Schedule(all, h);
                h.Complete();
            }, 10);
            world.Dispose();
            Debug.Log(line + ", in Entities " + TogetherProbe.ScheduleCost());
        }

        internal static string Best(Action action, int per = 1)
        {
            long best = long.MaxValue;
            for (int sample = 0; sample < 200; sample++)
            {
                long start = System.Diagnostics.Stopwatch.GetTimestamp();
                for (int i = 0; i < 20; i++)
                    action();
                best = Math.Min(best, System.Diagnostics.Stopwatch.GetTimestamp() - start);
            }
            return (best * 1e9 / System.Diagnostics.Stopwatch.Frequency / 20 / per).ToString("F0");
        }
    }
}
