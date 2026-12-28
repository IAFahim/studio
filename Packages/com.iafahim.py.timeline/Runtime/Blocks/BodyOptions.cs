using System;
using Tl;

namespace Py.Timeline
{
    [Flags]
    public enum BodyChannel : byte
    {
        Shape = 1,
        Surface = 2,
        Layers = 4,
        Response = 8,
        Gravity = 16,
        Damping = 32,
        Collider = Shape | Surface | Layers
    }

    public struct Options
    {
        public BodyChannel Channels;
        public int Shape;
        public int Surface;
        public int Layers;
        public CollisionResponse Response;
        public float Gravity;
        public float Linear;
        public float Angular;

        public readonly int CharacterSlot(int count) =>
            Channels == BodyChannel.Shape && (uint)Shape <= (uint)count ? Shape : 0;
    }

    [TlState]
    public partial struct BodyOptions
    {
        public Options Value;
    }

    [TlKind]
    public struct OptionsKind
    {
        public static void Combine(ref Options total, in Options next)
        {
            var mask = next.Channels;
            total.Channels |= mask;
            if ((mask & BodyChannel.Shape) != 0) total.Shape = next.Shape;
            if ((mask & BodyChannel.Surface) != 0) total.Surface = next.Surface;
            if ((mask & BodyChannel.Layers) != 0) total.Layers = next.Layers;
            if ((mask & BodyChannel.Response) != 0) total.Response = next.Response;
            if ((mask & BodyChannel.Gravity) != 0) total.Gravity = next.Gravity;
            if ((mask & BodyChannel.Damping) != 0)
            {
                total.Linear = next.Linear;
                total.Angular = next.Angular;
            }
        }

        public static void Apply(in Options total, ref BodyOptions state) => state.Value = total;

        public static void Idle(ref BodyOptions state) => state.Value = default;
    }

    [TlClip("Physics/Collider")]
    public struct ColliderClip
    {
        public int Preset;
    }

    [TlClip("Physics/Shape")]
    public struct ShapeClip
    {
        public int Preset;
    }

    [TlClip("Physics/Surface")]
    public struct SurfaceClip
    {
        public int Preset;
    }

    [TlClip("Physics/Layers")]
    public struct LayersClip
    {
        public int Preset;
    }

    [TlClip("Physics/Collision")]
    public struct CollisionClip
    {
        public CollisionResponse Response;
    }

    [TlClip("Physics/Gravity")]
    public struct GravityClip
    {
        public float Factor;
        public bool UseCurve;
        public TlCurve Strength;
    }

    [TlClip("Physics/Damping")]
    public struct DampingClip
    {
        public float Linear;
        public float Angular;
    }

    public struct ColliderTrack : ITlTrack<ColliderClip>
    {
        [Feeds(typeof(OptionsKind))]
        public static Options Evaluate(in TlFrame<ColliderClip> frame) => new Options
        {
            Channels = BodyChannel.Collider,
            Shape = frame.Clip.Preset,
            Surface = frame.Clip.Preset,
            Layers = frame.Clip.Preset
        };
    }

    public struct ShapeTrack : ITlTrack<ShapeClip>
    {
        [Feeds(typeof(OptionsKind))]
        public static Options Evaluate(in TlFrame<ShapeClip> frame) => new Options { Channels = BodyChannel.Shape, Shape = frame.Clip.Preset };
    }

    public struct SurfaceTrack : ITlTrack<SurfaceClip>
    {
        [Feeds(typeof(OptionsKind))]
        public static Options Evaluate(in TlFrame<SurfaceClip> frame) => new Options { Channels = BodyChannel.Surface, Surface = frame.Clip.Preset };
    }

    public struct LayersTrack : ITlTrack<LayersClip>
    {
        [Feeds(typeof(OptionsKind))]
        public static Options Evaluate(in TlFrame<LayersClip> frame) => new Options { Channels = BodyChannel.Layers, Layers = frame.Clip.Preset };
    }

    public struct CollisionTrack : ITlTrack<CollisionClip>
    {
        [Feeds(typeof(OptionsKind))]
        public static Options Evaluate(in TlFrame<CollisionClip> frame) => new Options { Channels = BodyChannel.Response, Response = frame.Clip.Response };
    }

    public struct GravityTrack : ITlTrack<GravityClip>
    {
        [Feeds(typeof(OptionsKind))]
        public static Options Evaluate(in TlFrame<GravityClip> frame) => new Options
        {
            Channels = BodyChannel.Gravity,
            Gravity = frame.Clip.Factor * (frame.Clip.UseCurve ? frame.Clip.Strength.Evaluate(frame.Progress) : 1f)
        };
    }

    public struct DampingTrack : ITlTrack<DampingClip>
    {
        [Feeds(typeof(OptionsKind))]
        public static Options Evaluate(in TlFrame<DampingClip> frame) => new Options
        {
            Channels = BodyChannel.Damping, Linear = frame.Clip.Linear, Angular = frame.Clip.Angular
        };
    }
}
