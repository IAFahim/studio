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
            Start = start;
            Clip = value;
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
            End = value is JumpClip or ImpulseClip or AngularImpulseClip or VelocityChangeClip
                ? start + 1 : Math.Max(start + 1, end);
        }

        public void Apply(int tick, int lane, ref PhysicsInput input)
        {
            switch (Clip)
            {
                case MovementClip move: DrivingKind.Combine(ref input.Driving, MovementTrack.Evaluate(Frame(move))); break;
                case JumpClip jump: DrivingKind.Combine(ref input.Driving, JumpTrack.Fire(Frame(jump))); break;
                case PlatformMoveClip shift: PlatformMotionKind.Combine(ref input.Platform, PlatformMoveTrack.Evaluate(Frame(shift))); break;
                case PlatformRotateClip turn: PlatformMotionKind.Combine(ref input.Platform, PlatformRotateTrack.Evaluate(Frame(turn))); break;
                case ForceClip force: LoadKind.Combine(ref input.Load, ForceTrack.Evaluate(Frame(force))); break;
                case TorqueClip torque: LoadKind.Combine(ref input.Load, TorqueTrack.Evaluate(Frame(torque))); break;
                case ImpulseClip push: KickKind.Apply(ImpulseTrack.Fire(Frame(push)), ref input.Forces); break;
                case AngularImpulseClip spin: KickKind.Apply(AngularImpulseTrack.Fire(Frame(spin)), ref input.Forces); break;
                case VelocityChangeClip delta: KickKind.Apply(VelocityChangeTrack.Fire(Frame(delta)), ref input.Forces); break;
                case ColliderClip collider: OptionsKind.Combine(ref input.Options, ColliderTrack.Evaluate(Frame(collider))); break;
                case ShapeClip shape: OptionsKind.Combine(ref input.Options, ShapeTrack.Evaluate(Frame(shape))); break;
                case SurfaceClip surface: OptionsKind.Combine(ref input.Options, SurfaceTrack.Evaluate(Frame(surface))); break;
                case LayersClip layers: OptionsKind.Combine(ref input.Options, LayersTrack.Evaluate(Frame(layers))); break;
                case CollisionClip collision: OptionsKind.Combine(ref input.Options, CollisionTrack.Evaluate(Frame(collision))); break;
                case GravityClip gravity: OptionsKind.Combine(ref input.Options, GravityTrack.Evaluate(Frame(gravity))); break;
                case DampingClip damping: OptionsKind.Combine(ref input.Options, DampingTrack.Evaluate(Frame(damping))); break;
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
