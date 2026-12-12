using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Gi;

internal static unsafe class Program
{
    private static void Main(string[] args)
    {
        var mode = args[0];
        var dir = args[1];
        var dll = typeof(World).Assembly.Location;
        var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(dll))).ToLowerInvariant();
        Require(hash == args[2], "wrong loaded Gi.dll hash");
        Console.WriteLine($"loaded {mode} Gi.dll sha256={hash}");
        Require(World.SetAllocator(&Allocate, &Free), "could not set host allocator");
        var a = World.New();
        var b = World.New();
        try
        {
            var old = Path.Combine(dir, "baseline-v4.bin");
            var expected = Path.Combine(dir, "baseline-v4.txt");
            var next = Path.Combine(dir, "candidate-v5.bin");
            if (mode == "emit-v4")
            {
                Grid.New(a, 9, 0f, 0f, 512f);
                var layer = Layer.New(a);
                var stamp = Stamp.Box(a, 1, 1, 40);
                World.Place(a, layer, 16f, 16f, stamp, 4);
                World.Process(a);
                Require(World.Changed(a, layer, 16f, 16f, 4f, World.Tick(a) - 1), "v4 fixture missing near change");
                Require(!World.Changed(a, layer, 500f, 500f, 4f, World.Tick(a) - 1), "v4 fixture reports far change");
                var save = Snapshot(a);
                Require(Version(save) == 4, "old package did not emit v4");
                File.WriteAllBytes(old, save);
                File.WriteAllText(expected, Observe(a));
                Grid.New(b, 9, 0f, 0f, 512f);
                var seed = Snapshot(b);
                Require(Version(seed) == 4 && seed[6] == 0 && seed[7] == 1, "expected empty v4 fixture");
                BinaryPrimitives.WriteInt32LittleEndian(seed.AsSpan(8), -1);
                File.WriteAllBytes(Path.Combine(dir, "baseline-v4-wrap-seed.bin"), seed);
                Console.WriteLine("baseline emitted nonempty v4: " + Observe(a));
                return;
            }

            Require(World.TryRestore(a, File.ReadAllBytes(old)), "v4 restore failed");
            var baseline = File.ReadAllText(expected);
            Require(Observe(a) == baseline, "v4 observation changed");
            if (mode == "reject-v5")
            {
                var newer = File.ReadAllBytes(next);
                Require(Version(newer) == 5, "refusal fixture not v5");
                var before = Snapshot(b);
                var revision = World.Revision(b);
                Require(!World.TryRestore(b, newer), "old package read v5");
                Require(before.AsSpan().SequenceEqual(Snapshot(b)), "old refusal changed empty snapshot bytes");
                Require(World.Revision(b) == revision, "old refusal changed empty target revision");
                Require(World.TryRestore(b, File.ReadAllBytes(old)), "old reader did not retry v4 on same target");
                Require(Observe(a) == baseline && Observe(b) == baseline, "old valid v4 retry changed restored state");
                Console.WriteLine("old package refused v5 on a fresh target and retried valid v4");
                return;
            }

            Require(mode == "migrate-v5", "unknown mode");
            var recapturedV4 = Snapshot(a);
            Require(World.TryRestore(b, recapturedV4) && Observe(b) == baseline, "ordinary recapture changed observable state");
            Console.WriteLine("candidate restored old v4 and retained tick, layer hash and change witnesses: " + baseline);
            World.Free(a);
            a = World.New();
            World.Free(b);
            b = World.New();

            var wrapSeed = File.ReadAllBytes(Path.Combine(dir, "baseline-v4-wrap-seed.bin"));
            Require(World.TryRestore(a, wrapSeed) && World.Tick(a) == -1, "v4 wrap seed restore failed");
            const byte grid = 0;
            World.Process(a);
            Require(World.Tick(a) == 0, "rollover fixture did not reach zero");
            var captured = Snapshot(a);
            Require(Version(captured) == 5, "wrapped package did not emit v5");
            File.WriteAllBytes(next, captured);
            Require(World.TryRestore(b, captured), "v5 restore failed");
            Require(captured.AsSpan().SequenceEqual(Snapshot(b)), "v5 recapture changed bytes");
            foreach (var world in new[] { a, b })
            {
                var layer = Layer.New(world);
                var stamp = Stamp.Box(world, 1, 1, 40);
                World.Place(world, layer, 16f, 16f, stamp, 4);
                World.Process(world);
                Require(World.Tick(world) == 1, "first use did not advance one tick");
                Require(World.ChangedTiles(world, grid, layer, -1, null) == 1, "first use changed more or fewer than one tile");
                Require(World.Changed(world, layer, 16f, 16f, 4f, -1), "first use missed near edit");
                Require(!World.Changed(world, layer, 500f, 500f, 4f, -1), "first use reported far edit");
            }
            Require(Snapshot(a).AsSpan().SequenceEqual(Snapshot(b)), "post-first-use v5 state changed");
            Console.WriteLine("candidate v5 recaptured byte-identically and preserved one-tile first use");
        }
        finally
        {
            World.Free(a);
            World.Free(b);
        }
    }

    private static string Observe(byte world)
    {
        var since = World.Tick(world) - 1;
        return FormattableString.Invariant($"{World.Tick(world)}|{World.LayerHash(world, 0, 0)}|{World.Changed(world, 0, 16f, 16f, 4f, since)}|{World.Changed(world, 0, 500f, 500f, 4f, since)}");
    }

    private static byte[] Snapshot(byte world)
    {
        var data = new byte[World.SnapshotSize(world)];
        Require(World.TrySnapshot(world, data, out int written) && written == data.Length, "capture length");
        return data;
    }

    private static int Version(byte[] data) => BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(4));

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void* Allocate(nuint size, nuint alignment) =>
        NativeMemory.AlignedAlloc(size == 0 ? 1 : size, alignment < 16 ? 16 : alignment);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Free(void* address) => NativeMemory.AlignedFree(address);

    private static void Require(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }
}
