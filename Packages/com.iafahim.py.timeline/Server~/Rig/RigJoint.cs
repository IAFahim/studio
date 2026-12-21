using System;

namespace Py.Timeline;

internal struct RigJoint
{
    public int Player;
    public int BodyA;
    public int BodyB;
    public (ushort Timeline, ushort At)[] Starts;
    public Joint Value;
    int slot;

    public bool Attach(ref World world, Span<JointTimelineState> states)
    {
        bool active = false;
        if (Player >= 0)
        {
            ref var state = ref states[Player];
            active = state.Active.Channels != 0;
            if ((state.Captured | state.Active.Channels) != 0 && state.Apply(ref Value))
            {
                world.Wake(BodyA);
                world.Wake(BodyB);
            }
        }
        slot = -1;
        if (Value.Enabled != 0 && Value.Broken == 0)
        {
            Value.BodyA = BodyA;
            Value.BodyB = BodyB;
            slot = world.AddJoint(Value);
        }
        return active;
    }

    public void Detach(ref World world)
    {
        if (slot >= 0)
        {
            Value = world.Joints[slot];
            world.Joints.Length = slot;
            return;
        }
        Value.LinearImpulse = Value.AngularImpulse = default;
        Value.AxialImpulse = Value.LowerImpulse = Value.UpperImpulse = 0;
        Value.StepImpulse = Value.MotorImpulse = 0;
        Value.BodyA = Value.BodyB = Joint.World;
    }
}
