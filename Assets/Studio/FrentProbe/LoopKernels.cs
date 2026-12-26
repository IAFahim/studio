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

[assembly: RegisterGenericJobType(typeof(LoopKernelJob<BounceCount>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<BouncePointer>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<BounceVolatile>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<BounceNone>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<GravityCount>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<GravityPointer>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<GravityNone>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<FloorBranch>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<FloorSelect>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<FloorPointer>))]

namespace Studio.Frent.Probe
{
    /// <summary>A loop over whole chunks of two columns of three floats each.</summary>
    public unsafe interface ILoopKernel
    {
        void Rows([NoAlias] float* p, [NoAlias] float* v, int count);
    }

    public unsafe struct BounceCount : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = count >> 31;
            float u0 = 1.6f, dt = 0.0001f, g = 9.81f * 0.0001f;
            uint m = 0x492492u | (uint)zero;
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
                    float r = n4 ? n3 : n2;
                    int b = *(int*)&r ^ zero; p2[i] = *(float*)&b;
                }
        }
    }

    public unsafe struct BouncePointer : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3);
            float u0 = 1.6f, dt = 0.0001f, g = 9.81f * 0.0001f;
            uint m = 0x492492u | (uint)zero;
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
                    float r = n4 ? n3 : n2;
                    int b = *(int*)&r ^ zero; p2[i] = *(float*)&b;
                }
        }
    }

    public unsafe struct BounceVolatile : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = 0; zero = System.Threading.Volatile.Read(ref zero);
            float u0 = 1.6f, dt = 0.0001f, g = 9.81f * 0.0001f;
            uint m = 0x492492u | (uint)zero;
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
                    float r = n4 ? n3 : n2;
                    int b = *(int*)&r ^ zero; p2[i] = *(float*)&b;
                }
        }
    }

    public unsafe struct BounceNone : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = 0;
            float u0 = 1.6f, dt = 0.0001f, g = 9.81f * 0.0001f;
            uint m = 0x492492u | (uint)zero;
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
                    float r = n4 ? n3 : n2;
                    int b = *(int*)&r ^ zero; p2[i] = *(float*)&b;
                }
        }
    }

    public unsafe struct GravityCount : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = count >> 31;
            float u0 = 1.6f, dt = 0.0001f, g = 9.81f * 0.0001f;
            uint m = 0x492492u | (uint)zero;
            int done = count & ~7;
            for (int row = 0; row < done; row += 8, p1 += 24, p2 += 24)
                for (int i = 0; i < 24; i++)
                {
                    bool at = ((m >> i) & 1) != 0;
                    float n0 = p1[i];
                    float n2 = p2[i];
                    float v = at ? n2 - g : n2 - 0f * dt;
                    float p = n0 + v * dt;
                    bool low = p < 0f;
                    p1[i] = at & low ? 0f : p;
                    float r = at ? (low ? -v * 0.5f : v) : v;
                    p2[i] = r;
                }
        }
    }

    public unsafe struct GravityPointer : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3);
            float u0 = 1.6f, dt = 0.0001f, g = 9.81f * 0.0001f;
            uint m = 0x492492u | (uint)zero;
            int done = count & ~7;
            for (int row = 0; row < done; row += 8, p1 += 24, p2 += 24)
                for (int i = 0; i < 24; i++)
                {
                    bool at = ((m >> i) & 1) != 0;
                    float n0 = p1[i];
                    float n2 = p2[i];
                    float v = at ? n2 - g : n2 - 0f * dt;
                    float p = n0 + v * dt;
                    bool low = p < 0f;
                    p1[i] = at & low ? 0f : p;
                    float r = at ? (low ? -v * 0.5f : v) : v;
                    p2[i] = r;
                }
        }
    }

    public unsafe struct GravityNone : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = 0;
            float u0 = 1.6f, dt = 0.0001f, g = 9.81f * 0.0001f;
            uint m = 0x492492u | (uint)zero;
            int done = count & ~7;
            for (int row = 0; row < done; row += 8, p1 += 24, p2 += 24)
                for (int i = 0; i < 24; i++)
                {
                    bool at = ((m >> i) & 1) != 0;
                    float n0 = p1[i];
                    float n2 = p2[i];
                    float v = at ? n2 - g : n2 - 0f * dt;
                    float p = n0 + v * dt;
                    bool low = p < 0f;
                    p1[i] = at & low ? 0f : p;
                    float r = at ? (low ? -v * 0.5f : v) : v;
                    p2[i] = r;
                }
        }
    }

    public unsafe struct FloorBranch : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = 0;
            float u0 = 1.3f, low = 1.31f;
            for (int i = 0; i < count * 3; i++)
            {
                if (p1[i] < u0) p1[i] = low;
                low += 0f;
            }
        }
    }

    public unsafe struct FloorSelect : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = 0;
            float u0 = 1.3f, low = 1.31f;
            for (int i = 0; i < count * 3; i++)
            {
                float n = p1[i];
                p1[i] = n < u0 ? low : n;
            }
        }
    }

    public unsafe struct FloorPointer : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3);
            float u0 = 1.3f, low = 1.31f;
            for (int i = 0; i < count * 3; i++)
            {
                float n = p1[i];
                float r = n < u0 ? low : n;
                int b = *(int*)&r ^ zero;
                p1[i] = *(float*)&b;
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
            if (Rows <= 0)
                return;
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
            foreach (int chunks in new[] { 17 })
            {
                Measure<BounceCount>(chunks);
                Measure<BouncePointer>(chunks);
                Measure<BounceVolatile>(chunks);
                Measure<BounceNone>(chunks);
                Measure<GravityCount>(chunks);
                Measure<GravityPointer>(chunks);
                Measure<GravityNone>(chunks);
                Measure<FloorBranch>(chunks);
                Measure<FloorSelect>(chunks);
                Measure<FloorPointer>(chunks);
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
