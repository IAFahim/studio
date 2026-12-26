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

[assembly: RegisterGenericJobType(typeof(LoopKernelJob<KernelMoveFlat>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<KernelMoveRows>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<KernelMoveFloat3>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<KernelGravityRows>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<KernelGravityTable>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<KernelGravityTable2>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<KernelGravityModulo>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<KernelGravityFloat4>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<KernelSinFlat>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<KernelSinRows>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<KernelBounceTable>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<KernelNormalizeRows>))]
[assembly: RegisterGenericJobType(typeof(LoopKernelJob<KernelNormalizeBlock>))]

namespace Studio.Frent.Probe
{
    /// <summary>A loop over whole chunks of two columns of three floats each.</summary>
    public unsafe interface ILoopKernel
    {
        void Rows([NoAlias] float* p, [NoAlias] float* v, int count);
    }

    public unsafe struct KernelMoveFlat : ILoopKernel
    {
        public void Rows([NoAlias] float* p, [NoAlias] float* v, int count)
        {
            float dt = 0.0001f;
            for (int i = 0; i < count * 3; i++)
                p[i] += v[i] * dt;
        }
    }

    public unsafe struct KernelMoveRows : ILoopKernel
    {
        public void Rows([NoAlias] float* p, [NoAlias] float* v, int count)
        {
            float dt = 0.0001f;
            for (int i = 0; i < count; i++, p += 3, v += 3)
            {
                p[0] += v[0] * dt;
                p[1] += v[1] * dt;
                p[2] += v[2] * dt;
            }
        }
    }

    public unsafe struct KernelMoveFloat3 : ILoopKernel
    {
        public void Rows([NoAlias] float* p, [NoAlias] float* v, int count)
        {
            float dt = 0.0001f;
            for (int i = 0; i < count; i++)
                ((float3*)p)[i] += ((float3*)v)[i] * dt;
        }
    }

    public unsafe struct KernelGravityRows : ILoopKernel
    {
        public void Rows([NoAlias] float* p, [NoAlias] float* v, int count)
        {
            float dt = 0.0001f;
            for (int i = 0; i < count; i++, p += 3, v += 3)
            {
                float px = p[0], py = p[1], pz = p[2], vx = v[0], vy = v[1], vz = v[2];
                vy = vy - 9.81f * dt;
                vx = vx - vx * 0.0001f * dt;
                vy = vy - vy * 0.0001f * dt;
                vz = vz - vz * 0.0001f * dt;
                px = px + vx * dt;
                py = py + vy * dt;
                pz = pz + vz * dt;
                bool low = py < 0;
                p[0] = px;
                p[1] = low ? -py : py;
                p[2] = pz;
                v[0] = vx;
                v[1] = low ? -vy * 0.5f : vy;
                v[2] = vz;
            }
        }
    }

    public unsafe struct KernelGravityTable : ILoopKernel
    {
        public void Rows([NoAlias] float* p, [NoAlias] float* v, int count)
        {
            float dt = 0.0001f;
            int* y = stackalloc int[24];
            for (int k = 0; k < 24; k++)
                y[k] = k % 3 == 1 ? -1 : 0;
            int blocks = count >> 3;
            for (int b = 0; b < blocks; b++, p += 24, v += 24)
                for (int k = 0; k < 24; k++)
                {
                    float p0 = p[k], v0 = v[k];
                    bool isY = y[k] != 0;
                    float v1 = isY ? v0 - 9.81f * dt : v0;
                    float v2 = v1 - v1 * 0.0001f * dt;
                    float p1 = p0 + v2 * dt;
                    bool low = isY & p1 < 0;
                    p[k] = low ? -p1 : p1;
                    v[k] = low ? -v2 * 0.5f : v2;
                }
            new KernelGravityRows().Rows(p, v, count & 7);
        }
    }

    public unsafe struct KernelGravityTable2 : ILoopKernel
    {
        public void Rows([NoAlias] float* p, [NoAlias] float* v, int count)
        {
            float dt = 0.0001f;
            int* y = stackalloc int[48];
            for (int k = 0; k < 48; k++)
                y[k] = k % 3 == 1 ? -1 : 0;
            int blocks = count >> 4;
            for (int b = 0; b < blocks; b++, p += 48, v += 48)
                for (int k = 0; k < 48; k++)
                {
                    float p0 = p[k], v0 = v[k];
                    bool isY = y[k] != 0;
                    float v1 = isY ? v0 - 9.81f * dt : v0;
                    float v2 = v1 - v1 * 0.0001f * dt;
                    float p1 = p0 + v2 * dt;
                    bool low = isY & p1 < 0;
                    p[k] = low ? -p1 : p1;
                    v[k] = low ? -v2 * 0.5f : v2;
                }
            new KernelGravityRows().Rows(p, v, count & 15);
        }
    }

    public unsafe struct KernelGravityModulo : ILoopKernel
    {
        public void Rows([NoAlias] float* p, [NoAlias] float* v, int count)
        {
            float dt = 0.0001f;
            int blocks = count >> 3;
            for (int b = 0; b < blocks; b++, p += 24, v += 24)
                for (int k = 0; k < 24; k++)
                {
                    float p0 = p[k], v0 = v[k];
                    bool isY = ((0x492492 >> k) & 1) != 0;
                    float v1 = isY ? v0 - 9.81f * dt : v0;
                    float v2 = v1 - v1 * 0.0001f * dt;
                    float p1 = p0 + v2 * dt;
                    bool low = isY & p1 < 0;
                    p[k] = low ? -p1 : p1;
                    v[k] = low ? -v2 * 0.5f : v2;
                }
            new KernelGravityRows().Rows(p, v, count & 7);
        }
    }

    public unsafe struct KernelGravityFloat4 : ILoopKernel
    {
        static void Four([NoAlias] float* p, [NoAlias] float* v, float dt, bool4 isY)
        {
            float4 p0 = *(float4*)p, v0 = *(float4*)v;
            float4 v1 = math.select(v0, v0 - 9.81f * dt, isY);
            float4 v2 = v1 - v1 * 0.0001f * dt;
            float4 p1 = p0 + v2 * dt;
            bool4 low = isY & p1 < 0;
            *(float4*)p = math.select(p1, -p1, low);
            *(float4*)v = math.select(v2, -v2 * 0.5f, low);
        }

        public void Rows([NoAlias] float* p, [NoAlias] float* v, int count)
        {
            float dt = 0.0001f;
            int blocks = count >> 2;
            for (int b = 0; b < blocks; b++, p += 12, v += 12)
            {
                Four(p, v, dt, new bool4(false, true, false, false));
                Four(p + 4, v + 4, dt, new bool4(true, false, false, true));
                Four(p + 8, v + 8, dt, new bool4(false, false, true, false));
            }
            new KernelGravityRows().Rows(p, v, count & 3);
        }
    }

    public unsafe struct KernelSinFlat : ILoopKernel
    {
        public void Rows([NoAlias] float* p, [NoAlias] float* v, int count)
        {
            float dt = 0.0001f;
            for (int i = 0; i < count * 3; i++)
                p[i] = math.sin(p[i] + v[i] * dt);
        }
    }

    public unsafe struct KernelSinRows : ILoopKernel
    {
        public void Rows([NoAlias] float* p, [NoAlias] float* v, int count)
        {
            float dt = 0.0001f;
            for (int i = 0; i < count; i++, p += 3, v += 3)
            {
                p[0] = math.sin(p[0] + v[0] * dt);
                p[1] = math.sin(p[1] + v[1] * dt);
                p[2] = math.sin(p[2] + v[2] * dt);
            }
        }
    }

    public unsafe struct KernelBounceTable : ILoopKernel
    {
        public void Rows([NoAlias] float* p, [NoAlias] float* v, int count)
        {
            float floor = 1.6f;
            int* y = stackalloc int[24];
            for (int k = 0; k < 24; k++)
                y[k] = k % 3 == 1 ? -1 : 0;
            int blocks = count >> 3;
            for (int b = 0; b < blocks; b++, p += 24, v += 24)
                for (int k = 0; k < 24; k++)
                    v[k] = y[k] != 0 & p[k] < floor ? -v[k] : v[k];
            for (int i = 0; i < (count & 7); i++)
                if (p[i * 3 + 1] < floor)
                    v[i * 3 + 1] = -v[i * 3 + 1];
        }
    }

    public unsafe struct KernelNormalizeRows : ILoopKernel
    {
        public void Rows([NoAlias] float* p, [NoAlias] float* v, int count)
        {
            float dt = 0.0001f;
            for (int i = 0; i < count; i++, p += 3, v += 3)
            {
                float px = p[0] + v[0] * dt, py = p[1] + v[1] * dt, pz = p[2] + v[2] * dt;
                float scale = 1.0f / math.sqrt(px * px + py * py + pz * pz);
                p[0] = scale * px;
                p[1] = scale * py;
                p[2] = scale * pz;
            }
        }
    }

    public unsafe struct KernelNormalizeBlock : ILoopKernel
    {
        public void Rows([NoAlias] float* p, [NoAlias] float* v, int count)
        {
            float dt = 0.0001f;
            float* x = stackalloc float[8], y = stackalloc float[8], z = stackalloc float[8];
            int blocks = count >> 3;
            for (int b = 0; b < blocks; b++, p += 24, v += 24)
            {
                for (int k = 0; k < 8; k++)
                {
                    x[k] = p[k * 3] + v[k * 3] * dt;
                    y[k] = p[k * 3 + 1] + v[k * 3 + 1] * dt;
                    z[k] = p[k * 3 + 2] + v[k * 3 + 2] * dt;
                }
                for (int k = 0; k < 8; k++)
                {
                    float scale = 1.0f / math.sqrt(x[k] * x[k] + y[k] * y[k] + z[k] * z[k]);
                    x[k] *= scale;
                    y[k] *= scale;
                    z[k] *= scale;
                }
                for (int k = 0; k < 8; k++)
                {
                    p[k * 3] = x[k];
                    p[k * 3 + 1] = y[k];
                    p[k * 3 + 2] = z[k];
                }
            }
            new KernelNormalizeRows().Rows(p, v, count & 7);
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
            foreach (int chunks in new[] { 17, 172, 1718 })
            {
                Measure<KernelMoveFlat>(chunks);
                Measure<KernelMoveRows>(chunks);
                Measure<KernelMoveFloat3>(chunks);
                Measure<KernelGravityRows>(chunks);
                Measure<KernelGravityTable>(chunks);
                Measure<KernelGravityTable2>(chunks);
                Measure<KernelGravityModulo>(chunks);
                Measure<KernelGravityFloat4>(chunks);
                Measure<KernelSinFlat>(chunks);
                Measure<KernelSinRows>(chunks);
                Measure<KernelBounceTable>(chunks);
                Measure<KernelNormalizeRows>(chunks);
                Measure<KernelNormalizeBlock>(chunks);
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
