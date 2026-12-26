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
            var idle = new TypedTimeline { Name = "Idle", Duration = 8 };
            Fixture.Add<ImpulseTrack, ImpulseClip>(idle, 0, 1, default);
            File.WriteAllText(Path.Combine(directory, "Idle.json"), TimelineJson.Export(idle));
            File.WriteAllText(Path.Combine(directory, "tl.project.json"), TlJson.ExportProject(["Launch.json", "Idle.json"], [], 60));
            var library = Library(directory);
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
        }
        finally
        {
            Directory.Delete(directory, true);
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

    const string Example = """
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
