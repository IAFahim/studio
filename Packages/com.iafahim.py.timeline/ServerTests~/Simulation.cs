using Py.Character;
using Tl;
using Tl.Generated;
using Tl.Mathematics;

namespace Py.Timeline.ServerTests;

sealed class Simulation : IDisposable
{
    static readonly Pose PlatformStart = new(Q.Identity, new V3(0, 1, 10));
    readonly TimelineWorld library;
    readonly PlaybackTable players;
    readonly KindStore kinds;
    readonly int sensor = -1;
    readonly ushort response;
    readonly ColliderPreset box;
    readonly ColliderPreset grip;
    readonly ContactPolicy policy;
    readonly DrivingInput manual = new() { Throttle = 0.05f, Brake = 0.2f, Steering = 0.1f, Move = new float3(0.1f, 0, 0.2f) };
    readonly AbilityInput buttons = new() { Held = PlatformerButtons.Interact, Look = new float3(1, 0, 0) };
    World world;
    BodyCommands commands;
    int cues;

    public int ActiveTicks { get; private set; }
    public ulong Digest => world.Digest();

    public Simulation(TimelineWorld library, PlaybackTable players, KindStore kinds, ushort timeline, Q rotation, bool fixture)
    {
        this.library = library;
        this.players = players;
        this.kinds = kinds;
        if (timeline == 0 || timeline > library.SystemView.TimelineCount)
            throw new ArgumentException("The requested timeline was not found.");
        world = World.Create(64);
        try
        {
            world.FixedDelta = 1f / 60f;
            world.Gravity = new V3(0, -9.81f, 0);
            world.Substeps = 1;
            world.SolverIterations = 4;
            int sphere = world.Shapes.AddSphere(default, 0.5f);
            var start = new Pose(rotation, new V3(0, 2, 0));
            int body = world.AddDynamic(sphere, start, 1f, Filter.Default);
            if (body != 0 || !commands.Capture(ref world, body)) throw new InvalidOperationException("Cannot capture the initial body.");
            int shape = world.Shapes.AddBox(default, new V3(0.5f), Q.Identity);
            if (!ColliderPreset.TryCreate(ref world, shape, Filter.Default, Material.Default, out box))
                throw new InvalidOperationException("Cannot create the box preset.");
            if (fixture)
            {
                var material = Material.Default;
                material.Friction = 0.85f;
                material.Response = CollisionResponse.CollideRaiseEvents;
                if (!ColliderPreset.TryCreate(ref world, sphere, new Filter(2, uint.MaxValue), material, out grip))
                    throw new InvalidOperationException("Cannot create the surface preset.");
                ushort platform = library.Find("platform");
                if (platform == 0 || world.AddKinematic(shape, PlatformStart, Filter.Default) != 1)
                    throw new InvalidOperationException("Cannot start kinematic actor.");
                players.Start(1, platform);
                sensor = world.AddStatic(sphere, start, Filter.Default, commands.Original.Trigger);
                world.BodyRef(sensor).Flags |= BodyFlags.ReportTriggers;
                int bob = world.AddDynamic(shape, new Pose(Q.Identity, new V3(10, 3, 0)), 1, Filter.Default);
                world.AddJoint(Joint.Hinge(Joint.World, new Pose(Q.Identity, new V3(10, 4, 0)), bob, new Pose(Q.Identity, V3.Up)));
                policy = ContactPolicy.TriggerEnter;
                policy.Receiver = PyContactReceiver.Other;
                policy.InstanceKey = 2;
                policy.RequireOther = true;
                response = library.Find("response");
                if (response == 0) throw new InvalidOperationException("Missing contact response timeline.");
            }
            players.Start(0, timeline);
        }
        catch
        {
            world.Dispose();
            throw;
        }
    }

    public void Dispose() => world.Dispose();

    ColliderPreset Pick(int index) => index switch
    {
        0 => commands.Original,
        1 => box,
        2 when sensor >= 0 => grip,
        _ => throw new InvalidOperationException($"Preset {index} has no matching server collider.")
    };

    public ulong Step(bool verify)
    {
        library.Tick(players);
        new TlAuto_Py_Timeline().Run(library, players);
        ref var options = ref kinds.Column<BodyOptions>()[0];
        var next = options.Value;
        options = default;
        if (!commands.Apply(ref world, 0, next, Pick(next.Shape), Pick(next.Surface), Pick(next.Layers), out bool dirty))
            throw new InvalidOperationException("Py rejected the timeline's body options.");
        if (sensor >= 0)
        {
            ref var platform = ref kinds.Column<PlatformMotionState>()[1];
            dirty |= platform.Apply(PlatformStart, ref world.BodyRef(1).Pose);
            ref var control = ref kinds.Column<JointTimelineState>()[0];
            ref var joint = ref world.Joints[0];
            if (control.Apply(ref joint)) world.Wake(joint.BodyB);
        }
        if (dirty) world.UpdateBroadphase();

        ref var forces = ref kinds.Column<BodyForces>()[0];
        var requested = forces;
        bool pushed = ForceCommands.Submit(ref world, 0, ref forces);
        ref var driving = ref kinds.Column<DrivingState>()[0];
        var channels = driving.Active.Channels;
        var input = manual;
        driving.BeforeController(ref input);
        var sampled = input;
        driving.AfterController(ref input);
        ref var ability = ref kinds.Column<AbilityState>()[0];
        bool acting = ability.Active.Any;
        var overlay = buttons;
        ability.BeforeController(ref overlay);
        var abilities = overlay;
        ability.AfterController(ref overlay);
        if (pushed || next.Channels != 0 || channels != 0 || acting) ActiveTicks++;
        world.Step();

        if (sensor >= 0) SendCues();
        if (!verify) return 0;
        if (players.DroppedStarts != 0 || kinds.DroppedPulses != 0)
            throw new InvalidOperationException($"Dropped Tl requests at physics tick {world.Tick}.");
        if (sensor >= 0)
        {
            Check(requested, next, sampled, input);
            CheckAbilities(abilities, overlay);
        }
        var hash = TlStateHash.Begin();
        hash.Column(requested);
        hash.Column(next);
        hash.Column(sampled);
        hash.Column(abilities);
        hash.Int((int)channels);
        hash.Int(cues);
        return hash.Value;
    }

    void SendCues()
    {
        bool sent = false;
        for (int i = 0; i < world.Events.Length; i++)
        {
            ref var hit = ref world.Events[i];
            int other = hit.BodyA == sensor ? hit.BodyB : hit.BodyB == sensor ? hit.BodyA : -1;
            if (other != 0 || !policy.Matches(hit, world.Bodies[other].Filter.BelongsTo, true, true, sent)) continue;
            int destination = policy.Destination(sensor, other, -1);
            players.Start(destination, response, 0, policy.InstanceKey);
            sent = true;
            cues++;
        }
    }

    void Check(in BodyForces forces, in Options next, in DrivingInput input, in DrivingInput restored)
    {
        int t = (int)world.Tick - 1;
        ref var body = ref world.Bodies[0];
        ref var motion = ref world.Motions[0];
        var surface = world.Materials[body.Material];
        Require(cues == 1, "single contact start");
        ref var joint = ref world.Joints[0];
        Require(joint.EnableMotor == (t < 2 ? 1 : 0) && joint.EnableDrive == (t is 3 or 4 ? 1 : 0), "joint drive hold and reset");
        Require(joint.EnableLimit == (t is 3 or 4 ? 1 : 0) && joint.Enabled == (t == 5 ? 0 : 1), "joint limits and activation");
        if (t == 1) Require(MathF.Abs(world.MotionRef(joint.BodyB).Angular.x) > 0.1f, "motor response");
        var platform = world.Bodies[1].Pose;
        Require(platform.pos.y == (t is 2 or 3 ? t : 1), "kinematic translation and restoration");
        var forward = platform.rot * V3.Forward;
        float turn = t < 3 ? 0f : t == 3 ? MathF.Sqrt(0.5f) : 1f;
        Require(MathF.Abs(forward.x - turn) < 0.0001f, "kinematic rotation and hold");
        Require(forces.Force.x == (t < 4 ? 60 : 0) && forces.Impulse.x == (t == 0 ? 1 : 0), "force and impulse");
        Require(forces.Torque.y == (t is 1 or 2 ? 12 : 0) && forces.AngularImpulse.y == (t == 1 ? 0.1f : 0), "torque and angular impulse");
        Require(forces.VelocityChange.y == (t == 1 ? 2 : 0) && forces.VelocityChange.z == (t == 2 ? 1 : 0), "contact and authored velocity changes");
        if (t < 5) Require(MathF.Abs(motion.Linear.x - (1 + Math.Min(t + 1, 4))) < 0.0001f, "force integration");
        if (t == 1) Require(MathF.Abs(motion.Linear.y - 2f) < 0.0001f && MathF.Abs(motion.Angular.y - 1.8f) < 0.0001f, "reaction and spin");
        Require(body.Shape == (t < 4 ? box.Shape : commands.Original.Shape), "collider restoration");
        Require(((next.Channels & BodyChannel.Shape) != 0) == (t < 4), "shape window");
        Require(surface.Response == (t is 2 or 3 ? CollisionResponse.RaiseTriggerEvents :
            t is 5 or 6 ? CollisionResponse.CollideRaiseEvents : CollisionResponse.Collide), "collision response");
        Require(surface.Friction == (t is 5 or 6 ? 0.85f : Material.Default.Friction), "surface");
        Require(body.BaseFilter.Equals(t is 5 or 6 ? grip.Filter : Filter.Default), "layers");
        Require(motion.GravityFactor == (t < 5 ? 0 : 1) && motion.LinearDamping == (t < 5 ? 0 : 0.01f)
            && motion.AngularDamping == (t < 5 ? 0 : 0.05f), "gravity and damping");
        if (t == 5) Require(motion.Linear.y < 2f, "gravity resumed");
        Require(input.Throttle == (t < 4 ? 0.8f : manual.Throttle) && input.Handbrake == (t == 2 ? 1 : 0), "throttle and handbrake");
        Require(input.Steering == (t is 1 or 2 ? -0.5f : manual.Steering) && input.Brake == (t is 1 or 2 ? 0.6f : manual.Brake), "steering and brake");
        Require(input.Jump == (t == 5) && input.Move.x == (t < 3 ? 0.6f : manual.Move.x)
            && input.Move.z == (t < 3 ? 0.8f : manual.Move.z), "movement and jump");
        Require(restored.Throttle == manual.Throttle && restored.Brake == manual.Brake && restored.Steering == manual.Steering
            && restored.Handbrake == manual.Handbrake && restored.Move.x == manual.Move.x && restored.Move.z == manual.Move.z
            && !restored.Jump, "manual control restoration");
    }

    void CheckAbilities(in AbilityInput active, in AbilityInput restored)
    {
        int t = (int)world.Tick - 1;
        var held = buttons.Held;
        if (t is 1 or 2) held |= PlatformerButtons.Jump;
        if (t is 2 or 3) held |= PlatformerButtons.Crouch;
        var pressed = t switch
        {
            5 => PlatformerButtons.Dash,
            1 => PlatformerButtons.Roll | PlatformerButtons.Interact,
            2 => PlatformerButtons.Fly,
            _ => PlatformerButtons.None
        };
        Require(active.Held == held && active.Pressed == pressed, "held and pulsed abilities");
        Require(t is >= 2 and < 5 ? active.Look.y == 0.6f && active.Look.z == 0.8f : active.Look.x == 1f, "look direction");
        Require(restored.Held == buttons.Held && restored.Pressed == buttons.Pressed && restored.Look.x == 1f, "ability restoration");
    }

    void Require(bool condition, string check)
    {
        if (!condition) throw new InvalidOperationException($"Failed {check} at completed physics tick {world.Tick}.");
    }
}
