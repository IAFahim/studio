using System;
using System.Diagnostics;
using Frent.Native;
using Frent.Native.UnityBridge;
using Studio.Frent.Probe;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Jobs.LowLevel.Unsafe;
using UnityEngine;
using Debug = UnityEngine.Debug;
using JobHandle = Unity.Jobs.JobHandle;

[assembly: RegisterGenericJobType(typeof(ForEachJob<ProbeMove, ProbePosition, ProbeVelocity>))]
[assembly: RegisterGenericJobType(typeof(ChunkJobParallel<ProbeDespawn>))]
[assembly: RegisterGenericJobType(typeof(ChunkJobParallel<ProbeWitnessJob>))]
[assembly: RegisterGenericJobType(typeof(ChunkJob<ProbeSum>))]

namespace Studio.Frent.Probe
{
    public struct ProbePosition { public float X, Y, Z; }
    public struct ProbeVelocity { public float X, Y, Z; }
    public struct ProbeWitness { public int RanManaged; }

    public struct ProbeMove : IForEach<ProbePosition, ProbeVelocity>
    {
        public float Dt;

        public void Execute(ref ProbePosition p, ref ProbeVelocity v)
        {
            p.X += v.X * Dt;
            p.Y += v.Y * Dt;
            p.Z += v.Z * Dt;
        }
    }

    public unsafe struct ProbeDespawn : IChunkJob
    {
        public ComponentType Position;
        public float Limit;
        public EntityCommandBuffer.ParallelWriter Commands;

        public void Execute(in ChunkView chunk, int chunkIndexInQuery)
        {
            ProbePosition* p = chunk.GetComponents<ProbePosition>(Position);
            EntityCommandBuffer.ParallelWriter writer = Commands.ForThread(chunk.ThreadIndex);
            for (int row = 0; row < chunk.Count; row++)
                if (p[row].X > Limit)
                    writer.DestroyEntity(chunkIndexInQuery, chunk.Entities[row]);
        }
    }

    public unsafe struct ProbeWitnessJob : IChunkJob
    {
        public ComponentType Witness;

        public void Execute(in ChunkView chunk, int chunkIndexInQuery)
        {
            int managed = 0;
            Mark(ref managed);
            ProbeWitness* w = chunk.GetComponents<ProbeWitness>(Witness);
            for (int row = 0; row < chunk.Count; row++)
                w[row].RanManaged = managed;
        }

        [BurstDiscard]
        static void Mark(ref int managed) => managed = 1;
    }

    public unsafe struct ProbeSum : IChunkJob
    {
        public ComponentType Position;
        public double Sum;

        public void Execute(in ChunkView chunk, int chunkIndexInQuery)
        {
            ProbePosition* p = chunk.GetComponents<ProbePosition>(Position);
            for (int row = 0; row < chunk.Count; row++)
                Sum += p[row].X;
        }
    }

    public sealed class FrentProbe : MonoBehaviour
    {
        int failures;

        void Check(string name, bool ok, string detail = "")
        {
            if (!ok)
                failures++;
            Debug.Log("FRENT_PROBE " + (ok ? "ok   " : "FAIL ") + name + (detail.Length == 0 ? "" : ": " + detail));
        }

        void Start()
        {
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            Debug.Log("FRENT_PROBE start " + Application.unityVersion + " " + Application.platform + " burst=" + BurstCompiler.IsEnabled
                + " workers=" + JobsUtility.JobWorkerCount + " runtime=" + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
            foreach (FrentHugePages pages in new[] { FrentHugePages.Off, FrentHugePages.On })
            {
                try
                {
                    Scenario(pages);
                }
                catch (Exception e)
                {
                    Check("scenario " + pages, false, e.ToString().Replace("\n", " | "));
                }
            }
            failures += VerbProbe.Run();
            failures += LoopReal.Run("player");
            LoopEntities.Run("player");
            Debug.Log("FRENT_PROBE done failures=" + failures);
            Application.Quit(failures == 0 ? 0 : 3);
        }

        void Scenario(FrentHugePages pages)
        {
            string tag = " [huge pages " + pages + "]";
            FrentUnityAllocator allocator = new FrentUnityAllocator(pages);
            NativeWorld world = allocator.CreateWorld(1024);
            const int count = 200000;
            long createStart = Stopwatch.GetTimestamp();
            for (int i = 0; i < count; i++)
                world.CreateEntity(new ProbePosition { X = i }, new ProbeVelocity { X = 1, Y = 2, Z = 3 }, new ProbeWitness { RanManaged = -1 });
            double createNs = Ns(createStart) / count;
            Check("creates entities" + tag, world.EntityCount == count, world.EntityCount + ", " + createNs.ToString("F1") + " ns each");

            NativeQuery all = world.Query().With<ProbePosition>().With<ProbeVelocity>().Build();
            NativeQuery witnesses = world.Query().With<ProbeWitness>().Build();

            witnesses.ScheduleBurst(new ProbeWitnessJob { Witness = ComponentType<ProbeWitness>.Value }, world).Complete();
            Entity first = witnesses.GetChunk(0).Entities[0];
            Check("chunk job runs as Burst code" + tag, world.GetComponent<ProbeWitness>(first).RanManaged == 0, "ranManaged=" + world.GetComponent<ProbeWitness>(first).RanManaged);

            for (int i = 0; i < 10; i++)
                all.ScheduleForEach<ProbeMove, ProbePosition, ProbeVelocity>(new ProbeMove { Dt = 0.5f }, world).Complete();
            ProbeSum sum = new ProbeSum { Position = ComponentType<ProbePosition>.Value };
            all.RunBurstSingleThreaded(ref sum, world);
            double expected = (double)count * (count - 1) / 2 + 5.0 * count;
            Check("foreach job and single-threaded sum" + tag, sum.Sum == expected, sum.Sum + " expected " + expected);

            EntityCommandBuffer commands = world.CreateCommandBuffer();
            all.ScheduleBurst(new ProbeDespawn { Position = ComponentType<ProbePosition>.Value, Limit = 100004.5f, Commands = commands.AsParallelWriter() }, world).Complete();
            commands.Playback(ref world);
            commands.Dispose();
            Check("parallel command buffer destroys" + tag, world.EntityCount == 100000, world.EntityCount.ToString());

            NativeQuery left = world.Query().With<ProbePosition>().Build();
            long best = long.MaxValue;
            for (int i = 0; i < 200; i++)
            {
                long start = Stopwatch.GetTimestamp();
                left.ScheduleForEach<ProbeMove, ProbePosition, ProbeVelocity>(new ProbeMove { Dt = 0.01f }, world).Complete();
                best = Math.Min(best, Stopwatch.GetTimestamp() - start);
            }
            Check("foreach speed" + tag, true, (best * 1e9 / Stopwatch.Frequency / world.EntityCount).ToString("F3") + " ns per entity over " + world.EntityCount + ", all workers");
            FrentJobSafety.DisposeWorld(ref world);
            Check("world disposed" + tag, !world.IsCreated);
            GC.KeepAlive(allocator);
        }

        static double Ns(long start) => (Stopwatch.GetTimestamp() - start) * 1e9 / Stopwatch.Frequency;
    }
}
