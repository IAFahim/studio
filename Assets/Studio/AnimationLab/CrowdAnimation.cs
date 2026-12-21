using System;
using SA;
using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;

namespace Studio.AnimationLab
{
    public struct CrowdPose : IComponentData
    {
        public int Index;
        public float Phase;
        public float Offset;
        public Entity Group;
    }

    public struct CrowdSequence : IComponentData
    {
        public float Seconds;
        public float Period;
        public float Rate;
        public float Fade;
        public bool Dance;
        public bool Mirror;
        public bool Gesture;
        public MaskId Mask;
    }

    public struct CrowdLayout : IComponentData
    {
        public uint Version;
    }

    [InternalBufferCapacity(0)]
    public struct CrowdAddress : IBufferElementData
    {
        public uint Matrix;
    }

    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateBefore(typeof(AnimationSystemGroup))]
    public partial struct CrowdAnimation : ISystem
    {
        public void OnCreate(ref SystemState state) => state.RequireForUpdate<CrowdSequence>();

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            foreach (var sequence in SystemAPI.Query<RefRW<CrowdSequence>>())
            {
                ref var value = ref sequence.ValueRW;
                value.Seconds = math.fmod(value.Seconds + value.Rate * SystemAPI.Time.DeltaTime, value.Period);
            }
            state.Dependency = new Perform
            {
                Sequences = SystemAPI.GetComponentLookup<CrowdSequence>(true)
            }.ScheduleParallel(state.Dependency);
        }

        [BurstCompile]
        partial struct Perform : IJobEntity
        {
            [Unity.Collections.ReadOnly] public ComponentLookup<CrowdSequence> Sequences;

            void Execute(in CrowdPose actor, in DynamicBuffer<ClipAsset> assets, ref DynamicBuffer<ClipState> states, ref TimeScale speed)
            {
                var sequence = Sequences[actor.Group];
                speed.Value = sequence.Rate * actor.Phase;
                if (speed.Value == 0f && states.Length > 0) return;
                var cycle = math.frac(sequence.Seconds / sequence.Period + actor.Offset);
                var clips = assets.AsNativeArray().AsReadOnlySpan();
                var options = PlayOptions.Default.WithMirror(sequence.Mirror);
                if (sequence.Dance)
                    Playback.CrossFade(ref states, Names.ClipAt(clips, 5), sequence.Fade, options);
                else
                {
                    var blend = 1.5f - 1.5f * math.cos(cycle * 2f * math.PI);
                    var lower = math.min(2, (int)blend);
                    var upperWeight = blend - lower;
                    Span<ClipId> pair = stackalloc ClipId[2] { Names.ClipAt(clips, lower), Names.ClipAt(clips, lower + 1) };
                    Span<float> weights = stackalloc float[2] { 1f - upperWeight, upperWeight };
                    Playback.Blend(ref states, pair, weights, sequence.Fade, options);
                }
                if (sequence.Gesture && cycle >= 1f / 3f && cycle < 7f / 12f)
                    Playback.CrossFade(ref states, Names.ClipAt(clips, 4), sequence.Fade,
                        options.WithLayer(1).WithMask(sequence.Mask).WithMode(ClipMode.Additive));
                else
                    Playback.Stop(ref states, 1, sequence.Fade);
            }
        }
    }

    [BurstCompile]
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    [UpdateAfter(typeof(SkinningSystem))]
    public partial struct CrowdAddresses : ISystem
    {
        public void OnCreate(ref SystemState state) => state.RequireForUpdate<CrowdSequence>();

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var addresses = SystemAPI.GetBufferLookup<CrowdAddress>();
            var layouts = SystemAPI.GetComponentLookup<CrowdLayout>();
            foreach (var (pose, binding) in SystemAPI.Query<RefRO<CrowdPose>, RefRO<SkinBinding>>())
            {
                var target = addresses[pose.ValueRO.Group];
                var index = pose.ValueRO.Index;
                var matrix = binding.ValueRO.MatrixBase;
                if (target[index].Matrix == matrix) continue;
                target[index] = new CrowdAddress { Matrix = matrix };
                layouts.GetRefRW(pose.ValueRO.Group).ValueRW.Version++;
            }
        }
    }
}
