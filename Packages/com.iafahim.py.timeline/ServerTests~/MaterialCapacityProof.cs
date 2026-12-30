using System.Numerics;

namespace Py.Timeline.ServerTests;

static class MaterialCapacityProof
{
    public static void Run()
    {
        int checks = 0, failures = 0, defects = 0;
        void Check(bool ok, string label)
        {
            checks++;
            if (!ok)
            {
                failures++;
                Console.WriteLine("FAIL " + label);
            }
        }

        const int capacity = ushort.MaxValue + 1;
        static Material Target(int response)
        {
            var m = Material.Default;
            m.Friction = .125f;
            m.Restitution = .75f;
            m.CustomTags = 233;
            m.Response = (CollisionResponse)response;
            return m;
        }

        static Material Filler(int i)
        {
            var m = Material.Default;
            m.Friction = 2f + i / 65536f;
            m.CustomTags = 112;
            return m;
        }

        foreach (int length in new[] { 16, capacity - 5, capacity - 4, capacity - 3, capacity - 2, capacity - 1, capacity })
            foreach (int mask in Enumerable.Range(0, 16))
                foreach (bool late in new[] { false, true })
                {
                    long mem = PyMemory.Live;
                    var w = World.Create(4);
                    try
                    {
                        int shape = w.Shapes.AddSphere(default, .5f);
                        int[] ids = [-1, -1, -1, -1];
                        void Existing()
                        {
                            for (int i = 0; i < 4; i++)
                                if ((mask & (1 << i)) != 0)
                                {
                                    ids[i] = w.AddMaterial(Target(i));
                                }
                        }

                        if (!late)
                            Existing();
                        int end = late ? length - BitOperations.PopCount((uint)mask) : length;
                        while (w.Materials.Length < end)
                        {
                            int prior = w.Materials.Length;
                            w.AddMaterial(Filler(prior));
                        }

                        if (late)
                            Existing();
                        var filter = new Filter(99, 199, -2);
                        int missing = 4 - BitOperations.PopCount((uint)mask);
                        bool expected = missing <= capacity - length;
                        string prefix = $"len {length} mask {mask} late {late}";
                        var requested = Target(3);
                        bool actual = ColliderPreset.TryCreate(ref w, shape, filter, requested, out var result);
                        Check(actual == expected, prefix + " acceptance");
                        if (expected && !actual)
                            defects++;
                        if (!expected)
                        {
                            Check(w.Materials.Length == length, prefix + " no mutation on failure");
                            Check(result.Shape == 0 && result.Solid == 0 && result.Events == 0 && result.Trigger == 0 && result.Ghost == 0 && result.Surface == 0 && result.Filter.Equals(default), prefix + " default result on failure");
                            continue;
                        }

                        Check(actual && w.Materials.Length == length + missing, prefix + " exact growth");
                        Check(actual && result.Shape == shape && result.Filter.Equals(filter), prefix + " shape/filter");
                        int next = length;
                        for (int i = 0; i < 4; i++)
                        {
                            int wanted = ids[i] >= 0 ? ids[i] : next++;
                            ushort id = result.WithResponse((CollisionResponse)i);
                            Check(actual && id == wanted, prefix + " response id " + i);
                            Check(actual && w.Materials[id].Equals(Target(i)), prefix + " response material " + i);
                        }

                        Check(actual && result.Surface == result.Ghost, prefix + " original response");
                        int before = w.Materials.Length;
                        for (int i = 0; i < 4; i++)
                        {
                            bool again = ColliderPreset.TryCreate(ref w, shape, filter, Target(i), out var repeat);
                            Check(actual && again && repeat.Surface == result.WithResponse((CollisionResponse)i), prefix + " repeat " + i);
                            Check(w.Materials.Length == before, prefix + " repeat no growth " + i);
                        }

                        Check(!ColliderPreset.TryCreate(ref w, -1, filter, requested, out _) && w.Materials.Length == before, prefix + " invalid shape");
                        requested.Response = (CollisionResponse)4;
                        Check(!ColliderPreset.TryCreate(ref w, shape, filter, requested, out _) && w.Materials.Length == before, prefix + " invalid response");
                    }
                    finally
                    {
                        w.Dispose();
                        Check(PyMemory.Live == mem, "memory baseline");
                    }
                }

        foreach (int length in new[] { 65532, 65533, 65534, 65535, 65536 })
        {
            long mem = PyMemory.Live;
            var w = World.Create(4);
            try
            {
                int shape = w.Shapes.AddSphere(default, .5f);
                while (w.Materials.Length < length - 4)
                    w.AddMaterial(Filler(w.Materials.Length));
                ushort[] ids = new ushort[4];
                for (int i = 0; i < 4; i++)
                    ids[i] = w.AddMaterial(Target(i));
                var neighbor = w.AddDynamic(shape, new Pose(Q.Identity, new V3(10, 0, 0)), 1, Filter.Default, ids[0]);
                var c = new BodyCommands();
                int first = -1;
                for (int cycle = 0; cycle < 4; cycle++)
                {
                    var authored = new Filter((uint)(1 + cycle), uint.MaxValue, -cycle);
                    int body = w.AddDynamic(shape, new Pose(Q.Identity, new V3(1, 2, 3)), 1, authored, ids[3]);
                    if (first < 0)
                        first = body;
                    Check(body == first && w.Bodies[body].Shape == shape, "actual pooled id and shape stability");
                    ref var motion = ref w.MotionRef(body);
                    motion.GravityFactor = .75f + cycle;
                    motion.LinearDamping = .125f + cycle;
                    motion.AngularDamping = .25f + cycle;
                    var n = w.Bodies[neighbor];
                    var nm = w.Motions[neighbor];
                    bool captured = c.Capture(ref w, body);
                    string label = $"capture recapture {length}/{cycle}";
                    Check(captured, label);
                    if (!captured)
                        defects++;
                    if (captured)
                    {
                        var change = new Options
                        {
                            Channels = BodyChannel.Response | BodyChannel.Gravity | BodyChannel.Damping,
                            Response = CollisionResponse.CollideRaiseEvents,
                            Gravity = 0,
                            Linear = 0,
                            Angular = 0
                        };
                        var preset = c.Original;
                        Check(c.Apply(ref w, body, change, preset, preset, preset, out _), label + " apply");
                        Check(w.Bodies[body].Material == ids[1] && motion.GravityFactor == 0 && motion.LinearDamping == 0 && motion.AngularDamping == 0, label + " overrides");
                        Check(c.Apply(ref w, body, default, preset, preset, preset, out _), label + " retire");
                        Check(w.Bodies[body].Material == ids[3] && motion.GravityFactor == .75f + cycle && motion.LinearDamping == .125f + cycle && motion.AngularDamping == .25f + cycle, label + " fresh original restored");
                        Check(w.Bodies[body].BaseFilter.Equals(authored), label + " original filter");
                    }
                    else
                    {
                        foreach (var step in new[] { " apply", " overrides", " retire", " fresh original restored", " original filter" })
                            Check(false, label + step);
                    }

                    Check(w.Bodies[neighbor].Shape == n.Shape && w.Bodies[neighbor].Material == n.Material && w.Bodies[neighbor].BaseFilter.Equals(n.BaseFilter) && w.Motions[neighbor].GravityFactor == nm.GravityFactor, label + " independent neighbor");
                    Check(w.Materials.Length == length, label + " no growth");
                    w.Remove(body);
                }
            }
            finally
            {
                w.Dispose();
                Check(PyMemory.Live == mem, "recapture memory baseline");
            }
        }

        foreach (int free in new[] { 0, 1, 2 })
        {
            long mem = PyMemory.Live;
            var w = World.Create(4);
            try
            {
                int originalShape = w.Shapes.AddSphere(default, .5f), newShape = w.Shapes.AddSphere(default, .75f);
                var originalFilter = new Filter(13, 23, -9);
                var originalSurface = Target(3);
                ushort material = w.AddMaterial(originalSurface);
                int a = w.AddDynamic(originalShape, new Pose(Q.Identity, new V3(0, 2, 0)), 1, originalFilter, material);
                ref var motion = ref w.MotionRef(a);
                motion.GravityFactor = .75f;
                motion.LinearDamping = .125f;
                motion.AngularDamping = .25f;
                BodyCommands commands = default;
                Check(commands.Capture(ref w, a), "transaction initial capture");
                var change = new Options
                {
                    Channels = BodyChannel.Response | BodyChannel.Gravity | BodyChannel.Damping,
                    Response = CollisionResponse.CollideRaiseEvents,
                    Gravity = 0,
                    Linear = 0,
                    Angular = 0
                };
                var original = commands.Original;
                Check(commands.Apply(ref w, a, change, original, original, original, out _), "transaction initial override");
                var novel = Material.Default;
                novel.Friction = 1.125f;
                novel.CustomTags = 31;
                novel.Response = CollisionResponse.Collide;
                while (w.Materials.Length < capacity - free - 1)
                    w.AddMaterial(Filler(w.Materials.Length));
                ushort newMaterial = w.AddMaterial(novel);
                int b = w.AddDynamic(newShape, new Pose(Q.Identity, new V3(4, 2, 0)), 1, Filter.Default, newMaterial);
                int before = w.Materials.Length;
                var frozen = commands;
                bool captured = commands.Capture(ref w, b);
                Check(!captured, "novel variants insufficient capacity rejects");
                Check(w.Materials.Length == before, "transaction no partial material growth");
                Check(commands.Original.Shape == frozen.Original.Shape && commands.Original.Surface == frozen.Original.Surface && commands.Original.Filter.Equals(frozen.Original.Filter) && commands.Original.Solid == frozen.Original.Solid && commands.Original.Events == frozen.Original.Events && commands.Original.Trigger == frozen.Original.Trigger && commands.Original.Ghost == frozen.Original.Ghost && commands.Active == frozen.Active && commands.CurrentShape == frozen.CurrentShape, "failed capture retains baseline");
                Check(commands.Apply(ref w, a, default, original, original, original, out _), "old owner remains usable after failed capture");
                Check(w.Bodies[a].Material == material && w.Bodies[a].Shape == originalShape && w.Bodies[a].BaseFilter.Equals(originalFilter) && motion.GravityFactor == .75f && motion.LinearDamping == .125f && motion.AngularDamping == .25f, "old original restored after failed capture");
                Check(w.Bodies[b].Material == newMaterial && w.Bodies[b].Shape == newShape, "new body unaffected on rejection");
            }
            finally
            {
                w.Dispose();
                Check(PyMemory.Live == mem, "transaction memory baseline");
            }
        }

        foreach (int length in new[] { 32, 65535, 65536 })
        {
            long mem = PyMemory.Live;
            var w = World.Create(4);
            try
            {
                int shape = w.Shapes.AddSphere(default, .5f);
                var filter = new Filter(7, 19, -1);
                ushort[] early = new ushort[4], late = new ushort[4];
                for (int i = 0; i < 4; i++)
                {
                    var near = Target(i);
                    near.CustomTags++;
                    w.AddMaterial(near);
                    near = Target(i);
                    near.FrictionCombine = CombinePolicy.Minimum;
                    w.AddMaterial(near);
                    near = Target(i);
                    near.RestitutionCombine = CombinePolicy.ArithmeticMean;
                    w.AddMaterial(near);
                    early[i] = w.AddMaterial(Target(i));
                }

                while (w.Materials.Length < length - 4)
                    w.AddMaterial(Filler(w.Materials.Length));
                for (int i = 0; i < 4; i++)
                    late[i] = w.AddMaterial(Target(i));
                int filled = w.Materials.Length;
                var expected = Target(3);
                bool captured = ColliderPreset.TryCreate(ref w, shape, filter, expected, out var preset);
                Check(captured, "duplicate exact first-match");
                for (int i = 0; i < 4; i++)
                    Check(captured && preset.WithResponse((CollisionResponse)i) == early[i], "duplicate earlier than later and near-match " + i);
                Check(w.Materials.Length == filled, "duplicate no growth");
                int body = w.AddDynamic(shape, new Pose(Q.Identity, V3.Zero), 1, filter, late[3]);
                BodyCommands commands = default;
                bool cap = commands.Capture(ref w, body);
                Check(cap && commands.Original.Surface == late[3], "duplicate body authored late surface ID");
                if (cap)
                {
                    var v = commands.Original;
                    var options = new Options
                    {
                        Channels = BodyChannel.Response,
                        Response = CollisionResponse.Collide
                    };
                    Check(commands.Apply(ref w, body, options, v, v, v, out _) && w.Bodies[body].Material == early[0], "duplicate override canonical ID");
                    Check(commands.Apply(ref w, body, default, v, v, v, out _) && w.Bodies[body].Material == late[3], "duplicate restore exact late authored ID");
                }
                else
                {
                    Check(false, "duplicate override canonical ID");
                    Check(false, "duplicate restore exact late authored ID");
                }

                ColliderPreset.TryCreate(ref w, shape, filter, expected, out _);
                long allocated = GC.GetAllocatedBytesForCurrentThread();
                long native = PyMemory.Live;
                bool repeated = true;
                for (int i = 0; i < 64; i++)
                    repeated &= ColliderPreset.TryCreate(ref w, shape, filter, expected, out var a) && a.Surface == early[3];
                long spent = GC.GetAllocatedBytesForCurrentThread() - allocated;
                Check(repeated, "duplicate repeat correctly");
                Check(spent == 0, "duplicate warm zero managed bytes");
                Check(PyMemory.Live == native && w.Materials.Length == filled, "duplicate warm no native live/growth");
            }
            finally
            {
                w.Dispose();
                Check(PyMemory.Live == mem, "duplicate memory baseline");
            }
        }

        Console.WriteLine($"Material capacity: {checks - failures}/{checks}, {failures} failures, missed fresh captures {defects}.");
        if (failures != 0)
            throw new InvalidDataException("Material capacity regression.");
    }
}
