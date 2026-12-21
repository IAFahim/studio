using System;
using System.IO;
using Py.Character;

namespace Py.Timeline;

internal sealed class RigCharacter
{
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
    readonly int first;
    CharacterSystem characters;
    CharacterContext context;
    PlatformerSystem platformer;
    Buf<BasicInput> inputs;

    public RigCharacters(RigData data, ref World world)
    {
        this.data = data;
        first = data.BodyRows;
        try
        {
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
                    ? p.StandShape : CrouchingShape(ref world.Shapes, p.Radius, c.CrouchHeight);
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    static int CrouchingShape(ref ShapeStore shapes, float radius, float height)
    {
        var a = new V3(0, radius, 0);
        var b = new V3(0, M.Max(height, 2 * radius) - radius, 0);
        for (int i = 0; i < shapes.Shapes.Length; i++)
        {
            ref readonly var s = ref shapes.Shapes[i];
            if (s.Type == ShapeType.Capsule && s.Radius == radius && s.A.Equals(a) && s.B.Equals(b)) return i;
        }
        return shapes.AddCapsule(a, b, radius);
    }

    public CharacterState State(int id) => characters.States[id - first];
    public PlatformerState Profile(int id) => platformer.States[id - first];

    public bool Step(ref World world, Span<DrivingState> driving, Span<AbilityState> abilities, ReadOnlySpan<RigInput> samples)
    {
        if (world.Tick == 0)
        {
            for (int id = 0; id < first; id++)
                if (data.Actors[id].Mode == RigMode.Kinematic) characters.AddPlatform(id, world.Bodies[id].Pose);
            if (characters.Platforms.Length != 0) world.UpdateBroadphase();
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
            Platformer.ApplyShapes(world.Bodies.Ptr, characters.Bodies.Ptr, platformer.States.Ptr,
                p.StandShape, p.CrouchShape, index, index + 1);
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
            hash.Column(characters.States[i]);
            hash.Column(characters.Props[i]);
            hash.Column(characters.RestStates[i]);
            hash.Int(characters.StatefulCount(i));
            for (int j = 0; j < characters.StatefulCount(i); j++) hash.Column(characters.StatefulAt(i, j));
            if (data.Actors[first + i].Character!.HasProfile) hash.Column(platformer.States[i]);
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
