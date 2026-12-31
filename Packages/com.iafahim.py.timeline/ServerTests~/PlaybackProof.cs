using Tl;
using Tl.Mathematics;

namespace Py.Timeline.ServerTests;

static class PlaybackProof
{
    static PhysicsActor Actor(PhysicsRole role, V3 start, V3 size) =>
        new() { Role = role, Start = new Pose(Q.Identity, start), Size = size, Mass = 1 };

    static TlFrame<T> At<T>(T clip, int tick, int start, int duration) where T : unmanaged =>
        new(new Frame<TlNoSettings<T>, T>(default, clip, (ushort)tick, (ushort)duration, (ushort)(tick - start), 0, default));

    static void Sample(PhysicsPlayback simulation, int tick)
    {
        if (tick < 72)
            simulation.Input(0).Driving = MovementTrack.Evaluate(At(new MovementClip { Right = 1 }, tick, 0, 72));
        if (tick == 12)
        {
            var jump = JumpTrack.Fire(At(new JumpClip(), tick, 12, 10));
            DrivingKind.Combine(ref simulation.Input(0).Driving, jump);
        }
        if (tick == 6)
            simulation.Input(4).Forces = ImpulseTrack.Fire(At(new ImpulseClip { NewtonSeconds = new float3(2, 5, 0) }, tick, 6, 10));
        if (tick < 30)
            simulation.Input(5).Platform = PlatformMoveTrack.Evaluate(At(new PlatformMoveClip { ToOffset = new float3(0, 1, 0), Hold = true }, tick, 0, 30));
        simulation.Step();
    }

    public static void Run()
    {
        SceneRecordingProof.Check();
        CheckSlots();
        foreach (uint rate in new uint[] { 37, 50, 60, 120 }) Check(rate);
        MaterialCapacityProof.Run();
        CheckRetiredInputs();
    }

    static void CheckRetiredInputs()
    {
        var actors = new[]
        {
            Actor(PhysicsRole.Static, V3.Zero, V3.One),
            Actor(PhysicsRole.Dynamic, new V3(0, 2, 0), V3.One)
        };
        var joints = new[]
        {
            new PhysicsJoint { BodyA = 0, BodyB = 1, Pivot = Pose.Identity }
        };
        long memory = PyMemory.Live;
        int rejected = 0;
        bool unchanged = false;
        using (var neighbor = new PhysicsPlayback(actors, 60, joints))
        {
            var retired = new PhysicsPlayback(actors, 60, joints);
            bool disposed = false;
            try
            {
                ref var oldInput = ref retired.Input(0);
                ref var oldJoint = ref retired.JointInput(0);
                oldInput.Options.Gravity = 7f;
                oldJoint.Reset = false;
                retired.Dispose();
                disposed = true;
                try { retired.Input(0).Options.Gravity = 19f; }
                catch (ObjectDisposedException) { rejected++; }
                try { retired.JointInput(0).Reset = true; }
                catch (ObjectDisposedException) { rejected++; }
                unchanged = oldInput.Options.Gravity == 7f && !oldJoint.Reset;
                neighbor.Input(0).Options.Gravity = 11f;
                neighbor.JointInput(0).Reset = true;
                if (neighbor.Input(0).Options.Gravity != 11f || !neighbor.JointInput(0).Reset)
                    throw new InvalidDataException("Retiring one playback changed its neighbor's input ownership.");
            }
            finally
            {
                if (!disposed) retired.Dispose();
            }
        }
        if (PyMemory.Live != memory) throw new InvalidDataException("Playback lifetime test leaked native Py memory.");
        Console.WriteLine($"Retired playback input acquisitions rejected {rejected}/2; retained managed staging unchanged {unchanged}.");
        if (rejected != 2 || !unchanged)
            throw new InvalidDataException("A retired playback owner exposed fresh mutable command staging.");
    }

    static void CheckSlots()
    {
        var body = new V3(1, 2, 1);
        var gate = new V3(1, 1, 10);
        var actors = new[]
        {
            Actor(PhysicsRole.Character, default, body),
            Actor(PhysicsRole.Static, new V3(0, -0.5f, 0), new V3(40, 1, 30)),
            Actor(PhysicsRole.Character, new V3(0, 0, 5), body),
            Actor(PhysicsRole.Static, new V3(3, 1.75f, 2.5f), gate),
            Actor(PhysicsRole.Static, new V3(7, 1.75f, 2.5f), gate),
            Actor(PhysicsRole.Dynamic, new V3(0, 1.01f, -5), V3.One)
        };
        actors[0].Presets = new[] { new PhysicsPreset { Size = new V3(1, 1, 1) } };
        actors[2].Presets = new[] { new PhysicsPreset { Size = new V3(1, 1.55f, 1) } };
        actors[5].Presets = new[] { new PhysicsPreset { Size = body } };
        var expected = new ulong[121];
        long live = PyMemory.Live;
        for (int pass = 0; pass < 2; pass++)
        {
            using var scene = new PhysicsPlayback(actors, 60);
            ulong initial = scene.Digest;
            for (int replay = 0; replay < 2; replay++)
            {
                var move = new MovementClip { Right = 1 };
                var shape = new ShapeClip { Preset = 1 };
                var collider = new ColliderClip { Preset = 1 };
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int tick = 0; tick < expected.Length; tick++)
                {
                    if (tick >= 6)
                        scene.Input(0).Driving = scene.Input(2).Driving = MovementTrack.Evaluate(At(move, tick, 6, 120));
                    if (tick >= 4 && tick < 28)
                        scene.Input(0).Options = scene.Input(2).Options = ShapeTrack.Evaluate(At(shape, tick, 4, 24));
                    if (tick < 60) scene.Input(5).Options = ColliderTrack.Evaluate(At(collider, tick, 0, 60));
                    scene.Step();
                    if (tick == 27 && MathF.Abs(scene.PoseAt(0).pos.x - 3) > 0.5f)
                        throw new InvalidDataException("The first capsule did not reach the low passage.");
                    if (tick == 59 && MathF.Abs(scene.PoseAt(5).pos.y - 1) > 0.05f)
                        throw new InvalidDataException("The box did not stand on its taller shape.");
                    if (pass == 0 && replay == 0) expected[tick] = scene.Digest;
                    else if (expected[tick] != scene.Digest) throw new InvalidDataException($"Preset replay changed tick {tick}.");
                }
                long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                if (replay != 0 && allocated != 0) throw new InvalidDataException($"Preset playback allocated {allocated} bytes.");
                var partner = scene.PoseAt(2).pos;
                var size = actors[2].Presets[0].Size;
                float radius = size.x * 0.5f;
                float dx = 2.5f - partner.x;
                float dy = 1.25f - (partner.y + size.y - radius);
                float gap = MathF.Sqrt(dx * dx + dy * dy) - radius;
                if (!(dx > 0 && MathF.Abs(gap - 0.01f) <= 0.001f))
                    throw new InvalidDataException("The upper cap must stop one collision offset from the first gate corner.");
                if (MathF.Abs(scene.PoseAt(0).pos.x - 6) > 0.2f ||
                    MathF.Abs(scene.PoseAt(5).pos.y - 0.5f) > 0.05f)
                    throw new InvalidDataException("Check independent capsule slots, blocked restoration and box reset.");
                scene.Reset();
                if (scene.Digest != initial) throw new InvalidDataException("Preset rewind changed the starting state.");
            }
        }
        if (PyMemory.Live != live) throw new InvalidDataException("Preset replay leaked Py buffers.");
    }

    static void Check(uint rate)
    {
        var actors = new[]
        {
            Actor(PhysicsRole.Character, default, new V3(1, 2, 1)),
            Actor(PhysicsRole.Static, new V3(0, -0.5f, 0), new V3(60, 1, 60)),
            Actor(PhysicsRole.Static, new V3(4, 4, 0), new V3(1, 8, 8)),
            Actor(PhysicsRole.Character, new V3(-3, 0, 0), new V3(1, 2, 1)),
            Actor(PhysicsRole.Dynamic, new V3(0, 2, -6), V3.One),
            Actor(PhysicsRole.Kinematic, new V3(0, 0, 10), V3.One)
        };
        long live = PyMemory.Live;
        using (var scene = new PhysicsPlayback(actors, rate))
        {
            ulong original = scene.Digest;
            var expected = new ulong[rate * 3];
            float peak = 0;
            for (int i = 0; i < expected.Length; i++)
            {
                Sample(scene, i);
                var p = scene.PoseAt(0).pos;
                if (p.x > 3.01f || p.y < -0.01f) throw new InvalidDataException($"Character crossed the wall or floor at {i}: {p}");
                peak = MathF.Max(peak, p.y);
                if (i == 11 && !scene.Grounded(0)) throw new InvalidDataException("Jump needs ground.");
                if (i == 29 && scene.PoseAt(5).pos.y != 1) throw new InvalidDataException("The platform missed its end.");
                expected[i] = scene.Digest;
            }
            if (peak < 1 || !scene.Grounded(0) || scene.PoseAt(0).pos.x < 2.8f || scene.PoseAt(3).pos.x != -3f ||
                scene.PoseAt(4).pos.x <= 0 || scene.PoseAt(5).pos.y != 1)
                throw new InvalidDataException($"Wrong collision, input or body movement: {peak} {scene.PoseAt(0).pos} {scene.PoseAt(3).pos} {scene.PoseAt(4).pos} {scene.PoseAt(5).pos}");
            scene.Reset();
            if (scene.Tick != 0 || scene.Digest != original) throw new InvalidDataException("Rewind changed the starting state.");
            for (int i = 0; i < expected.Length; i++)
            {
                Sample(scene, i);
                if (scene.Digest != expected[i]) throw new InvalidDataException($"Playback diverged after rewind at tick {i}.");
            }
            scene.Reset();
            long allocated = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < expected.Length; i++) Sample(scene, i);
            long delta = GC.GetAllocatedBytesForCurrentThread() - allocated;
            if (delta != 0) throw new InvalidDataException($"Playback allocated {delta} managed bytes.");
            Console.WriteLine($"{rate} Hz: character stopped at {scene.PoseAt(0).pos}, jump peak {peak:F3}, pose replay {expected.Length}/{expected.Length}, digest {scene.Digest:x16}, warm GC {delta}");
        }
        if (PyMemory.Live != live) throw new InvalidDataException("The timeline leaked Py buffers.");
    }
}
