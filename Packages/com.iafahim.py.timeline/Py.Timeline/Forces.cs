using Tl;
using Tl.Mathematics;

#if UNITY_5_3_OR_NEWER
[assembly: Tl.Unity.TlMenuEntries]
#endif

namespace Py.Timeline
{
    [TlState]
    public partial struct BodyForces
    {
        public float3 Force;
        public float3 Torque;
        public float3 Impulse;
        public float3 AngularImpulse;
        public float3 VelocityChange;
    }

    [TlClip("Physics/Impulse")]
    public struct ImpulseClip
    {
        public float3 NewtonSeconds;
    }

    [TlClip("Physics/Angular impulse")]
    public struct AngularImpulseClip
    {
        public float3 NewtonMetreSeconds;
    }

    [TlClip("Physics/Velocity change")]
    public struct VelocityChangeClip
    {
        public float3 MetresPerSecond;
    }

    [TlClip("Physics/Force")]
    public struct ForceClip
    {
        public float3 Newtons;
        public bool UseCurve;
        public TlCurve Strength;
    }

    [TlClip("Physics/Torque")]
    public struct TorqueClip
    {
        public float3 NewtonMetres;
        public bool UseCurve;
        public TlCurve Strength;
    }

    [TlKind(Accepts = KindEntries.Pulses, Mode = KindMode.Each)]
    public struct KickKind
    {
        public static void Apply(in BodyForces next, ref BodyForces state)
        {
            state.Impulse += next.Impulse;
            state.AngularImpulse += next.AngularImpulse;
            state.VelocityChange += next.VelocityChange;
        }
    }

    public struct Load
    {
        public float3 Force;
        public float3 Torque;
    }

    [TlKind]
    public struct LoadKind
    {
        public static void Combine(ref Load total, in Load next)
        {
            total.Force += next.Force;
            total.Torque += next.Torque;
        }

        public static void Apply(in Load total, ref BodyForces state)
        {
            state.Force = total.Force;
            state.Torque = total.Torque;
        }

        public static void Idle(ref BodyForces state)
        {
            state.Force = default;
            state.Torque = default;
        }
    }

    public struct ImpulseTrack : ITlTrack<ImpulseClip>
    {
        [Pulse(typeof(KickKind), On = ClipEvent.Start)]
        public static BodyForces Fire(in TlFrame<ImpulseClip> frame) => new BodyForces { Impulse = frame.Clip.NewtonSeconds * frame.Direction };
    }

    public struct AngularImpulseTrack : ITlTrack<AngularImpulseClip>
    {
        [Pulse(typeof(KickKind), On = ClipEvent.Start)]
        public static BodyForces Fire(in TlFrame<AngularImpulseClip> frame) => new BodyForces { AngularImpulse = frame.Clip.NewtonMetreSeconds * frame.Direction };
    }

    public struct VelocityChangeTrack : ITlTrack<VelocityChangeClip>
    {
        [Pulse(typeof(KickKind), On = ClipEvent.Start)]
        public static BodyForces Fire(in TlFrame<VelocityChangeClip> frame) => new BodyForces { VelocityChange = frame.Clip.MetresPerSecond * frame.Direction };
    }

    public struct ForceTrack : ITlTrack<ForceClip>
    {
        [Feeds(typeof(LoadKind))]
        public static Load Evaluate(in TlFrame<ForceClip> frame) => new Load
        {
            Force = frame.Clip.Newtons * (frame.Clip.UseCurve ? frame.Clip.Strength.Evaluate(frame.Progress) : 1f)
        };
    }

    public struct TorqueTrack : ITlTrack<TorqueClip>
    {
        [Feeds(typeof(LoadKind))]
        public static Load Evaluate(in TlFrame<TorqueClip> frame) => new Load
        {
            Torque = frame.Clip.NewtonMetres * (frame.Clip.UseCurve ? frame.Clip.Strength.Evaluate(frame.Progress) : 1f)
        };
    }

    public static class ForceCommands
    {
        public static bool Submit(ref World world, int body, ref BodyForces forces)
        {
            var push = new Push
            {
                Body = body,
                Force = Vector(forces.Force),
                Torque = Vector(forces.Torque),
                Impulse = Vector(forces.Impulse),
                AngularImpulse = Vector(forces.AngularImpulse),
                VelocityChange = Vector(forces.VelocityChange)
            };
            forces = default;
            if ((uint)body >= (uint)world.Bodies.Length || !Finite(push.Force) || !Finite(push.Torque) ||
                !Finite(push.Impulse) || !Finite(push.AngularImpulse) || !Finite(push.VelocityChange)) return false;
            if (Empty(push.Force) && Empty(push.Torque) && Empty(push.Impulse) && Empty(push.AngularImpulse) &&
                Empty(push.VelocityChange)) return false;
            const BodyFlags flags = BodyFlags.Dynamic | BodyFlags.Alive;
            if ((world.Bodies[body].Flags & (flags | BodyFlags.Kinematic)) != flags) return false;
            world.AddPush(push);
            return true;
        }

        static bool Empty(V3 v) => v.x == 0f && v.y == 0f && v.z == 0f;
        static bool Finite(V3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        static V3 Vector(float3 v) => new V3(v.x, v.y, v.z);
    }
}
