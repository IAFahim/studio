using System;
using System.Diagnostics;
using System.Globalization;
using Frent.Native;
using Frent.Native.UnityBridge;
using Studio.Frent.Probe;
using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Jobs.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;
using Debug = UnityEngine.Debug;
using JobHandle = Unity.Jobs.JobHandle;

[assembly: RegisterGenericJobType(typeof(ForEachJob<RealMove, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealMoveRow, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealGravity, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealGravityRow, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealSeek, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealSeekRow, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealSine, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealSineRow, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealNormalize, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealNormalizeRow, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealNormalizeSafe, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealNormalizeSafeRow, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealClamp, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealClampRow, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealLerp, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealLerpRow, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealSelect, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealSelectRow, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealBounce, LoopP3, LoopV3>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealBounceRow, LoopP3, LoopV3>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealFields, LoopP3, LoopV3>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealFieldsRow, LoopP3, LoopV3>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealHealth, LoopH1, LoopG1>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealHealthRow, LoopH1, LoopG1>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealFloor, LoopH1, LoopG1>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealFloorRow, LoopH1, LoopG1>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealFlag, Pos, LoopH1>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealFlagRow, Pos, LoopH1>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealCopy, Pos, LoopH1>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealCopyRow, Pos, LoopH1>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealSum2, Pos, LoopH1>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealSum2Row, Pos, LoopH1>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealLenSq, Pos, LoopH1>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealLenSqRow, Pos, LoopH1>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealDamage, Pos, LoopH1>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealDamageRow, Pos, LoopH1>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealNear, Pos, LoopH1>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealNearRow, Pos, LoopH1>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealHeight, Pos, LoopH1>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealHeightRow, Pos, LoopH1>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealSwizzle, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealSwizzleRow, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealStop, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealStopRow, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealFade, Tint, LoopH1>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealFadeRow, Tint, LoopH1>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealCross, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealCrossRow, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealTurn, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealTurnRow, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealColor, Tint, Tint2>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealColorRow, Tint, Tint2>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealVector, OldPos, OldVel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealVectorRow, OldPos, OldVel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealCells, Cell, Step>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealCellsRow, Cell, Step>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealDouble, Big, BigVel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealDoubleRow, Big, BigVel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealWave, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealWaveRow, Pos, Vel>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealAccelerate, Pos, Vel, Acc>))]
[assembly: RegisterGenericJobType(typeof(ForEachJob<RealAccelerateRow, Pos, Vel, Acc>))]
[assembly: RegisterGenericJobType(typeof(ChunkJobParallel<RealEntityGravity.ChunkJob>))]
[assembly: RegisterGenericJobType(typeof(ChunkJobParallel<RealEntityGravityRow.ChunkJob>))]

namespace Studio.Frent.Probe
{
    public struct Pos { public float3 Value; }
    public struct Vel { public float3 Value; }
    public struct Acc { public float3 Value; }
    public struct Tint { public float4 Value; }
    public struct Tint2 { public float4 Value; }
    public struct Cell { public int3 Value; }
    public struct Step { public int3 Value; }
    public struct Big { public double3 Value; }
    public struct BigVel { public double3 Value; }
    public struct OldPos { public Vector3 Value; }
    public struct OldVel { public Vector3 Value; }

    // Each job twice: as a user writes it, and with a call that Burst drops but that keeps the generator away (the old loop).
    public struct RealMove : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { p.Value += v.Value * Dt; }
    }

    public struct RealMoveRow : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { Keep(); p.Value += v.Value * Dt; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealGravity : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { v.Value += new float3(0f, -9.81f, 0f) * Dt; p.Value += v.Value * Dt; if (p.Value.y < 0f) { p.Value.y = 0f; v.Value.y = -v.Value.y * 0.5f; } }
    }

    public struct RealGravityRow : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { Keep(); v.Value += new float3(0f, -9.81f, 0f) * Dt; p.Value += v.Value * Dt; if (p.Value.y < 0f) { p.Value.y = 0f; v.Value.y = -v.Value.y * 0.5f; } }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealSeek : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { float3 d = Target - p.Value; float len = math.length(d); if (len > 0.5f) p.Value += d / len * Dt; else p.Value = Target; }
    }

    public struct RealSeekRow : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { Keep(); float3 d = Target - p.Value; float len = math.length(d); if (len > 0.5f) p.Value += d / len * Dt; else p.Value = Target; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealSine : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { p.Value = math.sin(p.Value + v.Value * Dt); }
    }

    public struct RealSineRow : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { Keep(); p.Value = math.sin(p.Value + v.Value * Dt); }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealNormalize : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { p.Value = math.normalize(p.Value + v.Value * Dt); }
    }

    public struct RealNormalizeRow : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { Keep(); p.Value = math.normalize(p.Value + v.Value * Dt); }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealNormalizeSafe : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { v.Value = math.normalizesafe(v.Value + math.cross(p.Value, v.Value) * Dt, new float3(0f, 1f, 0f)); }
    }

    public struct RealNormalizeSafeRow : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { Keep(); v.Value = math.normalizesafe(v.Value + math.cross(p.Value, v.Value) * Dt, new float3(0f, 1f, 0f)); }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealClamp : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { p.Value = math.clamp(p.Value + v.Value * Dt, -Target, Target); }
    }

    public struct RealClampRow : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { Keep(); p.Value = math.clamp(p.Value + v.Value * Dt, -Target, Target); }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealLerp : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { p.Value = math.lerp(p.Value, v.Value, math.saturate(Dt)); }
    }

    public struct RealLerpRow : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { Keep(); p.Value = math.lerp(p.Value, v.Value, math.saturate(Dt)); }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealSelect : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { p.Value += math.select(v.Value, -v.Value, p.Value > Target) * Dt; }
    }

    public struct RealSelectRow : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { Keep(); p.Value += math.select(v.Value, -v.Value, p.Value > Target) * Dt; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealBounce : IForEach<LoopP3, LoopV3>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref LoopP3 p, ref LoopV3 v) { if (p.Y < 1.6f) v.Y = -v.Y; }
    }

    public struct RealBounceRow : IForEach<LoopP3, LoopV3>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref LoopP3 p, ref LoopV3 v) { Keep(); if (p.Y < 1.6f) v.Y = -v.Y; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealFields : IForEach<LoopP3, LoopV3>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref LoopP3 p, ref LoopV3 v) { v.Y -= 9.81f * Dt; p.X += v.X * Dt; p.Y += v.Y * Dt; p.Z += v.Z * Dt; if (p.Y < 0f) { p.Y = 0f; v.Y *= -0.5f; } }
    }

    public struct RealFieldsRow : IForEach<LoopP3, LoopV3>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref LoopP3 p, ref LoopV3 v) { Keep(); v.Y -= 9.81f * Dt; p.X += v.X * Dt; p.Y += v.Y * Dt; p.Z += v.Z * Dt; if (p.Y < 0f) { p.Y = 0f; v.Y *= -0.5f; } }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealHealth : IForEach<LoopH1, LoopG1>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref LoopH1 p, ref LoopG1 v) { p.Value += v.Value * Dt; if (p.Value > 100f) p.Value = 100f; }
    }

    public struct RealHealthRow : IForEach<LoopH1, LoopG1>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref LoopH1 p, ref LoopG1 v) { Keep(); p.Value += v.Value * Dt; if (p.Value > 100f) p.Value = 100f; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealFloor : IForEach<LoopH1, LoopG1>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref LoopH1 p, ref LoopG1 v) { if (p.Value < v.Value) p.Value = v.Value; }
    }

    public struct RealFloorRow : IForEach<LoopH1, LoopG1>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref LoopH1 p, ref LoopG1 v) { Keep(); if (p.Value < v.Value) p.Value = v.Value; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealFlag : IForEach<Pos, LoopH1>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref LoopH1 v) { if (p.Value.y < 0.5f) v.Value = p.Value.x; }
    }

    public struct RealFlagRow : IForEach<Pos, LoopH1>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref LoopH1 v) { Keep(); if (p.Value.y < 0.5f) v.Value = p.Value.x; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealCopy : IForEach<Pos, LoopH1>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref LoopH1 v) { v.Value = p.Value.x; }
    }

    public struct RealCopyRow : IForEach<Pos, LoopH1>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref LoopH1 v) { Keep(); v.Value = p.Value.x; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealSum2 : IForEach<Pos, LoopH1>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref LoopH1 v) { v.Value = p.Value.x + p.Value.y; }
    }

    public struct RealSum2Row : IForEach<Pos, LoopH1>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref LoopH1 v) { Keep(); v.Value = p.Value.x + p.Value.y; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealLenSq : IForEach<Pos, LoopH1>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref LoopH1 v) { v.Value = math.lengthsq(p.Value); }
    }

    public struct RealLenSqRow : IForEach<Pos, LoopH1>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref LoopH1 v) { Keep(); v.Value = math.lengthsq(p.Value); }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealDamage : IForEach<Pos, LoopH1>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref LoopH1 v) { if (p.Value.y < 0.5f) v.Value -= Dt; }
    }

    public struct RealDamageRow : IForEach<Pos, LoopH1>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref LoopH1 v) { Keep(); if (p.Value.y < 0.5f) v.Value -= Dt; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealNear : IForEach<Pos, LoopH1>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref LoopH1 v) { if (math.distancesq(p.Value, Target) < 1f) v.Value += Dt; }
    }

    public struct RealNearRow : IForEach<Pos, LoopH1>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref LoopH1 v) { Keep(); if (math.distancesq(p.Value, Target) < 1f) v.Value += Dt; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealHeight : IForEach<Pos, LoopH1>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref LoopH1 v) { p.Value.y = v.Value; }
    }

    public struct RealHeightRow : IForEach<Pos, LoopH1>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref LoopH1 v) { Keep(); p.Value.y = v.Value; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealSwizzle : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { p.Value = v.Value.zxy; }
    }

    public struct RealSwizzleRow : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { Keep(); p.Value = v.Value.zxy; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealStop : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { if (p.Value.y < 0.5f) v.Value = float3.zero; }
    }

    public struct RealStopRow : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { Keep(); if (p.Value.y < 0.5f) v.Value = float3.zero; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealFade : IForEach<Tint, LoopH1>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Tint p, ref LoopH1 v) { if (v.Value < 1f) p.Value.w = v.Value; }
    }

    public struct RealFadeRow : IForEach<Tint, LoopH1>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Tint p, ref LoopH1 v) { Keep(); if (v.Value < 1f) p.Value.w = v.Value; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealCross : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { v.Value += math.cross(p.Value, v.Value) * Dt; }
    }

    public struct RealCrossRow : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { Keep(); v.Value += math.cross(p.Value, v.Value) * Dt; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealTurn : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { if (math.dot(p.Value, v.Value) > 0f) v.Value = -v.Value; }
    }

    public struct RealTurnRow : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { Keep(); if (math.dot(p.Value, v.Value) > 0f) v.Value = -v.Value; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealColor : IForEach<Tint, Tint2>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Tint p, ref Tint2 v) { p.Value = math.lerp(p.Value, v.Value, Dt); if (p.Value.w < 0.1f) p.Value.w = 0.1f; }
    }

    public struct RealColorRow : IForEach<Tint, Tint2>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Tint p, ref Tint2 v) { Keep(); p.Value = math.lerp(p.Value, v.Value, Dt); if (p.Value.w < 0.1f) p.Value.w = 0.1f; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealVector : IForEach<OldPos, OldVel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref OldPos p, ref OldVel v) { p.Value += v.Value * Dt; if (p.Value.y < 0f) p.Value.y = 0f; }
    }

    public struct RealVectorRow : IForEach<OldPos, OldVel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref OldPos p, ref OldVel v) { Keep(); p.Value += v.Value * Dt; if (p.Value.y < 0f) p.Value.y = 0f; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealCells : IForEach<Cell, Step>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Cell p, ref Step v) { p.Value += v.Value; if (p.Value.y > 1000000) p.Value.y = 0; }
    }

    public struct RealCellsRow : IForEach<Cell, Step>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Cell p, ref Step v) { Keep(); p.Value += v.Value; if (p.Value.y > 1000000) p.Value.y = 0; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealDouble : IForEach<Big, BigVel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Big p, ref BigVel v) { p.Value += v.Value * Dt; if (p.Value.y < 0.0) p.Value.y = 0.0; }
    }

    public struct RealDoubleRow : IForEach<Big, BigVel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Big p, ref BigVel v) { Keep(); p.Value += v.Value * Dt; if (p.Value.y < 0.0) p.Value.y = 0.0; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealWave : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { p.Value.y = math.sin(p.Value.x + Dt) * v.Value.y; }
    }

    public struct RealWaveRow : IForEach<Pos, Vel>
    {
        public float Dt;
        public float3 Target;
        public void Execute(ref Pos p, ref Vel v) { Keep(); p.Value.y = math.sin(p.Value.x + Dt) * v.Value.y; }
        [BurstDiscard] static void Keep() { }
    }

    public struct RealAccelerate : IForEach<Pos, Vel, Acc>
    {
        public float Dt;
        public void Execute(ref Pos p, ref Vel v, ref Acc a) { v.Value += a.Value * Dt; p.Value += v.Value * Dt; }
    }

    public partial struct RealEntityGravity : IJobEntity
    {
        public float Dt;
        public void Execute(ref Pos p, ref Vel v)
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

    public struct RealAccelerateRow : IForEach<Pos, Vel, Acc>
    {
        public float Dt;
        public void Execute(ref Pos p, ref Vel v, ref Acc a) { Keep(); v.Value += a.Value * Dt; p.Value += v.Value * Dt; }
        [BurstDiscard] static void Keep() { }
    }

    public partial struct RealEntityGravityRow : IJobEntity
    {
        public float Dt;
        public void Execute(ref Pos p, ref Vel v)
        {
            Keep(); v.Value += new float3(0f, -9.81f, 0f) * Dt;
            p.Value += v.Value * Dt;
            if (p.Value.y < 0f)
            {
                p.Value.y = 0f;
                v.Value.y = -v.Value.y * 0.5f;
            }
        }
        [BurstDiscard] static void Keep() { }
    }

    [global::Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static unsafe partial class LoopReal
    {
        static int failures;

        public static int Run(string where)
        {
            failures = 0;
            bool sync = BurstCompiler.Options.EnableBurstCompileSynchronously;
            BurstCompiler.Options.EnableBurstCompileSynchronously = true;
            int workers = JobsUtility.JobWorkerCount;
            Debug.Log("FRENT_PROBE real loops where=" + where + " burst=" + BurstCompiler.IsEnabled + " workers=" + workers + " columns=job entities | one thread old new ratio | all workers old new ratio (median ns per entity)");
            foreach (int count in new[] { 10000, 100000, 1000000 })
            {
                Pair<RealMoveRow, RealMove, Pos, Vel>("Move", new RealMoveRow { Dt = 0.001f, Target = 2f }, new RealMove { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealGravityRow, RealGravity, Pos, Vel>("Gravity", new RealGravityRow { Dt = 0.001f, Target = 2f }, new RealGravity { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealSeekRow, RealSeek, Pos, Vel>("Seek", new RealSeekRow { Dt = 0.001f, Target = 2f }, new RealSeek { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealSineRow, RealSine, Pos, Vel>("Sine", new RealSineRow { Dt = 0.001f, Target = 2f }, new RealSine { Dt = 0.001f, Target = 2f }, count, false);
                Pair<RealNormalizeRow, RealNormalize, Pos, Vel>("Normalize", new RealNormalizeRow { Dt = 0.001f, Target = 2f }, new RealNormalize { Dt = 0.001f, Target = 2f }, count, false);
                Pair<RealNormalizeSafeRow, RealNormalizeSafe, Pos, Vel>("NormalizeSafe", new RealNormalizeSafeRow { Dt = 0.001f, Target = 2f }, new RealNormalizeSafe { Dt = 0.001f, Target = 2f }, count, false);
                Pair<RealClampRow, RealClamp, Pos, Vel>("Clamp", new RealClampRow { Dt = 0.001f, Target = 2f }, new RealClamp { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealLerpRow, RealLerp, Pos, Vel>("Lerp", new RealLerpRow { Dt = 0.001f, Target = 2f }, new RealLerp { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealSelectRow, RealSelect, Pos, Vel>("Select", new RealSelectRow { Dt = 0.001f, Target = 2f }, new RealSelect { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealBounceRow, RealBounce, LoopP3, LoopV3>("Bounce", new RealBounceRow { Dt = 0.001f, Target = 2f }, new RealBounce { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealFieldsRow, RealFields, LoopP3, LoopV3>("Fields", new RealFieldsRow { Dt = 0.001f, Target = 2f }, new RealFields { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealHealthRow, RealHealth, LoopH1, LoopG1>("Health", new RealHealthRow { Dt = 0.001f, Target = 2f }, new RealHealth { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealFloorRow, RealFloor, LoopH1, LoopG1>("Floor", new RealFloorRow { Dt = 0.001f, Target = 2f }, new RealFloor { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealFlagRow, RealFlag, Pos, LoopH1>("Flag", new RealFlagRow { Dt = 0.001f, Target = 2f }, new RealFlag { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealCopyRow, RealCopy, Pos, LoopH1>("Copy", new RealCopyRow { Dt = 0.001f, Target = 2f }, new RealCopy { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealSum2Row, RealSum2, Pos, LoopH1>("Sum2", new RealSum2Row { Dt = 0.001f, Target = 2f }, new RealSum2 { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealLenSqRow, RealLenSq, Pos, LoopH1>("LenSq", new RealLenSqRow { Dt = 0.001f, Target = 2f }, new RealLenSq { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealDamageRow, RealDamage, Pos, LoopH1>("Damage", new RealDamageRow { Dt = 0.001f, Target = 2f }, new RealDamage { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealNearRow, RealNear, Pos, LoopH1>("Near", new RealNearRow { Dt = 0.001f, Target = 2f }, new RealNear { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealHeightRow, RealHeight, Pos, LoopH1>("Height", new RealHeightRow { Dt = 0.001f, Target = 2f }, new RealHeight { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealSwizzleRow, RealSwizzle, Pos, Vel>("Swizzle", new RealSwizzleRow { Dt = 0.001f, Target = 2f }, new RealSwizzle { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealStopRow, RealStop, Pos, Vel>("Stop", new RealStopRow { Dt = 0.001f, Target = 2f }, new RealStop { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealFadeRow, RealFade, Tint, LoopH1>("Fade", new RealFadeRow { Dt = 0.001f, Target = 2f }, new RealFade { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealCrossRow, RealCross, Pos, Vel>("Cross", new RealCrossRow { Dt = 0.001f, Target = 2f }, new RealCross { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealTurnRow, RealTurn, Pos, Vel>("Turn", new RealTurnRow { Dt = 0.001f, Target = 2f }, new RealTurn { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealColorRow, RealColor, Tint, Tint2>("Color", new RealColorRow { Dt = 0.001f, Target = 2f }, new RealColor { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealVectorRow, RealVector, OldPos, OldVel>("Vector", new RealVectorRow { Dt = 0.001f, Target = 2f }, new RealVector { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealCellsRow, RealCells, Cell, Step>("Cells", new RealCellsRow { Dt = 0.001f, Target = 2f }, new RealCells { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealDoubleRow, RealDouble, Big, BigVel>("Double", new RealDoubleRow { Dt = 0.001f, Target = 2f }, new RealDouble { Dt = 0.001f, Target = 2f }, count, true);
                Pair<RealWaveRow, RealWave, Pos, Vel>("Wave", new RealWaveRow { Dt = 0.001f, Target = 2f }, new RealWave { Dt = 0.001f, Target = 2f }, count, false);
                Three(count);
                Entity(count);
            }
            JobsUtility.JobWorkerCount = workers;
            BurstCompiler.Options.EnableBurstCompileSynchronously = sync;
            Debug.Log("FRENT_PROBE real loops done failures=" + failures);
            return failures;
        }

        static NativeWorld World<T1, T2, T3>(int count, out NativeQuery query) where T1 : unmanaged where T2 : unmanaged where T3 : unmanaged
        {
            NativeWorld world = new FrentUnityAllocator().CreateWorld(1024);
            for (int i = 0; i < count; i++)
                world.CreateEntity(default(T1), default(T2), default(T3));
            query = world.Query().With<T1>().With<T2>().With<T3>().Build();
            int seed = 1, chunks = query.UpdateChunkCache();
            for (int i = 0; i < chunks; i++)
            {
                ChunkView chunk = query.GetChunk(i);
                seed = Fill((float*)chunk.GetComponents<T1>(ComponentType<T1>.Value), chunk.Count * sizeof(T1) / 4, seed, typeof(T1));
                seed = Fill((float*)chunk.GetComponents<T2>(ComponentType<T2>.Value), chunk.Count * sizeof(T2) / 4, seed, typeof(T2));
                seed = Fill((float*)chunk.GetComponents<T3>(ComponentType<T3>.Value), chunk.Count * sizeof(T3) / 4, seed, typeof(T3));
            }
            return world;
        }

        static int Fill(float* f, int n, int seed, Type type)
        {
            if (type == typeof(Big) || type == typeof(BigVel))
            {
                for (int i = 0; i < n / 2; i++)
                    ((double*)f)[i] = (seed++ * 7919 % 1000) * 0.004 - 1;
                return seed;
            }
            if (type == typeof(Cell) || type == typeof(Step))
            {
                for (int i = 0; i < n; i++)
                    ((int*)f)[i] = seed++ * 7919 % 1000;
                return seed;
            }
            for (int i = 0; i < n; i++)
                f[i] = (seed++ * 7919 % 1000) * 0.004f - 1f;
            return seed;
        }

        /// <summary>The largest difference between two columns, in steps of the last bit; -1 when a value is NaN on one side only.</summary>
        static int Difference<T>(NativeQuery a, NativeQuery b) where T : unmanaged
        {
            int worst = 0;
            for (int i = 0; i < a.UpdateChunkCache() && i < b.UpdateChunkCache(); i++)
            {
                int* x = (int*)a.GetChunk(i).GetComponents<T>(ComponentType<T>.Value), y = (int*)b.GetChunk(i).GetComponents<T>(ComponentType<T>.Value);
                for (int k = 0; k < a.GetChunk(i).Count * sizeof(T) / 4; k++)
                {
                    if (float.IsNaN(((float*)x)[k]) != float.IsNaN(((float*)y)[k])) return -1;
                    long lx = x[k] < 0 ? (long)int.MinValue - x[k] : x[k], ly = y[k] < 0 ? (long)int.MinValue - y[k] : y[k];
                    worst = (int)Math.Max(worst, Math.Min(int.MaxValue, Math.Abs(lx - ly)));
                }
            }
            return worst;
        }

        static double[] Time(Action old, Action now, int count)
        {
            int repeat = Math.Max(1, 1000000 / count);
            const int rounds = 9;
            double[][] times = { new double[rounds], new double[rounds] };
            old();
            now();
            for (int r = 0; r < rounds; r++)
                for (int which = 0; which < 2; which++)
                {
                    Action run = which == 0 ? old : now;
                    long start = Stopwatch.GetTimestamp();
                    for (int i = 0; i < repeat; i++)
                        run();
                    times[which][r] = (Stopwatch.GetTimestamp() - start) * 1e9 / Stopwatch.Frequency / ((double)repeat * count);
                }
            Array.Sort(times[0]);
            Array.Sort(times[1]);
            return new[] { times[0][rounds / 2], times[1][rounds / 2] };
        }

        static string Row(double[] t) => " | " + t[0].ToString("F3", CultureInfo.InvariantCulture) + " " + t[1].ToString("F3", CultureInfo.InvariantCulture) + " " + (t[1] / t[0]).ToString("F2", CultureInfo.InvariantCulture);

        static void Report(string name, int count, Action old, Action now, Func<int> difference, bool exact)
        {
            int workers = JobsUtility.JobWorkerCount;
            JobsUtility.JobWorkerCount = 0;
            for (int i = 0; i < 3; i++)
            {
                old();
                now();
            }
            int off = difference();
            if (exact ? off != 0 : off < 0 || off > 64)
                failures++;
            double[] one = Time(old, now, count);
            JobsUtility.JobWorkerCount = workers;
            double[] all = Time(old, now, count);
            Debug.Log("FRENT_PROBE real " + name.PadRight(14) + count.ToString().PadLeft(8) + Row(one) + Row(all) + " | " + (off == 0 ? "same bits" : "differs by " + off + (exact ? " FAIL" : "")));
        }

        static void Pair<TOld, TNew, T1, T2>(string name, TOld old, TNew now, int count, bool exact)
            where TOld : unmanaged, IForEach<T1, T2>
            where TNew : unmanaged, IForEach<T1, T2>
            where T1 : unmanaged
            where T2 : unmanaged
        {
            NativeWorld a = World<T1, T2, ProbeWitness>(count, out NativeQuery qa), b = World<T1, T2, ProbeWitness>(count, out NativeQuery qb);
            Report(name, count, () => qa.ScheduleForEach<TOld, T1, T2>(old, a).Complete(), () => qb.ScheduleForEach<TNew, T1, T2>(now, b).Complete(),
                () => { int x = Difference<T1>(qa, qb), y = Difference<T2>(qa, qb); return x < 0 || y < 0 ? -1 : Math.Max(x, y); }, exact);
            FrentJobSafety.DisposeWorld(ref a);
            FrentJobSafety.DisposeWorld(ref b);
        }

        static void Three(int count)
        {
            NativeWorld a = World<Pos, Vel, Acc>(count, out NativeQuery qa), b = World<Pos, Vel, Acc>(count, out NativeQuery qb);
            Report("Accelerate", count, () => qa.ScheduleForEach<RealAccelerateRow, Pos, Vel, Acc>(new RealAccelerateRow { Dt = 0.001f }, a).Complete(),
                () => qb.ScheduleForEach<RealAccelerate, Pos, Vel, Acc>(new RealAccelerate { Dt = 0.001f }, b).Complete(), () => Math.Max(Difference<Pos>(qa, qb), Difference<Vel>(qa, qb)), true);
            FrentJobSafety.DisposeWorld(ref a);
            FrentJobSafety.DisposeWorld(ref b);
        }

        static void Entity(int count)
        {
            NativeWorld a = World<Pos, Vel, ProbeWitness>(count, out NativeQuery qa), b = World<Pos, Vel, ProbeWitness>(count, out NativeQuery qb);
            Report("IJobEntity", count, () => qa.ScheduleBurst(new RealEntityGravityRow { Dt = 0.001f }.Prepare(qa), a, RealEntityGravityRow.GetSystemDesc()).Complete(),
                () => qb.ScheduleBurst(new RealEntityGravity { Dt = 0.001f }.Prepare(qb), b, RealEntityGravity.GetSystemDesc()).Complete(), () => Math.Max(Difference<Pos>(qa, qb), Difference<Vel>(qa, qb)), true);
            FrentJobSafety.DisposeWorld(ref a);
            FrentJobSafety.DisposeWorld(ref b);
        }
    }
}
