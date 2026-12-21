using Py.Character;
using Tl.Mathematics;

namespace Py.Timeline.ServerTests;

static partial class FourClientProof
{
    const int Clients = 4, Ticks = 480, Window = 10, History = 32;
    const int Latency = 2, Jitter = 6, ReviseInterval = 43;
    const ulong Session = 10301;

    static int FirstActor(PhysicsRig rig)
    {
        string[] actors = ["Left", "Right", "Waiting", "Moving"];
        int first = rig.BodyCount - Clients;
        if (rig.CharacterCount != 2 || rig.VehicleCount != 2 || actors.Where((name, i) => name != rig.Name(first + i)).Any())
            throw new ArgumentException("Use the exported Mixed fixture for the four-client tests.");
        return first;
    }

    public static void Run(byte[] library, byte[] scene)
    {
        using var server = new RigRollback(library, scene, Session, true, History, Clients);
        int first = FirstActor(server.Simulation);
        var replicas = new Replica[Clients];
        var packet = new byte[server.MaxPacketBytes];
        var inputs = new RigInput[Clients];
        try
        {
            for (int i = 0; i < Clients; i++)
                replicas[i] = new Replica(i, library, scene, packet.Length);
            for (int tick = 1; tick <= Ticks + Window + Latency + Jitter; tick++)
            {
                if (tick <= Ticks)
                {
                    for (int i = 0; i < Clients; i++)
                    {
                        inputs[i] = Command(tick, i, first + i);
                        replicas[i].Client.Advance(inputs.AsSpan(i, 1));
                    }
                    server.Advance(inputs);
                    if (tick % ReviseInterval == 0) server.Revise(tick - 2, default);
                }
                foreach (var peer in replicas) peer.Exchange(server, tick, packet);
            }
            if (server.ReplayedTicks != Ticks / ReviseInterval * 3 || replicas.Sum(p => p.Stale) == 0)
                throw new InvalidOperationException("The test did not exercise late authoritative revisions.");
            foreach (var peer in replicas) peer.Verify(server);
            Console.WriteLine($"Four clients converged after {Ticks} ticks at {server.State:X16}. " +
                $"Lost {replicas.Sum(p => p.Link.Lost)}/{replicas.Sum(p => p.Link.Sent)}, " +
                $"queued {replicas.Sum(p => p.Queued)}, duplicates {replicas.Sum(p => p.Duplicates)}, " +
                $"stale {replicas.Sum(p => p.Stale)}, replayed {replicas.Sum(p => p.Client.ReplayedTicks)} ticks.");
        }
        finally
        {
            foreach (var peer in replicas) peer?.Dispose();
        }
    }

    static RigInput Command(int tick, int client, int body)
    {
        if (client >= 2)
            return new RigInput(body, new DrivingInput
            {
                Steering = client == 2 ? -0.2f : 0.2f,
                Throttle = tick % 110 < 45 ? 0.8f : 0,
                Brake = tick % 110 > 52 ? 0.5f : 0
            });
        int phase = (tick + 22 * client) % 64;
        var move = new float3(0, 0, (Math.Abs(phase - 32) - 16) / 32f);
        return new RigInput(body, new DrivingInput { Move = move, Jump = tick % 86 == 0 },
            new AbilityInput { Held = tick % 60 < 37 ? PlatformerButtons.Crouch : default });
    }

    static void VerifyReplica(int id, RigRollback replica, RigRollback server)
    {
        if (replica.ExpiredCorrections != 0 || replica.Count != History || replica.State != server.State ||
            replica.Simulation.StateDigest() != server.Simulation.StateDigest())
            throw new InvalidOperationException($"Client {id} failed to converge.");
        for (long tick = server.OldestTick; tick <= server.Tick; tick++)
            if (replica.Frame(tick) != server.Frame(tick))
                throw new InvalidOperationException($"Client {id} disagrees with authority at tick {tick}.");
    }

    sealed class Replica : IDisposable
    {
        public readonly RigRollback Client;
        public NetLink Link;
        public int Queued, Duplicates, Stale;
        readonly int id;

        public Replica(int id, byte[] library, byte[] scene, int size)
        {
            this.id = id;
            Client = new RigRollback(library, scene, Session, false, History, Clients);
            var settings = NetLinkSettings.Lossless(Latency, size, 128);
            settings.Jitter = Jitter;
            settings.Loss = 0.15f;
            settings.Seed += (uint)(id * 34 + 1);
            try
            {
                Link = NetLink.Create(settings);
            }
            catch
            {
                Client.Dispose();
                throw;
            }
        }

        public unsafe void Exchange(RigRollback server, int tick, byte[] packet)
        {
            fixed (byte* bytes = packet)
            {
                if (tick <= Ticks + Window)
                    for (long t = server.Tick; t >= Math.Max(1, server.Tick - Window + 1); t--)
                        Link.Send(tick, bytes, server.WriteFrame(t, packet));
                int size;
                while ((size = Link.Receive(tick, bytes, packet.Length)) > 0)
                {
                    var status = Client.Apply(packet.AsSpan(0, size));
                    switch (status)
                    {
                        case RigCorrection.Applied: break;
                        case RigCorrection.Queued: Queued++; break;
                        case RigCorrection.Duplicate: Duplicates++; break;
                        case RigCorrection.Stale: Stale++; break;
                        default: throw new InvalidOperationException($"Client {id} returned {status} at network tick {tick}.");
                    }
                }
            }
        }

        public void Verify(RigRollback server)
        {
            if (Link.InFlight != 0 || Link.Dropped != 0 || Link.Sent != Link.Lost + Link.Delivered ||
                Link.Lost == 0 || Duplicates == 0 || Queued == 0 || Client.ReplayedTicks == 0)
                throw new InvalidOperationException($"Client {id} did not complete the unreliable delivery test.");
            VerifyReplica(id, Client, server);
        }

        public void Dispose()
        {
            Link.Dispose();
            Client.Dispose();
        }
    }
}
