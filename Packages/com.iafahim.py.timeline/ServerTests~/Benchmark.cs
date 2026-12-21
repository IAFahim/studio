using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Tl;

namespace Py.Timeline.ServerTests;

static unsafe class Benchmark
{
    const int Ticks = 12000;
    static long native;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void* Allocate(nuint bytes, nuint alignment)
    {
        native += (long)bytes;
        return NativeMemory.AlignedAlloc(bytes, alignment);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void Free(void* memory) => NativeMemory.AlignedFree(memory);

    public static (long Managed, long Native) Allocations(Action batch)
    {
        native = 0;
        if (!PyMemory.SetAllocator(&Allocate, &Free)) throw new InvalidOperationException("Cannot install Py allocation probe.");
        try
        {
            long start = GC.GetAllocatedBytesForCurrentThread();
            batch();
            return (GC.GetAllocatedBytesForCurrentThread() - start, native);
        }
        finally
        {
            PyMemory.ResetAllocator();
        }
    }

    public static void MeasureRig(byte[] bytes, byte[] scene, int ticks, ulong expected)
    {
        var startup = new double[7];
        var playback = new double[startup.Length];
        for (int i = 0; i < playback.Length; i++)
        {
            long start = Stopwatch.GetTimestamp();
            using var host = new PhysicsRig(bytes, scene);
            startup[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
            start = Stopwatch.GetTimestamp();
            for (int t = 0; t < ticks; t++) host.Step();
            playback[i] = Stopwatch.GetElapsedTime(start).TotalNanoseconds / ticks;
            if (host.Digest() != expected) throw new InvalidOperationException("Rig benchmark diverged.");
        }
        Array.Sort(startup);
        Array.Sort(playback);
        Console.WriteLine($"Median of {startup.Length} independent runs, setup {startup[3]:F1} us, first {ticks} ticks {playback[3]:F1} ns/tick.");
        native = 0;
        if (!PyMemory.SetAllocator(&Allocate, &Free)) throw new InvalidOperationException("Cannot install Py allocation probe.");
        try
        {
            long start = GC.GetAllocatedBytesForCurrentThread();
            using var host = new PhysicsRig(bytes, scene);
            long setup = GC.GetAllocatedBytesForCurrentThread() - start;
            long creation = native;
            start = GC.GetAllocatedBytesForCurrentThread();
            for (int t = 0; t < ticks; t++) host.Step();
            long play = GC.GetAllocatedBytesForCurrentThread() - start;
            long first = native;
            if (host.Digest() != expected) throw new InvalidOperationException("Rig allocation probe diverged.");
            start = GC.GetAllocatedBytesForCurrentThread();
            for (int t = 0; t < ticks; t++) host.Step();
            long tail = GC.GetAllocatedBytesForCurrentThread() - start;
            Console.WriteLine($"Calling-thread managed / Py native bytes, setup {setup}/{creation}, first {ticks} ticks {play}/{first - creation}, next {ticks} ticks {tail}/{native - first}.");
        }
        finally
        {
            PyMemory.ResetAllocator();
        }
    }

    public static void Measure()
    {
        using var library = new TimelineWorld(Fixture.Bake(loop: true));
        using var players = new PlaybackTable(2);
        using var kinds = new KindStore(library, players);
        using var host = new Simulation(library, players, kinds, 1, Q.Identity, true);
        Batch(host);
        double[] samples = new double[7];
        for (int i = 0; i < samples.Length; i++)
        {
            long start = Stopwatch.GetTimestamp();
            Batch(host);
            samples[i] = Stopwatch.GetElapsedTime(start).TotalNanoseconds / Ticks;
        }
        Array.Sort(samples);
        Console.WriteLine($"Median {samples[3]:F1} ns/tick across {samples.Length} warmed batches of {Ticks} ticks.");

        native = 0;
        if (!PyMemory.SetAllocator(&Allocate, &Free)) throw new InvalidOperationException("Cannot install Py allocation probe.");
        try
        {
            long start = GC.GetAllocatedBytesForCurrentThread();
            Batch(host);
            long managed = GC.GetAllocatedBytesForCurrentThread() - start;
            Console.WriteLine($"Separate {Ticks} ticks allocated {managed} managed bytes on the calling thread and {native} Py native bytes.");
            if (managed != 0 || native != 0) throw new InvalidOperationException("Unexpected allocation in the warmed tick loop.");
        }
        finally
        {
            PyMemory.ResetAllocator();
        }
        if (players.DroppedStarts != 0 || kinds.DroppedPulses != 0) throw new InvalidOperationException("Dropped requests during measurement.");
    }

    static void Batch(Simulation host)
    {
        int before = host.ActiveTicks;
        for (int i = 0; i < Ticks; i++) host.Step(false);
        if (host.ActiveTicks - before != Ticks / 12 * 7)
            throw new InvalidOperationException($"Expected seven active ticks per twelve. Observed {host.ActiveTicks - before} active ticks over {Ticks}.");
    }
}
