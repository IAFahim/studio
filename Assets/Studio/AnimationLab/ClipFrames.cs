using System;
using SA;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Studio.AnimationLab
{
    public sealed class ClipFrames : IDisposable
    {
        public readonly Vector4[] Tracks;
        public readonly GraphicsBuffer Addresses;
        public readonly GraphicsBuffer Palette;
        public readonly int Length;

        struct Point
        {
            public ClipId Clip;
            public float Phase;
        }

        [BurstCompile]
        struct FrameJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Point> Points;
            [ReadOnly] public NativeArray<ClipAsset> Clips;
            [ReadOnly] public NativeArray<int> Order;
            public BlobAssetReference<RigBlob> Skeleton;
            public BlobAssetReference<SkinBlob> Skin;
            [WriteOnly] public NativeArray<uint> Addresses;
            [NativeDisableParallelForRestriction, WriteOnly] public NativeArray<float4x4> Palette;

            public void Execute(int frame)
            {
                ref var rig = ref Skeleton.Value;
                ref var skin = ref Skin.Value;
                Span<float3x4> model = stackalloc float3x4[Order.Length];
                var point = Points[frame];
                var state = new ClipState { Clip = point.Clip, Phase = point.Phase, Wrap = Wrap.Clamp };
                var clips = Clips.AsReadOnlySpan();
                for (int index = 0; index < Order.Length; index++)
                {
                    int bone = Order[index];
                    int parent = rig.Bones[bone].Parent;
                    var local = PoseAlgebra.Affine(Evaluation.Sample(ref rig, clips, state, bone));
                    model[bone] = parent < 0 ? local : PoseAlgebra.Mul(model[parent], local);
                }
                int offset = frame * skin.Bones.Length;
                Addresses[frame] = (uint)offset;
                for (int i = 0; i < skin.Bones.Length; i++)
                {
                    var fromBone = PoseAlgebra.Mul(skin.MeshFromRig, model[skin.Bones[i]]);
                    var m = PoseAlgebra.Mul(fromBone, skin.Bindposes[i]);
                    Palette[offset + i] = new float4x4(new float4(m.c0, 0), new float4(m.c1, 0), new float4(m.c2, 0), new float4(m.c3, 1));
                }
            }
        }

        public ClipFrames(BlobAssetReference<RigBlob> skeleton, BlobAssetReference<SkinBlob> skin, ClipAsset[] source, int framesPerSecond)
        {
            ref var rig = ref skeleton.Value;
            int bones = rig.Bones.Length;
            if (bones < 1 || bones > 256) throw new ArgumentException("Use a stage rig with 1 to 256 bones.");
            using var sorted = new NativeArray<int>(bones, Allocator.TempJob);
            var indices = sorted.AsSpan();
            var known = new bool[bones];
            for (int at = 0; at < bones;)
            {
                int before = at;
                for (int index = 0; index < bones; index++)
                {
                    if (known[index]) continue;
                    int parent = rig.Bones[index].Parent;
                    if (parent >= bones || parent >= 0 && !known[parent]) continue;
                    known[index] = true;
                    indices[at++] = index;
                }
                if (at == before) throw new ArgumentException("Check the bone hierarchy before preparing loop frames.");
            }
            using var clips = new NativeArray<ClipAsset>(source, Allocator.TempJob);
            using var points = new NativeList<Point>(Allocator.TempJob);
            Tracks = new Vector4[5];
            for (int track = 0; track < Tracks.Length; track++)
            {
                int index = track == 4 ? 5 : track;
                ref var clip = ref source[index].Value.Value;
                var duration = Mathf.Max(.01f, clip.Duration);
                int segments = Mathf.Clamp(Mathf.CeilToInt(duration * framesPerSecond), 1, 120);
                Tracks[track] = new Vector4(points.Length, segments, 1f / duration, 0);
                var id = Names.ClipAt(clips.AsReadOnlySpan(), index);
                for (int frame = 0; frame <= segments; frame++)
                    points.Add(new Point { Clip = id, Phase = (float)frame / segments });
            }
            Length = points.Length;
            using var addresses = new NativeArray<uint>(Length, Allocator.TempJob);
            using var palette = new NativeArray<float4x4>(Length * skin.Value.Bones.Length, Allocator.TempJob);
            new FrameJob
            {
                Skeleton = skeleton, Skin = skin, Clips = clips, Order = sorted,
                Points = points.AsArray(), Addresses = addresses, Palette = palette
            }.Schedule(Length, 8).Complete();
            Addresses = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Length, 4);
            Palette = new GraphicsBuffer(GraphicsBuffer.Target.Structured, palette.Length, 64);
            Addresses.SetData(addresses);
            Palette.SetData(palette);
        }

        public void Dispose()
        {
            Palette.Dispose();
            Addresses.Dispose();
        }
    }
}
