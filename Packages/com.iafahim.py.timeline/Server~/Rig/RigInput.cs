using System;
using Py.Character;
using Tl;
using Tl.Mathematics;

namespace Py.Timeline;

public readonly record struct RigInput(int Body, DrivingInput Driving = default, AbilityInput Ability = default, int StartSlot = 0)
{
    internal static RigInput Find(ReadOnlySpan<RigInput> inputs, int body)
    {
        int lo = 0, hi = inputs.Length;
        while (lo < hi)
        {
            int mid = lo + (hi - lo) / 2;
            int key = inputs[mid].Body;
            if (key == body) return inputs[mid];
            if (key < body) lo = mid + 1;
            else hi = mid;
        }
        return default;
    }

    internal bool Valid(RigActor actor)
    {
        const PlatformerButtons available = PlatformerButtons.Jump | PlatformerButtons.Crouch | PlatformerButtons.Dash |
            PlatformerButtons.Interact | PlatformerButtons.Fly | PlatformerButtons.Roll;
        var d = Driving;
        var a = Ability;
        if ((uint)StartSlot > (uint)actor.Slots.Length ||
            !Unit(d.Steering) || !Pedal(d.Throttle) || !Pedal(d.Brake) || !Pedal(d.Handbrake) ||
            !Unit(d.Move.x) || BitConverter.SingleToInt32Bits(d.Move.y) != 0 || !Unit(d.Move.z) || d.Move.x * d.Move.x + d.Move.z * d.Move.z > 1.00001f ||
            !Unit(a.Look.x) || !Unit(a.Look.y) || !Unit(a.Look.z) || ((a.Held | a.Pressed) & ~available) != 0) return false;
        if (actor.Vehicle == null && (d.Steering != 0 || d.Throttle != 0 || d.Brake != 0 || d.Handbrake != 0)) return false;
        if (actor.Character == null && (d.Jump || d.Move.x != 0 || d.Move.z != 0)) return false;
        return actor.Character?.HasProfile == true || (a.Held == 0 && a.Pressed == 0 && a.Look.x == 0 && a.Look.y == 0 && a.Look.z == 0);

        static bool Unit(float value) => value is >= -1 and <= 1;
        static bool Pedal(float value) => value is >= 0 and <= 1;
    }

    internal static ulong Digest(long tick, ReadOnlySpan<RigInput> inputs)
    {
        var hash = TlStateHash.Begin();
        hash.Lane((ulong)tick);
        hash.Int(inputs.Length);
        foreach (ref readonly var input in inputs)
        {
            hash.Int(input.Body);
            hash.Int(input.StartSlot);
            hash.Float(input.Driving.Steering);
            hash.Float(input.Driving.Throttle);
            hash.Float(input.Driving.Brake);
            hash.Float(input.Driving.Handbrake);
            Append(ref hash, input.Driving.Move);
            hash.Int(input.Driving.Jump ? 1 : 0);
            Append(ref hash, input.Ability.Look);
            hash.Word((uint)input.Ability.Held | (uint)input.Ability.Pressed << 8);
        }
        return hash.Value;

        static void Append(ref TlStateHash hash, float3 v)
        {
            hash.Float(v.x);
            hash.Float(v.y);
            hash.Float(v.z);
        }
    }
}
