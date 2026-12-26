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

[assembly: RegisterGenericJobType(typeof(LoopKernelJob<FlagMask>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<StopMask>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<StopMaskPlain>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<TurnMask>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<FadeMask>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<DamageNow>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<DamageMask>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<SeekNow>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<SeekMask>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<BounceNow>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<BounceMask>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<BounceMaskIn>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<GravityNow>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<GravityMask>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<FloorNow>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<FloorMask>))]

namespace Studio.Frent.Probe
{
    /// <summary>A loop over whole chunks of two columns of three floats each.</summary>
    public unsafe interface ILoopKernel
    {
        void Rows([NoAlias] float* p, [NoAlias] float* v, int count);
    }

    public unsafe struct FlagMask : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; 
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 1)
            {
                float n1 = p1[1]; bool c = n1 < u0; float n0 = p1[0]; float n5 = p2[0]; int m = c ? -1 : 0; m ^= zero; int o0 = *(int*)&n5, a0_ = *(int*)&n0; int b0 = o0 ^ ((a0_ ^ o0) & m); p2[0] = *(float*)&b0; 
            }
        }
    }

    public unsafe struct StopMask : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; 
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 3)
            {
                float y = p1[1]; bool c = y < u0; float v0 = p2[0], v1 = p2[1], v2 = p2[2]; float z = 0f; int m = c ? -1 : 0; m ^= zero; int o0 = *(int*)&v0, a0_ = *(int*)&z; int b0 = o0 ^ ((a0_ ^ o0) & m); int o1 = *(int*)&v1, a1_ = *(int*)&z; int b1 = o1 ^ ((a1_ ^ o1) & m); int o2 = *(int*)&v2, a2_ = *(int*)&z; int b2 = o2 ^ ((a2_ ^ o2) & m); p2[0] = *(float*)&b0; p2[1] = *(float*)&b1; p2[2] = *(float*)&b2; 
            }
        }
    }

    public unsafe struct StopMaskPlain : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; 
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 3)
            {
                float y = p1[1]; bool c = y < u0; float v0 = p2[0], v1 = p2[1], v2 = p2[2]; float z = 0f; int m = c ? -1 : 0; int o0 = *(int*)&v0, a0_ = *(int*)&z; int b0 = o0 ^ ((a0_ ^ o0) & m); int o1 = *(int*)&v1, a1_ = *(int*)&z; int b1 = o1 ^ ((a1_ ^ o1) & m); int o2 = *(int*)&v2, a2_ = *(int*)&z; int b2 = o2 ^ ((a2_ ^ o2) & m); p2[0] = *(float*)&b0; p2[1] = *(float*)&b1; p2[2] = *(float*)&b2; 
            }
        }
    }

    public unsafe struct TurnMask : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; 
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 3)
            {
                float x0 = p1[0], x1 = p1[1], x2 = p1[2], v0 = p2[0], v1 = p2[1], v2 = p2[2]; float d = x0 * v0 + x1 * v1 + x2 * v2; bool c = d > 3f; float m0 = -v0, m1 = -v1, m2 = -v2; int m = c ? -1 : 0; m ^= zero; int o0 = *(int*)&v0, a0_ = *(int*)&m0; int b0 = o0 ^ ((a0_ ^ o0) & m); int o1 = *(int*)&v1, a1_ = *(int*)&m1; int b1 = o1 ^ ((a1_ ^ o1) & m); int o2 = *(int*)&v2, a2_ = *(int*)&m2; int b2 = o2 ^ ((a2_ ^ o2) & m); p2[0] = *(float*)&b0; p2[1] = *(float*)&b1; p2[2] = *(float*)&b2; 
            }
        }
    }

    public unsafe struct FadeMask : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count * 3 / 4; 
            for (int row = 0; row < n_; row++, p1 += 4, p2 += 1)
            {
                float a3 = p1[3]; float h = p2[0]; bool c = h < u0; int m = c ? -1 : 0; m ^= zero; int o0 = *(int*)&a3, a0_ = *(int*)&h; int b0 = o0 ^ ((a0_ ^ o0) & m); p1[3] = *(float*)&b0; 
            }
        }
    }

    public unsafe struct DamageNow : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; 
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 1)
            {
                float n1 = p1[1]; bool c = n1 < u0; float n5 = p2[0]; float n6 = n5 - dt; float r = c ? n6 : n5; int b1 = *(int*)&r ^ zero; p2[0] = *(float*)&b1; 
            }
        }
    }

    public unsafe struct DamageMask : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; 
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 1)
            {
                float n1 = p1[1]; bool c = n1 < u0; float n5 = p2[0]; float n6 = n5 - dt; int m = c ? -1 : 0; m ^= zero; int o0 = *(int*)&n5, a0_ = *(int*)&n6; int b0 = o0 ^ ((a0_ ^ o0) & m); p2[0] = *(float*)&b0; 
            }
        }
    }

    public unsafe struct SeekNow : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; float t0 = 3f, t1 = 2f, t2 = 1f;
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 3)
            {
                float x0 = p1[0], x1 = p1[1], x2 = p1[2]; float d0 = t0 - x0, d1 = t1 - x1, d2 = t2 - x2; float len = math.sqrt(d0 * d0 + d1 * d1 + d2 * d2); bool c = len > 0.5f; float q0 = d0 / len, q1 = d1 / len, q2 = d2 / len; float n0 = x0 + q0 * dt, n1 = x1 + q1 * dt, n2 = x2 + q2 * dt; p1[0] = c ? n0 : t0; p1[1] = c ? n1 : t1; p1[2] = c ? n2 : t2;
            }
        }
    }

    public unsafe struct SeekMask : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; float t0 = 3f, t1 = 2f, t2 = 1f;
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 3)
            {
                float x0 = p1[0], x1 = p1[1], x2 = p1[2]; float d0 = t0 - x0, d1 = t1 - x1, d2 = t2 - x2; float len = math.sqrt(d0 * d0 + d1 * d1 + d2 * d2); bool c = len > 0.5f; float q0 = d0 / len, q1 = d1 / len, q2 = d2 / len; float n0 = x0 + q0 * dt, n1 = x1 + q1 * dt, n2 = x2 + q2 * dt; int m = c ? -1 : 0; m ^= zero; int o0 = *(int*)&t0, a0_ = *(int*)&n0; int b0 = o0 ^ ((a0_ ^ o0) & m); int o1 = *(int*)&t1, a1_ = *(int*)&n1; int b1 = o1 ^ ((a1_ ^ o1) & m); int o2 = *(int*)&t2, a2_ = *(int*)&n2; int b2 = o2 ^ ((a2_ ^ o2) & m); p1[0] = *(float*)&b0; p1[1] = *(float*)&b1; p1[2] = *(float*)&b2; 
            }
        }
    }

    public unsafe struct BounceNow : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f, g = 9.81f * 0.0001f;  int done = count & ~7;
            for (int row = 0; row < done; row += 8, p1 += 24, p2 += 24)
            for (int i = 0; i < 24; i++)
            {
                bool at = ((0x492492u >> i) & 1) != 0; float n0 = p1[i]; bool n1 = n0 < u0; float n2 = p2[i]; float n3 = -n2; bool c = at & n1; float r = c ? n3 : n2; int b0 = *(int*)&r ^ zero; p2[i] = *(float*)&b0; 
            }
        }
    }

    public unsafe struct BounceMask : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f, g = 9.81f * 0.0001f;  int done = count & ~7;
            for (int row = 0; row < done; row += 8, p1 += 24, p2 += 24)
            for (int i = 0; i < 24; i++)
            {
                bool at = ((0x492492u >> i) & 1) != 0; float n0 = p1[i]; bool n1 = n0 < u0; float n2 = p2[i]; float n3 = -n2; bool c = at & n1; int m = c ? -1 : 0; m ^= zero; int o0 = *(int*)&n2, a0_ = *(int*)&n3; int b0 = o0 ^ ((a0_ ^ o0) & m); p2[i] = *(float*)&b0; 
            }
        }
    }

    public unsafe struct BounceMaskIn : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f, g = 9.81f * 0.0001f;  int done = count & ~7;
            for (int row = 0; row < done; row += 8, p1 += 24, p2 += 24)
            for (int i = 0; i < 24; i++)
            {
                bool at = ((0x492492u >> i) & 1) != 0; float n0 = p1[i]; bool c = n0 < u0; float n2 = p2[i]; float n3 = -n2; int m = c ? -1 : 0; m &= at ? -1 : 0; m ^= zero; int o0 = *(int*)&n2, a0_ = *(int*)&n3; int b0 = o0 ^ ((a0_ ^ o0) & m); p2[i] = *(float*)&b0; 
            }
        }
    }

    public unsafe struct GravityNow : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f, g = 9.81f * 0.0001f;  int done = count & ~7;
            for (int row = 0; row < done; row += 8, p1 += 24, p2 += 24)
            for (int i = 0; i < 24; i++)
            {
                bool at = ((0x492492u >> i) & 1) != 0; float n0 = p1[i]; float n2 = p2[i]; float v = at ? n2 - g : n2 - 0f * dt; float p = n0 + v * dt; bool low = p < 0f; p1[i] = at & low ? 0f : p; float r = at ? (low ? -v * 0.5f : v) : v; p2[i] = r;
            }
        }
    }

    public unsafe struct GravityMask : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f, g = 9.81f * 0.0001f;  int done = count & ~7;
            for (int row = 0; row < done; row += 8, p1 += 24, p2 += 24)
            for (int i = 0; i < 24; i++)
            {
                bool at = ((0x492492u >> i) & 1) != 0; float n0 = p1[i]; float n2 = p2[i]; float v = at ? n2 - g : n2 - 0f * dt; float p = n0 + v * dt; bool low = p < 0f; float z = 0f, h = -v * 0.5f; bool c = at & low; int m = c ? -1 : 0; m ^= zero; int o0 = *(int*)&p, a0_ = *(int*)&z; int b0 = o0 ^ ((a0_ ^ o0) & m); int o1 = *(int*)&v, a1_ = *(int*)&h; int b1 = o1 ^ ((a1_ ^ o1) & m); p1[i] = *(float*)&b0; p2[i] = *(float*)&b1; 
            }
        }
    }

    public unsafe struct FloorNow : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, z = 1.7f;
            for (int i = 0; i < count * 3; i++)
            {
                float n = p1[i]; bool c = n < u0; float r = c ? z : n; int b0 = *(int*)&r ^ zero; p1[i] = *(float*)&b0; 
            }
        }
    }

    public unsafe struct FloorMask : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, z = 1.7f;
            for (int i = 0; i < count * 3; i++)
            {
                float n = p1[i]; bool c = n < u0; int m = c ? -1 : 0; m ^= zero; int o0 = *(int*)&n, a0_ = *(int*)&z; int b0 = o0 ^ ((a0_ ^ o0) & m); p1[i] = *(float*)&b0; 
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
                Measure<FlagMask>(chunks);
                Measure<StopMask>(chunks);
                Measure<StopMaskPlain>(chunks);
                Measure<TurnMask>(chunks);
                Measure<FadeMask>(chunks);
                Measure<DamageNow>(chunks);
                Measure<DamageMask>(chunks);
                Measure<SeekNow>(chunks);
                Measure<SeekMask>(chunks);
                Measure<BounceNow>(chunks);
                Measure<BounceMask>(chunks);
                Measure<BounceMaskIn>(chunks);
                Measure<GravityNow>(chunks);
                Measure<GravityMask>(chunks);
                Measure<FloorNow>(chunks);
                Measure<FloorMask>(chunks);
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
