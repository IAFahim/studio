using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Py.Character;
using Tl.Mathematics;

namespace Py.Timeline.ServerTests;

static class CharacterDigestProof
{
    const BindingFlags Everything = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    public static void Run(byte[] library, JsonNode scene)
    {
        using var rig = new PhysicsRig(library, PyRigJson.Build(library, WalkIntoCrate(scene).ToJsonString()));
        int walker = rig.BodyCount - 1;
        var walking = new RigInput(walker, new DrivingInput { Move = new float3(1, 0, 0) });
        int ticks = 0;
        while (!rig.GetCharacter(walker).IsGrounded || Live(rig).StatefulCount(0) == 0)
        {
            if (++ticks > 240) throw new Exception("The walker must stand on the floor and touch the crate.");
            rig.Step([walking]);
        }
        var characters = Live(rig);
        OnlyFieldsCount(rig, ref characters.States[0]);
        OnlyFieldsCount(rig, ref characters.Props[0]);
        OnlyFieldsCount(rig, ref characters.RestStates[0]);
        OnlyFieldsCount(rig, ref characters.StatefulAt(0, 0));
    }

    static CharacterSystem Live(PhysicsRig rig)
    {
        var owner = typeof(PhysicsRig).GetField("characters", Everything)!.GetValue(rig)!;
        return (CharacterSystem)owner.GetType().GetField("characters", Everything)!.GetValue(owner)!;
    }

    static JsonNode WalkIntoCrate(JsonNode scene)
    {
        var walk = scene.DeepClone();
        var actors = walk["actors"]!.AsArray();
        while (actors.Count > 1) actors.RemoveAt(1);
        var walker = actors[0]!.DeepClone();
        var body = walker["character"]!;
        body["capsules"] = new JsonArray();
        body["gravity"] = new JsonArray(0, -20, 0);
        foreach (string rule in new[] { "evaluateGrounding", "snapToGround", "constrainVelocityToGroundPlane" }) body[rule] = true;
        foreach (var (name, value) in new[]
        {
            ("groundSnappingDistance", 0.5f), ("maxGroundedSlopeDotProduct", 0.5f), ("groundMaxSpeed", 5f),
            ("groundedMovementSharpness", 15f), ("airAcceleration", 50f), ("airMaxSpeed", 5f), ("jumpSpeed", 8f)
        }) body[name] = value;
        walker["key"] = "Walker";
        walker["director"] = false;
        walker["starts"] = new JsonArray();
        walker["slots"] = new JsonArray();
        walker["initial"]!["position"] = new JsonArray(0, 1.2f, 0);
        walker.AsObject().Remove("authored");
        walker.AsObject().Remove("collider");
        actors.Clear();
        actors.Add(Box("Floor", 0, 0, -0.5f, 40));
        actors.Add(Box("Crate", 1, 2, 0.5f, 1));
        actors.Add(walker);
        return walk;
    }

    static JsonNode Box(string key, int mode, float x, float y, float size)
    {
        var box = JsonNode.Parse(JsonProof.Example)!["actors"]![0]!.DeepClone();
        box["key"] = key;
        box["mode"] = mode;
        foreach (string pose in new[] { "authored", "initial" }) box[pose]!["position"] = new JsonArray(x, y, 0);
        box["collider"]!["size"] = new JsonArray(size, 1, size);
        if (mode != 0) return box;
        box["director"] = false;
        box["starts"] = new JsonArray();
        box["slots"] = new JsonArray();
        return box;
    }

    static void OnlyFieldsCount<T>(PhysicsRig rig, ref T live) where T : unmanaged
    {
        var bytes = MemoryMarshal.AsBytes(new Span<T>(ref live));
        ulong digest = rig.StateDigest();
        string fields = Fields(live);
        int padding = 0;
        for (int at = 0; at < bytes.Length; at++)
        {
            bytes[at] ^= 1;
            bool inField = Fields(live) != fields;
            if (rig.StateDigest() != digest != inField)
                throw new Exception($"Byte {at} of {typeof(T).Name} {(inField ? "belongs to a field the state digest ignores" : "is padding, yet it changes the state digest")}.");
            bytes[at] ^= 1;
            if (!inField) padding++;
        }
        if (padding == 0 || rig.StateDigest() != digest) throw new Exception($"Checking {typeof(T).Name} found no padding or left the rig changed.");
        Console.WriteLine($"The state digest reads every field of {typeof(T).Name} and none of its {padding} padding bytes.");
    }

    static string Fields(object value)
    {
        var type = value.GetType();
        if (type.IsPrimitive || type.IsEnum) return Convert.ToString(value, CultureInfo.InvariantCulture) + " ";
        return string.Concat(type.GetFields(Everything).Select(field => Fields(field.GetValue(value)!)));
    }
}
