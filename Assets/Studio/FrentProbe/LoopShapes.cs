using System;
using System.Diagnostics;
using System.Globalization;
using Frent.Native;
using Frent.Native.UnityBridge;
using Studio.Frent.Probe;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using Debug = UnityEngine.Debug;

[assembly: RegisterGenericJobType(typeof(LoopShapeJob<LoopMove, LoopP3, LoopV3>))]
[assembly: RegisterGenericJobType(typeof(LoopShapeJob<LoopMoveMath, LoopFloat3A, LoopFloat3B>))]
[assembly: RegisterGenericJobType(typeof(LoopShapeJob<LoopGravity, LoopP3, LoopV3>))]
[assembly: RegisterGenericJobType(typeof(LoopShapeJob<LoopSum, LoopP3, LoopV3>))]
[assembly: RegisterGenericJobType(typeof(LoopShapeJob<LoopRegen, LoopH1, LoopG1>))]
[assembly: RegisterGenericJobType(typeof(LoopShapeJob<LoopClamp, LoopH1, LoopG1>))]
[assembly: RegisterGenericJobType(typeof(LoopShapeJob<LoopSin, LoopH1, LoopG1>))]
[assembly: RegisterGenericJobType(typeof(LoopShapeJob<LoopSin3, LoopFloat3A, LoopFloat3B>))]
[assembly: RegisterGenericJobType(typeof(LoopShapeJob<LoopBounce, LoopP3, LoopV3>))]
[assembly: RegisterGenericJobType(typeof(LoopShapeJob<LoopNormalize, LoopFloat3A, LoopFloat3B>))]
[assembly: RegisterGenericJobType(typeof(LoopShapeJob<LoopSpeed, LoopP3, LoopH1>))]
[assembly: RegisterGenericJobType(typeof(LoopShapeJob<LoopMatrix, LoopM16, LoopT8>))]
[assembly: RegisterGenericJobType(typeof(LoopShapeJob<LoopMoveMathFlat, LoopFloat3A, LoopFloat3B>))]
[assembly: RegisterGenericJobType(typeof(LoopShapeJob<LoopGravityFlat, LoopP3, LoopV3>))]
[assembly: RegisterGenericJobType(typeof(LoopShapeJob<LoopGravitySelect, LoopP3, LoopV3>))]
[assembly: RegisterGenericJobType(typeof(LoopShapeJob<LoopGravityMath, LoopFloat3A, LoopFloat3B>))]
[assembly: RegisterGenericJobType(typeof(LoopShapeJob<LoopSin3Flat, LoopFloat3A, LoopFloat3B>))]
[assembly: RegisterGenericJobType(typeof(LoopShapeJob<LoopBounceFlat, LoopP3, LoopV3>))]
[assembly: RegisterGenericJobType(typeof(LoopShapeJob<LoopNormalizeFlat, LoopFloat3A, LoopFloat3B>))]

namespace Studio.Frent.Probe
{
    public struct LoopP3 { public float X, Y, Z; }
    public struct LoopV3 { public float X, Y, Z; }
    public struct LoopFloat3A { public float3 Value; }
    public struct LoopFloat3B { public float3 Value; }
    public struct LoopH1 { public float Value; }
    public struct LoopG1 { public float Value; }
    public struct LoopM16 { public float4x4 Value; }
    public struct LoopT8 { public float3 Position; public float Scale; public quaternion Rotation; }

    public struct LoopMove : IForEach<LoopP3, LoopV3>
    {
        public float Dt;
        public void Execute(ref LoopP3 p, ref LoopV3 v)
        {
            p.X += v.X * Dt;
            p.Y += v.Y * Dt;
            p.Z += v.Z * Dt;
        }
    }

    public struct LoopMoveMath : IForEach<LoopFloat3A, LoopFloat3B>
    {
        public float Dt;
        public void Execute(ref LoopFloat3A p, ref LoopFloat3B v) => p.Value += v.Value * Dt;
    }

    public struct LoopGravity : IForEach<LoopP3, LoopV3>
    {
        public float Dt;
        public void Execute(ref LoopP3 p, ref LoopV3 v)
        {
            v.Y -= 9.81f * Dt;
            v.X -= v.X * 0.0001f * Dt;
            v.Y -= v.Y * 0.0001f * Dt;
            v.Z -= v.Z * 0.0001f * Dt;
            p.X += v.X * Dt;
            p.Y += v.Y * Dt;
            p.Z += v.Z * Dt;
            if (p.Y < 0)
            {
                p.Y = -p.Y;
                v.Y = -v.Y * 0.5f;
            }
        }
    }

    public struct LoopSum : IForEach<LoopP3, LoopV3>
    {
        public float Total;
        public void Execute(ref LoopP3 p, ref LoopV3 v) => Total += p.X + v.Y;
    }

    public struct LoopRegen : IForEach<LoopH1, LoopG1>
    {
        public float Dt;
        public void Execute(ref LoopH1 h, ref LoopG1 g) => h.Value += g.Value * Dt;
    }

    public struct LoopClamp : IForEach<LoopH1, LoopG1>
    {
        public float Dt;
        public void Execute(ref LoopH1 h, ref LoopG1 g) => h.Value = math.clamp(h.Value + g.Value * Dt, 0f, 100f);
    }

    public struct LoopSin : IForEach<LoopH1, LoopG1>
    {
        public float Dt;
        public void Execute(ref LoopH1 h, ref LoopG1 g) => h.Value = math.sin(h.Value + g.Value * Dt);
    }

    public struct LoopSin3 : IForEach<LoopFloat3A, LoopFloat3B>
    {
        public float Dt;
        public void Execute(ref LoopFloat3A p, ref LoopFloat3B v) => p.Value = math.sin(p.Value + v.Value * Dt);
    }

    public struct LoopBounce : IForEach<LoopP3, LoopV3>
    {
        public float Floor;
        public void Execute(ref LoopP3 p, ref LoopV3 v)
        {
            if (p.Y < Floor)
                v.Y = -v.Y;
        }
    }

    public struct LoopNormalize : IForEach<LoopFloat3A, LoopFloat3B>
    {
        public float Dt;
        public void Execute(ref LoopFloat3A p, ref LoopFloat3B v) => p.Value = math.normalize(p.Value + v.Value * Dt);
    }

    public struct LoopSpeed : IForEach<LoopP3, LoopH1>
    {
        public float Dt;
        public void Execute(ref LoopP3 p, ref LoopH1 s)
        {
            p.X += s.Value * Dt;
            p.Z -= s.Value * Dt;
        }
    }

    public struct LoopMatrix : IForEach<LoopM16, LoopT8>
    {
        public float Dt;
        public void Execute(ref LoopM16 m, ref LoopT8 t) => m.Value = float4x4.TRS(t.Position * Dt, t.Rotation, t.Scale);
    }

    // The same work as the jobs above, written the way a generator would: one plain number at a time and no branches.
    public struct LoopMoveMathFlat : IForEach<LoopFloat3A, LoopFloat3B>
    {
        public float Dt;
        public void Execute(ref LoopFloat3A p, ref LoopFloat3B v)
        {
            float px = p.Value.x, py = p.Value.y, pz = p.Value.z, vx = v.Value.x, vy = v.Value.y, vz = v.Value.z;
            p.Value.x = px + vx * Dt;
            p.Value.y = py + vy * Dt;
            p.Value.z = pz + vz * Dt;
        }
    }

    public struct LoopGravityFlat : IForEach<LoopP3, LoopV3>
    {
        public float Dt;
        public void Execute(ref LoopP3 p, ref LoopV3 v)
        {
            float px = p.X, py = p.Y, pz = p.Z, vx = v.X, vy = v.Y, vz = v.Z;
            vy = vy - 9.81f * Dt;
            vx = vx - vx * 0.0001f * Dt;
            vy = vy - vy * 0.0001f * Dt;
            vz = vz - vz * 0.0001f * Dt;
            px = px + vx * Dt;
            py = py + vy * Dt;
            pz = pz + vz * Dt;
            bool low = py < 0;
            p.X = px;
            p.Y = low ? -py : py;
            p.Z = pz;
            v.X = vx;
            v.Y = low ? -vy * 0.5f : vy;
            v.Z = vz;
        }
    }

    public struct LoopGravitySelect : IForEach<LoopP3, LoopV3>
    {
        public float Dt;
        public void Execute(ref LoopP3 p, ref LoopV3 v)
        {
            float px = p.X, py = p.Y, pz = p.Z, vx = v.X, vy = v.Y, vz = v.Z;
            vy = vy - 9.81f * Dt;
            vx = vx - vx * 0.0001f * Dt;
            vy = vy - vy * 0.0001f * Dt;
            vz = vz - vz * 0.0001f * Dt;
            px = px + vx * Dt;
            py = py + vy * Dt;
            pz = pz + vz * Dt;
            bool low = py < 0;
            p.X = px;
            p.Y = math.select(py, -py, low);
            p.Z = pz;
            v.X = vx;
            v.Y = math.select(vy, -vy * 0.5f, low);
            v.Z = vz;
        }
    }

    public struct LoopSin3Flat : IForEach<LoopFloat3A, LoopFloat3B>
    {
        public float Dt;
        public void Execute(ref LoopFloat3A p, ref LoopFloat3B v)
        {
            float px = p.Value.x, py = p.Value.y, pz = p.Value.z, vx = v.Value.x, vy = v.Value.y, vz = v.Value.z;
            p.Value.x = math.sin(px + vx * Dt);
            p.Value.y = math.sin(py + vy * Dt);
            p.Value.z = math.sin(pz + vz * Dt);
        }
    }

    public struct LoopBounceFlat : IForEach<LoopP3, LoopV3>
    {
        public float Floor;
        public void Execute(ref LoopP3 p, ref LoopV3 v)
        {
            float py = p.Y, vy = v.Y;
            v.Y = py < Floor ? -vy : vy;
        }
    }

    public struct LoopNormalizeFlat : IForEach<LoopFloat3A, LoopFloat3B>
    {
        public float Dt;
        public void Execute(ref LoopFloat3A p, ref LoopFloat3B v)
        {
            float px = p.Value.x, py = p.Value.y, pz = p.Value.z, vx = v.Value.x, vy = v.Value.y, vz = v.Value.z;
            px = px + vx * Dt;
            py = py + vy * Dt;
            pz = pz + vz * Dt;
            float scale = 1.0f / math.sqrt(px * px + py * py + pz * pz);
            p.Value.x = scale * px;
            p.Value.y = scale * py;
            p.Value.z = scale * pz;
        }
    }

    public struct LoopGravityMath : IForEach<LoopFloat3A, LoopFloat3B>
    {
        public float Dt;
        public void Execute(ref LoopFloat3A p, ref LoopFloat3B v)
        {
            v.Value += new float3(0, -9.81f, 0) * Dt;
            v.Value -= v.Value * 0.0001f * Dt;
            p.Value += v.Value * Dt;
            if (p.Value.y < 0)
            {
                p.Value.y = -p.Value.y;
                v.Value.y = -v.Value.y * 0.5f;
            }
        }
    }

    public unsafe struct LoopRun
    {
        public void* Rows1;
        public void* Rows2;
        public int Count;
    }

    [BurstCompile(CompileSynchronously = true)]
    public unsafe struct LoopShapeJob<TJob, T1, T2> : IJob
        where TJob : unmanaged, IForEach<T1, T2>
        where T1 : unmanaged
        where T2 : unmanaged
    {
        public const int Shapes = 6;

        [NativeDisableUnsafePtrRestriction] public LoopRun* Runs;
        [NativeDisableUnsafePtrRestriction] public int* Managed;
        public int RunCount;
        public int Repeat;
        public int Shape;
        public TJob Job;

        [BurstDiscard]
        void Mark() => *Managed = 1;

        public void Execute()
        {
            Mark();
            switch (Shape)
            {
                case 0:
                    for (int k = 0; k < Repeat; k++)
                        for (int i = 0; i < RunCount; i++)
                        {
                            TJob job = Job;
                            By1(ref job, (T1*)Runs[i].Rows1, (T2*)Runs[i].Rows2, Runs[i].Count);
                            Job = job;
                        }
                    break;
                case 1:
                    for (int k = 0; k < Repeat; k++)
                        for (int i = 0; i < RunCount; i++)
                        {
                            TJob job = Job;
                            By2(ref job, (T1*)Runs[i].Rows1, (T2*)Runs[i].Rows2, Runs[i].Count);
                            Job = job;
                        }
                    break;
                case 2:
                    for (int k = 0; k < Repeat; k++)
                        for (int i = 0; i < RunCount; i++)
                        {
                            TJob job = Job;
                            By4(ref job, (T1*)Runs[i].Rows1, (T2*)Runs[i].Rows2, Runs[i].Count);
                            Job = job;
                        }
                    break;
                case 3:
                    for (int k = 0; k < Repeat; k++)
                        for (int i = 0; i < RunCount; i++)
                        {
                            TJob job = Job;
                            By8(ref job, (T1*)Runs[i].Rows1, (T2*)Runs[i].Rows2, Runs[i].Count);
                            Job = job;
                        }
                    break;
                case 4:
                    for (int k = 0; k < Repeat; k++)
                        for (int i = 0; i < RunCount; i++)
                        {
                            TJob job = Job;
                            By8Pointers(ref job, (T1*)Runs[i].Rows1, (T2*)Runs[i].Rows2, Runs[i].Count);
                            Job = job;
                        }
                    break;
                case 5:
                    for (int k = 0; k < Repeat; k++)
                        for (int i = 0; i < RunCount; i++)
                        {
                            TJob job = Job;
                            By16(ref job, (T1*)Runs[i].Rows1, (T2*)Runs[i].Rows2, Runs[i].Count);
                            Job = job;
                        }
                    break;
            }
        }

        static void By1([NoAlias] ref TJob job, [NoAlias] T1* rows1, [NoAlias] T2* rows2, int rowCount)
        {
            for (int row = 0; row < rowCount; row++)
                job.Execute(ref rows1[row], ref rows2[row]);
        }

        static void By2([NoAlias] ref TJob job, [NoAlias] T1* rows1, [NoAlias] T2* rows2, int rowCount)
        {
            int row = 0;
            for (; row + 2 <= rowCount; row += 2)
            {
                job.Execute(ref rows1[row], ref rows2[row]);
                job.Execute(ref rows1[row + 1], ref rows2[row + 1]);
            }
            for (; row < rowCount; row++)
                job.Execute(ref rows1[row], ref rows2[row]);
        }

        static void By4([NoAlias] ref TJob job, [NoAlias] T1* rows1, [NoAlias] T2* rows2, int rowCount)
        {
            int row = 0;
            for (; row + 4 <= rowCount; row += 4)
            {
                job.Execute(ref rows1[row], ref rows2[row]);
                job.Execute(ref rows1[row + 1], ref rows2[row + 1]);
                job.Execute(ref rows1[row + 2], ref rows2[row + 2]);
                job.Execute(ref rows1[row + 3], ref rows2[row + 3]);
            }
            for (; row < rowCount; row++)
                job.Execute(ref rows1[row], ref rows2[row]);
        }

        static void By8([NoAlias] ref TJob job, [NoAlias] T1* rows1, [NoAlias] T2* rows2, int rowCount)
        {
            int row = 0;
            for (; row + 8 <= rowCount; row += 8)
            {
                job.Execute(ref rows1[row], ref rows2[row]);
                job.Execute(ref rows1[row + 1], ref rows2[row + 1]);
                job.Execute(ref rows1[row + 2], ref rows2[row + 2]);
                job.Execute(ref rows1[row + 3], ref rows2[row + 3]);
                job.Execute(ref rows1[row + 4], ref rows2[row + 4]);
                job.Execute(ref rows1[row + 5], ref rows2[row + 5]);
                job.Execute(ref rows1[row + 6], ref rows2[row + 6]);
                job.Execute(ref rows1[row + 7], ref rows2[row + 7]);
            }
            for (; row < rowCount; row++)
                job.Execute(ref rows1[row], ref rows2[row]);
        }

        static void By8Pointers([NoAlias] ref TJob job, [NoAlias] T1* rows1, [NoAlias] T2* rows2, int rowCount)
        {
            for (int left = rowCount >> 3; left > 0; left--)
            {
                job.Execute(ref rows1[0], ref rows2[0]);
                job.Execute(ref rows1[1], ref rows2[1]);
                job.Execute(ref rows1[2], ref rows2[2]);
                job.Execute(ref rows1[3], ref rows2[3]);
                job.Execute(ref rows1[4], ref rows2[4]);
                job.Execute(ref rows1[5], ref rows2[5]);
                job.Execute(ref rows1[6], ref rows2[6]);
                job.Execute(ref rows1[7], ref rows2[7]);
                rows1 += 8;
                rows2 += 8;
            }
            for (int row = 0; row < (rowCount & 7); row++)
                job.Execute(ref rows1[row], ref rows2[row]);
        }

        static void By16([NoAlias] ref TJob job, [NoAlias] T1* rows1, [NoAlias] T2* rows2, int rowCount)
        {
            int row = 0;
            for (; row + 16 <= rowCount; row += 16)
            {
                job.Execute(ref rows1[row], ref rows2[row]);
                job.Execute(ref rows1[row + 1], ref rows2[row + 1]);
                job.Execute(ref rows1[row + 2], ref rows2[row + 2]);
                job.Execute(ref rows1[row + 3], ref rows2[row + 3]);
                job.Execute(ref rows1[row + 4], ref rows2[row + 4]);
                job.Execute(ref rows1[row + 5], ref rows2[row + 5]);
                job.Execute(ref rows1[row + 6], ref rows2[row + 6]);
                job.Execute(ref rows1[row + 7], ref rows2[row + 7]);
                job.Execute(ref rows1[row + 8], ref rows2[row + 8]);
                job.Execute(ref rows1[row + 9], ref rows2[row + 9]);
                job.Execute(ref rows1[row + 10], ref rows2[row + 10]);
                job.Execute(ref rows1[row + 11], ref rows2[row + 11]);
                job.Execute(ref rows1[row + 12], ref rows2[row + 12]);
                job.Execute(ref rows1[row + 13], ref rows2[row + 13]);
                job.Execute(ref rows1[row + 14], ref rows2[row + 14]);
                job.Execute(ref rows1[row + 15], ref rows2[row + 15]);
            }
            for (; row < rowCount; row++)
                job.Execute(ref rows1[row], ref rows2[row]);
        }
    }

    public static unsafe class LoopShapes
    {
        public static void Run(string where)
        {
            Debug.Log("FRENT_PROBE loops where=" + where + " cpu=" + SystemInfo.processorType + " threads=" + SystemInfo.processorCount
                + " burst=" + BurstCompiler.IsEnabled + " columns=job entities by1 by2 by4 by8 by8pointers by16 (best ns per entity, then median)");
            foreach (int count in new[] { 10000, 100000, 1000000 })
            {
                Measure<LoopMove, LoopP3, LoopV3>("move", new LoopMove { Dt = 0.0001f }, count);
                Measure<LoopMoveMath, LoopFloat3A, LoopFloat3B>("move float3", new LoopMoveMath { Dt = 0.0001f }, count);
                Measure<LoopGravity, LoopP3, LoopV3>("gravity", new LoopGravity { Dt = 0.0001f }, count);
                Measure<LoopSum, LoopP3, LoopV3>("sum", default, count);
                Measure<LoopRegen, LoopH1, LoopG1>("regen", new LoopRegen { Dt = 0.0001f }, count);
                Measure<LoopClamp, LoopH1, LoopG1>("clamp", new LoopClamp { Dt = 0.0001f }, count);
                Measure<LoopSin, LoopH1, LoopG1>("sin", new LoopSin { Dt = 0.0001f }, count);
                Measure<LoopSin3, LoopFloat3A, LoopFloat3B>("sin float3", new LoopSin3 { Dt = 0.0001f }, count);
                Measure<LoopBounce, LoopP3, LoopV3>("bounce", new LoopBounce { Floor = 1.6f }, count);
                Measure<LoopNormalize, LoopFloat3A, LoopFloat3B>("normalize", new LoopNormalize { Dt = 0.0001f }, count);
                Measure<LoopSpeed, LoopP3, LoopH1>("speed", new LoopSpeed { Dt = 0.0001f }, count);
                Measure<LoopMatrix, LoopM16, LoopT8>("matrix", new LoopMatrix { Dt = 1.0001f }, count);
                Measure<LoopMoveMathFlat, LoopFloat3A, LoopFloat3B>("move f3 flat", new LoopMoveMathFlat { Dt = 0.0001f }, count);
                Measure<LoopGravityFlat, LoopP3, LoopV3>("gravity flat", new LoopGravityFlat { Dt = 0.0001f }, count);
                Measure<LoopGravitySelect, LoopP3, LoopV3>("gravity select", new LoopGravitySelect { Dt = 0.0001f }, count);
                Measure<LoopGravityMath, LoopFloat3A, LoopFloat3B>("gravity f3", new LoopGravityMath { Dt = 0.0001f }, count);
                Measure<LoopSin3Flat, LoopFloat3A, LoopFloat3B>("sin f3 flat", new LoopSin3Flat { Dt = 0.0001f }, count);
                Measure<LoopBounceFlat, LoopP3, LoopV3>("bounce flat", new LoopBounceFlat { Floor = 1.6f }, count);
                Measure<LoopNormalizeFlat, LoopFloat3A, LoopFloat3B>("norm f3 flat", new LoopNormalizeFlat { Dt = 0.0001f }, count);
            }
        }

        static void Measure<TJob, T1, T2>(string name, TJob job, int count)
            where TJob : unmanaged, IForEach<T1, T2>
            where T1 : unmanaged
            where T2 : unmanaged
        {
            NativeWorld world = new FrentUnityAllocator(FrentHugePages.Off).CreateWorld(1024);
            for (int i = 0; i < count; i++)
                world.CreateEntity(default(T1), default(T2));
            NativeQuery query = world.Query().With<T1>().With<T2>().Build();
            int chunks = query.UpdateChunkCache();
            LoopRun* runs = (LoopRun*)UnsafeUtility.Malloc(sizeof(LoopRun) * chunks, 16, Allocator.Persistent);
            int* managed = (int*)UnsafeUtility.Malloc(sizeof(int), 16, Allocator.Persistent);
            *managed = 0;
            int seed = 0;
            for (int i = 0; i < chunks; i++)
            {
                ChunkView chunk = query.GetChunk(i);
                float* rows1 = (float*)chunk.GetComponents<T1>(ComponentType<T1>.Value);
                float* rows2 = (float*)chunk.GetComponents<T2>(ComponentType<T2>.Value);
                for (int k = 0; k < chunk.Count * sizeof(T1) / 4; k++)
                    rows1[k] = 1 + seed++ % 7 * 0.25f;
                for (int k = 0; k < chunk.Count * sizeof(T2) / 4; k++)
                    rows2[k] = 1 + seed++ % 5 * 0.25f;
                runs[i] = new LoopRun { Rows1 = rows1, Rows2 = rows2, Count = chunk.Count };
            }

            const int shapes = LoopShapeJob<TJob, T1, T2>.Shapes, rounds = 11;
            double[][] times = new double[shapes][];
            LoopShapeJob<TJob, T1, T2> loop = new LoopShapeJob<TJob, T1, T2> { Runs = runs, RunCount = chunks, Managed = managed, Job = job };
            for (int shape = 0; shape < shapes; shape++)
            {
                times[shape] = new double[rounds];
                loop.Shape = shape;
                loop.Repeat = 1;
                loop.Run();
            }
            int repeat = Math.Max(1, 2000000 / count);
            for (int round = 0; round < rounds; round++)
                for (int shape = 0; shape < shapes; shape++)
                {
                    loop.Shape = shape;
                    loop.Repeat = repeat;
                    long start = Stopwatch.GetTimestamp();
                    loop.Run();
                    times[shape][round] = (Stopwatch.GetTimestamp() - start) * 1e9 / Stopwatch.Frequency / ((double)repeat * count);
                }
            string line = "";
            for (int shape = 0; shape < shapes; shape++)
            {
                Array.Sort(times[shape]);
                line += "  " + times[shape][0].ToString("F3", CultureInfo.InvariantCulture) + "/" + times[shape][rounds / 2].ToString("F3", CultureInfo.InvariantCulture);
            }
            Debug.Log("FRENT_PROBE loop " + (name + (*managed != 0 ? " MANAGED" : "")).PadRight(15) + count.ToString().PadLeft(8) + line);
            UnsafeUtility.Free(runs, Allocator.Persistent);
            UnsafeUtility.Free(managed, Allocator.Persistent);
            FrentJobSafety.DisposeWorld(ref world);
        }
    }
}
