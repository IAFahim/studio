using System.Diagnostics;
using Tl;
using Tl.Mathematics;

namespace Py.Timeline.ServerTests;

static class RollbackProof
{
    public static void Run(byte[] library, byte[] scene, int ticks, bool benchmark)
    {
        VerifyCheckpoints(library, scene, ticks);
        Corrections(library, scene);
        LostPredecessor(library, scene);
        UnreliableDelivery(library, scene);
        if (benchmark) Measure(library, scene);
    }

    static void VerifyCheckpoints(byte[] library, byte[] scene, int ticks)
    {
        using var first = new PhysicsRig(library, scene);
        using var second = new PhysicsRig(library, scene);
        using var snapshot = second.Capture();
        var initial = second.StateDigest();
        try
        {
            first.Restore(snapshot);
            throw new InvalidOperationException("Accepted a checkpoint from another host.");
        }
        catch (ArgumentException) { }
        var reference = new ulong[ticks + 1];
        var events = new ulong[ticks + 1];
        reference[0] = first.StateDigest();
        Require(reference[0] == initial, "Mismatched initial rigs.");
        for (int i = 1; i <= ticks; i++)
        {
            first.Step();
            reference[i] = first.StateDigest();
            events[i] = SignalHash(first);
        }
        for (int t = 0; t < ticks;)
        {
            second.Capture(snapshot);
            int end = Math.Min(ticks, t + 7);
            for (int j = t; j < end; j++)
            {
                second.Step();
                if (HasTransitionSignal(second)) end = j + 1;
            }
            second.Restore(snapshot);
            for (int id = 0; id < second.BodyCount; id++)
                Require(second.GetSignals(id).IsEmpty, "Restoring a checkpoint left stale signal output.");
            Require(second.Tick == t && second.StateDigest() == reference[t], $"Checkpoint mismatch at tick {t}.");
            while (t < end)
            {
                second.Step();
                t++;
                Require(second.StateDigest() == reference[t], $"Checkpoint replay mismatch at tick {t}.");
                Require(SignalHash(second) == events[t], $"Signal replay mismatch at tick {t}.");
            }
        }
        Console.WriteLine($"Verified {ticks} ticks after checkpoint restores. Last Py image {snapshot.PhysicsBytes} bytes, Tl image {snapshot.PlaybackBytes} bytes.");
    }

    static bool HasTransitionSignal(PhysicsRig host)
    {
        for (int id = 0; id < host.BodyCount; id++)
            foreach (ref readonly var signal in host.GetSignals(id))
                if (signal.When != PyContactMoment.Stay) return true;
        return false;
    }

    static ulong SignalHash(PhysicsRig host)
    {
        var hash = TlStateHash.Begin();
        for (int id = 0; id < host.BodyCount; id++) FieldProof.Append(ref hash, host.GetSignals(id));
        return hash.Value;
    }

    static RigInput Command(PhysicsRig host)
    {
        if (host.VehicleCount != 0)
        {
            int car = host.BodyCount - 1;
            return new RigInput(car, new DrivingInput { Throttle = 0.8f, Steering = 0.3f }, StartSlot: Math.Min(1, host.StartSlotCount(car)));
        }
        if (host.CharacterCount != 0)
        {
            int id = host.BodyCount - host.CharacterCount;
            return new RigInput(id, new DrivingInput { Move = new float3(0.65f, 0, 0), Jump = true });
        }
        int body = Enumerable.Range(0, host.BodyCount).First(i => host.StartSlotCount(i) > 0);
        return new RigInput(body, StartSlot: host.StartSlotCount(body));
    }

    static void Corrections(byte[] library, byte[] scene)
    {
        using var server = new RigRollback(library, scene, 77, true, 12);
        using var replica = new RigRollback(library, scene, 77, false, 12);
        var packet = new byte[server.MaxPacketBytes];
        var command = Command(server.Simulation);
        var inputs = new[] { command };
        Require(!server.Simulation.Accepts([command, command]) &&
            !server.Simulation.Accepts([new RigInput(-1)]) &&
            !server.Simulation.Accepts([command with { StartSlot = int.MaxValue }]) &&
            !server.Simulation.Accepts([new RigInput(command.Body, new DrivingInput { Throttle = float.NaN })]), "Invalid actor input accepted.");
        for (int i = 0; i < 14; i++)
        {
            server.Advance();
            replica.Advance();
        }
        Require(server.State == replica.State, "Prediction mismatch before corrections.");
        var original = server.Frame(8);
        var predicted = replica.State;
        var accepted = server.Revise(8, inputs);
        Require(accepted.Revision == 2 && accepted.State != original.State, "Revised input did not affect gameplay.");
        server.Revise(10, inputs);
        Require(replica.Apply(accepted with { Session = 12 }, inputs) == RigCorrection.WrongSession, "Wrong session accepted.");
        Require(replica.Apply(accepted with { Asset = default }, inputs) == RigCorrection.WrongRig, "Different rig accepted.");
        Require(replica.Apply(accepted with { Tick = 18 }, inputs) == RigCorrection.Future, "Unexpected future correction.");
        Require(replica.Apply(accepted with { Tick = 9 }, inputs) == RigCorrection.Invalid, "Retimed payload accepted.");
        Require(replica.Apply(accepted, default) == RigCorrection.Invalid, "Missing inputs accepted.");
        Require(replica.Apply(accepted with { State = accepted.State ^ 1 }, inputs) == RigCorrection.Diverged &&
            replica.State == predicted && replica.Simulation.StateDigest() == predicted, "Bad state correction changed live prediction.");
        int size = server.WriteFrame(10, packet);
        Require(replica.Apply(packet.AsSpan(0, size - 1)) == RigCorrection.Invalid, "Truncated packet accepted.");
        packet[size - 2] ^= 1;
        Require(replica.Apply(packet.AsSpan(0, size)) == RigCorrection.Invalid, "Corrupt packet accepted.");
        int queued = 0;
        for (int t = 14; t >= 9; t--)
        {
            int n = server.WriteFrame(t, packet);
            var result = replica.Apply(packet.AsSpan(0, n));
            Require(result is RigCorrection.Queued or RigCorrection.Applied, $"Unexpected frame {t} result {result}.");
            if (result == RigCorrection.Queued) queued++;
            Require(replica.Apply(packet.AsSpan(0, n)) == RigCorrection.Duplicate, $"Duplicate {t} accepted.");
        }
        Require(queued > 0, "No out-of-order corrections exercised.");
        size = server.WriteFrame(8, packet);
        Require(replica.Apply(packet.AsSpan(0, size)) == RigCorrection.Applied, "Late correction failed.");
        Require(replica.Apply(accepted, inputs) == RigCorrection.Duplicate, "Duplicate correction accepted.");
        Require(replica.Apply(accepted with { State = 0 }, inputs) == RigCorrection.Conflict, "Conflicting revision accepted.");
        Require(replica.Apply(original, default) == RigCorrection.Stale, "Stale revision accepted.");
        Require(replica.State == server.State && replica.Simulation.StateDigest() == server.Simulation.StateDigest(), "Late replay failed to converge.");
        for (int t = 8; t <= 14; t++) Require(replica.Frame(t) == server.Frame(t), $"Authoritative frame {t} did not match.");
        for (int t = 0; t < 48; t++)
        {
            server.Advance();
            replica.Advance();
            Require(replica.State == server.State, "Prediction mismatch after history wrapped.");
        }
        Require(replica.Apply(accepted, inputs) == RigCorrection.Stale && replica.OldestTick == replica.Tick - 11, "Expired input reentered the ring.");
        Require(replica.ExpiredCorrections == 0, "Corrections were left queued after replay.");
        Console.WriteLine($"Late input corrected a 12-tick ring. Reordered frames {queued}, packet {size} bytes, expired and duplicate updates rejected.");
    }

    static void LostPredecessor(byte[] library, byte[] scene)
    {
        using var server = new RigRollback(library, scene, 77, true, 2);
        using var queued = new RigRollback(library, scene, 77, false, 2);
        using var delayed = new RigRollback(library, scene, 77, false, 2);
        using var timely = new RigRollback(library, scene, 77, false, 2);
        for (int i = 0; i < 2; i++)
        {
            server.Advance();
            queued.Advance();
            delayed.Advance();
            timely.Advance();
        }
        var old = server.Frame(2);
        var inputs = new[] { Command(server.Simulation) };
        var first = server.Revise(1, inputs);
        var second = server.Frame(2);
        var packet = new byte[server.MaxPacketBytes];
        int size = server.WriteFrame(2, packet);
        var next = packet.AsSpan(0, size);
        Require(queued.Apply(next) == RigCorrection.Queued && queued.Apply(next) == RigCorrection.Duplicate, "Expected pending duplicate.");
        Require(timely.Apply(next) == RigCorrection.Queued && timely.Apply(first, inputs) == RigCorrection.Applied &&
            timely.State == server.State, "In-window replay failed.");
        server.Advance();
        queued.Advance();
        delayed.Advance();
        timely.Advance();
        Require(queued.Apply(first, inputs) == RigCorrection.Stale, "Tick one survived eviction.");
        var retry = queued.Apply(next);
        var delayedPrediction = delayed.State;
        var late = delayed.Apply(next);
        Console.WriteLine($"Queued retry {retry}, first late delivery {late}, expired {queued.ExpiredCorrections}, divergent {queued.State != server.State}.");
        Require(queued.State != server.State && queued.ExpiredCorrections == 1, "Missing predecessor went unnoticed on advance.");
        Require(retry == RigCorrection.NeedsCheckpoint && late == RigCorrection.NeedsCheckpoint, "Expected checkpoint request.");
        Require(queued.Apply(old, default) == RigCorrection.Stale && queued.Apply(second with { State = 0 }, default) == RigCorrection.Conflict,
            "Lost revision ordering at the history boundary.");
        var lateOlder = delayed.Apply(old, default);
        var lateConflict = delayed.Apply(second with { State = second.State ^ 1 }, default);
        var lateRetry = delayed.Apply(next);
        Require(lateOlder == RigCorrection.Stale && lateConflict == RigCorrection.Conflict && lateRetry == RigCorrection.NeedsCheckpoint,
            $"Lost first-late revision ordering at oldest tick: older {lateOlder}, conflict {lateConflict}, retry {lateRetry}.");
        Require(delayed.State == delayedPrediction && delayed.Simulation.StateDigest() == delayedPrediction && delayed.ReplayedTicks == 0,
            "Checkpoint requests changed the live prediction.");
        Require(timely.Apply(next) == RigCorrection.Duplicate && timely.Apply(old, default) == RigCorrection.Stale &&
            timely.State == server.State && timely.ExpiredCorrections == 0, "Confirmed history requested recovery.");
        queued.Advance();
        Require(queued.ExpiredCorrections == 1, "Counted the same loss twice.");
    }

    static unsafe void UnreliableDelivery(byte[] library, byte[] scene)
    {
        using var server = new RigRollback(library, scene, 103, true);
        using var replica = new RigRollback(library, scene, 103, false);
        var packet = new byte[server.MaxPacketBytes];
        var inputs = new[] { Command(server.Simulation) };
        var settings = NetLinkSettings.Lossless(2, packet.Length, 64);
        settings.Jitter = 5;
        settings.Loss = 0.15f;
        var link = NetLink.Create(settings);
        try
        {
            int duplicates = 0;
            fixed (byte* bytes = packet)
            {
                for (int tick = 1; tick <= 134; tick++)
                {
                    if (tick <= 120)
                    {
                        server.Advance(tick % 11 == 0 ? inputs : default);
                        replica.Advance();
                        if (tick % 24 == 0) server.Revise(tick - 2, inputs);
                    }
                    if (tick <= 126)
                    {
                        for (long t = server.Tick; t >= Math.Max(1, server.Tick - 5); t--)
                            link.Send(tick, bytes, server.WriteFrame(t, packet));
                    }
                    int size;
                    while ((size = link.Receive(tick, bytes, packet.Length)) > 0)
                    {
                        var status = replica.Apply(packet.AsSpan(0, size));
                        if (status == RigCorrection.Duplicate) duplicates++;
                        if (status is not (RigCorrection.Applied or RigCorrection.Queued or RigCorrection.Duplicate or RigCorrection.Stale))
                            throw new InvalidOperationException($"Unexpected network result {status} at tick {tick}.");
                    }
                }
            }
            Require(link.InFlight == 0 && link.Sent == link.Lost + link.Delivered && link.Lost > 0 && duplicates > 0, "NetLink did not exercise packet loss and duplication.");
            Require(replica.State == server.State && replica.ReplayedTicks > 0 && replica.ExpiredCorrections == 0, "Unreliable delivery failed to converge.");
            Console.WriteLine($"NetLink delivered {link.Delivered}/{link.Sent}, lost {link.Lost}, duplicates {duplicates}, replayed {replica.ReplayedTicks} ticks and converged.");
        }
        finally
        {
            link.Dispose();
        }
    }

    static void Measure(byte[] library, byte[] scene)
    {
        const int batches = 7, ticks = 256;
        using var server = new RigRollback(library, scene, 99, true, 16);
        using var replica = new RigRollback(library, scene, 99, false, 16);
        var inputs = new[] { Command(server.Simulation) };
        var buffer = new byte[server.MaxPacketBytes];
        var samples = new double[batches];
        Batch();
        for (int i = 0; i < batches; i++)
        {
            long start = Stopwatch.GetTimestamp();
            Batch();
            samples[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds / ticks;
        }
        Array.Sort(samples);
        var allocation = Benchmark.Allocations(Batch);
        var sizes = replica.ImageBytes();
        Require(replica.Count == replica.Capacity && server.Count == server.Capacity, "History grew beyond capacity.");
        Console.WriteLine($"Two hosts, four-tick correction every eight ticks, median {samples[batches / 2]:F2} us per shared tick across {batches} x {ticks} ticks.");
        Console.WriteLine($"Separate {ticks} ticks allocated {allocation.Managed} managed and {allocation.Native} Py native bytes. Replica {replica.Count} retained Py / Tl images contain {sizes.Physics} / {sizes.Playback} bytes.");

        void Batch()
        {
            for (int i = 0; i < ticks; i++)
            {
                server.Advance((i & 7) == 4 ? inputs : default);
                replica.Advance();
                if ((i & 7) != 7) continue;
                int size = server.WriteFrame(server.Tick - 3, buffer);
                if (replica.Apply(buffer.AsSpan(0, size)) != RigCorrection.Applied || server.State != replica.State)
                    throw new InvalidOperationException($"Correction failed at tick {server.Tick}.");
            }
        }
    }

    static void Require(bool result, string message)
    {
        if (!result) throw new InvalidOperationException(message);
    }
}
