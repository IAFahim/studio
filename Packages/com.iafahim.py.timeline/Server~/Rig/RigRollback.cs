using System;
using System.Buffers.Binary;

namespace Py.Timeline;

public readonly record struct RigAsset(ulong A, ulong B, ulong C, ulong D)
{
    internal static RigAsset Read(ReadOnlySpan<byte> data) => new(
        BinaryPrimitives.ReadUInt64LittleEndian(data), BinaryPrimitives.ReadUInt64LittleEndian(data[8..]),
        BinaryPrimitives.ReadUInt64LittleEndian(data[16..]), BinaryPrimitives.ReadUInt64LittleEndian(data[24..]));
}

public readonly record struct RigFrame(RigAsset Asset, ulong Session, long Tick, uint Revision, ulong Previous, ulong State, ulong Input);

public enum RigCorrection
{
    Applied,
    Queued,
    Duplicate,
    Conflict,
    Stale,
    Future,
    WrongSession,
    WrongRig,
    Invalid,
    Diverged,
    NeedsCheckpoint
}

public sealed partial class RigRollback : IDisposable
{
    sealed class Slot(int inputLimit)
    {
        public PhysicsRig.Checkpoint? Before;
        public RigFrame Frame;
        public RigFrame Pending;
        public RigFrame Confirmed;
        public readonly RigInput[] Current = new RigInput[inputLimit];
        public readonly RigInput[] Incoming = new RigInput[inputLimit];
        public int Count;
        public int IncomingCount;

        public void Assign(ReadOnlySpan<RigInput> values)
        {
            values.CopyTo(Current);
            Count = values.Length;
        }
    }

    readonly Slot[] history;
    readonly RigInput[] receive;
    bool disposed;

    public PhysicsRig Simulation { get; }
    public RigAsset Asset { get; }
    public ulong Session { get; }
    public bool IsAuthority { get; }
    public int Capacity => history.Length;
    public int Count => (int)Math.Min(Tick, Capacity);

    public (long Physics, long Playback) ImageBytes()
    {
        Check();
        long physics = 0, playback = 0;
        foreach (var slot in history)
        {
            if (slot.Before == null) continue;
            physics += slot.Before.PhysicsBytes;
            playback += slot.Before.PlaybackBytes;
        }
        return (physics, playback);
    }

    public int InputLimit => receive.Length;
    public long Tick { get; private set; }
    public ulong State { get; private set; }
    public long OldestTick => Math.Max(1, Tick - Capacity + 1);
    public long ReplayedTicks { get; private set; }
    public long ExpiredCorrections { get; private set; }
    public long DivergentTick { get; private set; }

    public RigRollback(byte[] timelineLibrary, byte[] physicsRig, ulong session, bool authority, int capacity = 32, int inputLimit = 16)
    {
        if (capacity is < 1 or > 1024) throw new ArgumentOutOfRangeException(nameof(capacity));
        if (inputLimit is < 1 or > 256) throw new ArgumentOutOfRangeException(nameof(inputLimit));
        if (session == 0) throw new ArgumentOutOfRangeException(nameof(session));
        Simulation = new PhysicsRig(timelineLibrary, physicsRig);
        try
        {
            Asset = RigAsset.Read(physicsRig.AsSpan(^32));
            Session = session;
            IsAuthority = authority;
            receive = new RigInput[Math.Min(Simulation.BodyCount, inputLimit)];
            history = new Slot[capacity];
            for (int i = 0; i < capacity; i++) history[i] = new Slot(InputLimit);
            State = Simulation.StateDigest();
        }
        catch
        {
            Simulation.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        foreach (var slot in history) slot.Before?.Dispose();
        Simulation.Dispose();
    }

    void Check()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (Simulation.Tick != Tick) throw new InvalidOperationException("Advance the timeline through this rollback session.");
    }

    Slot At(long tick) => history[(int)((tick - 1) % Capacity)];

    Slot Read(long tick)
    {
        Check();
        if (tick < OldestTick || tick > Tick) throw new ArgumentOutOfRangeException(nameof(tick));
        return At(tick);
    }

    public RigFrame Frame(long tick) => Read(tick).Frame;

    public ReadOnlySpan<RigInput> Inputs(long tick)
    {
        var slot = Read(tick);
        return slot.Current.AsSpan(0, slot.Count);
    }

    void CheckInputs(ReadOnlySpan<RigInput> inputs)
    {
        if (inputs.Length > InputLimit || !Simulation.Accepts(inputs))
            throw new ArgumentException("Invalid or excessive input for this tick.", nameof(inputs));
    }

    public RigFrame Advance(ReadOnlySpan<RigInput> inputs = default)
    {
        Check();
        CheckInputs(inputs);
        long tick = checked(Tick + 1);
        var slot = At(tick);
        slot.Pending = default;
        slot.Confirmed = default;
        slot.Assign(inputs);
        Capture(slot);
        slot.Frame = Simulate(tick, IsAuthority ? 1u : 0u, slot.Current.AsSpan(0, slot.Count));
        Tick = tick;
        State = slot.Frame.State;
        if (!IsAuthority && tick > Capacity && At(OldestTick).Pending.Revision != 0)
            ExpiredCorrections++;
        return slot.Frame;
    }

    void Capture(Slot slot)
    {
        slot.Before ??= new PhysicsRig.Checkpoint(Simulation);
        Simulation.Capture(slot.Before);
    }

    RigFrame Simulate(long tick, uint revision, ReadOnlySpan<RigInput> inputs)
    {
        Simulation.Step(inputs);
        return new RigFrame(Asset, Session, tick, revision, State, Simulation.StateDigest(), RigInput.Digest(tick, inputs));
    }

    public RigFrame Revise(long tick, ReadOnlySpan<RigInput> inputs)
    {
        if (!IsAuthority) throw new InvalidOperationException("Only the authority can revise inputs.");
        var slot = Read(tick);
        CheckInputs(inputs);
        if (RigInput.Digest(tick, inputs) == slot.Frame.Input) return slot.Frame;
        for (long t = tick; t <= Tick; t++)
            if (At(t).Frame.Revision == uint.MaxValue) throw new InvalidOperationException("Revision limit reached.");
        slot.Assign(inputs);
        Replay(tick);
        return slot.Frame;
    }

    public RigCorrection Apply(in RigFrame frame, ReadOnlySpan<RigInput> inputs)
    {
        Check();
        if (IsAuthority) throw new InvalidOperationException("Only a replica can apply an authoritative correction.");
        if (frame.Asset != Asset) return RigCorrection.WrongRig;
        if (frame.Session != Session) return RigCorrection.WrongSession;
        if (frame.Tick > Tick) return RigCorrection.Future;
        if (frame.Tick < OldestTick) return RigCorrection.Stale;
        if (frame.Revision == 0 || inputs.Length > InputLimit || !Simulation.Accepts(inputs) ||
            frame.Input != RigInput.Digest(frame.Tick, inputs)) return RigCorrection.Invalid;
        var slot = At(frame.Tick);
        var latest = slot.Pending.Revision != 0 ? slot.Pending : slot.Confirmed;
        if (frame.Revision < latest.Revision) return RigCorrection.Stale;
        if (frame.Revision == latest.Revision)
        {
            if (frame != latest) return RigCorrection.Conflict;
            if (slot.Pending.Revision != 0 && frame.Tick == OldestTick) return RigCorrection.NeedsCheckpoint;
            return RigCorrection.Duplicate;
        }
        if (frame.Previous == slot.Frame.Previous && frame.Input == slot.Frame.Input)
        {
            if (frame.State != slot.Frame.State)
            {
                DivergentTick = frame.Tick;
                return RigCorrection.Diverged;
            }
            slot.Frame = slot.Confirmed = frame;
            slot.Pending = default;
            return RigCorrection.Applied;
        }
        if (frame.Previous != slot.Frame.Previous && frame.Tick == OldestTick) return RigCorrection.NeedsCheckpoint;
        slot.Pending = frame;
        inputs.CopyTo(slot.Incoming);
        slot.IncomingCount = inputs.Length;
        if (frame.Previous != slot.Frame.Previous) return RigCorrection.Queued;
        return Replay(frame.Tick) ? RigCorrection.Applied : RigCorrection.Diverged;
    }

    bool Replay(long first)
    {
        var start = At(first);
        Simulation.Restore(start.Before!);
        State = start.Frame.Previous;
        bool success = true;
        for (long t = first; t <= Tick; t++)
        {
            var slot = At(t);
            if (t != first) Capture(slot);
            ReplayedTicks++;
            if (slot.Pending.Revision != 0 && slot.Pending.Previous == State)
            {
                var expected = slot.Pending;
                slot.Pending = default;
                var incoming = slot.Incoming.AsSpan(0, slot.IncomingCount);
                var result = Simulate(t, expected.Revision, incoming);
                if (result == expected)
                {
                    slot.Assign(incoming);
                    slot.Frame = slot.Confirmed = result;
                    State = result.State;
                    continue;
                }
                DivergentTick = t;
                success = false;
                Simulation.Restore(slot.Before!);
            }
            uint revision = IsAuthority ? slot.Frame.Revision + 1 : slot.Confirmed.Previous == State ? slot.Confirmed.Revision : 0;
            slot.Frame = Simulate(t, revision, slot.Current.AsSpan(0, slot.Count));
            State = slot.Frame.State;
        }
        return success;
    }
}
