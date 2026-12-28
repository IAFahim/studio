using System;
using System.Runtime.CompilerServices;
using Tl;

[assembly: InternalsVisibleTo("Py.Timeline.GameObject")]
[assembly: InternalsVisibleTo("Py.Timeline.Scene.Editor")]
[assembly: InternalsVisibleTo("Py.Timeline.ServerTests")]

namespace Py.Timeline
{
    internal sealed class PhysicsWindow
    {
        public readonly int Start, End;
        public readonly object Clip;

        public PhysicsWindow(int start, int end, object value, in PhysicsActor actor, string input)
        {
            if (start < 0 || start > ushort.MaxValue || (uint)end > ushort.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(start), "Py: use up to 65535 ticks.");
            Validate(value, actor, input);
            Start = start;
            Clip = value;
            End = value is JumpClip or ImpulseClip or AngularImpulseClip or VelocityChangeClip
                ? start + 1 : Math.Max(start + 1, end);
        }

        internal static void Validate(object value, in PhysicsActor actor, string input)
        {
            bool supported = value switch
            {
                MovementClip or JumpClip => actor.Role == PhysicsRole.Character,
                PlatformMoveClip or PlatformRotateClip => actor.Role == PhysicsRole.Kinematic,
                ShapeClip => true,
                ColliderClip or SurfaceClip or LayersClip => actor.Role != PhysicsRole.Character,
                ForceClip or TorqueClip or ImpulseClip or AngularImpulseClip or VelocityChangeClip or
                    CollisionClip or GravityClip or DampingClip => actor.Role == PhysicsRole.Dynamic,
                _ => false
            };
            if (!supported) throw new ArgumentException($"Py: {actor.Role} cannot play {input}. Check the Scene Body role.");
            int slot = value switch
            {
                ShapeClip shape => shape.Preset,
                ColliderClip collider => collider.Preset,
                SurfaceClip surface => surface.Preset,
                LayersClip layers => layers.Preset,
                _ => 0
            };
            if ((uint)slot > (uint)(actor.Presets?.Length ?? 0))
                throw new ArgumentException($"Py: assign preset {slot} for {input}, or use 0 for the original.");
        }

        internal static void Write(in TlFrame<MovementClip> sample, ref PhysicsInput input) =>
            DrivingKind.Combine(ref input.Driving, MovementTrack.Evaluate(sample));

        internal static void Write(in TlFrame<JumpClip> sample, ref PhysicsInput input)
        {
            if (sample.WithinClip == 0) DrivingKind.Combine(ref input.Driving, JumpTrack.Fire(sample));
        }

        internal static void Write(in TlFrame<PlatformMoveClip> sample, ref PhysicsInput input) =>
            PlatformMotionKind.Combine(ref input.Platform, PlatformMoveTrack.Evaluate(sample));

        internal static void Write(in TlFrame<PlatformRotateClip> sample, ref PhysicsInput input) =>
            PlatformMotionKind.Combine(ref input.Platform, PlatformRotateTrack.Evaluate(sample));

        internal static void Write(in TlFrame<ForceClip> sample, ref PhysicsInput input) =>
            LoadKind.Combine(ref input.Load, ForceTrack.Evaluate(sample));

        internal static void Write(in TlFrame<TorqueClip> sample, ref PhysicsInput input) =>
            LoadKind.Combine(ref input.Load, TorqueTrack.Evaluate(sample));

        internal static void Write(in TlFrame<ImpulseClip> sample, ref PhysicsInput input)
        {
            if (sample.WithinClip == 0) KickKind.Apply(ImpulseTrack.Fire(sample), ref input.Forces);
        }

        internal static void Write(in TlFrame<AngularImpulseClip> sample, ref PhysicsInput input)
        {
            if (sample.WithinClip == 0) KickKind.Apply(AngularImpulseTrack.Fire(sample), ref input.Forces);
        }

        internal static void Write(in TlFrame<VelocityChangeClip> sample, ref PhysicsInput input)
        {
            if (sample.WithinClip == 0) KickKind.Apply(VelocityChangeTrack.Fire(sample), ref input.Forces);
        }

        internal static void Write(in TlFrame<ColliderClip> sample, ref PhysicsInput input) =>
            OptionsKind.Combine(ref input.Options, ColliderTrack.Evaluate(sample));

        internal static void Write(in TlFrame<ShapeClip> sample, ref PhysicsInput input) =>
            OptionsKind.Combine(ref input.Options, ShapeTrack.Evaluate(sample));

        internal static void Write(in TlFrame<SurfaceClip> sample, ref PhysicsInput input) =>
            OptionsKind.Combine(ref input.Options, SurfaceTrack.Evaluate(sample));

        internal static void Write(in TlFrame<LayersClip> sample, ref PhysicsInput input) =>
            OptionsKind.Combine(ref input.Options, LayersTrack.Evaluate(sample));

        internal static void Write(in TlFrame<CollisionClip> sample, ref PhysicsInput input) =>
            OptionsKind.Combine(ref input.Options, CollisionTrack.Evaluate(sample));

        internal static void Write(in TlFrame<GravityClip> sample, ref PhysicsInput input) =>
            OptionsKind.Combine(ref input.Options, GravityTrack.Evaluate(sample));

        internal static void Write(in TlFrame<DampingClip> sample, ref PhysicsInput input) =>
            OptionsKind.Combine(ref input.Options, DampingTrack.Evaluate(sample));

        public void Apply(int tick, int lane, ref PhysicsInput input)
        {
            switch (Clip)
            {
                case MovementClip move: Write(Frame(move), ref input); break;
                case JumpClip jump: Write(Frame(jump), ref input); break;
                case PlatformMoveClip shift: Write(Frame(shift), ref input); break;
                case PlatformRotateClip turn: Write(Frame(turn), ref input); break;
                case ForceClip force: Write(Frame(force), ref input); break;
                case TorqueClip torque: Write(Frame(torque), ref input); break;
                case ImpulseClip push: Write(Frame(push), ref input); break;
                case AngularImpulseClip spin: Write(Frame(spin), ref input); break;
                case VelocityChangeClip delta: Write(Frame(delta), ref input); break;
                case ColliderClip collider: Write(Frame(collider), ref input); break;
                case ShapeClip shape: Write(Frame(shape), ref input); break;
                case SurfaceClip surface: Write(Frame(surface), ref input); break;
                case LayersClip layers: Write(Frame(layers), ref input); break;
                case CollisionClip collision: Write(Frame(collision), ref input); break;
                case GravityClip gravity: Write(Frame(gravity), ref input); break;
                case DampingClip damping: Write(Frame(damping), ref input); break;
            }

            TlFrame<T> Frame<T>(T clip) where T : unmanaged
            {
                var flags = tick == Start ? FrameFlags.ClipStart : FrameFlags.None;
                if (tick + 1 == End) flags |= FrameFlags.ClipEnd;
                return new TlFrame<T>(new Frame<TlNoSettings<T>, T>(default, clip, (ushort)tick,
                    (ushort)(End - Start), (ushort)(tick - Start), (ushort)lane, flags));
            }
        }
    }
}
