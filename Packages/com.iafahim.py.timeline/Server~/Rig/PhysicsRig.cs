using System;
using System.IO;
using System.Runtime.InteropServices;
using Py.Character;
using Py.Vehicles;
using Tl;
using Tl.Generated;

namespace Py.Timeline;

public sealed partial class PhysicsRig : IDisposable
{
    readonly RigData data;
    readonly TimelineWorld library;
    readonly PlaybackTable players;
    readonly KindStore kinds;
    readonly RigCharacters? characters;
    readonly RigVehicles? vehicles;
    World world;
    bool disposed;
    long lastEvents = -1;

    public int BodyCount => data.Actors.Length;
    public int VehicleCount => data.VehicleOrder.Length;
    public int CharacterCount => data.CharacterCount;
    public int JointCount => data.Joints.Length;
    public long Tick => world.Tick;
    public uint TickRate => data.Rate;
    public long ContactStarts { get; private set; }
    public long ActiveTicks { get; private set; }

    public PhysicsRig(byte[] timelineLibrary, byte[] physicsRig)
    {
        ArgumentNullException.ThrowIfNull(timelineLibrary);
        ArgumentNullException.ThrowIfNull(physicsRig);
        library = new TimelineWorld(timelineLibrary);
        try
        {
            data = new RigData(timelineLibrary, physicsRig, library.SystemView.TimelineCount);
            players = new PlaybackTable(data.PlayerCount);
            kinds = new KindStore(library, players);
            new TlAuto_Py_Timeline().Run(library, players);
            world = World.Create(data.Capacity);
            world.FixedDelta = 1f / data.Rate;
            world.Gravity = data.Gravity;
            world.SolverIterations = data.Iterations;
            world.Substeps = data.Substeps;
            for (int id = 0; id < BodyCount; id++)
            {
                var actor = data.Actors[id];
                if (id < data.BodyRows) Spawn(id, actor);
                foreach (var start in actor.Starts) players.Start(id, start.Timeline, start.At);
            }
            foreach (int id in data.OptionOrder) Capture(id, data.Actors[id]);
            if (CharacterCount != 0) characters = new RigCharacters(data, ref world);
            if (VehicleCount != 0) vehicles = new RigVehicles(data, ref world);
            foreach (ref readonly var joint in data.Joints.AsSpan())
            foreach (var start in joint.Starts)
                players.Start(joint.Player, start.Timeline, start.At);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        characters?.Dispose();
        world.Dispose();
        kinds?.Dispose();
        players?.Dispose();
        library.Dispose();
    }

    public string Name(int id) => data.Actors[id].Name;

    int VehicleIndex(int id)
    {
        CheckBody(id);
        return data.Actors[id].Vehicle?.Index ?? throw new ArgumentException("Expected a vehicle body.", nameof(id));
    }

    public VehicleState GetVehicle(int id) => vehicles!.State(VehicleIndex(id));
    public VehicleTelemetry GetTelemetry(int id) => vehicles!.Telemetry(VehicleIndex(id));
    public ReadOnlySpan<WheelState> GetWheels(int id) => vehicles!.Wheels(VehicleIndex(id));
    public ReadOnlySpan<WheelContact> GetWheelContacts(int id) => vehicles!.Contacts(VehicleIndex(id));

    public CharacterState GetCharacter(int id)
    {
        CheckBody(id);
        if (data.Actors[id].Character == null) throw new ArgumentException("Expected a character body.", nameof(id));
        return characters!.State(id);
    }

    public PlatformerState GetPlatformer(int id)
    {
        CheckBody(id);
        if (data.Actors[id].Character?.HasProfile != true) throw new ArgumentException("Expected a Platformer profile.", nameof(id));
        return characters!.Profile(id);
    }

    public ReadOnlySpan<ContactSignal> GetSignals(int id)
    {
        CheckBody(id);
        return CollectionsMarshal.AsSpan(data.Actors[id].Signals);
    }

    public Joint GetJoint(int index)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        return data.Joints[index].Value;
    }

    public Body Body(int id)
    {
        CheckBody(id);
        var actor = data.Actors[id];
        return Tick == 0 && actor.Vehicle != null ? actor.Vehicle.InitialBody(actor.Initial) : world.Bodies[id];
    }

    public Motion Motion(int id)
    {
        CheckBody(id);
        var vehicle = data.Actors[id].Vehicle;
        return Tick == 0 && vehicle != null ? vehicle.InitialMotion(world) : world.Motions[id];
    }

    void CheckBody(int id)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if ((uint)id >= (uint)BodyCount) throw new ArgumentOutOfRangeException(nameof(id));
    }

    public ulong Digest()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        return world.Digest();
    }

    void Spawn(int id, RigActor actor)
    {
        int shape = actor.Shape.Add(ref world.Shapes);
        var surface = actor.Shape.Material;
        int index = 0;
        while (index < world.Materials.Length && !world.Materials[index].Equals(surface)) index++;
        if (index >= ushort.MaxValue) throw new InvalidDataException("Too many Py materials.");
        ushort material = index == world.Materials.Length ? world.AddMaterial(surface) : (ushort)index;
        int spawned = actor.Mode switch
        {
            RigMode.Dynamic => world.AddDynamic(shape, actor.Initial, actor.Mass, actor.Shape.Filter, material),
            RigMode.Kinematic => world.AddKinematic(shape, actor.Initial, actor.Shape.Filter, material),
            _ => world.AddStatic(shape, actor.Initial, actor.Shape.Filter, material)
        };
        if (spawned != id) throw new InvalidDataException($"Could not restore Py body {id}.");
        if (actor.Mode == RigMode.Dynamic && actor.OverrideMotion)
        {
            ref var motion = ref world.MotionRef(id);
            motion.Linear = actor.Linear;
            if (!actor.Angular.Equals(V3.Zero))
                motion.Angular = M.Conjugate(actor.Initial.rot * motion.CenterOfMass.rot) * actor.Angular;
            motion.LinearDamping = actor.LinearDamping;
            motion.AngularDamping = actor.AngularDamping;
            motion.GravityFactor = actor.GravityFactor;
        }
        ref var body = ref world.BodyRef(id);
        if (surface.Response == CollisionResponse.CollideRaiseEvents) body.Flags |= BodyFlags.ReportContacts;
        if (actor.ReportTriggers || surface.Response == CollisionResponse.RaiseTriggerEvents) body.Flags |= BodyFlags.ReportTriggers;
    }

    void Capture(int id, RigActor actor)
    {
        if (!actor.Commands.Capture(ref world, id)) throw new InvalidDataException($"Cannot bind {actor.Name}.");
        actor.Presets = new ColliderPreset[actor.Shapes.Length];
        for (int i = 0; i < actor.Shapes.Length; i++)
        {
            var definition = actor.Shapes[i];
            int shape = definition.Add(ref world.Shapes);
            if (!ColliderPreset.TryCreate(ref world, shape, definition.Filter, definition.Material, out actor.Presets[i]))
                throw new InvalidDataException($"Cannot prepare preset {i + 1} on {actor.Name}.");
        }
    }

    public int StartSlotCount(int id) => data.Actors[id].Slots.Length;

    public int FindStartSlot(int id, string timeline)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        return Array.IndexOf(data.Actors[id].Slots, library.Find(timeline)) + 1;
    }

    public bool Accepts(ReadOnlySpan<RigInput> inputs)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        int previous = -1;
        foreach (ref readonly var input in inputs)
        {
            if (input.Body <= previous || input.Body >= BodyCount || !input.Valid(data.Actors[input.Body])) return false;
            previous = input.Body;
        }
        return true;
    }

    public void Step() => Step(default);

    public void Step(ReadOnlySpan<RigInput> inputs)
    {
        if (!Accepts(inputs)) throw new ArgumentException("Use a single valid input per actor, in ascending body order.", nameof(inputs));
        foreach (ref readonly var input in inputs)
        {
            if (input.StartSlot == 0) continue;
            players.Start(input.Body, data.Actors[input.Body].Slots[input.StartSlot - 1]);
        }
        library.Tick(players);
        new TlAuto_Py_Timeline().Run(library, players);
        bool dirty = false, active = false;
        var movement = kinds.Column<PlatformMotionState>();
        for (int i = 0; i < BodyCount; i++)
        {
            var actor = data.Actors[i];
            if (actor.Mode != RigMode.Kinematic) continue;
            active |= movement[i].Value.Channels != 0;
            ref var pose = ref world.BodyRef(i).Pose;
            var prior = pose;
            if (movement[i].Apply(actor.Authored, ref pose) && characters != null)
                dirty |= !prior.pos.Equals(pose.pos) || !prior.rot.Equals(pose.rot);
        }
        var options = kinds.Column<BodyOptions>();
        foreach (int i in data.OptionOrder)
        {
            var actor = data.Actors[i];
            var next = options[i].Value;
            options[i] = default;
            if ((actor.Commands.Active | next.Channels) == 0) continue;
            active |= next.Channels != 0;
            if (!actor.Commands.Apply(ref world, i, next, actor.Pick(next.Shape), actor.Pick(next.Surface), actor.Pick(next.Layers), out bool changed))
                throw new InvalidDataException($"Collider update failed on {actor.Name} at tick {Tick + 1}.");
            dirty |= changed;
        }
        if (characters != null && characters.Selected.Length != 0)
            active |= characters.ApplyCapsules(ref world, options, ref dirty);
        if (dirty) world.UpdateBroadphase();
        var forces = kinds.Column<BodyForces>();
        for (int id = 0; id < data.BodyRows; id++)
            active |= ForceCommands.Submit(ref world, id, ref forces[id]);
        if (characters != null) active |= characters.Step(ref world, kinds.Column<DrivingState>(), kinds.Column<AbilityState>(), inputs);
        if (vehicles != null) active |= vehicles.Step(ref world, kinds.Column<DrivingState>(), inputs);
        if (data.HasCues)
            for (int id = 0; id < BodyCount; id++) EnableReports(id, data.Actors[id]);
        if (JointCount != 0)
        {
            var controls = kinds.Column<JointTimelineState>();
            foreach (ref var joint in data.Joints.AsSpan())
                active |= joint.Attach(ref world, controls);
        }
        if (active) ActiveTicks++;
        world.Step();
        for (int i = JointCount - 1; i >= 0; i--) data.Joints[i].Detach(ref world);
        if (data.HasCues && world.Events.Length > 0)
        {
            bool continued = lastEvents == Tick - 1;
            for (int i = 0; i < world.Events.Length; i++)
            {
                ref readonly var hit = ref world.Events[i];
                Send(hit.BodyA, hit.BodyB, hit, continued);
                Send(hit.BodyB, hit.BodyA, hit, continued);
            }
            lastEvents = Tick;
        }
        if (players.DroppedStarts != 0 || kinds.DroppedPulses != 0)
            throw new InvalidOperationException($"Tl dropped {players.DroppedStarts} starts and {kinds.DroppedPulses} pulses by tick {Tick}. Check the target kinds and the limit of {PlaybackTable.MaxSlots} concurrent playback slots per target.");
    }

    void EnableReports(int id, RigActor actor)
    {
        actor.Signals?.Clear();
        ref var body = ref world.BodyRef(id);
        if (actor.Mode == RigMode.Kinematic || (actor.Mode == RigMode.Character && actor.Cues.Length != 0)) body.Flags |= BodyFlags.ReportTriggers;
        foreach (ref var cue in actor.Cues.AsSpan())
        {
            cue.LastOther = -1;
            if ((cue.Policy.Contacts & PyContactType.Trigger) != 0) body.Flags |= BodyFlags.ReportTriggers;
            if ((cue.Policy.Contacts & PyContactType.Collision) != 0) body.Flags |= BodyFlags.ReportContacts;
        }
    }

    void Send(int self, int other, in ContactEvent hit, bool continued)
    {
        var layers = world.Bodies[other].Filter.BelongsTo;
        var actor = data.Actors[self];
        for (int i = 0; i < actor.Cues.Length; i++)
        {
            ref var cue = ref actor.Cues[i];
            bool sent = cue.Policy.Receiver == PyContactReceiver.Other ? cue.LastOther == other : cue.SentAt == Tick;
            if (!cue.Policy.Matches(hit, layers, continued, cue.Other == other, sent)) continue;
            if (cue.Policy.Action == PyContactAction.Signal)
            {
                actor.Signals!.Add(cue.Policy.Signal(Tick, i, self, other, hit, continued));
                continue;
            }
            int target = cue.Policy.Destination(self, other, cue.Target);
            if (!data.Actors[target].Director) continue;
            if (cue.Policy.Action == PyContactAction.Stop) players.Stop(target, cue.Timeline);
            else
            {
                players.Start(target, cue.Timeline, 0, cue.Policy.InstanceKey);
                ContactStarts++;
            }
            if (cue.Policy.Receiver == PyContactReceiver.Other) cue.LastOther = other;
            else cue.SentAt = Tick;
        }
    }
}
