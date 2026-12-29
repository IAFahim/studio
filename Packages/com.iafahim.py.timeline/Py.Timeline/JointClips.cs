using System;
using Tl;

namespace Py.Timeline
{
    [Flags]
    public enum JointChannels : byte
    {
        Enabled = 1,
        Drive = 2,
        Limits = 4
    }

    public struct JointCommand
    {
        public JointChannels Channels;
        public JointChannels Hold;
        public bool Reset;
        public bool Enabled;
        public bool Servo;
        public bool DisableLimits;
        public float Value;
        public float MaxEffort;
        public float Stiffness;
        public float Damping;
        public float Minimum;
        public float Maximum;

        internal static JointCommand Span(JointChannels channels, bool hold) => new JointCommand
        {
            Channels = channels,
            Hold = hold ? channels : 0
        };
    }

    [TlState]
    public partial struct JointTimelineState
    {
        public JointCommand Active;
        public JointChannels Captured;
        public JointType Type;
        public byte Enabled;
        public byte Motor;
        public byte Servo;
        public byte Limited;
        public float MotorSpeed;
        public float MotorEffort;
        public float Target;
        public float Stiffness;
        public float Damping;
        public float ServoEffort;
        public float Minimum;
        public float Maximum;

        public bool Apply(ref Joint joint)
        {
            if (Type != joint.Type) Captured = 0;
            Type = joint.Type;
            bool hinge = Type == JointType.Hinge;
            bool actuator = hinge || Type == JointType.Prismatic;
            var channels = Active.Channels;
            if (joint.Broken != 0)
            {
                channels &= ~JointChannels.Enabled;
                Captured &= ~JointChannels.Enabled;
            }
            if (!actuator || !float.IsFinite(Active.Value) || !float.IsFinite(Active.MaxEffort) ||
                (Active.Servo && (!float.IsFinite(Active.Stiffness) || !float.IsFinite(Active.Damping))))
                channels &= ~JointChannels.Drive;
            if ((!actuator && (Type != JointType.Distance || Active.DisableLimits)) ||
                !float.IsFinite(Active.Minimum) || !float.IsFinite(Active.Maximum))
                channels &= ~JointChannels.Limits;

            var update = Captured | channels;
            var enter = channels & ~Captured;
            Captured = channels;
            bool changed = false;
            if ((update & JointChannels.Enabled) != 0)
            {
                if ((enter & JointChannels.Enabled) != 0) Enabled = joint.Enabled;
                byte flag = (channels & JointChannels.Enabled) != 0 ? (byte)(Active.Enabled ? 1 : 0) : Enabled;
                if (joint.Enabled != flag)
                {
                    joint.Enabled = flag;
                    joint.LinearImpulse = joint.AngularImpulse = default;
                    joint.StepImpulse = joint.MotorImpulse = joint.AxialImpulse = joint.UpperImpulse = joint.LowerImpulse = 0;
                    changed = true;
                }
            }
            if ((update & JointChannels.Drive) != 0)
            {
                if ((enter & JointChannels.Drive) != 0)
                {
                    Motor = joint.EnableMotor;
                    Servo = joint.EnableDrive;
                    MotorSpeed = joint.MotorSpeed;
                    MotorEffort = joint.MaxMotorTorque;
                    Target = joint.Drive.TargetPosition;
                    Stiffness = joint.Drive.Stiffness;
                    Damping = joint.Drive.Damping;
                    ServoEffort = joint.Drive.MaxForce;
                }
                bool control = (channels & JointChannels.Drive) != 0;
                bool speed = control && !Active.Servo;
                bool target = control && Active.Servo;
                byte motor = control ? (byte)(speed ? 1 : 0) : Motor;
                byte servo = control ? (byte)(target ? 1 : 0) : Servo;
                float value = Active.Value * (hinge ? M.Pi / 180f : 1f);
                float effort = M.Max(0, Active.MaxEffort);
                float velocity = speed ? value : MotorSpeed;
                float torque = speed ? effort : MotorEffort;
                float position = target ? value : Target;
                float stiffness = target ? M.Max(0, Active.Stiffness) : Stiffness;
                float damping = target ? M.Max(0, Active.Damping) : Damping;
                float force = target ? effort : ServoEffort;
                if (joint.EnableMotor != motor || joint.MotorSpeed != velocity || joint.MaxMotorTorque != torque)
                {
                    joint.EnableMotor = motor;
                    joint.MotorSpeed = velocity;
                    joint.MaxMotorTorque = torque;
                    joint.MotorImpulse = 0;
                    changed = true;
                }
                if (joint.EnableDrive != servo || joint.Drive.TargetPosition != position || joint.Drive.Stiffness != stiffness ||
                    joint.Drive.Damping != damping || joint.Drive.MaxForce != force)
                {
                    joint.EnableDrive = servo;
                    joint.Drive.TargetPosition = position;
                    joint.Drive.Stiffness = stiffness;
                    joint.Drive.Damping = damping;
                    joint.Drive.MaxForce = force;
                    joint.AxialImpulse = 0;
                    changed = true;
                }
            }
            if ((update & JointChannels.Limits) != 0)
            {
                ref float low = ref (hinge ? ref joint.LowerAngle : ref joint.MinDistance);
                ref float high = ref (hinge ? ref joint.UpperAngle : ref joint.MaxDistance);
                if ((enter & JointChannels.Limits) != 0)
                {
                    Limited = joint.EnableLimit;
                    Minimum = low;
                    Maximum = high;
                }
                bool control = (channels & JointChannels.Limits) != 0;
                byte enabled = control && actuator ? (byte)(Active.DisableLimits ? 0 : 1) : Limited;
                float minimum = Minimum, maximum = Maximum;
                if (control && !Active.DisableLimits)
                {
                    minimum = M.Min(Active.Minimum, Active.Maximum);
                    maximum = M.Max(Active.Minimum, Active.Maximum);
                    if (hinge)
                    {
                        minimum = M.Clamp(minimum, -180f, 180f) * (M.Pi / 180f);
                        maximum = M.Clamp(maximum, -180f, 180f) * (M.Pi / 180f);
                    }
                    else if (Type == JointType.Distance)
                    {
                        minimum = M.Max(0f, minimum);
                        maximum = M.Max(0f, maximum);
                    }
                }
                if (low != minimum || high != maximum || joint.EnableLimit != enabled)
                {
                    low = minimum;
                    high = maximum;
                    joint.EnableLimit = enabled;
                    joint.LowerImpulse = joint.UpperImpulse = 0;
                    if (Type == JointType.Distance) joint.AxialImpulse = 0;
                    changed = true;
                }
            }
            return changed;
        }
    }

    [TlKind(Accepts = KindEntries.Both)]
    public struct JointTimelineKind
    {
        public static void Combine(ref JointCommand total, in JointCommand next)
        {
            if ((next.Channels & JointChannels.Enabled) != 0) total.Enabled = next.Enabled;
            if ((next.Channels & JointChannels.Drive) != 0)
            {
                total.Servo = next.Servo;
                total.Value = next.Value;
                total.MaxEffort = next.MaxEffort;
                total.Stiffness = next.Stiffness;
                total.Damping = next.Damping;
            }
            if ((next.Channels & JointChannels.Limits) != 0)
            {
                total.DisableLimits = next.DisableLimits;
                total.Minimum = next.Minimum;
                total.Maximum = next.Maximum;
            }
            total.Hold = (total.Hold & ~next.Channels) | (next.Hold & next.Channels);
            total.Channels |= next.Channels;
            total.Reset |= next.Reset;
        }

        public static void Apply(in JointCommand total, ref JointTimelineState state)
        {
            ref var active = ref state.Active;
            if (total.Reset) active = default;
            active.Channels &= active.Hold;
            Combine(ref active, total);
            active.Reset = false;
        }

        public static void Idle(ref JointTimelineState state) => Apply(default, ref state);
    }

    [TlClip("Physics/Joint/Enabled")]
    public struct JointEnabledClip
    {
        public bool Enabled;
        public bool Hold;
    }

    [TlClip("Physics/Joint/Motor")]
    public struct JointMotorClip
    {
        public float Speed;
        public float MaxEffort;
        public bool UseCurve;
        public TlCurve Strength;
        public bool Hold;
    }

    [TlClip("Physics/Joint/Servo")]
    public struct JointServoClip
    {
        public float Target;
        public float Stiffness;
        public float Damping;
        public float MaxEffort;
        public bool UseCurve;
        public TlCurve Strength;
        public bool Hold;
    }

    [TlClip("Physics/Joint/Limits")]
    public struct JointLimitsClip
    {
        public float Minimum;
        public float Maximum;
        public bool Disable;
        public bool Hold;
    }

    [TlClip("Physics/Joint/Reset")]
    public struct JointResetClip
    {
        public bool AlsoOnReverse;
    }

    public struct JointEnabledTrack : ITlTrack<JointEnabledClip>
    {
        [Feeds(typeof(JointTimelineKind))]
        public static JointCommand Evaluate(in TlFrame<JointEnabledClip> frame)
        {
            var command = JointCommand.Span(JointChannels.Enabled, frame.Clip.Hold);
            command.Enabled = frame.Clip.Enabled;
            return command;
        }
    }

    public struct JointMotorTrack : ITlTrack<JointMotorClip>
    {
        [Feeds(typeof(JointTimelineKind))]
        public static JointCommand Evaluate(in TlFrame<JointMotorClip> frame)
        {
            var command = JointCommand.Span(JointChannels.Drive, frame.Clip.Hold);
            command.Value = frame.Clip.Speed * (frame.Clip.UseCurve ? frame.Clip.Strength.Evaluate(frame.Progress) : 1f);
            command.MaxEffort = frame.Clip.MaxEffort;
            return command;
        }
    }

    public struct JointServoTrack : ITlTrack<JointServoClip>
    {
        [Feeds(typeof(JointTimelineKind))]
        public static JointCommand Evaluate(in TlFrame<JointServoClip> frame)
        {
            var command = JointCommand.Span(JointChannels.Drive, frame.Clip.Hold);
            command.Servo = true;
            command.Value = frame.Clip.Target * (frame.Clip.UseCurve ? frame.Clip.Strength.Evaluate(frame.Progress) : 1f);
            command.Stiffness = frame.Clip.Stiffness;
            command.Damping = frame.Clip.Damping;
            command.MaxEffort = frame.Clip.MaxEffort;
            return command;
        }
    }

    public struct JointLimitsTrack : ITlTrack<JointLimitsClip>
    {
        [Feeds(typeof(JointTimelineKind))]
        public static JointCommand Evaluate(in TlFrame<JointLimitsClip> frame)
        {
            var command = JointCommand.Span(JointChannels.Limits, frame.Clip.Hold);
            command.DisableLimits = frame.Clip.Disable;
            command.Minimum = frame.Clip.Minimum;
            command.Maximum = frame.Clip.Maximum;
            return command;
        }
    }

    public struct JointResetTrack : ITlTrack<JointResetClip>
    {
        [Pulse(typeof(JointTimelineKind), On = ClipEvent.Start)]
        public static JointCommand Fire(in TlFrame<JointResetClip> frame) =>
            new JointCommand { Reset = frame.Direction > 0 || frame.Clip.AlsoOnReverse };
    }
}
