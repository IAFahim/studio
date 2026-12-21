using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Py.Character;
using Tl.Mathematics;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Py.Timeline.ServerTests;

static partial class FourClientProof
{
    public static void RunUdp(byte[] library, byte[] scene)
    {
        using var reference = new PhysicsRig(library, scene);
        int first = FirstActor(reference);
        using var authority = new UdpPeer(library, scene, true);
        var clients = new UdpPeer[Clients];
        try
        {
            for (int i = 0; i < Clients; i++) clients[i] = new UdpPeer(library, scene, false);
            ExchangeInputs(reference, first, authority, clients);
        }
        finally
        {
            foreach (var client in clients) client?.Dispose();
        }
    }

    static void ExchangeInputs(PhysicsRig reference, int first, UdpPeer authority, UdpPeer[] clients)
    {
        var server = authority.Rig;
        var packet = new byte[server.MaxPacketBytes];
        var old = new byte[server.MaxPacketBytes];
        var predicted = new RigInput[Clients];
        var received = new RigInput[Clients];
        var late = default(RigInput);
        int delayed = -1, queued = 0, corrections = 0;
        long start = Stopwatch.GetTimestamp();
        for (int tick = 1; tick <= Ticks; tick++)
        {
            if (Stopwatch.GetElapsedTime(start).TotalSeconds > 60)
                throw new TimeoutException($"UDP loopback exceeded 60 seconds at tick {tick}.");
            for (int i = 0; i < Clients; i++)
            {
                predicted[i] = Command(tick, i, first + i);
                clients[i].Rig.Advance(predicted.AsSpan(i, 1));
                if ((tick + 2) % ReviseInterval == 0 && i == corrections % Clients)
                {
                    delayed = i;
                    late = predicted[i];
                    received[i] = new RigInput(first + i);
                }
                else received[i] = clients[i].SendInput(authority, tick, first + i, predicted[i]);
            }
            reference.Step(predicted);
            server.Advance(received);
            int size = server.WriteFrame(tick, packet);
            foreach (var peer in clients)
                if (authority.SendFrame(peer, packet.AsSpan(0, size)) != RigCorrection.Applied)
                    throw new InvalidOperationException($"UDP prediction failed at tick {tick}.");

            if (tick % ReviseInterval == 0)
            {
                int revised = tick - 2;
                int staleSize = server.WriteFrame(revised, old);
                server.Inputs(revised).CopyTo(received);
                received[delayed] = clients[delayed].SendInput(authority, revised, first + delayed, late);
                if (server.Revise(revised, received).Revision != 2)
                    throw new InvalidOperationException($"Late UDP input did not revise tick {revised}.");
                for (int t = tick; t >= revised; t--)
                {
                    size = server.WriteFrame(t, packet);
                    foreach (var peer in clients)
                    {
                        var result = authority.SendFrame(peer, packet.AsSpan(0, size));
                        if (result == RigCorrection.Queued) queued++;
                        else if (result != RigCorrection.Applied)
                            throw new InvalidOperationException($"UDP correction returned {result} at tick {t}.");
                    }
                }
                foreach (var peer in clients)
                {
                    if (authority.SendFrame(peer, old.AsSpan(0, staleSize)) != RigCorrection.Stale)
                        throw new InvalidOperationException($"Accepted stale UDP frame at tick {revised}.");
                    for (int t = revised; t <= tick; t++)
                        if (peer.Rig.Frame(t) != server.Frame(t))
                            throw new InvalidOperationException($"UDP replay differs at revised tick {t}.");
                }
                corrections++;
                delayed = -1;
            }

            if (delayed < 0 && reference.StateDigest() != server.State)
                throw new InvalidOperationException($"UDP authority differs from the complete input replay at tick {tick}.");
            foreach (var peer in clients)
                if (peer.Rig.State != server.State || peer.Rig.Frame(tick) != server.Frame(tick))
                    throw new InvalidOperationException($"UDP replica diverged at tick {tick}.");
        }
        var elapsed = Stopwatch.GetElapsedTime(start);
        if (delayed >= 0 || queued != 2 * Clients * corrections || corrections != Ticks / ReviseInterval ||
            server.ReplayedTicks != 3 * corrections || reference.StateDigest() != server.Simulation.StateDigest())
            throw new InvalidOperationException("UDP loopback did not exercise out-of-order corrections.");
        for (int i = 0; i < Clients; i++) VerifyReplica(i, clients[i].Rig, server);
        long packets = authority.Sent + clients.Sum(p => p.Sent);
        long bytes = authority.Bytes + clients.Sum(p => p.Bytes);
        if (packets != Clients * (2 * Ticks + 4 * corrections))
            throw new InvalidOperationException("Incomplete UDP exchange.");
        Console.WriteLine($"UDP loopback converged after {Ticks} ticks at {server.State:X16}. " +
            $"{Clients} clients, {corrections} revisions, {queued} queued, {packets} datagrams, {bytes} payload bytes.");
        Console.WriteLine($"UDP simulation, replay and I/O took {elapsed.TotalMilliseconds:F2} ms.");
    }

    sealed class UdpPeer : IDisposable
    {
        public readonly RigRollback Rig;
        public long Sent, Bytes;
        readonly Socket socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        readonly SocketAddress address;
        readonly SocketAddress sender = new(AddressFamily.InterNetwork);
        readonly byte[] receive;

        public UdpPeer(byte[] library, byte[] scene, bool authority)
        {
            try
            {
                socket.ReceiveTimeout = socket.SendTimeout = 2000;
                socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
                address = socket.LocalEndPoint!.Serialize();
                Rig = new RigRollback(library, scene, Session, authority, History, Clients);
                receive = new byte[Rig.MaxPacketBytes + 1];
            }
            catch
            {
                socket.Dispose();
                Rig?.Dispose();
                throw;
            }
        }

        ReadOnlySpan<byte> Transfer(UdpPeer target, ReadOnlySpan<byte> packet)
        {
            int sent = socket.SendTo(packet, SocketFlags.None, target.address);
            int size = target.socket.ReceiveFrom(target.receive, SocketFlags.None, target.sender);
            if (sent != packet.Length || size != sent || !address.Equals(target.sender))
                throw new InvalidOperationException("Unexpected UDP sender or datagram length.");
            Sent++;
            Bytes += sent;
            return target.receive.AsSpan(0, size);
        }

        public RigInput SendInput(UdpPeer server, int tick, int actor, RigInput input)
        {
            Span<byte> request = stackalloc byte[32];
            WriteUInt64LittleEndian(request, Rig.Session);
            WriteInt32LittleEndian(request[8..], tick);
            WriteUInt16LittleEndian(request[12..], checked((ushort)input.Body));
            request[14] = input.Driving.Jump ? (byte)1 : (byte)0;
            request[15] = (byte)input.Ability.Held;
            WriteSingleLittleEndian(request[16..], input.Driving.Move.z);
            WriteSingleLittleEndian(request[20..], input.Driving.Steering);
            WriteSingleLittleEndian(request[24..], input.Driving.Throttle);
            WriteSingleLittleEndian(request[28..], input.Driving.Brake);
            var data = Transfer(server, request);
            if (ReadUInt64LittleEndian(data) != server.Rig.Session || ReadInt32LittleEndian(data[8..]) != tick ||
                ReadUInt16LittleEndian(data[12..]) != actor || data[14] > 1)
                throw new InvalidOperationException($"Unexpected UDP input for actor {actor} at tick {tick}.");
            return new RigInput(actor, new DrivingInput
            {
                Jump = data[14] != 0,
                Move = new float3(0, 0, ReadSingleLittleEndian(data[16..])),
                Steering = ReadSingleLittleEndian(data[20..]),
                Throttle = ReadSingleLittleEndian(data[24..]),
                Brake = ReadSingleLittleEndian(data[28..])
            }, new AbilityInput { Held = (PlatformerButtons)data[15] });
        }

        public RigCorrection SendFrame(UdpPeer client, ReadOnlySpan<byte> packet) =>
            client.Rig.Apply(Transfer(client, packet));

        public void Dispose()
        {
            socket.Dispose();
            Rig.Dispose();
        }
    }
}
