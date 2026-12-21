namespace Py.Timeline.ServerTests;

sealed class RelayProof
{
    public const int Ticks = 300;
    readonly V3[] origins;
    readonly int striker;
    readonly int shutter;
    readonly int[] targets;
    int first = -1;
    float apex, right = float.NegativeInfinity, lowest = float.PositiveInfinity, displaced;

    public RelayProof(PhysicsRig rig)
    {
        if (rig.BodyCount != 11 || rig.TickRate != 60) throw new InvalidOperationException("Expected the eleven-body 60 Hz Momentum Relay scene.");
        var ids = Enumerable.Range(0, rig.BodyCount);
        origins = ids.Select(i => rig.Body(i).Pose.pos).ToArray();
        shutter = ids.Single(i => (rig.Body(i).Flags & BodyFlags.Kinematic) != 0);
        striker = ids.Single(i => i != shutter && rig.Body(i).IsDynamic && origins[i].x < 0);
        targets = ids.Where(i => rig.Body(i).IsDynamic && i != striker && i != shutter).ToArray();
        if (targets.Length != 6) throw new InvalidOperationException("Expected six dynamic Relay targets.");
    }

    public void Observe(PhysicsRig rig)
    {
        if (first == -1 && rig.ContactStarts != 0) first = (int)rig.Tick - 1;
        var pos = rig.Body(striker).Pose.pos;
        apex = MathF.Max(apex, pos.y);
        right = MathF.Max(right, pos.x);
        lowest = MathF.Min(lowest, rig.Body(shutter).Pose.pos.y);
        foreach (int target in targets)
            displaced = MathF.Max(displaced, M.Length(rig.Body(target).Pose.pos - origins[target]));
    }

    public void Verify(PhysicsRig rig)
    {
        Console.WriteLine($"Relay contact frame {first}, striker apex {apex:F3} m, rightmost X {right:F3} m, lowest gate Y {lowest:F3} m, largest target displacement {displaced:F3} m.");
        if (rig.ContactStarts != 2 || first is < 30 or > 80 || !(apex > 2 && right > 2.6f && lowest < -1 && displaced > 0.4f))
            throw new InvalidOperationException("Relay did not complete both contact reactions, clear the gate and move a target.");
    }
}
