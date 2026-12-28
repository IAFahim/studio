using System.Text.Json;
using Py.Character;
using Py.Vehicles;
using Tl;
using Tl.Mathematics;
using static Py.Timeline.PhysicsRecording;

namespace Py.Timeline.ServerTests;

static class SceneRecordingProof
{
    public static void Read(string path, string? digestFile = null)
    {
        string file = Directory.Exists(path) ? Path.Combine(path, "py.scene.json") : path;
        var recording = PhysicsRecording.Read(File.ReadAllText(file));
        var expected = new ulong[recording.Duration];
        long baseline = PyMemory.Live;
        if (digestFile == null)
            recording.Replay((tick, world) => expected[tick] = world.Digest);
        else
        {
            var rows = File.ReadAllLines(digestFile);
            if (rows.Length != expected.Length)
                throw new InvalidDataException($"Expected {expected.Length} live digests, found {rows.Length}.");
            for (int tick = 0; tick < rows.Length; tick++)
                if (rows[tick].Length != 16 || !ulong.TryParse(rows[tick], System.Globalization.NumberStyles.AllowHexSpecifier,
                    System.Globalization.CultureInfo.InvariantCulture, out expected[tick]))
                    throw new InvalidDataException($"Use 16 hex digits at tick {tick}.");
        }
        Compare(recording, expected);
        if (baseline != PyMemory.Live) throw new InvalidDataException("Py scene still owns native buffers.");
        Console.WriteLine($"Actors: {string.Join(", ", recording.Keys)}, {recording.Rate} Hz, {expected.Length} matching ticks, digest {expected[^1]:x16}");
    }

    static void Compare(PhysicsRecording recording, ulong[] expected)
    {
        recording.Replay((tick, world) =>
        {
            if (world.Digest != expected[tick])
                throw new InvalidDataException($"Py scene changed at tick {tick}. Expected {expected[tick]:x16}, got {world.Digest:x16}.");
        });
    }

    public static void Check()
    {
        var settings = Settings();
        var surface = Material.Default;
        surface.Friction = 0.163f;
        surface.Response = CollisionResponse.None;
        var box = new PhysicsActor
        {
            Role = PhysicsRole.Dynamic, Mass = 2, Start = new Pose(Q.Identity, new V3(0, 3, 0)), Size = V3.One,
            Presets = [new PhysicsPreset { Layers = new Filter(0x80000000, 17, -2), Surface = surface, Size = new V3(1, 2, 1) }]
        };
        var ground = new PhysicsActor
        {
            Role = PhysicsRole.Static, Start = new Pose(Q.Identity, new V3(0, -0.5f, 0)), Size = new V3(30, 1, 30)
        };
        TlCurve curve = default;
        for (int i = 0; i < TlCurve.Samples; i++) curve[i] = i / 32f;
        var wind = new ForceClip { Newtons = new float3(10, 0, 0), UseCurve = true, Strength = curve };
        var body = new ColliderClip { Preset = 1 };
        var kick = new ImpulseClip { NewtonSeconds = new float3(0, 2, 0) };
        var data = new FileData
        {
            Version = 1, Rate = 50, Duration = 80,
            Actors = [new Actor { Key = "Crate", Body = box }, new Actor { Key = "Floor", Body = ground }],
            Tracks = [Track(wind, 0, 40), Track(body, 5, 65), Track(kick, 10, 11)]
        };
        var anchor = new V3(0, 10, 0);
        var driver = new Actor
        {
            Key = "Crate", Vehicle = PhysicsVehicle.Car(),
            Body = new PhysicsActor
            {
                Role = PhysicsRole.Dynamic, Mass = VehiclePresets.CarMass, Size = VehiclePresets.CarSize,
                Start = new Pose(Q.Identity, V3.Up * 0.8f)
            }
        };
        var garage = new FileData
        {
            Version = 4, Rate = 50, Duration = 180,
            Actors = [driver, data.Actors[1]],
            Tracks =
            [
                Track(new AccelerationClip { Throttle = 1 }, 5, 85),
                Track(new SteeringClip { Turn = 0.2f }, 42, 66),
                Track(new BrakeClip { Pressure = 0.75f }, 96, 116),
                Track(new HandbrakeClip { Pressure = 1 }, 116, 135)
            ]
        };
        var race = PhysicsRecording.Read(JsonSerializer.Serialize(garage, settings));
        using (var manualCar = new PhysicsPlayback([driver.Body.WithVehicle(driver.Vehicle), ground], garage.Rate))
        {
            var hashes = new ulong[race.Duration];
            race.Replay((tick, replayed) =>
            {
                ref var command = ref manualCar.Input(0).Driving;
                if (tick is >= 5 and < 85)
                {
                    command.Channels |= DrivingChannels.Acceleration;
                    command.Input.Throttle = 1;
                }
                if (tick is >= 42 and < 66)
                {
                    command.Channels |= DrivingChannels.Steering;
                    command.Input.Steering = 0.2f;
                }
                if (tick is >= 96 and < 116)
                {
                    command.Channels |= DrivingChannels.Brake;
                    command.Input.Brake = 0.75f;
                }
                if (tick is >= 116 and < 135)
                {
                    command.Channels |= DrivingChannels.Handbrake;
                    command.Input.Handbrake = 1;
                }
                manualCar.Step();
                hashes[tick] = manualCar.Digest;
                if (hashes[tick] != replayed.Digest)
                    throw new InvalidDataException($"Vehicle input changed at tick {tick}.");
                if (tick == 50 && !(MathF.Abs(replayed.VehicleAt(0).SteeringPosition) > 0.01f &&
                    replayed.ContactsAt(0)[0].Grounded != 0 && MathF.Abs(replayed.WheelsAt(0)[2].AngularVelocity) > 0.05f))
                    throw new InvalidDataException("Expected tyre contact, wheel spin and steering.");
                if (tick == 83 && !(replayed.PoseAt(0).pos.z > 0.1f))
                    throw new InvalidDataException("Engine torque did not drive the chassis forward.");
            });
            Compare(race, hashes);
            for (int run = 0; run < 2; run++)
            {
                manualCar.Reset();
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < garage.Duration; i++) manualCar.Step();
                if (run > 0 && GC.GetAllocatedBytesForCurrentThread() != before)
                    throw new InvalidDataException("Vehicle playback allocated after warmup.");
            }
        }
        garage.Version = 1;
        Reject<InvalidDataException>(garage);
        garage.Version = 4;
        driver.Vehicle.Wheels[1].Radius = 0;
        Reject<ArgumentException>(garage);
        driver.Vehicle = null!;
        garage.Version = 1;
        Reject<ArgumentException>(garage);

        var runner = new Actor
        {
            Key = "Crate", Profile = new PhysicsProfile
            {
                CrouchHeight = 1, DashSpeed = 17, UseAnchor = true, Anchor = anchor
            },
            Body = new PhysicsActor
            {
                Role = PhysicsRole.Character, Start = Pose.Identity, Size = new V3(1, 2, 1), Mass = 1
            }
        };
        var flight = Track(new ToggleFlightClip(), 54, 55);
        flight.Clips = [flight.Clips[0], Track(new ToggleFlightClip(), 64, 65).Clips[0]];
        var course = new FileData
        {
            Version = 3, Rate = 50, Duration = 90,
            Actors = [runner, data.Actors[1]],
            Tracks =
            [
                Track(new LookClip { Right = 2 }, 0, 25),
                Track(new CrouchClip(), 5, 10),
                Track(new RollClip(), 12, 13),
                Track(new HoldJumpClip(), 40, 50),
                flight, Track(new InteractClip(), 66, 67)
            ]
        };
        var controller = PhysicsRecording.Read(JsonSerializer.Serialize(course, settings));
        var replay = new ulong[course.Duration];
        V3 centerBeforeGrab = default;
        controller.Replay((tick, scene) =>
        {
            replay[tick] = scene.Digest;
            var state = scene.PlatformerAt(0);
            if (tick == 7 && !state.Crouched) throw new InvalidDataException("Crouch did not change stance.");
            if (tick == 14 && state.Mode != PlatformerMode.Roll) throw new InvalidDataException("Roll did not enter its ground mode.");
            if (tick == 46 && !(state.HeldJump > 0)) throw new InvalidDataException("Jump hold did not extend the ascent.");
            if (tick == 58 && state.Mode != PlatformerMode.Fly) throw new InvalidDataException("Flight toggle was lost.");
            if (tick == 65) centerBeforeGrab = scene.PoseAt(0).pos + V3.Up;
            if (tick == 67)
            {
                float expectedLength = M.Length(anchor - centerBeforeGrab);
                if (state.Mode != PlatformerMode.Rope || !state.Anchor.Equals(anchor) ||
                    !(anchor.y > centerBeforeGrab.y && MathF.Abs(state.RopeLength - expectedLength) < 0.001f))
                    throw new InvalidDataException($"Interact expected the rope at {anchor} from {centerBeforeGrab}, got {state.Mode} with length {state.RopeLength}.");
            }
        });
        Compare(controller, replay);
        runner.Profile.Anchor = V3.Down;
        var below = PhysicsRecording.Read(JsonSerializer.Serialize(course, settings));
        below.Replay((tick, scene) =>
        {
            if (tick == 67 && scene.OnRope(0))
                throw new InvalidDataException("Interact grabbed the anchor below the character.");
        });
        runner.Profile.Anchor = anchor;
        course.Tracks = [Track(new DashClip(), 4, 5)];
        var sprint = PhysicsRecording.Read(JsonSerializer.Serialize(course, settings));
        using (var pass = sprint.Open())
        {
            var baseline = new ulong[course.Duration];
            for (int run = 0; run < 3; run++)
            {
                pass.Reset();
                long start = GC.GetAllocatedBytesForCurrentThread();
                for (int tick = 0; tick < baseline.Length; tick++)
                {
                    if (tick == 4) pass.SubmitAbility(0, new AbilityCommand { Pressed = PlatformerButtons.Dash });
                    pass.Step();
                    if (run == 0) baseline[tick] = pass.Digest;
                    else if (baseline[tick] != pass.Digest) throw new InvalidDataException($"Platformer reset changed tick {tick}.");
                    if (tick == 8 && pass.PlatformerAt(0).Mode != PlatformerMode.Dash)
                        throw new InvalidDataException("Dash did not enter its active mode.");
                }
                if (run > 0 && GC.GetAllocatedBytesForCurrentThread() != start)
                    throw new InvalidDataException("Platformer allocated after warmup.");
            }
            Compare(sprint, baseline);
        }
        runner.Profile.CrouchHeight = 0.5f;
        Reject<ArgumentException>(course);
        runner.Profile.CrouchHeight = 1;
        runner.Body.Role = PhysicsRole.Dynamic;
        Reject<ArgumentException>(course);
        runner.Body.Role = PhysicsRole.Character;
        runner.Profile = null!;
        Reject<InvalidDataException>(course);
        course.Version = 1;
        Reject<ArgumentException>(course);

        var motor = new JointMotorClip { Speed = -90, MaxEffort = 120 };
        var pivot = new Pose(Q.Identity, new V3(0, 5, 0));
        var link = new Link { Key = "Pivot", BodyA = "Floor", BodyB = "Crate", Pivot = pivot };
        var drive = Track(motor, 0, 40);
        drive.Target = link.Key;
        var rig = new FileData
        {
            Version = 2, Rate = data.Rate, Duration = data.Duration,
            Actors = data.Actors, Joints = [link], Tracks = [drive]
        };
        var driven = PhysicsRecording.Read(JsonSerializer.Serialize(rig, settings));
        using (var reference = new PhysicsPlayback([box, ground], rig.Rate,
            [new PhysicsJoint { BodyA = 1, BodyB = 0, Pivot = pivot }]))
        {
            var expected = new ulong[rig.Duration];
            driven.Replay((tick, playback) =>
            {
                if (tick < 40)
                {
                    var frame = new Frame<TlNoSettings<JointMotorClip>, JointMotorClip>(default, motor, (ushort)tick, 40, (ushort)tick, 0, default);
                    reference.JointInput(0) = JointMotorTrack.Evaluate(new TlFrame<JointMotorClip>(frame));
                }
                reference.Step();
                expected[tick] = reference.Digest;
                if (expected[tick] != playback.Digest) throw new InvalidDataException($"Joint replay changed at tick {tick}.");
                if (playback.JointAt(0).Type != JointType.Hinge)
                    throw new InvalidDataException("Expected a hinge at the authored pivot.");
                if (tick == 16 && !(MathF.Abs(playback.PoseAt(0).pos.z) > 0.05f))
                    throw new InvalidDataException("The authored hinge did not move the box.");
            });
            Compare(driven, expected);
            reference.Reset();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int tick = 0; tick < rig.Duration; tick++)
            {
                if (tick < 40)
                {
                    var frame = new Frame<TlNoSettings<JointMotorClip>, JointMotorClip>(default, motor, (ushort)tick, 40, (ushort)tick, 0, default);
                    reference.JointInput(0) = JointMotorTrack.Evaluate(new TlFrame<JointMotorClip>(frame));
                }
                reference.Step();
                if (reference.Digest != expected[tick]) throw new InvalidDataException($"Joint rewind changed at tick {tick}.");
            }
            if (GC.GetAllocatedBytesForCurrentThread() != before)
                throw new InvalidDataException("Joint replay allocated after warmup.");
        }
        link.Slider = true;
        var slide = Track(new JointMotorClip { Speed = 2, MaxEffort = 120 }, 0, 40);
        slide.Target = link.Key;
        rig.Tracks = [slide];
        var rail = PhysicsRecording.Read(JsonSerializer.Serialize(rig, settings));
        var travel = new ulong[rig.Duration];
        rail.Replay((tick, playback) =>
        {
            travel[tick] = playback.Digest;
            if (playback.JointAt(0).Type != JointType.Prismatic)
                throw new InvalidDataException("Expected a prismatic joint for the exported slider.");
            if (tick != 24) return;
            var pose = playback.PoseAt(0);
            if (!(MathF.Abs(pose.pos.x) > 0.5f && MathF.Abs(pose.pos.z) < 0.001f && MathF.Abs(pose.rot.w) > 0.999f))
                throw new InvalidDataException("Expected the slider to move the crate along X without rotating it.");
        });
        Compare(rail, travel);
        rig.Version = 1;
        Reject<InvalidDataException>(rig);
        rig.Version = 2;
        slide.Target = link.BodyB;
        Reject<InvalidDataException>(rig);
        slide.Target = link.Key;
        link.BodyA = string.Empty;
        Reject<InvalidDataException>(rig);
        link.BodyA = link.BodyB;
        Reject<ArgumentException>(rig);
        link.BodyA = "Floor";
        link.Pivot = default;
        Reject<ArgumentException>(rig);

        var json = JsonSerializer.Serialize(data, settings);
        var recording = PhysicsRecording.Read(json);
        data.Tracks[0].Target = "Missing";
        Reject<InvalidDataException>();
        data.Tracks[0].Target = "Crate";
        data.Tracks[1] = Track(new ColliderClip { Preset = 2 }, 5, 65);
        Reject<ArgumentException>();
        data.Tracks[1] = Track(body, 5, 65);
        data.Actors[0].Body.Role = PhysicsRole.Character;
        Reject<ArgumentException>();
        data.Actors[0].Body.Role = PhysicsRole.Dynamic;
        data.Tracks[0].Kind = "UnknownClip";
        Reject<InvalidDataException>();
        var digest = new ulong[recording.Duration];
        using var manual = new PhysicsPlayback(new[] { box, ground }, 50);
        recording.Replay((tick, playback) =>
        {
            if (tick < 40)
            {
                var frame = new Frame<TlNoSettings<ForceClip>, ForceClip>(default, wind, (ushort)tick, 40, (ushort)tick, 0, default);
                manual.Input(0).Load = ForceTrack.Evaluate(new TlFrame<ForceClip>(frame));
            }
            if (tick >= 5 && tick < 65)
                manual.Input(0).Options = new Options { Channels = BodyChannel.Collider, Shape = 1, Surface = 1, Layers = 1 };
            if (tick == 10) manual.Input(0).Forces.Impulse = kick.NewtonSeconds;
            manual.Step();
            digest[tick] = manual.Digest;
            if (playback.Digest != manual.Digest) throw new InvalidDataException($"Scene JSON disagrees with manual tick {tick}.");
        });
        Compare(recording, digest);
        digest[17] ^= 1;
        try
        {
            Compare(recording, digest);
            throw new InvalidDataException("An altered intermediate digest was accepted.");
        }
        catch (InvalidDataException error) when (error.Message.Contains("tick 17."))
        {
        }
        if (manual.PoseAt(0).pos.x <= 0 || manual.PoseAt(0).pos.y >= -1)
            throw new InvalidDataException("Expected the force curve to move the filtered box past the floor.");
        Console.WriteLine($"Scene JSON: {recording.Duration} ticks matched manual input, digest {manual.Digest:x16}.");

        void Reject<T>(FileData? input = null) where T : Exception
        {
            try
            {
                PhysicsRecording.Read(JsonSerializer.Serialize(input ?? data, settings));
            }
            catch (T)
            {
                return;
            }
            throw new InvalidDataException($"Malformed scene should fail with {typeof(T).Name}.");
        }

        Binding Track<T>(T value, int start, int end) where T : struct => new()
        {
            Target = "Crate", Kind = typeof(T).Name,
            Clips = [new Clip { Start = start, End = end, Value = JsonSerializer.SerializeToElement(value, settings) }]
        };
    }
}
