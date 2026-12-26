#pragma warning disable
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

[assembly: RegisterGenericJobType(typeof(LoopKernelJob<BounceNow>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<BounceTimes>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<BounceXor>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<BounceZero>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<BounceNested>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<BounceOther>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<BounceSelect>))]

namespace Studio.Frent.Probe
{
    /// <summary>A loop over whole chunks of two columns of three floats each.</summary>
    public unsafe interface ILoopKernel
    {
        void Rows([NoAlias] float* p, [NoAlias] float* v, int count);
    }

    public unsafe struct BounceNow : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            float u0 = 1.6f, dt = 0.0001f, one = 1f, minus = -1f;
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
                    p2[i] = n4 ? n3 : n2;
                }
        }
    }

    public unsafe struct BounceTimes : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            float u0 = 1.6f, dt = 0.0001f, one = 1f, minus = -1f;
            uint m = 0x492492u | (uint)(count >> 31);
            int done = count & ~7;
            for (int row = 0; row < done; row += 8, p1 += 24, p2 += 24)
                for (int i = 0; i < 24; i++)
                {
                    bool at = ((m >> i) & 1) != 0;
                    float n0 = p1[i];
                    bool n1 = n0 < u0;
                    float n2 = p2[i];
                    bool n4 = at & n1;
                    p2[i] = n2 * (n4 ? minus : one);
                }
        }
    }

    public unsafe struct BounceXor : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            float u0 = 1.6f, dt = 0.0001f, one = 1f, minus = -1f;
            uint m = 0x492492u | (uint)(count >> 31);
            int done = count & ~7;
            for (int row = 0; row < done; row += 8, p1 += 24, p2 += 24)
                for (int i = 0; i < 24; i++)
                {
                    bool at = ((m >> i) & 1) != 0;
                    float n0 = p1[i];
                    bool n1 = n0 < u0;
                    float n2 = p2[i];
                    bool n4 = at & n1;
                    p2[i] = math.asfloat(math.asuint(n2) ^ (n4 ? 0x80000000u : 0u));
                }
        }
    }

    public unsafe struct BounceZero : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            float u0 = 1.6f, dt = 0.0001f, one = 1f, minus = -1f;
            uint m = 0x492492u | (uint)(count >> 31);
            int done = count & ~7;
            for (int row = 0; row < done; row += 8, p1 += 24, p2 += 24)
                for (int i = 0; i < 24; i++)
                {
                    bool at = ((m >> i) & 1) != 0;
                    float n0 = p1[i];
                    bool n1 = n0 < u0;
                    float n2 = p2[i];
                    float n3 = 0f - n2;
                    bool n4 = at & n1;
                    p2[i] = n4 ? n3 : n2;
                }
        }
    }

    public unsafe struct BounceNested : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            float u0 = 1.6f, dt = 0.0001f, one = 1f, minus = -1f;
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
                    float n4 = n1 ? n3 : n2;
                    p2[i] = at ? n4 : n2;
                }
        }
    }

    public unsafe struct BounceOther : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            float u0 = 1.6f, dt = 0.0001f, one = 1f, minus = -1f;
            uint m = 0x492492u | (uint)(count >> 31);
            int done = count & ~7;
            for (int row = 0; row < done; row += 8, p1 += 24, p2 += 24)
                for (int i = 0; i < 24; i++)
                {
                    bool at = ((m >> i) & 1) != 0;
                    float n0 = p1[i];
                    bool n1 = n0 < u0;
                    float n2 = p2[i];
                    float n3 = n2 * dt;
                    bool n4 = at & n1;
                    p2[i] = n4 ? n3 : n2;
                }
        }
    }

    public unsafe struct BounceSelect : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            float u0 = 1.6f, dt = 0.0001f, one = 1f, minus = -1f;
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
                    p2[i] = math.select(n2, n3, n4);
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
                Measure<BounceNow>(chunks);
                Measure<BounceTimes>(chunks);
                Measure<BounceXor>(chunks);
                Measure<BounceZero>(chunks);
                Measure<BounceNested>(chunks);
                Measure<BounceOther>(chunks);
                Measure<BounceSelect>(chunks);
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
