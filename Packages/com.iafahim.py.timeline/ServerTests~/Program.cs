using System.Buffers.Binary;
using System.Globalization;
using Py.Character;
using Py.Vehicles;
using Tl;

namespace Py.Timeline.ServerTests;

static class Program
{
    readonly record struct Frame(ulong Commands, ulong Physics, ulong Controller = 0);

    static int Main(string[] args)
    {
        try
        {
            if (args.Length is 2 or 3 && args[0] == "--scene-json")
            {
                SceneRecordingProof.Read(args[1], args.Length == 3 ? args[2] : null);
                return 0;
            }
            if (args is ["--gameobject-proof"])
            {
                PlaybackProof.Run();
                return 0;
            }
            if (args is ["--json", var directory])
            {
                JsonProof.Run(directory);
                return 0;
            }
            if (args is ["--json-proof"])
            {
                JsonProof.Verify();
                return 0;
            }

            string? library = null, rig = null, pose = null, trace = null, expect = null;
            string? timeline = null;
            int? requestedTicks = null;
            string mode = "--rig";
            bool benchmark = false, rollback = false, fourClients = false, udpLoopback = false;
            for (int i = 0; i < args.Length; i++)
            {
                string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"Missing value after {args[i]}.");
                switch (args[i])
                {
                    case "--library": library = Path.GetFullPath(Next()); break;
                    case "--character":
                    case "--drive":
                    case "--runner":
                    case "--field":
                    case "--hinge":
                    case "--relay":
                    case "--rig":
                        if (rig != null) throw new ArgumentException("Choose a single .pyrig file.");
                        mode = args[i];
                        rig = Path.GetFullPath(Next());
                        break;
                    case "--pose": pose = Path.GetFullPath(Next()); break;
                    case "--timeline": timeline = Next(); break;
                    case "--ticks": requestedTicks = int.Parse(Next(), CultureInfo.InvariantCulture); break;
                    case "--trace": trace = Path.GetFullPath(Next()); break;
                    case "--expect": expect = Path.GetFullPath(Next()); break;
                    case "--rollback": rollback = true; break;
                    case "--four-clients": fourClients = true; break;
                    case "--udp-loopback": udpLoopback = true; break;
                    case "--benchmark": benchmark = true; break;
                    default: throw new ArgumentException($"Unknown option {args[i]}.");
                }
            }
            int ticks = requestedTicks ?? (mode == "--relay" ? RelayProof.Ticks : mode == "--drive" ? 240 : 120);
            if (mode == "--relay" && ticks != RelayProof.Ticks) throw new ArgumentException("The Relay test requires 300 ticks.");
            if (mode is "--hinge" or "--runner" or "--field" && ticks != 120) throw new ArgumentException("This fixture requires 120 ticks.");
            if (mode != "--rig") expect ??= Path.ChangeExtension(rig, ".csv");
            string? controllers = mode is "--runner" or "--drive" or "--character" ? Path.ChangeExtension(rig, ".controller.csv") : null;
            string? signals = mode == "--field" ? Path.ChangeExtension(rig, ".signals.csv") : null;
            if (rig != null) library ??= Path.ChangeExtension(rig, ".tlib");
            if (ticks < (library == null ? 12 : 1)) throw new ArgumentException("Choose at least one tick, or 12 for the built-in fixture.");
            if (trace != null && (trace == expect || trace == library || trace == pose || trace == rig || trace == controllers || trace == signals))
                throw new ArgumentException("Use a separate trace path.");
            if (fourClients && (rig == null || mode != "--rig")) throw new ArgumentException("Use --four-clients with --rig Mixed.pyrig.");
            if (udpLoopback && (rig == null || mode != "--rig")) throw new ArgumentException("Use --udp-loopback with --rig Mixed.pyrig.");
            if (rollback && rig == null) throw new ArgumentException("Choose a scene rig to verify rollback.");
            if (benchmark && library != null && rig == null) throw new ArgumentException("Use --benchmark with --rig or with the built-in fixture.");
            if (pose != null && library == null) throw new ArgumentException("Use --pose together with --library.");
            if (rig != null && (pose != null || timeline != null))
                throw new ArgumentException("A rig already supplies the actor poses and timeline starts.");
            var rotation = pose == null ? Q.Identity : ReadRotation(pose);
            var bytes = library == null ? Fixture.Bake() : File.ReadAllBytes(library);
            var frames = new Frame[ticks];
            long initial = PyMemory.Live;
            long active;
            var scene = rig == null ? null : File.ReadAllBytes(rig);
            if (scene != null)
            {
                active = RunRig(bytes, scene, frames, false, mode);
                RunRig(bytes, scene, frames, true, mode);
                if (rollback) RollbackProof.Run(bytes, scene, frames.Length, benchmark);
                if (fourClients) FourClientProof.Run(bytes, scene);
                if (udpLoopback) FourClientProof.RunUdp(bytes, scene);
            }
            else
            {
                active = Run(bytes, timeline ?? "1", rotation, library == null, frames, false);
                Run(bytes, timeline ?? "1", rotation, library == null, frames, true);
            }
            if (PyMemory.Live != initial) throw new InvalidOperationException("Py native allocation count did not return to baseline.");
            if (trace != null) Save(trace, frames);
            if (expect != null) Compare(expect, frames);
            if (controllers != null) Compare(controllers, frames, "controller");
            if (signals != null) Compare(signals, frames, "signal");
            Console.WriteLine($"Verified {ticks} ticks twice, {active} active ticks, final digest {frames[^1].Physics:X16}.");
            if (benchmark && scene != null) Benchmark.MeasureRig(bytes, scene, ticks, frames[^1].Physics);
            else if (benchmark) Benchmark.Measure();
            if (PyMemory.Live != initial) throw new InvalidOperationException("The allocation benchmark leaked native Py memory.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    static long RunRig(byte[] bytes, byte[] scene, Frame[] frames, bool replay, string mode)
    {
        using var host = new PhysicsRig(bytes, scene);
        if (mode == "--character" && host.CharacterCount != 1) throw new ArgumentException("The character trace requires one profiled character.");
        if (mode == "--drive" && host.VehicleCount != 1) throw new ArgumentException("The drive trace requires one vehicle.");
        var field = mode == "--field" ? new FieldProof(host) : null;
        var proof = !replay && mode == "--relay" ? new RelayProof(host) : null;
        int rider = mode == "--runner" ? Enumerable.Range(0, host.BodyCount).Single(i => host.Name(i) == "Rider") : -1;
        int hero = mode == "--runner" ? Enumerable.Range(0, host.BodyCount).Single(i => host.Name(i) == "Runner") : -1;
        for (int i = 0; i < frames.Length; i++)
        {
            host.Step();
            proof?.Observe(host);
            if (mode == "--hinge") VerifyHinge(host, i);
            var commands = TlStateHash.Begin();
            commands.Column(host.ContactStarts);
            for (int j = 0; j < host.JointCount; j++) commands.Column(host.GetJoint(j));
            ulong controller = mode switch
            {
                "--field" => field!.Observe(host),
                "--runner" => VerifyRunner(host, rider, hero, i),
                "--character" => CharacterDigest(host, -1, host.BodyCount - host.VehicleCount - 1),
                _ => 0
            };
            for (int id = host.BodyCount - host.VehicleCount; id < host.BodyCount; id++)
            {
                ulong value = DriveDigest(host, id);
                if (mode == "--drive") controller = value;
                commands.Lane(value);
            }
            var frame = new Frame(commands.Value, host.Digest(), controller);
            if (replay && frames[i] != frame)
                throw new InvalidOperationException($"Rig replay diverged at completed tick {i + 1}. Expected {frames[i]}, got {frame}.");
            frames[i] = frame;
        }
        proof?.Verify(host);
        if (!replay) Console.WriteLine($"Bodies {host.BodyCount}, characters {host.CharacterCount}, vehicles {host.VehicleCount}, joints {host.JointCount}, rate {host.TickRate} Hz, contact starts {host.ContactStarts}.");
        return host.ActiveTicks;
    }

    static ulong DriveDigest(PhysicsRig host, int id)
    {
        var hash = VehicleDigest.Mix(VehicleDigest.Start, host.GetVehicle(id));
        var wheels = host.GetWheels(id);
        var contacts = host.GetWheelContacts(id);
        for (int i = 0; i < wheels.Length; i++)
        {
            hash = VehicleDigest.Mix(hash, wheels[i]);
            hash = VehicleDigest.Mix(hash, contacts[i].MotorTorque);
            hash = VehicleDigest.Mix(hash, contacts[i].BrakeTorque);
        }
        var telemetry = host.GetTelemetry(id);
        hash = VehicleDigest.Mix(hash, telemetry.ThrottlePosition);
        hash = VehicleDigest.Mix(hash, telemetry.BrakePosition);
        hash = VehicleDigest.Mix(hash, telemetry.RelativeForwardSpeed);
        return VehicleDigest.Finish(hash);
    }

    static ulong VerifyRunner(PhysicsRig host, int rider, int hero, int frame)
    {
        var basic = host.GetCharacter(rider);
        var active = host.GetCharacter(hero);
        var profile = host.GetPlatformer(hero);
        if (host.CharacterCount != 2 || host.TickRate != 60 ||
            (frame == 15 && !(basic.Pose.pos.y > 0.3f && active.Pose.pos.y > 0.3f)) ||
            (frame == 25 && !(active.Velocity.z + basic.Velocity.z > 2)) || (frame == 26 && !(active.Velocity.y > 5)) ||
            (frame == 38 && profile.Mode != PlatformerMode.Dash) ||
            (frame == 95 && !profile.Crouched) || (frame == 110 && profile.Crouched))
            throw new InvalidOperationException($"Unexpected character control at frame {frame}, velocity {active.Velocity}, mode {profile.Mode}.");
        return CharacterDigest(host, rider, hero);
    }

    static ulong CharacterDigest(PhysicsRig host, int rider, int hero)
    {
        var hash = TlStateHash.Begin();
        if (rider >= 0) Append(ref hash, host.GetCharacter(rider));
        Append(ref hash, host.GetCharacter(hero));
        hash.Column(host.GetPlatformer(hero));
        return hash.Value;

        static void Append(ref TlStateHash hash, in CharacterState state)
        {
            hash.Column(state.Velocity);
            hash.Column(state.GroundHit.Normal);
            hash.Int(state.IsGrounded ? 1 : 0);
        }
    }

    static void VerifyHinge(PhysicsRig host, int t)
    {
        if (host.JointCount != 2 || host.GetJoint(1).Type != JointType.Distance)
            throw new InvalidOperationException("Expected a hinge followed by the safety rope.");
        var joint = host.GetJoint(0);
        if (joint.Type != JointType.Hinge || joint.EnableMotor != (t < 16 ? 1 : 0)
            || joint.EnableLimit != (t < 12 ? 1 : 0) || joint.EnableDrive != (t is >= 20 and < 40 ? 1 : 0)
            || joint.Enabled != (t is 42 or 43 ? 0 : 1))
            throw new InvalidOperationException($"Unexpected hinge control at frame {t}.");
        if (t == 15 && !(MathF.Abs(host.Body(joint.BodyB).Pose.pos.x - 8) > 0.1f))
            throw new InvalidOperationException("The held motor did not move the pendulum.");
    }

    static Q ReadRotation(string path)
    {
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length != 16) throw new InvalidDataException("Expected a 16-byte XYZW orientation.");
        float Read(int offset) => BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(offset));
        var q = new Q(Read(0), Read(4), Read(8), Read(12));
        float norm = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
        if (!float.IsFinite(norm) || MathF.Abs(norm - 1f) > 0.0001f)
            throw new InvalidDataException("Expected a finite unit quaternion.");
        return q;
    }

    static int Run(byte[] bytes, string timeline, Q rotation, bool fixture, Frame[] frames, bool replay)
    {
        using var library = new TimelineWorld(bytes);
        if (BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(24)) != 60)
            throw new InvalidDataException("This host expects a 60 Hz .tlib.");
        using var players = new PlaybackTable(fixture ? 2 : 1);
        using var kinds = new KindStore(library, players);
        if (!ushort.TryParse(timeline, NumberStyles.None, CultureInfo.InvariantCulture, out ushort id))
            id = library.Find(timeline);
        using var host = new Simulation(library, players, kinds, id, rotation, fixture);
        for (int i = 0; i < frames.Length; i++)
        {
            var frame = new Frame(host.Step(true), host.Digest);
            if (replay && frames[i] != frame)
                throw new InvalidOperationException($"Replay diverged at completed tick {i + 1}. Expected {frames[i]}, got {frame}.");
            frames[i] = frame;
        }
        if (host.ActiveTicks == 0) throw new InvalidOperationException("The selected timeline supplied no Py commands during the test.");
        return host.ActiveTicks;
    }

    static void Save(string path, Frame[] frames)
    {
        using var output = new StreamWriter(path);
        output.WriteLine("tick,digest");
        for (int i = 0; i < frames.Length; i++)
            output.WriteLine($"{i + 1},{frames[i].Physics:X16}");
    }

    static void Compare(string path, Frame[] frames, string column = "physics")
    {
        using var input = new StreamReader(path);
        if (input.ReadLine() != "tick,digest") throw new InvalidDataException("Expected a tick,digest CSV header.");
        for (int i = 0; i < frames.Length; i++)
        {
            var row = input.ReadLine()?.Split(',');
            if (row is not { Length: 2 } || row[0] != (i + 1).ToString(CultureInfo.InvariantCulture)
                || row[1].Length != 16 || !ulong.TryParse(row[1], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ulong expected))
                throw new InvalidDataException($"Invalid or missing trace row for completed tick {i + 1}.");
            ulong actual = column == "physics" ? frames[i].Physics : frames[i].Controller;
            if (actual != expected)
                throw new InvalidDataException($"Digest mismatch in {path} at completed tick {i + 1}. Expected {expected:X16}, got {actual:X16}.");
        }
        if (input.ReadLine() != null) throw new InvalidDataException($"Expected {frames.Length} completed ticks. The trace contains additional rows.");
        Console.WriteLine($"Matched {frames.Length} {column} digests in {path}.");
    }
}
