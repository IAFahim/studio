using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Combat;
using Sv.Columns;
using Tl;
using Tl.Gen.Tlb;
using Xunit;

public class ImmunityTests
{
    static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));

    static byte[] Bytes(string file) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, file));

    sealed record Entity(string Name, string Template, LaneValue[] Lanes);
    sealed record LaneValue(string Lane, int Value);
    sealed record Initial(int Schema, int Capacity, Entity[] Entities);

    static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };

    static (byte[] Library, string Target, ushort Timeline, ushort Tick) Bake(string guard, string sceneJson, int hit)
    {
        var game = typeof(ImmunityClip).Assembly;
        var resolver = BakerAssemblyResolver.FromAssemblies([typeof(TimelineWorld).Assembly, game]);
        using var project = TlJson.ReadProject(Bytes("tl.project.json"));
        var root = project.RootElement;
        var rate = root.GetProperty("tickRate").GetUInt32();
        var channels = root.GetProperty("channels").EnumerateArray().Select(item => item.GetString()).ToArray();
        var tlb = TimelineBaker.BakeJson(guard, resolver);
        var timeline = TimelineJson.Read(tlb, resolver);
        var name = timeline.Name;
        if (root.GetProperty("timelines").GetArrayLength() != 1 || root.GetProperty("timelines")[0].GetString() != name + ".json" ||
            timeline.Tracks.Count != 1 || timeline.Tracks[0].Clips.Count != 1 ||
            timeline.Tracks[0].Clips[0].Type != typeof(ImmunityClip) || timeline.Loops || timeline.Hold || timeline.Next != null)
            throw new InvalidDataException("Expected one non-looping immunity timeline in the project.");

        var clip = timeline.Tracks[0].Clips[0];
        if (clip.Data == null || MemoryMarshal.Read<ImmunityClip>(clip.Data).ChannelMask != 1 << hit)
            throw new InvalidDataException("The clip's ChannelMask must select only the Physical channel.");

        var manifest = LibraryBake.Manifest([name], channels, rate);
        var scene = TlScene.Read(Encoding.UTF8.GetBytes(sceneJson), resolver, manifest);
        if (scene.Project != "tl.project.json" || scene.Entities.Count != 1 ||
            string.IsNullOrWhiteSpace(scene.Entities[0].Name) || scene.Entities[0].Play.Count != 1 ||
            scene.Columns.Count != 0 || scene.Requests.Count != 0 || scene.Direction.Count != 0)
            throw new InvalidDataException("Expected one named director with one Play On Awake binding.");

        var (id, tick) = scene.Entities[0].Play[0];
        var part = new LibraryPart
        {
            Name = name,
            Tlb = tlb,
            Kinds = LibraryBake.KindPayload(name, tlb, LibraryBake.Kinds([game]))
        };
        return (LibraryAssembler.Assemble([part], rate, LibrarySettings.Default), scene.Entities[0].Name, id, tick);
    }

    static Dictionary<string, int> Spawn(Initial initial, CompiledPack pack, ColumnWorld world)
    {
        var slots = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var entity in initial.Entities)
        {
            if (string.IsNullOrWhiteSpace(entity.Name) || slots.ContainsKey(entity.Name))
                throw new InvalidDataException("Expected unique nonempty Columns entity names: " + entity.Name);
            var slot = world.Spawn(pack.Template(entity.Template));
            slots.Add(entity.Name, slot);
            var seen = new HashSet<int>();
            foreach (var entry in entity.Lanes)
            {
                var lane = pack.Lane(entry.Lane);
                if (!seen.Add(lane)) throw new InvalidDataException(entity.Name + " repeats lane " + entry.Lane);
                world.Set(slot, lane, entry.Value);
            }
        }
        return slots;
    }

    static (int Player, int Ally)[] Hits(string guard, string scene, string packJson, string initialJson)
    {
        var source = PackJson.Read(packJson);
        using var pack = source.Compile();
        var health = pack.Lane("Health");
        var immune = pack.Lane("ImmuneMask");
        var hit = pack.Channel("Physical");
        if (!source.Rules.OfType<DenyByMaskRule>().Any(rule => rule.Lane == "ImmuneMask" && !rule.ByKind))
            throw new InvalidDataException("ImmuneMask must block channels with denyByMask.");

        if (!source.Rules.OfType<FlowRule>().Any(rule => rule.Lane == "Health" && rule.Subtract.Contains("Physical")))
            throw new InvalidDataException("Expected a Health flow that subtracts Physical.");

        var binding = Bake(guard, scene, hit);
        var initial = JsonSerializer.Deserialize<Initial>(initialJson, Options);
        if (initial?.Schema != 1 || initial.Capacity < ColumnWorld.Rows)
            throw new InvalidDataException("Expected Columns schema 1 and at least 64 slots.");
        using var world = new ColumnWorld(pack, initial.Capacity);
        var slots = Spawn(initial, pack, world);
        if (!slots.TryGetValue(binding.Target, out var target))
            throw new InvalidDataException("Missing Columns entity for director " + binding.Target);
        if (!slots.TryGetValue("Player", out var player) || !slots.TryGetValue("Ally", out var ally))
            throw new InvalidDataException("Expected both Player and Ally for the hit trace.");
        if (world.Get(target, immune) != 0)
            throw new InvalidDataException("The sample owns the target's initially empty ImmuneMask.");

        using var timeline = new TimelineWorld(binding.Library);
        using var players = new PlaybackTable(1);
        using var kinds = new KindStore(timeline, players);
        var effect = new Tl.Generated.TlAuto_Binding_Tests { Immunity = new Immunity[1] };
        players.Start(0, binding.Timeline, binding.Tick);
        var trace = new (int Player, int Ally)[6];
        for (int tick = 0; tick < trace.Length; tick++)
        {
            timeline.Tick(players, true);
            effect.Run(timeline, players, true);
            world.Set(target, immune, effect.Immunity[0].Mask);
            world.Writer(0).Send(player, hit, 10);
            world.Writer(0).Send(ally, hit, 10);
            world.Step();
            trace[tick] = (world.Get(player, health), world.Get(ally, health));
        }
        return trace;
    }

    [Fact]
    public void PlayerIsProtectedOnlyOnTicksTwoAndThree()
    {
        var trace = Hits(Read("guard.json"), Read("export.scene.json"), Read("pack.json"), Read("initial.json"));
        Assert.Equal([(70, 90), (60, 80), (60, 70), (60, 60), (50, 50), (40, 40)], trace);
    }

    [Fact]
    public void MovingTheClipAndRetargetingTheDirectorProtectsAllyInstead()
    {
        var guard = JsonNode.Parse(Read("guard.json"));
        var clip = guard["tracks"][0]["clips"][0];
        clip["start"] = 1;
        clip["end"] = 3;
        var scene = JsonNode.Parse(Read("export.scene.json"));
        scene["entities"][0]["name"] = "Ally";
        var trace = Hits(guard.ToJsonString(), scene.ToJsonString(), Read("pack.json"), Read("initial.json"));
        Assert.Equal([(70, 90), (60, 90), (50, 90), (40, 80), (30, 70), (20, 60)], trace);
    }

    [Fact]
    public void PlayOnAwakeOffsetAdvancesProtectionWithoutMovingTheClip()
    {
        var scene = JsonNode.Parse(Read("export.scene.json"));
        scene["entities"][0]["play"][0]["tick"] = 1;
        var trace = Hits(Read("guard.json"), scene.ToJsonString(), Read("pack.json"), Read("initial.json"));
        Assert.Equal([(70, 90), (70, 80), (70, 70), (60, 60), (50, 50), (40, 40)], trace);
    }

    [Fact]
    public void PhysicalUsesItsAuthoredChannelBit()
    {
        var pack = JsonNode.Parse(Read("pack.json"));
        pack["channels"].AsArray().Insert(0, "Cold");
        var scene = Read("export.scene.json");
        var initial = Read("initial.json");
        var guard = JsonNode.Parse(Read("guard.json"));
        var wrong = Assert.Throws<InvalidDataException>(() => Hits(guard.ToJsonString(), scene, pack.ToJsonString(), initial));
        Assert.Contains("ChannelMask", wrong.Message);
        guard["tracks"][0]["clips"][0]["data"]["ChannelMask"] = 2;
        var trace = Hits(guard.ToJsonString(), scene, pack.ToJsonString(), initial);
        Assert.Equal((60, 70), trace[2]);
        Assert.Equal((50, 50), trace[4]);
    }

    [Fact]
    public void MissingPlaybackTargetAndUnknownTimelineFailBeforeStepping()
    {
        var scene = JsonNode.Parse(Read("export.scene.json"));
        var director = scene["entities"][0];
        var play = director["play"].AsArray();
        var start = play[0];
        play.Clear();
        var absent = Assert.Throws<InvalidDataException>(() => Bake(Read("guard.json"), scene.ToJsonString(), 0));
        Assert.Contains("Play On Awake", absent.Message);
        play.Add(start);
        director["name"] = "Missing";
        var missing = Assert.Throws<InvalidDataException>(() =>
            Hits(Read("guard.json"), scene.ToJsonString(), Read("pack.json"), Read("initial.json")));
        Assert.Contains("Missing", missing.Message);
        director["play"][0]["timeline"] = "unknown";
        var unknown = Assert.Throws<BakeDiagnosticException>(() => Bake(Read("guard.json"), scene.ToJsonString(), 0));
        Assert.Contains("unknown", unknown.Message);
    }

    [Fact]
    public void ColumnsRejectsAmbiguousNamesAndUnknownLaneOverrides()
    {
        var initial = JsonNode.Parse(Read("initial.json"));
        var entities = initial["entities"];
        entities[1]["name"] = entities[0]["name"].GetValue<string>();
        var duplicate = Assert.Throws<InvalidDataException>(() =>
            Hits(Read("guard.json"), Read("export.scene.json"), Read("pack.json"), initial.ToJsonString()));
        Assert.Contains("unique", duplicate.Message);
        entities[1]["name"] = "Player";
        entities[1]["lanes"][0]["lane"] = "Unknown";
        var unknown = Assert.Throws<KeyNotFoundException>(() =>
            Hits(Read("guard.json"), Read("export.scene.json"), Read("pack.json"), initial.ToJsonString()));
        Assert.Contains("Unknown", unknown.Message);
    }

    [Fact]
    public void MissingMaskRuleCannotSilentlyDisableProtection()
    {
        var pack = JsonNode.Parse(Read("pack.json"));
        pack["rules"].AsArray().RemoveAt(0);
        var error = Assert.Throws<InvalidDataException>(() =>
            Hits(Read("guard.json"), Read("export.scene.json"), pack.ToJsonString(), Read("initial.json")));
        Assert.Contains("denyByMask", error.Message);
    }

    [Fact]
    public void TimelineDocumentsRoundTripThroughPortableExportWriters()
    {
        void Same(string file, string exported) =>
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Read(file)), JsonNode.Parse(exported)), file);

        Same("tl.project.json", TlJson.ExportProject(["guard.json"], [], 60));
        var manifest = LibraryBake.Manifest(["guard"], [], 60);
        var resolver = BakerAssemblyResolver.FromAssemblies([typeof(TimelineWorld).Assembly, typeof(ImmunityClip).Assembly]);
        var tlb = TimelineBaker.BakeJson(Read("guard.json"), resolver);
        Same("guard.json", TimelineJson.Export(TimelineJson.Read(tlb, resolver), manifest));
        Same("export.scene.json", TlScene.Read(Bytes("export.scene.json"), resolver, manifest).ToJson(manifest));
    }

    [Fact]
    public void ColumnsDocumentsMatchTheExportLayout()
    {
        using var pack = JsonDocument.Parse(Read("pack.json"));
        var initial = JsonSerializer.Deserialize<Initial>(Read("initial.json"), Options);
        var layout = new JsonSerializerOptions(Options) { WriteIndented = true };
        void Same(string file, object data) =>
            Assert.Equal(Read(file).Trim().ReplaceLineEndings("\n"), JsonSerializer.Serialize(data, layout).ReplaceLineEndings("\n"));

        Same("pack.json", pack.RootElement);
        Same("initial.json", initial);
    }
}
