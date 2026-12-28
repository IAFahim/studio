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
        foreach (uint rate in new uint[] { 37, 50, 60, 120 }) Check(rate);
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
