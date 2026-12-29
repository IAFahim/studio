using System;
using Tl;
using Tl.Mathematics;

namespace Py.Timeline
{
    [Flags]
    public enum DrivingChannels : byte
    {
        Acceleration = 1,
        Brake = 2,
        Steering = 4,
        Handbrake = 8,
        Movement = 16,
        Jump = 32
    }

    public struct DrivingInput
    {
        public float Throttle;
        public float Brake;
        public float Steering;
        public float Handbrake;
        public float3 Move;
        public bool Jump;

        internal void Overlay(in DrivingInput source, DrivingChannels channels)
        {
            if ((channels & DrivingChannels.Acceleration) != 0) Throttle = source.Throttle;
            if ((channels & DrivingChannels.Brake) != 0) Brake = source.Brake;
            if ((channels & DrivingChannels.Steering) != 0) Steering = source.Steering;
            if ((channels & DrivingChannels.Handbrake) != 0) Handbrake = source.Handbrake;
            if ((channels & DrivingChannels.Movement) != 0) Move = source.Move;
        }
    }

    public struct DrivingCommand
    {
        public DrivingInput Input;
        public DrivingChannels Channels;
    }

    [TlState]
    public partial struct DrivingState
    {
        public DrivingCommand Active;
        public DrivingCommand Saved;

        public void BeforeController(ref DrivingInput input)
        {
            Saved = new DrivingCommand { Input = input, Channels = Active.Channels };
            input.Overlay(Active.Input, Active.Channels);
            input.Jump |= (Active.Channels & DrivingChannels.Jump) != 0;
            Active = default;
        }

        public void AfterController(ref DrivingInput input)
        {
            input.Overlay(Saved.Input, Saved.Channels);
            if ((Saved.Channels & DrivingChannels.Jump) != 0) input.Jump &= Saved.Input.Jump;
            Saved = default;
        }
    }

    [TlKind(Accepts = KindEntries.Both)]
    public struct DrivingKind
    {
        public static void Combine(ref DrivingCommand total, in DrivingCommand next)
        {
            total.Channels |= next.Channels;
            total.Input.Throttle += next.Input.Throttle;
            total.Input.Brake += next.Input.Brake;
            total.Input.Steering += next.Input.Steering;
            total.Input.Handbrake += next.Input.Handbrake;
            total.Input.Move += next.Input.Move;
        }

        static float Limit(float value, float min) => !float.IsFinite(value) ? 0 : value < min ? min : value > 1 ? 1 : value;

        public static void Apply(in DrivingCommand total, ref DrivingState state)
        {
            var input = total.Input;
            input.Throttle = Limit(input.Throttle, 0);
            input.Brake = Limit(input.Brake, 0);
            input.Handbrake = Limit(input.Handbrake, 0);
            input.Steering = Limit(input.Steering, -1);
            var move = input.Move;
            float lengthSq = move.x * move.x + move.z * move.z;
            input.Move = !float.IsFinite(lengthSq) ? default :
                new float3(move.x, 0, move.z) * (lengthSq > 1 ? 1f / MathF.Sqrt(lengthSq) : 1f);
            state.Active = new DrivingCommand { Input = input, Channels = total.Channels };
        }

        public static void Idle(ref DrivingState state) => state.Active = default;
    }

    [TlClip("Physics/Acceleration")]
    public struct AccelerationClip
    {
        public float Throttle;
        public bool UseCurve;
        public TlCurve Strength;
    }

    [TlClip("Physics/Brake")]
    public struct BrakeClip
    {
        public float Pressure;
        public bool UseCurve;
        public TlCurve Strength;
    }

    [TlClip("Physics/Steering")]
    public struct SteeringClip
    {
        public float Turn;
        public bool UseCurve;
        public TlCurve Strength;
    }

    [TlClip("Physics/Handbrake")]
    public struct HandbrakeClip
    {
        public float Pressure;
        public bool UseCurve;
        public TlCurve Strength;
    }

    [TlClip("Physics/Movement")]
    public struct MovementClip
    {
        public float Right;
        public float Forward;
        public bool UseCurve;
        public TlCurve Strength;
    }

    [TlClip("Physics/Jump")]
    public struct JumpClip
    {
        public bool AlsoOnReverse;
    }

    public struct AccelerationTrack : ITlTrack<AccelerationClip>
    {
        [Feeds(typeof(DrivingKind))]
        public static DrivingCommand Evaluate(in TlFrame<AccelerationClip> frame) => new DrivingCommand
        {
            Channels = DrivingChannels.Acceleration,
            Input = new DrivingInput { Throttle = frame.Clip.Throttle * (frame.Clip.UseCurve ? frame.Clip.Strength.Evaluate(frame.Progress) : 1f) }
        };
    }

    public struct BrakeTrack : ITlTrack<BrakeClip>
    {
        [Feeds(typeof(DrivingKind))]
        public static DrivingCommand Evaluate(in TlFrame<BrakeClip> frame) => new DrivingCommand
        {
            Channels = DrivingChannels.Brake,
            Input = new DrivingInput { Brake = frame.Clip.Pressure * (frame.Clip.UseCurve ? frame.Clip.Strength.Evaluate(frame.Progress) : 1f) }
        };
    }

    public struct SteeringTrack : ITlTrack<SteeringClip>
    {
        [Feeds(typeof(DrivingKind))]
        public static DrivingCommand Evaluate(in TlFrame<SteeringClip> frame) => new DrivingCommand
        {
            Channels = DrivingChannels.Steering,
            Input = new DrivingInput { Steering = frame.Clip.Turn * (frame.Clip.UseCurve ? frame.Clip.Strength.Evaluate(frame.Progress) : 1f) }
        };
    }

    public struct HandbrakeTrack : ITlTrack<HandbrakeClip>
    {
        [Feeds(typeof(DrivingKind))]
        public static DrivingCommand Evaluate(in TlFrame<HandbrakeClip> frame) => new DrivingCommand
        {
            Channels = DrivingChannels.Handbrake,
            Input = new DrivingInput { Handbrake = frame.Clip.Pressure * (frame.Clip.UseCurve ? frame.Clip.Strength.Evaluate(frame.Progress) : 1f) }
        };
    }

    public struct MovementTrack : ITlTrack<MovementClip>
    {
        [Feeds(typeof(DrivingKind))]
        public static DrivingCommand Evaluate(in TlFrame<MovementClip> frame) => new DrivingCommand
        {
            Channels = DrivingChannels.Movement,
            Input = new DrivingInput
            {
                Move = new float3(frame.Clip.Right, 0, frame.Clip.Forward) *
                    (frame.Clip.UseCurve ? frame.Clip.Strength.Evaluate(frame.Progress) : 1f)
            }
        };
    }

    public struct JumpTrack : ITlTrack<JumpClip>
    {
        [Pulse(typeof(DrivingKind), On = ClipEvent.Start)]
        public static DrivingCommand Fire(in TlFrame<JumpClip> frame) => new DrivingCommand
        {
            Channels = frame.Direction > 0 || frame.Clip.AlsoOnReverse ? DrivingChannels.Jump : 0
        };
    }
}
