#pragma warning disable CS0219
using System;
using System.Diagnostics;
using System.Globalization;
using Studio.Frent.Probe;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using Debug = UnityEngine.Debug;

[assembly: RegisterGenericJobType(typeof(LoopKernelJob<BounceLane24>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<BounceLane48>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<BounceLaneTrip>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<BounceRowAll>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<BounceRowOne>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<SingleLane24>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<SingleLane48>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<SingleLaneTrip>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<SingleRowAll>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<SingleRowOne>))]

namespace Studio.Frent.Probe
{
    /// <summary>A loop over whole chunks of two columns of three floats each.</summary>
    public unsafe interface ILoopKernel
    {
        void Rows([NoAlias] float* p, [NoAlias] float* v, int count);
    }

    public unsafe struct BounceLane24 : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            float u0 = 1.6f, dt = 0.0001f;
            uint m = 0x492492u | (uint)(count >> 31);
            int done = count & ~7;
            
            for (int row = 0; row < done; row += 8, p1 += 24, p2 += 24)
                for (int i = 0; i < 24; i++)
                {
                    bool at = ((m >> i) & 1) != 0;
                    float n0 = p1[i];
                    bool n1 = n0 < u0;
                    float n2 = p2[i];
                    float n3 = -n2;
                    bool n4 = at & n1;
                    float n5 = n4 ? n3 : n2;
                    p2[i] = n5;
                }
        }
    }

    public unsafe struct BounceLane48 : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            float u0 = 1.6f, dt = 0.0001f;
            ulong m = 0x492492492492ul | (ulong)(count >> 31);
            int done = count & ~15;
            
            for (int row = 0; row < done; row += 16, p1 += 48, p2 += 48)
                for (int i = 0; i < 48; i++)
                {
                    bool at = ((m >> i) & 1) != 0;
                    float n0 = p1[i];
                    bool n1 = n0 < u0;
                    float n2 = p2[i];
                    float n3 = -n2;
                    bool n4 = at & n1;
                    float n5 = n4 ? n3 : n2;
                    p2[i] = n5;
                }
        }
    }

    public unsafe struct BounceLaneTrip : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            float u0 = 1.6f, dt = 0.0001f;
            uint m = 0x492492u | (uint)(count >> 31);
            int done = count & ~7;
            int places = 24 + (count >> 31);
            for (int row = 0; row < done; row += 8, p1 += 24, p2 += 24)
                for (int i = 0; i < places; i++)
                {
                    bool at = ((m >> i) & 1) != 0;
                    float n0 = p1[i];
                    bool n1 = n0 < u0;
                    float n2 = p2[i];
                    float n3 = -n2;
                    bool n4 = at & n1;
                    float n5 = n4 ? n3 : n2;
                    p2[i] = n5;
                }
        }
    }

    public unsafe struct BounceRowAll : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            float u0 = 1.6f, dt = 0.0001f;
            for (int row = 0; row < count; row++, p1 += 3, p2 += 3)
            {
                float n0 = p1[1];
                bool n1 = n0 < u0;
                float n2 = p2[1];
                float n3 = -n2;
                float n4 = n1 ? n3 : n2;
                float a = p2[0], b = p2[2];
                p2[0] = a;
                p2[1] = n4;
                p2[2] = b;
            }
        }
    }

    public unsafe struct BounceRowOne : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            float u0 = 1.6f, dt = 0.0001f;
            for (int row = 0; row < count; row++, p1 += 3, p2 += 3)
            {
                float n0 = p1[1];
                bool n1 = n0 < u0;
                float n2 = p2[1];
                float n3 = -n2;
                float n4 = n1 ? n3 : n2;
                p2[1] = n4;
            }
        }
    }

    public unsafe struct SingleLane24 : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            float u0 = 1.6f, dt = 0.0001f;
            uint m = 0x492492u | (uint)(count >> 31);
            int done = count & ~7;
            
            for (int row = 0; row < done; row += 8, p1 += 24, p2 += 24)
                for (int i = 0; i < 24; i++)
                {
                    bool at = ((m >> i) & 1) != 0;
                    float n0 = p1[i];
                    float n1 = p2[i];
                    float n2 = n1 * dt;
                    float n3 = n0 + n2;
                    float n4 = at ? n3 : n0;
                    p1[i] = n4;
                }
        }
    }

    public unsafe struct SingleLane48 : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            float u0 = 1.6f, dt = 0.0001f;
            ulong m = 0x492492492492ul | (ulong)(count >> 31);
            int done = count & ~15;
            
            for (int row = 0; row < done; row += 16, p1 += 48, p2 += 48)
                for (int i = 0; i < 48; i++)
                {
                    bool at = ((m >> i) & 1) != 0;
                    float n0 = p1[i];
                    float n1 = p2[i];
                    float n2 = n1 * dt;
                    float n3 = n0 + n2;
                    float n4 = at ? n3 : n0;
                    p1[i] = n4;
                }
        }
    }

    public unsafe struct SingleLaneTrip : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            float u0 = 1.6f, dt = 0.0001f;
            uint m = 0x492492u | (uint)(count >> 31);
            int done = count & ~7;
            int places = 24 + (count >> 31);
            for (int row = 0; row < done; row += 8, p1 += 24, p2 += 24)
                for (int i = 0; i < places; i++)
                {
                    bool at = ((m >> i) & 1) != 0;
                    float n0 = p1[i];
                    float n1 = p2[i];
                    float n2 = n1 * dt;
                    float n3 = n0 + n2;
                    float n4 = at ? n3 : n0;
                    p1[i] = n4;
                }
        }
    }

    public unsafe struct SingleRowAll : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            float u0 = 1.6f, dt = 0.0001f;
            for (int row = 0; row < count; row++, p1 += 3, p2 += 3)
            {
                float n0 = p1[1];
                float n1 = p2[1];
                float n2 = n1 * dt;
                float n3 = n0 + n2;
                float a = p1[0], b = p1[2];
                p1[0] = a;
                p1[1] = n3;
                p1[2] = b;
            }
        }
    }

    public unsafe struct SingleRowOne : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            float u0 = 1.6f, dt = 0.0001f;
            for (int row = 0; row < count; row++, p1 += 3, p2 += 3)
            {
                float n0 = p1[1];
                float n1 = p2[1];
                float n2 = n1 * dt;
                float n3 = n0 + n2;
                p1[1] = n3;
            }
        }
    }

    [BurstCompile(CompileSynchronously = true)]
    public unsafe struct LoopKernelJob<TKernel> : IJob
        where TKernel : unmanaged, ILoopKernel
    {
        [NativeDisableUnsafePtrRestriction] public float* P;
        [NativeDisableUnsafePtrRestriction] public float* V;
        public int Chunks, Rows, Stride, Repeat;

        public void Execute()
        {
            TKernel kernel = default;
            for (int r = 0; r < Repeat; r++)
                for (int c = 0; c < Chunks; c++)
                    kernel.Rows(P + c * Stride, V + c * Stride, Rows);
        }
    }

    public static unsafe class LoopKernels
    {
        public static void Run(string where)
        {
            Debug.Log("FRENT_PROBE loop kernels where=" + where + " columns=kernel entities best/median ns per entity, 582 rows in every 16 KiB chunk");
            foreach (int chunks in new[] { 17, 172 })
            {
                Measure<BounceLane24>(chunks);
                Measure<BounceLane48>(chunks);
                Measure<BounceLaneTrip>(chunks);
                Measure<BounceRowAll>(chunks);
                Measure<BounceRowOne>(chunks);
                Measure<SingleLane24>(chunks);
                Measure<SingleLane48>(chunks);
                Measure<SingleLaneTrip>(chunks);
                Measure<SingleRowAll>(chunks);
                Measure<SingleRowOne>(chunks);
            }
        }

        static void Measure<TKernel>(int chunks) where TKernel : unmanaged, ILoopKernel
        {
            const int rows = 582, bytes = 16384;
            byte* memory = (byte*)UnsafeUtility.Malloc((long)chunks * bytes, 4096, Allocator.Persistent);
            for (int c = 0; c < chunks; c++)
            {
                float* f = (float*)(memory + (long)c * bytes);
                for (int k = 0; k < bytes / 4; k++)
                    f[k] = 1 + (c + k) % 7 * 0.25f;
            }
            LoopKernelJob<TKernel> job = new LoopKernelJob<TKernel> { P = (float*)(memory + 128), V = (float*)(memory + 128 + rows * 12 + 32), Chunks = chunks, Rows = rows, Stride = bytes / 4, Repeat = 1 };
            job.Run();
            int count = chunks * rows;
            job.Repeat = Math.Max(1, 2000000 / count);
            double[] times = new double[11];
            for (int r = 0; r < times.Length; r++)
            {
                long start = Stopwatch.GetTimestamp();
                job.Run();
                times[r] = (Stopwatch.GetTimestamp() - start) * 1e9 / Stopwatch.Frequency / ((double)job.Repeat * count);
            }
            Array.Sort(times);
            Debug.Log("FRENT_PROBE loop " + typeof(TKernel).Name.PadRight(22) + count.ToString().PadLeft(8) + "  " + times[0].ToString("F3", CultureInfo.InvariantCulture) + "/" + times[5].ToString("F3", CultureInfo.InvariantCulture));
            UnsafeUtility.Free(memory, Allocator.Persistent);
        }
    }
}
