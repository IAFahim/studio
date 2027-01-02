using System;
using System.IO;
using Py.Character;

namespace Py.Timeline;

internal sealed class RigCharacter
{
    public (float Radius, float Height)[] Capsules = [];
    public float Radius;
    public float Height;
    public Filter Filter;
    public V3 Gravity;
    public CharacterProperties Properties;
    public BasicControlParams Control;
    public StepParams Steps;
    public bool HasProfile;
    public float CrouchHeight;
    public PlatformerParams Settings;
}

internal sealed unsafe class RigCharacters : IDisposable
{
    readonly RigData data;
    readonly int[] receivers;
    readonly int[][] shapes;
    internal readonly int[] Selected;
    readonly int first;
    CharacterSystem characters;
    CharacterContext context;
    PlatformerSystem platformer;
    Buf<BasicInput> inputs;

    public RigCharacters(RigData data, ref World world)
    {
        this.data = data;
        first = data.BodyRows;
        int count = data.CapsuleReceiverCount;
        receivers = count == 0 ? [] : new int[count];
        shapes = count == 0 ? [] : new int[count][];
        Selected = count == 0 ? [] : new int[count];
        try
        {
            int row = 0;
            for (int id = first; row < count; id++)
            {
                var capsules = data.Actors[id].Character!.Capsules;
                if (capsules.Length == 0) continue;
                receivers[row] = id;
                var slots = shapes[row++] = new int[capsules.Length];
                for (int i = 0; i < slots.Length; i++)
                    slots[i] = CapsuleShape(ref world.Shapes, capsules[i].Radius, capsules[i].Height);
            }
            characters = CharacterSystem.Create(data.CharacterCount);
            context = CharacterContext.Create();
            inputs = new Buf<BasicInput>(data.CharacterCount);
            inputs.Resize(data.CharacterCount);
            for (int id = first; id < first + data.CharacterCount; id++)
            {
                var actor = data.Actors[id];
                var c = actor.Character!;
                var mid = new V3(0, c.Height * 0.5f, 0);
                var half = new V3(0, M.Max(0, c.Height * 0.5f - c.Radius), 0);
                int shape = world.Shapes.AddCapsule(mid - half, mid + half, c.Radius);
                int index = characters.Add(ref world, shape, actor.Initial, c.Filter, c.Properties);
                if (characters.Bodies[index] != id) throw new InvalidDataException($"Could not restore character {id}.");
                if (data.ProfileOrder.Length != 0) platformer.Add(actor.Initial.rot * V3.Up);
            }
            foreach (int id in data.ProfileOrder)
            {
                var c = data.Actors[id].Character!;
                ref var p = ref c.Settings;
                p.StandShape = characters.Colliders[id - first].Shape;
                p.CrouchShape = (p.Abilities & (PlatformerAbilities.Roll | PlatformerAbilities.Crouch)) == 0
                    ? p.StandShape : FindCapsule(ref world.Shapes, p.Radius, new V3(0, p.Radius, 0),
                        new V3(0, M.Max(c.CrouchHeight, 2 * p.Radius) - p.Radius, 0));
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    static int CapsuleShape(ref ShapeStore shapes, float radius, float height)
    {
        var mid = new V3(0, height * 0.5f, 0);
        var half = new V3(0, M.Max(0, height * 0.5f - radius), 0);
        return FindCapsule(ref shapes, radius, mid - half, mid + half);
    }

    static int FindCapsule(ref ShapeStore shapes, float radius, V3 a, V3 b)
    {
        for (int i = 0; i < shapes.Shapes.Length; i++)
        {
            ref readonly var s = ref shapes.Shapes[i];
            if (s.Type == ShapeType.Capsule && s.Radius == radius && s.A.Equals(a) && s.B.Equals(b)) return i;
        }
        return shapes.AddCapsule(a, b, radius);
    }

    public CharacterState State(int id) => characters.States[id - first];
    public PlatformerState Profile(int id) => platformer.States[id - first];

    public bool ApplyCapsules(ref World world, Span<BodyOptions> options, ref bool dirty)
    {
        bool active = false;
        bool refreshed = false;
        for (int i = 0; i < receivers.Length; i++)
        {
            int id = receivers[i];
            var next = options[id].Value;
            options[id] = default;
            if (next.Channels != 0 && (next.Channels != BodyChannel.Shape || (uint)next.Shape > (uint)shapes[i].Length))
                throw new InvalidDataException($"Invalid Character preset {next.Shape} on {data.Actors[id].Name} at tick {world.Tick + 1}.");
            int slot = next.CharacterSlot(shapes[i].Length);
            active |= slot != 0;
            if (Selected[i] == slot) continue;
            if (!refreshed)
            {
                world.UpdateBroadphase();
                dirty = false;
                refreshed = true;
            }
            int shape = slot == 0 ? -1 : shapes[i][slot - 1];
            if (characters.TrySetCapsule(ref world, id, shape)) Selected[i] = slot;
        }
        return active;
    }

    public bool Step(ref World world, Span<DrivingState> driving, Span<AbilityState> abilities, ReadOnlySpan<RigInput> samples)
    {
        if (world.Tick == 0)
        {
            for (int id = 0; id < first; id++)
                if (data.Actors[id].Mode == RigMode.Kinematic) characters.AddPlatform(id, world.Bodies[id].Pose);
            world.UpdateBroadphase();
        }
        characters.UpdatePlatforms(world);
        bool active = false;
        characters.BeginTick(world);
        var basic = BasicRules.Create(inputs);
        var rules = platformer.Rules(default);
        for (int i = 0; i < characters.Count; i++)
        {
            int id = first + i;
            var c = data.Actors[id].Character!;
            var sample = RigInput.Find(samples, id);
            var move = sample.Driving;
            active |= driving[id].Active.Channels != 0;
            driving[id].BeforeController(ref move);
            var direction = new V3(move.Move.x, move.Move.y, move.Move.z);
            if (c.HasProfile)
            {
                var ability = sample.Ability;
                active |= abilities[id].Active.Any;
                abilities[id].BeforeController(ref ability);
                var pressed = ability.Pressed | (move.Jump ? PlatformerButtons.Jump : PlatformerButtons.None);
                platformer.States.Ptr[i].Held &= ~pressed;
                platformer.Inputs.Ptr[i] = new PlatformerInput
                {
                    Move = direction,
                    Look = new V3(ability.Look.x, ability.Look.y, ability.Look.z),
                    Buttons = pressed | ability.Held
                };
                rules.Base.StepAndSlope = c.Steps;
                rules.Base.GravityVector = c.Gravity;
                rules.Params = c.Settings;
                characters.UpdateRange(ref world, ref rules, ref context, i, i + 1, world.FixedDelta);
                ability.Pressed = default;
                abilities[id].AfterController(ref ability);
            }
            else
            {
                inputs.Ptr[i] = new BasicInput { Move = direction, Jump = move.Jump };
                basic.Control = c.Control;
                basic.Base.StepAndSlope = c.Steps;
                basic.Base.GravityVector = c.Gravity;
                characters.UpdateRange(ref world, ref basic, ref context, i, i + 1, world.FixedDelta);
            }
            move.Jump = false;
            driving[id].AfterController(ref move);
        }
        fixed (CharacterContext* ptr = &context) characters.ApplyDeferredOrdered(ref world, ptr, 1);
        foreach (int id in data.ProfileOrder)
        {
            int index = id - first;
            ref var p = ref data.Actors[id].Character!.Settings;
            int stance = platformer.States[index].Crouched ? p.CrouchShape : p.StandShape;
            world.Bodies.Ptr[id].Shape = characters.ResolveStance(index, stance);
        }
        characters.WriteBack(ref world);
        return active;
    }

    public void Save(in World world, ref PlatformerSnapshot image)
    {
        while (platformer.Count < characters.Count) platformer.Add(V3.Up);
        if (!image.TrySave(world, ref characters, platformer, default, default))
            throw new InvalidOperationException("Cannot checkpoint the current character roster.");
    }

    public void Restore(in World world, in PlatformerSnapshot image)
    {
        Buf<V3> fixedAnchors = default;
        Buf<RopeAnchor> attached = default;
        if (!image.TryRestore(world, ref characters, ref platformer, ref fixedAnchors, ref attached))
            throw new InvalidOperationException("Character snapshot no longer matches the world.");
    }

    public void Hash(ref Tl.TlStateHash hash)
    {
        for (int i = 0; i < characters.Count; i++)
        {
            CharacterHash.Append(ref hash, characters.States[i]);
            CharacterHash.Append(ref hash, characters.Props[i]);
            CharacterHash.Append(ref hash, characters.RestStates[i]);
            hash.Int(characters.StatefulCount(i));
            for (int j = 0; j < characters.StatefulCount(i); j++)
                CharacterHash.Append(ref hash, characters.StatefulAt(i, j));
            if (data.Actors[first + i].Character!.HasProfile) hash.Column(platformer.States[i]);
        }
        if (Selected.Length != 0)
        {
            hash.Lane(characters.CapsuleDigest());
            foreach (int slot in Selected) hash.Int(slot);
        }
        foreach (ref readonly var platform in characters.Platforms.AsSpan()) hash.Column(platform);
    }

    public void Dispose()
    {
        characters.Dispose();
        context.Dispose();
        inputs.Dispose();
        platformer.Dispose();
    }
}
