using SA;
using SA.Shape;
using SA.Shape.Unity;
using Unity.Entities;
using Unity.Mathematics;

namespace Studio.AnimationLab
{
    public static class StudioShape
    {
        public const uint LegLengthChannel = 1;
        public const uint RightArmLengthChannel = 2;
        public const uint LeftLegLengthChannel = 3;
        public const float LegFactor = 1.25f;
        public const float ArmFactor = 1.3f;
        public const float LeftLegFactor = 1.12f;

        public static bool SetSliders(EntityManager manager, Entity rig, float legs, float rightArm) =>
            SetSliders(manager, rig, legs, rightArm, 0f, out _);

        public static bool SetSliders(EntityManager manager, Entity rig, float legs, float rightArm, float leftLeg, out bool hasLeftLeg)
        {
            hasLeftLeg = false;
            if (!math.isfinite(legs) || !math.isfinite(rightArm) || !math.isfinite(leftLeg)
                || !manager.Exists(rig) || !manager.HasBuffer<ShapeChannelState>(rig)
                || !manager.HasComponent<ShapeDefinitionRef>(rig))
                return false;

            var definition = manager.GetComponentData<ShapeDefinitionRef>(rig).Value;
            if (!definition.IsCreated)
                return false;

            ref var channels = ref definition.Value.Channels;
            var states = manager.GetBuffer<ShapeChannelState>(rig);
            var legIndex = ShapeControl.FindChannel(states, LegLengthChannel);
            var armIndex = ShapeControl.FindChannel(states, RightArmLengthChannel);
            if ((uint)legIndex >= (uint)channels.Length || (uint)armIndex >= (uint)channels.Length
                || channels[legIndex].Id != LegLengthChannel || channels[armIndex].Id != RightArmLengthChannel)
                return false;

            var leftIndex = ShapeControl.FindChannel(states, LeftLegLengthChannel);
            hasLeftLeg = (uint)leftIndex < (uint)channels.Length && channels[leftIndex].Id == LeftLegLengthChannel;
            if (!hasLeftLeg && leftLeg != 0f) return false;
            if (hasLeftLeg)
                ShapeControl.SetRequested(states, LeftLegLengthChannel, SliderValue(channels[leftIndex], leftLeg));
            ShapeControl.SetRequested(states, LegLengthChannel, SliderValue(channels[legIndex], legs));
            ShapeControl.SetRequested(states, RightArmLengthChannel, SliderValue(channels[armIndex], rightArm));
            return true;
        }

        public static bool RestoreNeutral(EntityManager manager, Entity rig) => SetSliders(manager, rig, 0f, 0f);

        public static bool SelectClip(EntityManager manager, Entity rig, int index)
        {
            if ((uint)index >= 3 || !HasPlayback(manager, rig) || !manager.HasBuffer<SharedClipAsset>(rig))
                return false;

            var clips = manager.GetBuffer<SharedClipAsset>(rig, true);
            if (index >= clips.Length || !clips[index].Value.IsCreated)
                return false;

            var contributions = manager.GetBuffer<SharedContribution>(rig);
            for (var i = 0; i < contributions.Length; i++)
            {
                var contribution = contributions[i];
                if (contribution.Clip != index)
                    continue;
                if (contribution.Weight <= 0f)
                {
                    contribution.Sample = 0d;
                    contributions[i] = contribution;
                }
                SharedFamilyControl.PlaySingle(ref contributions, index);
                return true;
            }
            return false;
        }

        public static bool SetSpeed(EntityManager manager, Entity rig, float rate)
        {
            if (!HasPlayback(manager, rig))
                return false;

            var contributions = manager.GetBuffer<SharedContribution>(rig);
            for (var i = 0; i < contributions.Length; i++)
            {
                var contribution = contributions[i];
                contribution.Speed = rate;
                contributions[i] = contribution;
            }
            return true;
        }

        static bool HasPlayback(EntityManager manager, Entity rig) => manager.Exists(rig)
            && manager.HasComponent<ShapeDriven>(rig) && manager.HasBuffer<SharedContribution>(rig);

        static float SliderValue(in ShapeChannel channel, float value) => value < 0f
            ? math.lerp(channel.Default, channel.Minimum, math.saturate(-value))
            : math.lerp(channel.Default, channel.Maximum, math.saturate(value));
    }
}
