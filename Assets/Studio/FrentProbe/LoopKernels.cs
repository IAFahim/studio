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

[assembly: RegisterGenericJobType(typeof(LoopKernelJob<FlagNow>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<FlagPlain>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<FlagHideNew>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<FlagHideBoth>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<FlagHideOld>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<FlagAll>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<FlagMask>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<StopNow>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<StopHide>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<StopAnd>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<TurnNow>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<TurnHide>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<FadeNow>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<FadeHide>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<FadeHideAll>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<FadeOnly>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<HeightNow>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<HeightHideAll>))]

namespace Studio.Frent.Probe
{
    /// <summary>A loop over whole chunks of two columns of three floats each.</summary>
    public unsafe interface ILoopKernel
    {
        void Rows([NoAlias] float* p, [NoAlias] float* v, int count);
    }

    public unsafe struct FlagNow : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; 
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 1)
            {
                float n1 = p1[1]; bool c = n1 < u0; float n0 = p1[0]; float n5 = p2[0]; float r = c ? n0 : n5; int b1 = *(int*)&r ^ zero; p2[0] = *(float*)&b1; 
            }
        }
    }

    public unsafe struct FlagPlain : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; 
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 1)
            {
                float n1 = p1[1]; bool c = n1 < u0; float n0 = p1[0]; float n5 = p2[0]; float r = c ? n0 : n5; p2[0] = r;
            }
        }
    }

    public unsafe struct FlagHideNew : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; 
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 1)
            {
                float n1 = p1[1]; bool c = n1 < u0; float n0 = p1[0]; float n5 = p2[0]; int a = *(int*)&n0 ^ zero; int o = *(int*)&n5; int r = c ? a : o; *(int*)&p2[0] = r;
            }
        }
    }

    public unsafe struct FlagHideBoth : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; 
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 1)
            {
                float n1 = p1[1]; bool c = n1 < u0; float n0 = p1[0]; float n5 = p2[0]; int a = *(int*)&n0 ^ zero; int o = *(int*)&n5 ^ zero; int r = c ? a : o; *(int*)&p2[0] = r;
            }
        }
    }

    public unsafe struct FlagHideOld : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; 
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 1)
            {
                float n1 = p1[1]; bool c = n1 < u0; float n0 = p1[0]; float n5 = p2[0]; int a = *(int*)&n0; int o = *(int*)&n5 ^ zero; int r = c ? a : o; *(int*)&p2[0] = r;
            }
        }
    }

    public unsafe struct FlagAll : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; 
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 1)
            {
                float n1 = p1[1]; bool c = n1 < u0; float n0 = p1[0]; float n5 = p2[0]; float n9 = p1[2]; int z = *(int*)&n9 & zero; float r = c ? n0 : n5; int b1 = *(int*)&r ^ z; p2[0] = *(float*)&b1; 
            }
        }
    }

    public unsafe struct FlagMask : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; 
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 1)
            {
                float n1 = p1[1]; bool c = n1 < u0; float n0 = p1[0]; float n5 = p2[0]; int m = c ? -1 : 0; m ^= zero; int a = *(int*)&n0, o = *(int*)&n5; int r = o ^ ((a ^ o) & m); *(int*)&p2[0] = r;
            }
        }
    }

    public unsafe struct StopNow : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; 
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 3)
            {
                float y = p1[1]; bool c = y < u0; float v0 = p2[0], v1 = p2[1], v2 = p2[2]; float r0 = c ? 0f : v0; float r1 = c ? 0f : v1; float r2 = c ? 0f : v2; p2[0] = r0; p2[1] = r1; p2[2] = r2;
            }
        }
    }

    public unsafe struct StopHide : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; 
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 3)
            {
                float y = p1[1]; bool c = y < u0; float v0 = p2[0], v1 = p2[1], v2 = p2[2]; float r0 = c ? 0f : v0; float r1 = c ? 0f : v1; float r2 = c ? 0f : v2; int b0 = *(int*)&r0 ^ zero; int b1 = *(int*)&r1 ^ zero; int b2 = *(int*)&r2 ^ zero; p2[0] = *(float*)&b0; p2[1] = *(float*)&b1; p2[2] = *(float*)&b2; 
            }
        }
    }

    public unsafe struct StopAnd : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; 
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 3)
            {
                float y = p1[1]; int m = y < u0 ? 0 : -1; m ^= zero; int* q = (int*)p2; int v0 = q[0], v1 = q[1], v2 = q[2]; q[0] = v0 & m; q[1] = v1 & m; q[2] = v2 & m;
            }
        }
    }

    public unsafe struct TurnNow : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; 
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 3)
            {
                float x0 = p1[0], x1 = p1[1], x2 = p1[2], v0 = p2[0], v1 = p2[1], v2 = p2[2]; float d = x0 * v0 + x1 * v1 + x2 * v2; bool c = d > 3f; float m0 = -v0, m1 = -v1, m2 = -v2; float r0 = c ? m0 : v0; float r1 = c ? m1 : v1; float r2 = c ? m2 : v2; p2[0] = r0; p2[1] = r1; p2[2] = r2;
            }
        }
    }

    public unsafe struct TurnHide : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; 
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 3)
            {
                float x0 = p1[0], x1 = p1[1], x2 = p1[2], v0 = p2[0], v1 = p2[1], v2 = p2[2]; float d = x0 * v0 + x1 * v1 + x2 * v2; bool c = d > 3f; float m0 = -v0, m1 = -v1, m2 = -v2; float r0 = c ? m0 : v0; float r1 = c ? m1 : v1; float r2 = c ? m2 : v2; int b0 = *(int*)&r0 ^ zero; int b1 = *(int*)&r1 ^ zero; int b2 = *(int*)&r2 ^ zero; p2[0] = *(float*)&b0; p2[1] = *(float*)&b1; p2[2] = *(float*)&b2; 
            }
        }
    }

    public unsafe struct FadeNow : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count * 3 / 4; 
            for (int row = 0; row < n_; row++, p1 += 4, p2 += 1)
            {
                float a0 = p1[0], a1 = p1[1], a2 = p1[2], a3 = p1[3]; float h = p2[0]; bool c = h < u0; float r3 = c ? h : a3; p1[0] = a0; p1[1] = a1; p1[2] = a2; p1[3] = r3;
            }
        }
    }

    public unsafe struct FadeHide : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count * 3 / 4; 
            for (int row = 0; row < n_; row++, p1 += 4, p2 += 1)
            {
                float a0 = p1[0], a1 = p1[1], a2 = p1[2], a3 = p1[3]; float h = p2[0]; bool c = h < u0; float r3 = c ? h : a3; p1[0] = a0; p1[1] = a1; p1[2] = a2; int b3 = *(int*)&r3 ^ zero; p1[3] = *(float*)&b3; 
            }
        }
    }

    public unsafe struct FadeHideAll : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count * 3 / 4; 
            for (int row = 0; row < n_; row++, p1 += 4, p2 += 1)
            {
                float a0 = p1[0], a1 = p1[1], a2 = p1[2], a3 = p1[3]; float h = p2[0]; bool c = h < u0; float r3 = c ? h : a3; int b0 = *(int*)&a0 ^ zero; int b1 = *(int*)&a1 ^ zero; int b2 = *(int*)&a2 ^ zero; int b3 = *(int*)&r3 ^ zero; p1[0] = *(float*)&b0; p1[1] = *(float*)&b1; p1[2] = *(float*)&b2; p1[3] = *(float*)&b3; 
            }
        }
    }

    public unsafe struct FadeOnly : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count * 3 / 4; 
            for (int row = 0; row < n_; row++, p1 += 4, p2 += 1)
            {
                float a3 = p1[3]; float h = p2[0]; bool c = h < u0; float r3 = c ? h : a3; int b3 = *(int*)&r3 ^ zero; p1[3] = *(float*)&b3; 
            }
        }
    }

    public unsafe struct HeightNow : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; 
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 1)
            {
                float a0 = p1[0], a2 = p1[2]; float h = p2[0]; p1[0] = a0; p1[1] = h; p1[2] = a2;
            }
        }
    }

    public unsafe struct HeightHideAll : ILoopKernel
    {
        public void Rows([NoAlias] float* p1, [NoAlias] float* p2, int count)
        {
            int zero = (int)((ulong)p1 & 3); float u0 = 1.6f, dt = 0.0001f; int n_ = count; 
            for (int row = 0; row < n_; row++, p1 += 3, p2 += 1)
            {
                float a0 = p1[0], a2 = p1[2]; float h = p2[0]; int b0 = *(int*)&a0 ^ zero; int b1 = *(int*)&h ^ zero; int b2 = *(int*)&a2 ^ zero; p1[0] = *(float*)&b0; p1[1] = *(float*)&b1; p1[2] = *(float*)&b2; 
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
                Measure<FlagNow>(chunks);
                Measure<FlagPlain>(chunks);
                Measure<FlagHideNew>(chunks);
                Measure<FlagHideBoth>(chunks);
                Measure<FlagHideOld>(chunks);
                Measure<FlagAll>(chunks);
                Measure<FlagMask>(chunks);
                Measure<StopNow>(chunks);
                Measure<StopHide>(chunks);
                Measure<StopAnd>(chunks);
                Measure<TurnNow>(chunks);
                Measure<TurnHide>(chunks);
                Measure<FadeNow>(chunks);
                Measure<FadeHide>(chunks);
                Measure<FadeHideAll>(chunks);
                Measure<FadeOnly>(chunks);
                Measure<HeightNow>(chunks);
                Measure<HeightHideAll>(chunks);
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
