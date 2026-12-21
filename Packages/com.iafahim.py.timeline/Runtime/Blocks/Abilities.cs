using System;
using Py.Character;
using Tl;
using Tl.Mathematics;

namespace Py.Timeline
{
    public struct AbilityInput
    {
        public PlatformerButtons Held;
        public PlatformerButtons Pressed;
        public float3 Look;
    }

    public struct AbilityCommand
    {
        public PlatformerButtons Held;
        public PlatformerButtons Pressed;
        public float3 Look;
        public bool Aim;

        public readonly bool Any => Aim || (Held | Pressed) != 0;

        internal static AbilityCommand Press(PlatformerButtons button, bool fire) =>
            new AbilityCommand { Pressed = fire ? button : PlatformerButtons.None };
    }

    [TlState]
    public partial struct AbilityState
    {
        public AbilityCommand Active;
        public AbilityCommand Saved;

        public void BeforeController(ref AbilityInput input)
        {
            Saved = new AbilityCommand
            {
                Held = Active.Held & ~input.Held,
                Pressed = Active.Pressed & ~input.Pressed,
                Aim = Active.Aim,
                Look = input.Look
            };
            input.Held |= Active.Held;
            input.Pressed |= Active.Pressed;
            if (Active.Aim) input.Look = Active.Look;
            Active = default;
        }

        public void AfterController(ref AbilityInput input)
        {
            input.Held &= ~Saved.Held;
            input.Pressed &= ~Saved.Pressed;
            if (Saved.Aim) input.Look = Saved.Look;
            Saved = default;
        }
    }

    [TlKind(Accepts = KindEntries.Both)]
    public struct AbilityKind
    {
        public static void Combine(ref AbilityCommand total, in AbilityCommand next)
        {
            total.Held |= next.Held;
            total.Pressed |= next.Pressed;
            total.Aim |= next.Aim;
            total.Look += next.Look;
        }

        public static void Apply(in AbilityCommand total, ref AbilityState state)
        {
            state.Active = total;
            if (!total.Aim) return;
            var look = total.Look;
            float lengthSq = look.x * look.x + look.y * look.y + look.z * look.z;
            if (float.IsFinite(lengthSq) && lengthSq > 1e-12f)
                state.Active.Look = look * (1f / MathF.Sqrt(lengthSq));
            else state.Active.Aim = false;
        }

        public static void Idle(ref AbilityState state) => state.Active = default;
    }

    [TlClip("Physics/Platformer/Dash")]
    public struct DashClip
    {
        public bool AlsoOnReverse;
    }

    [TlClip("Physics/Platformer/Roll")]
    public struct RollClip
    {
        public bool AlsoOnReverse;
    }

    [TlClip("Physics/Platformer/Interact")]
    public struct InteractClip
    {
        public bool AlsoOnReverse;
    }

    [TlClip("Physics/Platformer/Toggle Flight")]
    public struct ToggleFlightClip
    {
        public bool AlsoOnReverse;
    }

    [TlClip("Physics/Platformer/Hold Jump")]
    public struct HoldJumpClip
    {
        public bool ForwardOnly;
    }

    [TlClip("Physics/Platformer/Crouch")]
    public struct CrouchClip
    {
        public bool ForwardOnly;
    }

    [TlClip("Physics/Platformer/Look")]
    public struct LookClip
    {
        public float Right;
        public float Up;
        public float Forward;
    }

    public struct DashTrack : ITlTrack<DashClip>
    {
        [Pulse(typeof(AbilityKind), On = ClipEvent.Start)]
        public static AbilityCommand Fire(in TlFrame<DashClip> frame) =>
            AbilityCommand.Press(PlatformerButtons.Dash, frame.Direction > 0 || frame.Clip.AlsoOnReverse);
    }

    public struct RollTrack : ITlTrack<RollClip>
    {
        [Pulse(typeof(AbilityKind), On = ClipEvent.Start)]
        public static AbilityCommand Fire(in TlFrame<RollClip> frame) =>
            AbilityCommand.Press(PlatformerButtons.Roll, frame.Direction > 0 || frame.Clip.AlsoOnReverse);
    }

    public struct InteractTrack : ITlTrack<InteractClip>
    {
        [Pulse(typeof(AbilityKind), On = ClipEvent.Start)]
        public static AbilityCommand Fire(in TlFrame<InteractClip> frame) =>
            AbilityCommand.Press(PlatformerButtons.Interact, frame.Direction > 0 || frame.Clip.AlsoOnReverse);
    }

    public struct ToggleFlightTrack : ITlTrack<ToggleFlightClip>
    {
        [Pulse(typeof(AbilityKind), On = ClipEvent.Start)]
        public static AbilityCommand Fire(in TlFrame<ToggleFlightClip> frame) =>
            AbilityCommand.Press(PlatformerButtons.Fly, frame.Direction > 0 || frame.Clip.AlsoOnReverse);
    }

    public struct HoldJumpTrack : ITlTrack<HoldJumpClip>
    {
        [Feeds(typeof(AbilityKind))]
        public static AbilityCommand Evaluate(in TlFrame<HoldJumpClip> frame) => new AbilityCommand
        {
            Held = frame.Direction > 0 || !frame.Clip.ForwardOnly ? PlatformerButtons.Jump : PlatformerButtons.None
        };
    }

    public struct CrouchTrack : ITlTrack<CrouchClip>
    {
        [Feeds(typeof(AbilityKind))]
        public static AbilityCommand Evaluate(in TlFrame<CrouchClip> frame) => new AbilityCommand
        {
            Held = frame.Direction > 0 || !frame.Clip.ForwardOnly ? PlatformerButtons.Crouch : PlatformerButtons.None
        };
    }

    public struct LookTrack : ITlTrack<LookClip>
    {
        [Feeds(typeof(AbilityKind))]
        public static AbilityCommand Evaluate(in TlFrame<LookClip> frame) => new AbilityCommand
        {
            Aim = true,
            Look = new float3(frame.Clip.Right, frame.Clip.Up, frame.Clip.Forward)
        };
    }
}
