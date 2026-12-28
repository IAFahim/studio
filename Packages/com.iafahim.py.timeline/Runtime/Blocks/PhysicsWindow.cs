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
        public readonly bool Ability;

        public PhysicsWindow(int start, int end, object value, in PhysicsActor actor, string input)
        {
            if (start < 0 || start > ushort.MaxValue || (uint)end > ushort.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(start), "Py: use up to 65535 ticks.");
            if (!IsJoint(value.GetType())) Validate(value, actor, input);
            Start = start;
            Clip = value;
            Ability = IsAbility(value);
            End = value is DashClip or RollClip or InteractClip or ToggleFlightClip or
                JointResetClip or JumpClip or ImpulseClip or AngularImpulseClip or VelocityChangeClip
                ? start + 1 : Math.Max(start + 1, end);
        }

        static bool IsAbility(object clip) =>
            clip is DashClip or RollClip or InteractClip or ToggleFlightClip or HoldJumpClip or CrouchClip or LookClip;

        internal static void Validate(object value, in PhysicsActor actor, string input)
        {
            if (value is AccelerationClip or BrakeClip or SteeringClip or HandbrakeClip)
            {
                if (actor.Role != PhysicsRole.Dynamic || actor.Vehicle == null)
                    throw new ArgumentException($"Py: bind {input} to a Dynamic Scene Body with an enabled Scene Vehicle.");
                return;
            }
            if (actor.Vehicle != null && value is ShapeClip)
                throw new ArgumentException($"Py: keep the authored chassis box on a Scene Vehicle for {input}.");
            if (IsAbility(value))
            {
                if (actor.Role != PhysicsRole.Character || actor.Profile == null)
                    throw new ArgumentException($"Py: set Scene Body to Character and enable Platformer for {input}.");
                if (value is InteractClip && !actor.Profile.UseAnchor)
                    throw new ArgumentException($"Py: enable Use Anchor and set a rope point for {input}.");
                return;
            }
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

        internal static void Write(in TlFrame<DashClip> sample, ref AbilityCommand input)
        {
            if (sample.WithinClip == 0) AbilityKind.Combine(ref input, DashTrack.Fire(sample));
        }

        internal static void Write(in TlFrame<RollClip> sample, ref AbilityCommand input)
        {
            if (sample.WithinClip == 0) AbilityKind.Combine(ref input, RollTrack.Fire(sample));
        }

        internal static void Write(in TlFrame<InteractClip> sample, ref AbilityCommand input)
        {
            if (sample.WithinClip == 0) AbilityKind.Combine(ref input, InteractTrack.Fire(sample));
        }

        internal static void Write(in TlFrame<ToggleFlightClip> sample, ref AbilityCommand input)
        {
            if (sample.WithinClip == 0) AbilityKind.Combine(ref input, ToggleFlightTrack.Fire(sample));
        }

        internal static void Write(in TlFrame<HoldJumpClip> sample, ref AbilityCommand input) =>
            AbilityKind.Combine(ref input, HoldJumpTrack.Evaluate(sample));

        internal static void Write(in TlFrame<CrouchClip> sample, ref AbilityCommand input) =>
            AbilityKind.Combine(ref input, CrouchTrack.Evaluate(sample));

        internal static void Write(in TlFrame<LookClip> sample, ref AbilityCommand input) =>
            AbilityKind.Combine(ref input, LookTrack.Evaluate(sample));

        public void Apply(int tick, int lane, ref AbilityCommand input)
        {
            switch (Clip)
            {
                case DashClip value: Write(Frame(value, tick, lane), ref input); break;
                case RollClip value: Write(Frame(value, tick, lane), ref input); break;
                case InteractClip value: Write(Frame(value, tick, lane), ref input); break;
                case ToggleFlightClip value: Write(Frame(value, tick, lane), ref input); break;
                case HoldJumpClip value: Write(Frame(value, tick, lane), ref input); break;
                case CrouchClip value: Write(Frame(value, tick, lane), ref input); break;
                case LookClip value: Write(Frame(value, tick, lane), ref input); break;
            }
        }

        internal static void Write(in TlFrame<AccelerationClip> sample, ref PhysicsInput input) =>
            DrivingKind.Combine(ref input.Driving, AccelerationTrack.Evaluate(sample));

        internal static void Write(in TlFrame<BrakeClip> sample, ref PhysicsInput input) =>
            DrivingKind.Combine(ref input.Driving, BrakeTrack.Evaluate(sample));

        internal static void Write(in TlFrame<SteeringClip> sample, ref PhysicsInput input) =>
            DrivingKind.Combine(ref input.Driving, SteeringTrack.Evaluate(sample));

        internal static void Write(in TlFrame<HandbrakeClip> sample, ref PhysicsInput input) =>
            DrivingKind.Combine(ref input.Driving, HandbrakeTrack.Evaluate(sample));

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

        internal static bool IsJoint(Type type) =>
            type == typeof(JointEnabledClip) || type == typeof(JointMotorClip) || type == typeof(JointServoClip) ||
            type == typeof(JointLimitsClip) || type == typeof(JointResetClip);

        internal static void Write(in TlFrame<JointEnabledClip> sample, ref JointCommand input) =>
            JointTimelineKind.Combine(ref input, JointEnabledTrack.Evaluate(sample));

        internal static void Write(in TlFrame<JointMotorClip> sample, ref JointCommand input) =>
            JointTimelineKind.Combine(ref input, JointMotorTrack.Evaluate(sample));

        internal static void Write(in TlFrame<JointServoClip> sample, ref JointCommand input) =>
            JointTimelineKind.Combine(ref input, JointServoTrack.Evaluate(sample));

        internal static void Write(in TlFrame<JointLimitsClip> sample, ref JointCommand input) =>
            JointTimelineKind.Combine(ref input, JointLimitsTrack.Evaluate(sample));

        internal static void Write(in TlFrame<JointResetClip> sample, ref JointCommand input)
        {
            if (sample.WithinClip == 0) JointTimelineKind.Combine(ref input, JointResetTrack.Fire(sample));
        }

        public void Apply(int tick, int lane, ref JointCommand input)
        {
            switch (Clip)
            {
                case JointEnabledClip value: Write(Frame(value, tick, lane), ref input); break;
                case JointMotorClip value: Write(Frame(value, tick, lane), ref input); break;
                case JointServoClip value: Write(Frame(value, tick, lane), ref input); break;
                case JointLimitsClip value: Write(Frame(value, tick, lane), ref input); break;
                case JointResetClip value: Write(Frame(value, tick, lane), ref input); break;
            }
        }

        public void Apply(int tick, int lane, ref PhysicsInput input)
        {
            switch (Clip)
            {
                case AccelerationClip move: Write(Frame(move, tick, lane), ref input); break;
                case BrakeClip move: Write(Frame(move, tick, lane), ref input); break;
                case SteeringClip move: Write(Frame(move, tick, lane), ref input); break;
                case HandbrakeClip move: Write(Frame(move, tick, lane), ref input); break;
                case MovementClip move: Write(Frame(move, tick, lane), ref input); break;
                case JumpClip jump: Write(Frame(jump, tick, lane), ref input); break;
                case PlatformMoveClip shift: Write(Frame(shift, tick, lane), ref input); break;
                case PlatformRotateClip turn: Write(Frame(turn, tick, lane), ref input); break;
                case ForceClip force: Write(Frame(force, tick, lane), ref input); break;
                case TorqueClip torque: Write(Frame(torque, tick, lane), ref input); break;
                case ImpulseClip push: Write(Frame(push, tick, lane), ref input); break;
                case AngularImpulseClip spin: Write(Frame(spin, tick, lane), ref input); break;
                case VelocityChangeClip delta: Write(Frame(delta, tick, lane), ref input); break;
                case ColliderClip collider: Write(Frame(collider, tick, lane), ref input); break;
                case ShapeClip shape: Write(Frame(shape, tick, lane), ref input); break;
                case SurfaceClip surface: Write(Frame(surface, tick, lane), ref input); break;
                case LayersClip layers: Write(Frame(layers, tick, lane), ref input); break;
                case CollisionClip collision: Write(Frame(collision, tick, lane), ref input); break;
                case GravityClip gravity: Write(Frame(gravity, tick, lane), ref input); break;
                case DampingClip damping: Write(Frame(damping, tick, lane), ref input); break;
            }
        }

        TlFrame<T> Frame<T>(T clip, int tick, int lane) where T : unmanaged
        {
            var flags = tick == Start ? FrameFlags.ClipStart : FrameFlags.None;
            if (tick + 1 == End) flags |= FrameFlags.ClipEnd;
            return new TlFrame<T>(new Frame<TlNoSettings<T>, T>(default, clip, (ushort)tick,
                (ushort)(End - Start), (ushort)(tick - Start), (ushort)lane, flags));
        }
    }
}
