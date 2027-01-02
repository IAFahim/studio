using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.Json;
using Tl;
using Tl.Gen.Tlb;
using Tl.Mathematics;

namespace Py.Timeline.ServerTests;

static class JsonProof
{
    static byte[] Library(string directory)
    {
        using var project = TlJson.ReadProject(File.ReadAllBytes(Path.Combine(directory, "tl.project.json")));
        var root = project.RootElement;
        uint rate = root.GetProperty("tickRate").GetUInt32();
        var channels = root.GetProperty("channels").EnumerateArray().Select(c => c.GetString()!).ToArray();
        var sources = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var entry in root.GetProperty("timelines").EnumerateArray())
        {
            string file = entry.GetString()!;
            if (Path.GetFileName(file) != file || !file.EndsWith(".json", StringComparison.Ordinal))
                throw new InvalidDataException("Expected a local Timeline file: " + file);
            byte[] bytes = File.ReadAllBytes(Path.Combine(directory, file));
            using var document = JsonDocument.Parse(bytes);
            string name = document.RootElement.GetProperty("name").GetString()!;
            if (name + ".json" != file || !sources.TryAdd(name, bytes))
                throw new InvalidDataException("Duplicate or mismatched timeline " + name);
        }
        var manifest = LibraryBake.Manifest(sources.Keys.ToList(), channels, rate);
        var resolver = BakerAssemblyResolver.FromAssemblies([typeof(ImpulseTrack).Assembly, typeof(TlNoSettings<>).Assembly]);
        var kinds = LibraryBake.Kinds([typeof(ImpulseTrack).Assembly]);
        var parts = new List<LibraryPart>();
        foreach (var (name, bytes) in sources)
        {
            byte[] tlb = TimelineBaker.BakeJson(bytes, resolver, manifest: manifest);
            parts.Add(new LibraryPart
            {
                Name = name, Tlb = tlb, Kinds = LibraryBake.KindPayload(name, tlb, kinds),
                Next = checked((ushort)LibraryAssembler.NextOf(tlb))
            });
        }
        var settings = LibrarySettings.Default;
        settings.StackDepth = 1;
        settings.ChannelCount = channels.Length;
        return LibraryAssembler.Assemble(parts, rate, settings);
    }

    internal static float Run(string directory)
    {
        byte[] bytes = Library(directory);
        string json = File.ReadAllText(Path.Combine(directory, "py.rig.json"));
        using var rig = new PhysicsRig(bytes, PyRigJson.Build(bytes, json));
        rig.Step();
        Console.WriteLine($"Tick {rig.Tick} at {rig.TickRate} Hz, {rig.BodyCount} actors, digest {rig.Digest():X16}");
        for (int i = 0; i < rig.BodyCount; i++)
            Console.WriteLine($"{rig.Name(i)} {rig.Motion(i).Linear}");
        return rig.Motion(0).Linear.x;
    }

    internal static void Verify()
    {
        string directory = Directory.CreateTempSubdirectory("py-json-").FullName;
        try
        {
            var launch = new TypedTimeline { Name = "Launch", Duration = 8 };
            Fixture.Add<ImpulseTrack, ImpulseClip>(launch, 0, 1, new() { NewtonSeconds = new float3(6, 0, 0) });
            string asset = Path.Combine(directory, "Launch.json");
            File.WriteAllText(asset, TimelineJson.Export(launch));
            var delayed = new TypedTimeline { Name = "Delayed", Duration = 8 };
            Fixture.Add<ImpulseTrack, ImpulseClip>(delayed, 2, 3, new() { NewtonSeconds = new float3(8, 0, 0) });
            File.WriteAllText(Path.Combine(directory, "Delayed.json"), TimelineJson.Export(delayed));
            File.WriteAllText(Path.Combine(directory, "tl.project.json"), TlJson.ExportProject(["Launch.json", "Delayed.json"], [], 60));
            var library = Library(directory);
            ContactVersions(library);
            byte[] rig = PyRigJson.Build(library, Example);
            var json = PyRigJson.Export(library, rig, ["Ball"], []);
            string path = Path.Combine(directory, "py.rig.json");
            File.WriteAllText(path, json);
            if (Math.Abs(Run(directory) - 3f) > 0.0001f) throw new Exception("Expected a 6 N s impulse on 2 kg.");
            File.WriteAllText(path, json.Replace("\"mass\": 2", "\"mass\": 3"));
            if (Math.Abs(Run(directory) - 2f) > 0.0001f) throw new Exception("Changing the mass must affect the motion.");
            var edited = new TypedTimeline { Name = "Launch", Duration = 8 };
            Fixture.Add<ImpulseTrack, ImpulseClip>(edited, 0, 1, new() { NewtonSeconds = new float3(12, 0, 0) });
            File.WriteAllText(asset, TimelineJson.Export(edited));
            if (Math.Abs(Run(directory) - 4f) > 0.0001f) throw new Exception("Doubling the clip impulse must double the velocity.");
            Reject(directory, json.Replace("Launch", "Missing"), "Missing");
            Reject(directory, json.Replace("\"tickRate\": 60", "\"tickRate\": 30"), "tick");
            Reject(directory, json.Replace("\"mass\": 2", "\"mass\": -1"), "Ball");
            CharacterShapes(directory);
            IndependentJointStartup(directory);
            MaterialIdBoundary(library);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    static void MaterialIdBoundary(byte[] library)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var type = typeof(PhysicsRig);
        var worldField = type.GetField("world", flags)!;
        var spawn = type.GetMethod("Spawn", flags)!;
        var actorType = type.Assembly.GetType("Py.Timeline.RigActor", true)!;
        var shapeType = type.Assembly.GetType("Py.Timeline.RigShape", true)!;
        var bytes = PyRigJson.Build(library, Example);
        Material Value(float friction)
        {
            var material = Material.Default;
            material.Friction = friction;
            return material;
        }
        var last = Value(.12345f);
        var absent = Value(.23456f);

        bool Case(string label, int count, bool uniqueLast, Material wanted, bool reject, ushort expected, int resultCount)
        {
            long memory = PyMemory.Live;
            bool pass;
            using (var rig = new PhysicsRig(library, bytes))
            {
                var world = (World)worldField.GetValue(rig)!;
                int beforeBodies = world.BodyCount;
                try
                {
                    for (int i = 0; i < world.Materials.Length; i++)
                        if (world.Materials[i].Equals(last) || world.Materials[i].Equals(absent))
                            throw new Exception("Boundary material must be unique in the seed fixture.");
                    while (world.Materials.Length < count)
                    {
                        int at = world.Materials.Length;
                        var material = uniqueLast && at == ushort.MaxValue ? last : Material.Default;
                        if (world.AddMaterial(material) != at)
                            throw new Exception("Material seed ID differs from the actual table index.");
                    }
                }
                finally
                {
                    worldField.SetValue(rig, world);
                }
                var actor = Activator.CreateInstance(actorType, nonPublic: true)!;
                actorType.GetField("Name", flags)!.SetValue(actor, "Material boundary");
                actorType.GetField("Initial", flags)!.SetValue(actor, Pose.Identity);
                var shape = Activator.CreateInstance(shapeType, flags, null,
                    new object[] { (byte)1, V3.Zero, new V3(.5f, .5f, .5f), Filter.Default, wanted }, null)!;
                actorType.GetField("Shape", flags)!.SetValue(actor, shape);
                Exception? failure = null;
                try
                {
                    spawn.Invoke(rig, new[] { (object)beforeBodies, actor });
                }
                catch (TargetInvocationException error)
                {
                    failure = error.InnerException ?? error;
                }
                world = (World)worldField.GetValue(rig)!;
                pass = reject
                    ? failure is InvalidDataException && failure.Message == "Too many Py materials." &&
                      world.BodyCount == beforeBodies && world.Materials.Length == count && world.Materials[ushort.MaxValue].Equals(last)
                    : failure == null && world.BodyCount == beforeBodies + 1 && world.Materials.Length == resultCount &&
                      world.Bodies[beforeBodies].Material == expected && world.Materials[expected].Equals(wanted);
                Console.WriteLine($"Material ID {label}: {(pass ? "pass" : "fail")}, table {world.Materials.Length}, {failure?.GetType().Name ?? "no error"}.");
            }
            if (PyMemory.Live != memory) throw new Exception("Material boundary test leaked native Py memory.");
            return pass;
        }

        int passed = 0;
        if (Case("append final", ushort.MaxValue, false, last, false, ushort.MaxValue, ushort.MaxValue + 1)) passed++;
        if (Case("reuse final", ushort.MaxValue + 1, true, last, false, ushort.MaxValue, ushort.MaxValue + 1)) passed++;
        if (Case("reject full unseen", ushort.MaxValue + 1, true, absent, true, 0, ushort.MaxValue + 1)) passed++;
        if (Case("reuse earlier at full", ushort.MaxValue + 1, true, Material.Default, false, 0, ushort.MaxValue + 1)) passed++;
        if (passed != 4) throw new Exception($"Material ID boundary: {passed}/4 cases passed.");
        Console.WriteLine("Material ID boundary: 4/4 cases passed.");
    }

    static void IndependentJointStartup(string directory)
    {
        string path = Directory.CreateDirectory(Path.Combine(directory, "joint-only")).FullName;
        var timeline = new TypedTimeline { Name = "JointOnly", Duration = 12 };
        Fixture.Add<JointEnabledTrack, JointEnabledClip>(timeline, 0, 3, new() { Enabled = false });
        File.WriteAllText(Path.Combine(path, "JointOnly.json"), TimelineJson.Export(timeline));
        File.WriteAllText(Path.Combine(path, "tl.project.json"), TlJson.ExportProject(["JointOnly.json"], [], 60));
        var library = Library(path);
        long memory = PyMemory.Live;
        for (int version = 5; version <= 7; version++)
        {
            var document = JsonNode.Parse(Example)!.AsObject();
            document["version"] = version;
            document["gravity"] = JsonNode.Parse("[0,0,0]");
            var actors = document["actors"]!.AsArray();
            var ball = actors[0]!.AsObject();
            ball["director"] = false;
            ball["starts"] = new JsonArray();
            ball["slots"] = new JsonArray();
            var anchor = ball.DeepClone();
            anchor["key"] = "Anchor";
            anchor["mode"] = 0;
            anchor["authored"]!["position"]![0] = -3;
            anchor["initial"]!["position"]![0] = -3;
            actors.Add(anchor);
            var neighbor = anchor.DeepClone();
            neighbor["key"] = "Neighbor";
            neighbor["authored"]!["position"]![0] = 12;
            neighbor["initial"]!["position"]![0] = 12;
            actors.Add(neighbor);
            var joint = JsonNode.Parse("""
                {"key":"Joint","owner":null,"starts":[{"timeline":"JointOnly","at":0}],
                 "bodyA":"Anchor","bodyB":"Ball","type":2,"enabled":true,
                 "enableLimit":false,"enableMotor":false,"enableDrive":false,
                 "frameA":{"position":[3,0,0],"rotation":[0,0,0,1]},
                 "frameB":{"position":[0,0,0],"rotation":[0,0,0,1]},
                 "minDistance":0,"maxDistance":0,"lowerAngle":0,"upperAngle":0,
                 "motorSpeed":0,"maxMotorTorque":0,"breakImpulse":0,
                 "targetPosition":0,"stiffness":0,"damping":0,"maxForce":0}
                """)!;
            document["joints"]!.AsArray().Add(joint);
            byte[] bytes = PyRigJson.Build(library, document.ToJsonString());
            string exported = PyRigJson.Export(library, bytes, ["Ball", "Anchor", "Neighbor"], ["Joint"]);
            if (!bytes.AsSpan().SequenceEqual(PyRigJson.Build(library, exported)))
                throw new Exception("Joint-only JSON round trip failed.");
            using (var rig = new PhysicsRig(library, bytes))
            {
                if (rig.GetJoint(0).Enabled != 1) throw new Exception("Expected authored enabled hinge.");
                using var checkpoint = rig.Capture();
                var states = new ulong[12];
                var enabled = new byte[12];
                for (int i = 0; i < states.Length; i++)
                {
                    rig.Step();
                    enabled[i] = rig.GetJoint(0).Enabled;
                    states[i] = rig.StateDigest();
                    if (rig.Body(2).Pose.pos.x != 12f) throw new Exception("Unrelated actor was moved.");
                }
                if (!enabled.Contains((byte)0) || enabled[^1] != 1)
                    throw new Exception("Joint-only timeline did not disable and restore its hinge.");
                rig.Restore(checkpoint);
                for (int i = 0; i < states.Length; i++)
                {
                    rig.Step();
                    if (rig.StateDigest() != states[i] || rig.GetJoint(0).Enabled != enabled[i])
                        throw new Exception("Joint-only checkpoint replay diverged.");
                }
                Console.WriteLine($"Joint-only V{version}: enabled {string.Join("", enabled)}, replay {states[^1]:X16}.");
            }
            joint["starts"] = new JsonArray();
            try
            {
                using var rejected = new PhysicsRig(library, PyRigJson.Build(library, document.ToJsonString()));
                throw new Exception("A rig without any startup timeline was accepted.");
            }
            catch (InvalidDataException error) when (error.Message.Contains("Play On Awake")) { }
            if (PyMemory.Live != memory) throw new Exception("Joint-only loading leaked native Py memory.");
        }
    }

    static void ContactVersions(byte[] library)
    {
        var document = JsonNode.Parse(Example)!.AsObject();
        var actors = document["actors"]!.AsArray();
        var ball = actors[0]!;
        ball["starts"]![0]!["timeline"] = "Delayed";
        ball["slots"]![0]!["timeline"] = "Delayed";
        var trigger = ball.DeepClone();
        trigger["key"] = "Sensor";
        trigger["mode"] = 0;
        trigger["collider"]!["response"] = 2;
        trigger["starts"] = new JsonArray();
        trigger["slots"] = new JsonArray();
        trigger["director"] = false;
        actors.Add(trigger);
        var rule = JsonNode.Parse("""
            {"timeline":"Delayed","onlyOther":null,"target":null,"otherLayers":1,
             "instanceKey":0,"when":1,"contacts":1,"receiver":0}
            """)!.AsObject();
        ball["contacts"]!.AsArray().Add(rule);
        Check(PyContactAction.Start);
        rule["action"] = 1;
        rule["signalId"] = 0;
        RejectDowngrade();
        rule.Remove("action");
        RejectDowngrade();
        rule.Remove("signalId");
        rule["action"] = 0;
        RejectDowngrade();
        document["version"] = 6;
        rule["signalId"] = 0;
        Check(PyContactAction.Start);
        rule["action"] = 1;
        Check(PyContactAction.Stop);
        rule["action"] = 2;
        rule["timeline"] = null;
        rule["signalId"] = 42;
        Check(PyContactAction.Signal);

        void Check(PyContactAction action)
        {
            var bytes = PyRigJson.Build(library, document.ToJsonString());
            string exported = PyRigJson.Export(library, bytes, ["Ball", "Sensor"], []);
            using var host = new PhysicsRig(library, PyRigJson.Build(library, exported));
            host.Step();
            long starts = action == PyContactAction.Start ? 1 : 0;
            if (host.ContactStarts != starts) throw new Exception($"Unexpected contact starts for {action}");
            if (action == PyContactAction.Signal && (host.GetSignals(0).Length != 1 || host.GetSignals(0)[0].Id != 42))
                throw new Exception("Missing contact signal");
            host.Step();
            host.Step();
            float expected = action == PyContactAction.Stop ? 0 : 4;
            if (Math.Abs(host.Motion(0).Linear.x - expected) > 0.0001f)
                throw new Exception($"Unexpected velocity after {action}: {host.Motion(0).Linear.x}");
            Console.WriteLine($"Version {document["version"]} {action} read by the host.");
        }

        void RejectDowngrade()
        {
            try
            {
                var bytes = PyRigJson.Build(library, document.ToJsonString());
                using var host = new PhysicsRig(library, bytes);
                host.Step();
                throw new Exception($"Version 5 ignored incompatible contact fields and started {host.ContactStarts} Timelines.");
            }
            catch (InvalidDataException error) when (error.Message.Contains("version 6"))
            {
                Console.WriteLine(error.Message);
            }
        }
    }

    static void Reject(string directory, string json, string expected)
    {
        File.WriteAllText(Path.Combine(directory, "py.rig.json"), json);
        try
        {
            Run(directory);
            throw new Exception("Expected rejection mentioning " + expected);
        }
        catch (InvalidDataException error) when (error.Message.Contains(expected, StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("Rejected: " + error.Message);
        }
    }

    static void CharacterShapes(string directory)
    {
        var slide = new TypedTimeline { Name = "Launch", Duration = 8 };
        Fixture.Add<ShapeTrack, ShapeClip>(slide, 0, 4, new() { Preset = 1 });
        File.WriteAllText(Path.Combine(directory, "Launch.json"), TimelineJson.Export(slide));
        var barrier = new TypedTimeline { Name = "Delayed", Duration = 12 };
        Fixture.Add<PlatformMoveTrack, PlatformMoveClip>(barrier, 1, 8, new() { FromOffset = new float3(0, -4, 0), ToOffset = new float3(0, -4, 0) });
        File.WriteAllText(Path.Combine(directory, "Delayed.json"), TimelineJson.Export(barrier));
        var lift = new TypedTimeline { Name = "Lift", Duration = 32 };
        Fixture.Add<PlatformMoveTrack, PlatformMoveClip>(lift, 2, 24, new() { ToOffset = new float3(0, 0.46f, 0), Hold = true });
        File.WriteAllText(Path.Combine(directory, "Lift.json"), TimelineJson.Export(lift));
        var missing = new TypedTimeline { Name = "MissingSlot", Duration = 8 };
        Fixture.Add<ShapeTrack, ShapeClip>(missing, 0, 4, new() { Preset = 2 });
        File.WriteAllText(Path.Combine(directory, "MissingSlot.json"), TimelineJson.Export(missing));
        File.WriteAllText(Path.Combine(directory, "tl.project.json"), TlJson.ExportProject(["Launch.json", "Delayed.json", "Lift.json", "MissingSlot.json"], [], 60));
        var library = Library(directory);
        var document = JsonNode.Parse(Example)!.AsObject();
        document["version"] = 7;
        var actors = document["actors"]!.AsArray();
        var runner = actors[0]!.AsObject();
        runner["mode"] = 3;
        runner["character"] = JsonNode.Parse("""
            {
                "belongsTo": 1, "collidesWith": 4294967295, "groupIndex": 0, "gravity": [0,0,0],
                "radius": 0.4, "height": 2, "evaluateGrounding": false,
                "snapToGround": false, "groundSnappingDistance": 0, "enhancedGroundPrecision": false,
                "maxGroundedSlopeDotProduct": 0, "detectMovementCollisions": true, "decollideFromOverlaps": true,
                "projectVelocityOnInitialOverlaps": false, "maxContinuousCollisionsIterations": 4, "maxOverlapDecollisionIterations": 4,
                "discardMovementWhenExceedMaxIterations": false, "killVelocityWhenExceedMaxIterations": false, "detectObstructionsForParentBodyMovement": false,
                "simulateDynamicBody": false, "mass": 1, "rotationSharpness": 0,
                "groundMaxSpeed": 0, "groundedMovementSharpness": 0, "airAcceleration": 0,
                "airMaxSpeed": 0, "airDrag": 0, "jumpSpeed": 0,
                "preventAirAccelerationAgainstUngroundedHits": false, "rotateWithParent": false, "stepHandling": false,
                "maxStepHeight": 0, "extraStepChecksDistance": 0, "characterWidthForStepGroundingCheck": 0,
                "preventGroundingWhenMovingTowardsNoGrounding": false, "hasMaxDownwardSlopeChangeAngle": false, "maxDownwardSlopeChangeAngle": 0,
                "constrainVelocityToGroundPlane": false, "hasProfile": false,
                "capsules": [{"radius":0.5,"height":1}]
            }
            """);
        var other = runner.DeepClone();
        other["key"] = "Neighbor";
        other["initial"]!["position"]![0] = 4;
        other["character"]!["capsules"]![0]!["radius"] = 0.25f;
        actors.Add(other);
        BoundMovement(directory, document.DeepClone());
        CharacterDigestProof.Run(library, document);
        var bytes = PyRigJson.Build(library, document.ToJsonString());
        var json = PyRigJson.Export(library, bytes, ["Ball", "Neighbor"], []);
        if (!bytes.AsSpan().SequenceEqual(PyRigJson.Build(library, json))) throw new Exception("Capsule round trip failed.");
        var invalid = document.DeepClone();
        invalid["actors"]![1]!["character"]!["capsules"]![0]!["height"] = 0.1f;
        try
        {
            using var rejected = new PhysicsRig(library, PyRigJson.Build(library, invalid.ToJsonString()));
            throw new Exception("A shorter capsule than its diameter must fail.");
        }
        catch (InvalidDataException error) when (error.Message.Contains("Neighbor"))
        {
            Console.WriteLine("Rejected: " + error.Message);
        }
        void RejectJson(JsonNode input, string expected)
        {
            try
            {
                PyRigJson.Build(library, input.ToJsonString());
                throw new Exception("Expected rejection mentioning " + expected);
            }
            catch (InvalidDataException error) when (error.Message.Contains(expected))
            {
                Console.WriteLine("Rejected: " + error.Message);
            }
        }

        var malformed = document.DeepClone();
        var first = malformed["actors"]![0]!["character"]!;
        first["capsules"] = null;
        RejectJson(malformed, "Ball");
        first["capsules"] = JsonNode.Parse("[{}]");
        RejectJson(malformed, "Ball");
        var wrongSlot = document.DeepClone();
        wrongSlot["actors"]![1]!["starts"]![0]!["timeline"] = "MissingSlot";
        wrongSlot["actors"]![1]!["slots"]![0]!["timeline"] = "MissingSlot";
        try
        {
            using var missingRig = new PhysicsRig(library, PyRigJson.Build(library, wrongSlot.ToJsonString()));
            missingRig.Step();
            throw new Exception("Missing character slot 2 silently selected the original capsule.");
        }
        catch (InvalidDataException error) when (error.Message.Contains("Neighbor") && error.Message.Contains("2"))
        {
            Console.WriteLine("Rejected: " + error.Message);
        }

        var legacy = document.DeepClone();
        legacy["version"] = 6;
        RejectJson(legacy, "version 7");
        legacy["actors"]![0]!["character"]!.AsObject().Remove("capsules");
        legacy["actors"]![1]!["character"]!.AsObject().Remove("capsules");
        ulong? baseline = null;
        foreach (int version in new[] { 5, 6, 7 })
        {
            legacy["version"] = version;
            var plain = PyRigJson.Build(library, legacy.ToJsonString());
            if (!plain.AsSpan().SequenceEqual(PyRigJson.Build(library, PyRigJson.Export(library, plain, ["Ball", "Neighbor"], []))))
                throw new Exception($"Version {version} did not preserve a character without presets.");
            using var plainRig = new PhysicsRig(library, plain);
            int stand = plainRig.Body(0).Shape;
            plainRig.Step();
            baseline ??= plainRig.StateDigest();
            if (baseline != plainRig.StateDigest()) throw new Exception($"Character state changed with format {version}.");
            if (plainRig.Body(0).Shape != stand) throw new Exception("A character without presets changed shape.");
        }

        using var rig = new PhysicsRig(library, bytes);
        using var before = rig.Capture();
        int original = rig.Body(0).Shape;
        int neighbor = rig.Body(1).Shape;
        rig.Step();
        if (rig.Body(0).Shape == original || rig.Body(1).Shape == neighbor || rig.Body(0).Shape == rig.Body(1).Shape)
            throw new Exception("Shape 1 must resolve independently for each character.");
        using var image = rig.Capture();
        ulong inside = rig.StateDigest();
        for (int i = 0; i < 6; i++) rig.Step();
        if (rig.Body(0).Shape != original || rig.Body(1).Shape != neighbor) throw new Exception("Character shape did not reset.");
        ulong after = rig.StateDigest();
        rig.Restore(image);
        if (rig.StateDigest() != inside) throw new Exception("Active shape lost on restore.");
        for (int i = 0; i < 6; i++) rig.Step();
        if (rig.StateDigest() != after) throw new Exception("Character replay diverged.");
        void Replay()
        {
            rig.Restore(image);
            for (int i = 0; i < 6; i++) rig.Step();
        }
        Replay();
        var memory = Benchmark.Allocations(Replay);
        if (memory.Managed != 0 || memory.Native != 0 || rig.StateDigest() != after)
            throw new Exception($"Character replay allocated {memory} or changed the final digest.");

        rig.Restore(before);
        rig.Step();
        if (rig.StateDigest() != inside) throw new Exception("Shape selection differs after rewinding before the first clip.");
        var roof = JsonNode.Parse(Example)!["actors"]![0]!.DeepClone();
        roof["key"] = "Bar";
        roof["mode"] = 2;
        roof["starts"]![0]!["timeline"] = "Delayed";
        roof["slots"]![0]!["timeline"] = "Delayed";
        roof["authored"]!["position"]![1] = 7.75f;
        roof["initial"]!["position"]![1] = 7.75f;
        roof["collider"]!["size"] = JsonNode.Parse("[1,0.5,1]");
        actors.Insert(0, roof);
        using var tunnel = new PhysicsRig(library, PyRigJson.Build(library, document.ToJsonString()));
        int standing = tunnel.Body(1).Shape;
        int clear = tunnel.Body(2).Shape;
        tunnel.Step();
        int low = tunnel.Body(1).Shape;
        if (standing == low) throw new Exception("Slide did not start.");
        for (int i = 0; i < 5; i++) tunnel.Step();
        if (tunnel.Body(1).Shape != low || tunnel.Body(2).Shape != clear)
            throw new Exception("Only the character under the bar must wait to stand.");
        using var blocked = tunnel.Capture();
        for (int i = 0; i < 6; i++) tunnel.Step();
        if (tunnel.Body(1).Shape != standing) throw new Exception("Blocked exit was not retried.");
        ulong outside = tunnel.StateDigest();
        tunnel.Restore(blocked);
        for (int i = 0; i < 6; i++) tunnel.Step();
        if (outside != tunnel.StateDigest()) throw new Exception("Blocked exit replay diverged.");
        tunnel.Restore(blocked);
        tunnel.Step([new RigInput(1, StartSlot: 1)]);
        for (int i = 0; i < 3; i++) tunnel.Step();
        if (tunnel.Body(1).Shape != low) throw new Exception("The pending exit replaced a newer slide.");
        tunnel.Step();
        if (tunnel.Body(1).Shape != standing) throw new Exception("The replacement slide outlived its clip.");

        roof["starts"]![0]!["timeline"] = "Lift";
        roof["slots"]![0]!["timeline"] = "Lift";
        roof["authored"]!["position"]![1] = 1.49f;
        roof["initial"]!["position"]![1] = 1.49f;
        roof["collider"]!["size"] = JsonNode.Parse("[6,0.5,6]");
        var control = runner["character"]!;
        control["gravity"]![1] = -10;
        control["evaluateGrounding"] = true;
        control["snapToGround"] = true;
        control["groundSnappingDistance"] = 0.2f;
        control["maxGroundedSlopeDotProduct"] = 0.7f;
        var elevated = document.DeepClone();
        var floor = elevated["actors"]![0]!;
        floor["starts"]!.AsArray().Clear();
        floor["initial"]!["position"]![1] = 127.5f;
        floor["authored"]!["position"]![1] = 127.5f;
        floor["collider"]!["size"] = JsonNode.Parse("[6,0.5,6]");
        elevated["actors"]![1]!["initial"]!["position"]![1] = 128;
        using (var grounded = new PhysicsRig(library, PyRigJson.Build(library, elevated.ToJsonString())))
        {
            int full = grounded.Body(1).Shape;
            grounded.Step();
            if (grounded.Body(1).Shape == full) throw new Exception("Changing width on a high floor was blocked.");
            for (int i = 0; i < 4; i++) grounded.Step();
            if (!grounded.GetCharacter(1).IsGrounded || grounded.Body(1).Shape != full)
                throw new Exception("The character must stand on the high floor.");
        }

        FirstStaticSupport(directory, elevated);

        using var ride = new PhysicsRig(library, PyRigJson.Build(library, document.ToJsonString()));
        int tall = ride.Body(1).Shape;
        for (int i = 0; i < 4; i++) ride.Step();
        if (ride.GetCharacter(1).Parent != 0 || ride.Body(1).Shape == tall)
            throw new Exception("The sliding character must be grounded on the lift.");
        using var rising = ride.Capture();
        float y = ride.Body(1).Pose.pos.y;
        ride.Step();
        if (ride.Body(1).Shape != tall || ride.Body(1).Pose.pos.y <= y)
            throw new Exception("The rider must stand on the first clear tick while the lift rises.");
        ulong grown = ride.StateDigest();
        ride.Restore(rising);
        ride.Step();
        if (ride.StateDigest() != grown) throw new Exception("Rising exit replay diverged.");
        Console.WriteLine($"Two character capsule lists, restore and replay {after:X16}.");
    }

    static void FirstStaticSupport(string directory, JsonNode scene)
    {
        string assets = Path.Combine(directory, "first-static-support");
        Directory.CreateDirectory(assets);
        var walk = new TypedTimeline { Name = "GroundedWalk", Duration = 16 };
        Fixture.Add<MovementTrack, MovementClip>(walk, 0, 15, new() { Forward = 0.25f });
        File.WriteAllText(Path.Combine(assets, "GroundedWalk.json"), TimelineJson.Export(walk));
        File.WriteAllText(Path.Combine(assets, "tl.project.json"), TlJson.ExportProject(["GroundedWalk.json"], [], 60));
        var library = Library(assets);
        int failures = 0;
        foreach (int version in new[] { 5, 6, 7 })
        foreach (float height in new[] { 0f, 128f })
        {
            var fixture = scene.DeepClone();
            fixture["version"] = version;
            var actors = fixture["actors"]!.AsArray();
            var floor = actors[0]!.DeepClone();
            var runner = actors[1]!.DeepClone();
            floor["mode"] = 0;
            floor["director"] = false;
            floor["starts"] = new JsonArray();
            floor["slots"] = new JsonArray();
            floor["initial"]!["position"]![0] = 0;
            floor["initial"]!["position"]![1] = height - 0.5f;
            floor["authored"] = floor["initial"]!.DeepClone();
            floor["collider"]!["size"] = JsonNode.Parse("[4,0.5,4]");
            var secondFloor = floor.DeepClone();
            secondFloor["key"] = "SecondFloor";
            secondFloor["initial"]!["position"]![0] = 20;
            secondFloor["authored"] = secondFloor["initial"]!.DeepClone();

            runner["initial"]!["position"]![0] = 0;
            runner["initial"]!["position"]![1] = height;
            runner["authored"] = runner["initial"]!.DeepClone();
            runner["starts"]![0]!["timeline"] = "GroundedWalk";
            runner["slots"]![0]!["timeline"] = "GroundedWalk";
            var control = runner["character"]!.AsObject();
            control["gravity"]![1] = -9.81f;
            control["groundMaxSpeed"] = 6;
            control["groundedMovementSharpness"] = 10;
            control["airAcceleration"] = 6;
            control["airMaxSpeed"] = 6;
            if (version == 7) control["capsules"] = new JsonArray();
            else control.Remove("capsules");
            var neighbor = runner.DeepClone();
            neighbor["key"] = "Neighbor";
            neighbor["initial"]!["position"]![0] = 20;
            var unsupported = runner.DeepClone();
            unsupported["key"] = "Unsupported";
            unsupported["initial"]!["position"]![0] = 40;
            actors.Clear();
            actors.Add(floor);
            actors.Add(secondFloor);
            actors.Add(runner);
            actors.Add(neighbor);
            actors.Add(unsupported);
            var bytes = PyRigJson.Build(library, fixture.ToJsonString());
            var exported = PyRigJson.Export(library, bytes, actors.Select(x => x!["key"]!.GetValue<string>()).ToArray(), []);
            if (!bytes.AsSpan().SequenceEqual(PyRigJson.Build(library, exported)))
                throw new InvalidDataException("First support fixture did not round trip.");

            using var rig = new PhysicsRig(library, bytes);
            rig.Step();
            bool supported = true;
            for (int id = 2; id < 4; id++)
            {
                var state = rig.GetCharacter(id);
                float y = rig.Body(id).Pose.pos.y - height;
                bool good = state.IsGrounded && state.GroundHit.Body == id - 2 && y is >= 0 and < 0.03f &&
                    MathF.Abs(state.RelativeVelocity.y) < 0.00001f;
                supported &= good;
                Console.WriteLine($"First static floor V{version} height {height} body {id}: grounded={state.IsGrounded}, support={state.GroundHit.Body}, dy={y:R}, vy={state.RelativeVelocity.y:R}, tick={rig.Tick}");
            }
            var free = rig.GetCharacter(4);
            float freeY = rig.Body(4).Pose.pos.y - height;
            bool falls = !free.IsGrounded && freeY < 0 && free.RelativeVelocity.y < 0 && rig.Tick == 1;
            Console.WriteLine($"No-floor control V{version} height {height}: grounded={free.IsGrounded}, dy={freeY:R}, vy={free.RelativeVelocity.y:R}, tick={rig.Tick}");
            if (!supported || !falls) { failures++; continue; }

            using var replay = new PhysicsRig(library, bytes);
            using var before = replay.Capture();
            var states = new ulong[12];
            for (int tick = 0; tick < states.Length; tick++)
            {
                replay.Step();
                states[tick] = replay.StateDigest();
                if (tick == 0 && states[tick] != rig.StateDigest())
                    throw new InvalidDataException("Initial checkpoint changed the first tick.");
            }
            replay.Restore(before);
            for (int tick = 0; tick < states.Length; tick++)
            {
                replay.Step();
                if (replay.StateDigest() != states[tick] || replay.Tick != tick + 1)
                    throw new InvalidDataException($"First static support replay diverged at {tick + 1}.");
            }
            for (int tick = 0; tick < 60; tick++) replay.Step();
            void Warm()
            {
                for (int tick = 0; tick < 60; tick++) replay.Step();
            }
            Warm();
            var memory = Benchmark.Allocations(Warm);
            if (memory.Managed != 0 || memory.Native != 0)
                throw new InvalidDataException($"First static support warm playback allocated {memory}.");
        }
        if (failures != 0)
            throw new InvalidDataException($"First character query missed ready static support in {failures} of 6 scenes.");
    }

    static void BoundMovement(string directory, JsonNode scene)
    {
        string[] names = ["Walk__tl_actor10", "Walk__tl_actor01", "Gate"];
        var gate = new TypedTimeline { Name = names[2], Duration = 90 };
        Fixture.Add<PlatformMoveTrack, PlatformMoveClip>(gate, 40, 50, new() { ToOffset = new float3(0, 7, 0), Hold = true });
        File.WriteAllText(Path.Combine(directory, "Gate.json"), TimelineJson.Export(gate));
        var actors = scene["actors"]!.AsArray();
        for (int i = 0; i < 2; i++)
        {
            var walk = new TypedTimeline { Name = names[i], Duration = 90 };
            Fixture.Add<MovementTrack, MovementClip>(walk, 0, 89, new() { Right = i == 0 ? 1 : -1 });
            File.WriteAllText(Path.Combine(directory, names[i] + ".json"), TimelineJson.Export(walk));
            var actor = actors[i]!;
            actor["starts"]![0]!["timeline"] = names[i];
            actor["slots"]![0]!["timeline"] = names[i];
            actor["character"]!["airAcceleration"] = 24;
            actor["character"]!["airMaxSpeed"] = 6;
            actor["initial"]!["position"]![2] = i * 4;
        }
        var wall = JsonNode.Parse(Example)!["actors"]![0]!.DeepClone();
        wall["key"] = "Gate";
        wall["mode"] = 2;
        wall["starts"]![0]!["timeline"] = names[2];
        wall["slots"]![0]!["timeline"] = names[2];
        wall["initial"]!["position"]![0] = 2;
        wall["authored"]!["position"]![0] = 2;
        wall["collider"]!["size"] = JsonNode.Parse("[0.5,4,2]");
        actors.Insert(0, wall);
        File.WriteAllText(Path.Combine(directory, "tl.project.json"), TlJson.ExportProject(names.Select(name => name + ".json").ToArray(), [], 60));
        var library = Library(directory);
        var bytes = PyRigJson.Build(library, scene.ToJsonString());
        using var rig = new PhysicsRig(library, bytes);
        for (int i = 0; i < 38; i++) rig.Step();
        float blocked = rig.Body(1).Pose.pos.x;
        float neighbor = rig.Body(2).Pose.pos.x;
        if (Math.Abs(blocked - (2f - 0.5f - 0.4f - 0.01f)) > 0.001f || neighbor >= 2f)
            throw new Exception($"Movement must stop at the wall while its neighbor walks left. X={blocked}, {neighbor}.");
        using var checkpoint = rig.Capture();
        for (int i = 0; i < 46; i++) rig.Step();
        float released = rig.Body(1).Pose.pos.x;
        if (rig.Body(0).Pose.pos.y - 4 <= rig.Body(1).Pose.pos.y + 2 || released <= 2.5f || rig.Body(2).Pose.pos.x >= neighbor)
            throw new Exception($"Both characters must keep walking when the gate opens. Gate Y={rig.Body(0).Pose.pos.y}, X={released}, neighbor X={rig.Body(2).Pose.pos.x}.");
        ulong expected = rig.StateDigest();
        rig.Restore(checkpoint);
        for (int i = 0; i < 46; i++) rig.Step();
        if (rig.StateDigest() != expected) throw new Exception("Movement through the gate diverged after restore.");
        Console.WriteLine($"Two Movement targets, blocked at {blocked:R}, released at {released:R}, replay {expected:X16}.");
    }

    internal const string Example = """
        {
          "version": 5, "tickRate": 60, "capacity": 64, "solverIterations": 4, "substeps": 1,
          "gravity": [0, -9.81, 0],
          "actors": [{
            "key": "Ball", "mode": 1,
            "authored": { "position": [0,2,0], "rotation": [0,0,0,1] },
            "initial": { "position": [0,2,0], "rotation": [0,0,0,1] },
            "collider": {
              "shape": 0, "center": [0,0,0], "size": [1,1,1],
              "belongsTo": 1, "collidesWith": 4294967295, "groupIndex": 0,
              "friction": 0.5, "restitution": 0, "frictionCombine": 0,
              "restitutionCombine": 0, "response": 0, "customTags": 0
            },
            "mass": 2, "initialLinearVelocity": [0,0,0], "initialAngularVelocity": [0,0,0],
            "linearDamping": 0, "angularDamping": 0, "gravityFactor": 1,
            "reportTriggers": false, "overrideMotion": true, "director": true,
            "starts": [{"timeline":"Launch","at":0}], "slots": [{"timeline":"Launch"}],
            "presets": [], "contacts": []
          }],
          "optionOrder": [], "joints": [], "profileOrder": [], "vehicleOrder": []
        }
        """;
}
