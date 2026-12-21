using Tl;

namespace Py.Timeline.ServerTests;

sealed class FieldProof
{
    readonly int ball;
    readonly int fan;
    float speed;

    public FieldProof(PhysicsRig host)
    {
        if (host.BodyCount != 2 || host.TickRate != 60)
            throw new ArgumentException("Choose the exported 60 Hz Field rig.");
        ball = Enumerable.Range(0, host.BodyCount).Single(i => host.Name(i) == "Ball");
        fan = Enumerable.Range(0, host.BodyCount).Single(i => host.Name(i) == "Fan");
    }

    public ulong Observe(PhysicsRig host)
    {
        const int enter = 13, exit = 50;
        long tick = host.Tick;
        var rows = host.GetSignals(fan);
        int expected = tick == enter ? 2 : tick > enter && tick <= exit ? 1 : 0;
        if (rows.Length != expected || !host.GetSignals(ball).IsEmpty || host.ContactStarts != (tick >= enter ? 1 : 0))
            throw new InvalidDataException($"Unexpected Field contact count at tick {tick}.");
        var when = tick == enter ? PyContactMoment.Enter : tick == exit ? PyContactMoment.Exit : PyContactMoment.Stay;
        for (int i = 0; i < rows.Length; i++)
        {
            ref readonly var signal = ref rows[i];
            if (signal.Tick != tick || signal.Id != 41 + i || signal.Rule != 2 + i ||
                signal.Source != fan || signal.Other != ball || signal.When != when ||
                signal.Type != PyContactType.Trigger || signal.Impulse != 0)
                throw new InvalidDataException($"Unexpected Field signal {i} at tick {tick}.");
        }
        float delta = tick == enter + 1 ? 3.1f : tick > enter && tick <= exit ? 0.1f : 0;
        float velocity = host.Motion(ball).Linear.y;
        if (!float.IsFinite(velocity) || MathF.Abs(velocity - speed - delta) > 0.0001f)
            throw new InvalidDataException($"Unexpected Field force at tick {tick}.");
        speed = velocity;
        var hash = TlStateHash.Begin();
        Append(ref hash, rows);
        return hash.Value;
    }

    public static void Append(ref TlStateHash hash, ReadOnlySpan<ContactSignal> rows)
    {
        hash.Int(rows.Length);
        foreach (ref readonly var signal in rows)
        {
            hash.Lane((ulong)signal.Tick);
            hash.Int(signal.Source);
            hash.Int(signal.Other);
            hash.Int(signal.Id);
            hash.Int(signal.Rule);
            hash.Int((int)signal.When);
            hash.Int((int)signal.Type);
            hash.Float(signal.Impulse);
        }
    }
}
