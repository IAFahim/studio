using System;
using Tl;
using Tl.Mathematics;

namespace Py.Timeline
{
    [Flags]
    public enum PlatformChannels : byte
    {
        Move = 1,
        Rotate = 2
    }

    public struct PlatformMotion
    {
        public float3 Offset;
        public float3 Degrees;
        public PlatformChannels Channels;
        public PlatformChannels Hold;

        internal static float3 Sample(float3 from, float3 to, int within, int length, bool useCurve, in TlCurve ease)
        {
            float t = length <= 1 || within >= length - 1 ? 1f : within / (float)(length - 1);
            if (useCurve) t = ease.Evaluate(t);
            var value = t == 0f ? from : t == 1f ? to : from + (to - from) * t;
            return float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z) ? value : default;
        }
    }

    [TlState]
    public partial struct PlatformMotionState
    {
        public PlatformMotion Value;
        public PlatformChannels Restore;

        static Q Rotation(float3 degrees)
        {
            const float radians = M.Pi / 180f;
            var x = M.AxisAngle(V3.Right, degrees.x % 720f * radians);
            var y = M.AxisAngle(V3.Up, degrees.y % 720f * radians);
            var z = M.AxisAngle(V3.Forward, degrees.z % 720f * radians);
            return y * x * z;
        }

        public bool Apply(in Pose authored, ref Pose target)
        {
            var channels = Value.Channels;
            if ((channels | Restore) == 0) return false;
            if ((channels & PlatformChannels.Move) != 0)
                target.pos = authored.pos + new V3(Value.Offset.x, Value.Offset.y, Value.Offset.z);
            else if ((Restore & PlatformChannels.Move) != 0) target.pos = authored.pos;
            if ((channels & PlatformChannels.Rotate) != 0)
                target.rot = M.Normalize(authored.rot * Rotation(Value.Degrees));
            else if ((Restore & PlatformChannels.Rotate) != 0) target.rot = authored.rot;
            Restore = 0;
            return true;
        }
    }

    [TlKind]
    public struct PlatformMotionKind
    {
        public static void Combine(ref PlatformMotion total, in PlatformMotion next)
        {
            if ((next.Channels & PlatformChannels.Move) != 0) total.Offset = next.Offset;
            if ((next.Channels & PlatformChannels.Rotate) != 0) total.Degrees = next.Degrees;
            total.Hold = (total.Hold & ~next.Channels) | (next.Hold & next.Channels);
            total.Channels |= next.Channels;
        }

        public static void Apply(in PlatformMotion total, ref PlatformMotionState state)
        {
            ref var prior = ref state.Value;
            state.Restore = (state.Restore | (prior.Channels & ~prior.Hold)) & ~total.Channels;
            prior.Channels &= prior.Hold;
            Combine(ref prior, total);
        }

        public static void Idle(ref PlatformMotionState state) => Apply(default, ref state);
    }

    [TlClip("Physics/Move")]
    public struct PlatformMoveClip
    {
        public float3 FromOffset;
        public float3 ToOffset;
        public bool UseCurve;
        public TlCurve Ease;
        public bool Hold;
    }

    [TlClip("Physics/Rotate")]
    public struct PlatformRotateClip
    {
        public float3 FromDegrees;
        public float3 ToDegrees;
        public bool UseCurve;
        public TlCurve Ease;
        public bool Hold;
    }

    public struct PlatformMoveTrack : ITlTrack<PlatformMoveClip>
    {
        [Feeds(typeof(PlatformMotionKind))]
        public static PlatformMotion Evaluate(in TlFrame<PlatformMoveClip> frame) => new PlatformMotion
        {
            Channels = PlatformChannels.Move,
            Hold = frame.Clip.Hold ? PlatformChannels.Move : 0,
            Offset = PlatformMotion.Sample(frame.Clip.FromOffset, frame.Clip.ToOffset, frame.WithinClip, frame.ClipLength, frame.Clip.UseCurve, frame.Clip.Ease)
        };
    }

    public struct PlatformRotateTrack : ITlTrack<PlatformRotateClip>
    {
        [Feeds(typeof(PlatformMotionKind))]
        public static PlatformMotion Evaluate(in TlFrame<PlatformRotateClip> frame) => new PlatformMotion
        {
            Channels = PlatformChannels.Rotate,
            Hold = frame.Clip.Hold ? PlatformChannels.Rotate : 0,
            Degrees = PlatformMotion.Sample(frame.Clip.FromDegrees, frame.Clip.ToDegrees, frame.WithinClip, frame.ClipLength, frame.Clip.UseCurve, frame.Clip.Ease)
        };
    }
}
