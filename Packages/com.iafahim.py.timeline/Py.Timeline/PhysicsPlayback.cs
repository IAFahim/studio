using System;
using System.Runtime.CompilerServices;
using Py.Character;
using Py.Vehicles;

namespace Py.Timeline
{
    public enum PhysicsRole
    {
        Character,
        Static,
        Dynamic,
        Kinematic
    }

    [Serializable]
    public sealed class PhysicsPreset
    {
        public V3 Size = V3.One;
        public Material Surface = Material.Default;
        public Filter Layers = Filter.Default;
    }

    public sealed class PhysicsProfile
    {
        public float CrouchHeight;
        public static float DefaultDashSpeed => PlatformerParams.Default.DashSpeed;
        public float DashSpeed = DefaultDashSpeed;
        public bool UseAnchor;
        public V3 Anchor;

        internal void Validate(in PhysicsActor body)
        {
            if (body.Role != PhysicsRole.Character)
                throw new ArgumentException("Py: enable Platformer only on a Character Scene Body.");
            if (!(CrouchHeight >= body.Size.x && CrouchHeight <= body.Size.y && float.IsFinite(CrouchHeight)))
                throw new ArgumentException("Py: set Crouch Height between the character diameter and standing height.");
            if (!float.IsFinite(DashSpeed) || DashSpeed < 0)
                throw new ArgumentException("Py: set Dash Speed to a finite nonnegative value.");
            if (UseAnchor && !(float.IsFinite(Anchor.x) && float.IsFinite(Anchor.y) && float.IsFinite(Anchor.z)))
                throw new ArgumentException("Py: use a finite rope anchor in world metres.");
        }
    }

    public struct PhysicsActor
    {
        public PhysicsRole Role;
        public Pose Start;
        public V3 Size;
        public float Mass;
        public PhysicsPreset[] Presets;
#nullable enable annotations
        PhysicsVehicle? vehicle;
        public readonly PhysicsVehicle? Vehicle => vehicle;
        PhysicsProfile? profile;
        public readonly PhysicsProfile? Profile => profile;
#nullable restore annotations

        public readonly PhysicsActor WithVehicle(PhysicsVehicle tuning)
        {
            if (tuning == null) throw new ArgumentNullException(nameof(tuning));
            tuning.Validate(this);
            var actor = this;
            actor.vehicle = tuning;
            return actor;
        }

        public readonly PhysicsActor WithPlatformer(PhysicsProfile settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            settings.Validate(this);
            var actor = this;
            actor.profile = settings;
            return actor;
        }
    }

    public struct PhysicsJoint
    {
        public int BodyA;
        public int BodyB;
        public Pose Pivot;
        public bool Slider;

        internal Joint Build(ReadOnlySpan<PhysicsActor> bodies)
        {
            if ((uint)BodyA >= (uint)bodies.Length || (uint)BodyB >= (uint)bodies.Length || BodyA == BodyB ||
                bodies[BodyA].Role == PhysicsRole.Character || bodies[BodyB].Role == PhysicsRole.Character ||
                (bodies[BodyA].Role != PhysicsRole.Dynamic && bodies[BodyB].Role != PhysicsRole.Dynamic))
                throw new ArgumentException("Py: connect two distinct boxes in the same Scene World with at least one dynamic body.");
            var p = Pivot.pos;
            var q = Pivot.rot;
            if (!float.IsFinite(p.x) || !float.IsFinite(p.y) || !float.IsFinite(p.z) ||
                !(MathF.Abs(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w - 1) < 0.001f))
                throw new ArgumentException("Py: give the joint a finite pivot and a unit rotation.");
            var a = bodies[BodyA].Start.Inverse() * Pivot;
            var b = bodies[BodyB].Start.Inverse() * Pivot;
            return Slider ? Joint.Prismatic(BodyA, a, BodyB, b) : Joint.Hinge(BodyA, a, BodyB, b);
        }
    }

    public struct PhysicsInput
    {
        public DrivingCommand Driving;
        public PlatformMotion Platform;
        public BodyForces Forces;
        public Load Load;
        public Options Options;
    }

    public sealed unsafe class PhysicsPlayback : IDisposable
    {
        struct Actor
        {
            public PhysicsRole Role;
            public Pose Start;
            public int Character;
            public BodyCommands Commands;
            public PlatformMotionState Platform;
        }

        struct Receiver
        {
            public int Index;
            public ColliderPreset[] Slots;
            public BodyCommands Commands;
            public int Requested;
            public int Applied;

            public readonly ref readonly ColliderPreset Pick(int slot)
            {
                if ((uint)slot >= (uint)Slots.Length) throw new ArgumentOutOfRangeException(nameof(slot));
                return ref Slots[slot];
            }
        }

        readonly Receiver[] receivers = Array.Empty<Receiver>();
        readonly int bodyTables;
        readonly Actor[] actors;
        PhysicsInput[] inputs;
        struct Constraint
        {
            public JointTimelineState State;
            public JointCommand Input;
        }

        Constraint[] constraints;
        World world;
        CharacterSystem characters;
        CharacterContext context;
        CharacterSnapshot initial;
        Buf<BasicInput> controls;
#nullable enable annotations
        VehicleHost? vehicles;
        PlatformerHost? profiles;
#nullable restore annotations
        Buf<byte> snapshot;

        public PhysicsPlayback(ReadOnlySpan<PhysicsActor> definitions, uint rate) : this(definitions, rate, default) { }

        public PhysicsPlayback(ReadOnlySpan<PhysicsActor> definitions, uint rate, ReadOnlySpan<PhysicsJoint> joints)
        {
            if (rate == 0) throw new ArgumentOutOfRangeException(nameof(rate));
            constraints = joints.IsEmpty ? Array.Empty<Constraint>() : new Constraint[joints.Length];
            actors = new Actor[definitions.Length];
            inputs = new PhysicsInput[definitions.Length];
            try
            {
                world = World.Create(definitions.Length);
                world.FixedDelta = 1f / rate;
                int count = 0, tables = 0;
                bool hasProfiles = false;
                int vehicleCount = 0;
                foreach (ref readonly var actor in definitions)
                {
                    if (actor.Role == PhysicsRole.Character) count++;
                    hasProfiles |= actor.Profile != null;
                    if (actor.Vehicle != null) vehicleCount++;
                    if (actor.Presets is { Length: > 0 })
                    {
                        tables++;
                        if (actor.Role != PhysicsRole.Character) bodyTables++;
                    }
                }
                if (count > 0)
                {
                    characters = CharacterSystem.Create(count);
                    context = CharacterContext.Create();
                    controls = new Buf<BasicInput>(count);
                    controls.Resize(count);
                    if (hasProfiles) profiles = new PlatformerHost(count);
                }
                if (vehicleCount != 0) vehicles = new VehicleHost(definitions, vehicleCount);
                for (int i = 0; i < actors.Length; i++) Add(i, definitions[i]);
                foreach (ref readonly var joint in joints) world.AddJoint(joint.Build(definitions));
                if (tables > 0)
                {
                    receivers = new Receiver[tables];
                    int body = 0, capsule = bodyTables;
                    for (int i = 0; i < actors.Length; i++)
                        if (definitions[i].Presets is { Length: > 0 } presets)
                        {
                            int row = actors[i].Role == PhysicsRole.Character ? capsule++ : body++;
                            Prepare(ref receivers[row], i, presets);
                        }
                }
                if (count > 0)
                {
                    characters.EnsureMaps(world);
                    for (int i = 0; i < actors.Length; i++)
                        if (actors[i].Role == PhysicsRole.Kinematic)
                            characters.AddPlatform(world, i);
                    profiles?.Save();
                    characters.Save(ref initial);
                }
                world.UpdateBroadphase();
                snapshot = new Buf<byte>(world.SnapshotSize);
                world.Capture(snapshot.Ptr);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        void Add(int index, in PhysicsActor actor)
        {
            ref var item = ref actors[index];
            item.Role = actor.Role;
            item.Start = actor.Start;
            item.Character = -1;
            var size = actor.Size;
            if (!(size.x > 0 && size.y > 0 && size.z > 0 &&
                  float.IsFinite(size.x) && float.IsFinite(size.y) && float.IsFinite(size.z)))
                throw new ArgumentException("Use positive, finite Py body dimensions.");
            if (item.Role == PhysicsRole.Character)
            {
                float radius = size.x * 0.5f;
                if (size.y < size.x) throw new ArgumentException("The character height must be at least its diameter.");
                int capsule = world.Shapes.AddCapsule(new V3(0, radius, 0), new V3(0, size.y - radius, 0), radius);
                item.Character = characters.Add(ref world, capsule, item.Start, Filter.Default, CharacterProperties.Default);
                profiles?.Add(item.Character, actor, capsule, ref world);
                return;
            }
            int box = world.Shapes.AddBox(default, size * 0.5f, Q.Identity);
            switch (item.Role)
            {
                case PhysicsRole.Static:
                    world.AddStatic(box, item.Start, Filter.Default);
                    break;
                case PhysicsRole.Dynamic:
                    if (!(actor.Mass > 0 && float.IsFinite(actor.Mass))) throw new ArgumentException("Use a positive, finite Py mass.");
                    world.AddDynamic(box, item.Start, actor.Mass, actor.Vehicle?.Filter ?? Filter.Default);
                    if (actor.Vehicle != null) world.MotionRef(index) = actor.Vehicle.InitialMotion(world, box, actor);
                    if (!item.Commands.Capture(ref world, index)) throw new InvalidOperationException("Py could not capture this body's settings.");
                    break;
                case PhysicsRole.Kinematic:
                    world.AddKinematic(box, item.Start, Filter.Default);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(actor.Role));
            }
        }

        void Prepare(ref Receiver receiver, int index, PhysicsPreset[] presets)
        {
            ref var actor = ref actors[index];
            receiver.Index = index;
            var slots = receiver.Slots = new ColliderPreset[presets.Length + 1];
            if (actor.Role == PhysicsRole.Character) slots[0].Shape = -1;
            else
            {
                if (actor.Role == PhysicsRole.Dynamic) receiver.Commands = actor.Commands;
                else if (!receiver.Commands.Capture(ref world, index))
                    throw new InvalidOperationException("Py could not capture the original collider.");
                slots[0] = receiver.Commands.Original;
            }
            for (int slot = 1; slot < slots.Length; slot++)
            {
                var row = presets[slot - 1] ?? throw new ArgumentException($"Py: assign preset {slot} on actor {index}.");
                var size = row.Size;
                if (!(size.x > 0 && size.y > 0 && float.IsFinite(size.x) && float.IsFinite(size.y)))
                    throw new ArgumentException($"Py: check dimensions on actor {index}, preset {slot}.");
                if (actor.Role == PhysicsRole.Character)
                {
                    if (size.y < size.x) throw new ArgumentException($"Py: height must cover the diameter on actor {index}, preset {slot}.");
                    float r = size.x * 0.5f;
                    slots[slot].Shape = world.Shapes.AddCapsule(new V3(0, r, 0), new V3(0, size.y - r, 0), r);
                    continue;
                }
                var surface = row.Surface;
                if (!(size.z > 0 && float.IsFinite(size.z) && surface.Friction >= 0 && float.IsFinite(surface.Friction) &&
                    surface.Restitution >= 0 && surface.Restitution <= 1 && (uint)surface.FrictionCombine <= 3 &&
                    (uint)surface.RestitutionCombine <= 3))
                    throw new ArgumentException($"Py: check box size and surface on actor {index}, preset {slot}.");
                int box = world.Shapes.AddBox(default, size * 0.5f, Q.Identity);
                if (!ColliderPreset.TryCreate(ref world, box, row.Layers, surface, out slots[slot]))
                    throw new ArgumentException($"Py: invalid collider on actor {index}, preset {slot}.");
            }
        }

        void EnsureLive()
        {
            if (!snapshot.IsCreated) throw new ObjectDisposedException(nameof(PhysicsPlayback));
        }

        public long Tick => world.Tick;
        public int BodyCount => actors.Length;
        public ulong Digest
        {
            get
            {
                EnsureLive();
                ulong value = world.Digest();
                if (vehicles != null) value ^= vehicles.Digest();
                return profiles == null ? value : value ^ profiles.Digest();
            }
        }

        public bool CastRay(in RayInput input, out RayHit hit)
        {
            EnsureLive();
            return world.CastRay(in input, out hit);
        }

        public ReadOnlySpan<ContactEvent> Contacts
        {
            get
            {
                EnsureLive();
                return new ReadOnlySpan<ContactEvent>(world.Events.Ptr, world.Events.Length);
            }
        }

        public uint BodyLayers(int index)
        {
            EnsureLive();
            if ((uint)index >= (uint)actors.Length) throw new ArgumentOutOfRangeException(nameof(index));
            return world.Bodies[index].Filter.BelongsTo;
        }

        public void EnableContactReporting(int index, bool triggers = true, bool contacts = true)
        {
            EnsureLive();
            if ((uint)index >= (uint)actors.Length) throw new ArgumentOutOfRangeException(nameof(index));
            ref var flags = ref world.Bodies[index].Flags;
            if (triggers) flags |= BodyFlags.ReportTriggers;
            if (contacts) flags |= BodyFlags.ReportContacts;
        }

        public Pose PoseAt(int index)
        {
            EnsureLive();
            if ((uint)index >= (uint)actors.Length) throw new ArgumentOutOfRangeException(nameof(index));
            return world.Bodies[index].Pose;
        }

        VehicleHost VehicleHostAt(int index)
        {
            EnsureLive();
            return vehicles ?? throw new ArgumentException("Py: add Scene Vehicle to a Dynamic Scene Body.", nameof(index));
        }

        public VehicleState VehicleAt(int index)
        {
            var host = VehicleHostAt(index);
            return host.State(host.Slot(index));
        }

        public VehicleTelemetry TelemetryAt(int index)
        {
            var host = VehicleHostAt(index);
            return host.Telemetry(host.Slot(index));
        }

        public ReadOnlySpan<WheelState> WheelsAt(int index)
        {
            var host = VehicleHostAt(index);
            return host.Wheels(host.Slot(index));
        }

        public ReadOnlySpan<WheelContact> ContactsAt(int index)
        {
            var host = VehicleHostAt(index);
            return host.Contacts(host.Slot(index));
        }

        public bool Grounded(int index)
        {
            EnsureLive();
            int id = actors[index].Character;
            return id >= 0 && characters.States[id].IsGrounded;
        }

        public bool OnRope(int index) => PlatformerAt(index).Mode == PlatformerMode.Rope;

        public PlatformerState PlatformerAt(int index)
        {
            EnsureLive();
            int id = actors[index].Character;
            if (profiles == null || id < 0 || !profiles.Enabled(id))
                throw new ArgumentException("Py: select a Character with Platformer enabled.", nameof(index));
            return profiles.State(id);
        }

        internal ref AbilityCommand Abilities(int index)
        {
            EnsureLive();
            int id = actors[index].Character;
            if (profiles == null || id < 0 || !profiles.Enabled(id))
                throw new ArgumentException("Py: enable Platformer on the receiving Character.", nameof(index));
            return ref profiles.Commands[id];
        }

        public void SubmitAbility(int index, in AbilityCommand command) =>
            AbilityKind.Combine(ref Abilities(index), command);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref PhysicsInput Input(int index)
        {
            var staging = inputs;
            if ((uint)index < (uint)staging.Length) return ref staging[index];
            throw InvalidInputIndex();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal ref JointCommand JointInput(int index)
        {
            var staging = constraints;
            if ((uint)index < (uint)staging.Length) return ref staging[index].Input;
            throw InvalidInputIndex();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        Exception InvalidInputIndex()
        {
            EnsureLive();
            return new IndexOutOfRangeException();
        }

        internal Joint JointAt(int index)
        {
            EnsureLive();
            if ((uint)index >= (uint)constraints.Length) throw new ArgumentOutOfRangeException(nameof(index));
            return world.Joints[index];
        }

        public void Step()
        {
            EnsureLive();
            vehicles?.Gather(inputs);
            bool moved = false;
            for (int row = 0; row < bodyTables; row++)
            {
                ref var receiver = ref receivers[row];
                ref var command = ref inputs[receiver.Index].Options;
                if ((receiver.Commands.Active | command.Channels) == 0) continue;
                if (!receiver.Commands.Apply(ref world, receiver.Index, command, receiver.Pick(command.Shape),
                    receiver.Pick(command.Surface), receiver.Pick(command.Layers), out bool changed))
                    throw new InvalidOperationException("Py rejected a collider command.");
                moved |= changed;
                command = default;
            }
            for (int row = bodyTables; row < receivers.Length; row++)
            {
                ref var receiver = ref receivers[row];
                var command = inputs[receiver.Index].Options;
                if (command.Channels != 0 && (command.Channels != BodyChannel.Shape || (uint)command.Shape >= (uint)receiver.Slots.Length))
                    throw new ArgumentException($"Py: select a valid character shape on actor {receiver.Index}.");
                receiver.Requested = command.CharacterSlot(receiver.Slots.Length - 1);
            }
            for (int i = 0; i < actors.Length; i++)
            {
                ref var actor = ref actors[i];
                ref var next = ref inputs[i];
                switch (actor.Role)
                {
                    case PhysicsRole.Character:
                        DrivingState state = default;
                        DrivingKind.Apply(next.Driving, ref state);
                        DrivingInput drive = default;
                        state.BeforeController(ref drive);
                        controls[actor.Character] = new BasicInput { Move = new V3(drive.Move.x, 0, drive.Move.z), Jump = drive.Jump };
                        break;
                    case PhysicsRole.Dynamic:
                        var preset = actor.Commands.Original;
                        if (!actor.Commands.Apply(ref world, i, next.Options, preset, preset, preset, out bool changed))
                            throw new InvalidOperationException("Py rejected a body command.");
                        moved |= changed;
                        LoadKind.Apply(next.Load, ref next.Forces);
                        ForceCommands.Submit(ref world, i, ref next.Forces);
                        break;
                    case PhysicsRole.Kinematic:
                        PlatformMotionKind.Apply(next.Platform, ref actor.Platform);
                        moved |= actor.Platform.Apply(actor.Start, ref world.Bodies[i].Pose);
                        break;
                }
                next = default;
            }
            if (moved) world.UpdateBroadphase();
            if (characters.Count != 0)
            {
                for (int row = bodyTables; row < receivers.Length; row++)
                {
                    ref var receiver = ref receivers[row];
                    if (receiver.Requested != receiver.Applied &&
                        characters.TrySetCapsule(ref world, receiver.Index, receiver.Slots[receiver.Requested].Shape))
                        receiver.Applied = receiver.Requested;
                }
                characters.UpdatePlatforms(world);
                var rules = BasicRules.Create(controls);
                rules.Base.GravityVector = world.Gravity;
                if (profiles != null) profiles.Tick(ref world, ref characters, ref context, ref rules, controls);
                else characters.Tick(ref world, ref rules, ref context, world.FixedDelta);
            }
            for (int i = 0; i < constraints.Length; i++)
            {
                ref var receiver = ref constraints[i];
                if (receiver.Input.Channels == 0 && !receiver.Input.Reset && receiver.State.Active.Channels == 0 &&
                    receiver.State.Captured == 0) continue;
                JointTimelineKind.Apply(receiver.Input, ref receiver.State);
                receiver.Input = default;
                ref var joint = ref world.Joints[i];
                if (!receiver.State.Apply(ref joint)) continue;
                world.Wake(joint.BodyA);
                world.Wake(joint.BodyB);
            }
            vehicles?.Step(ref world);
            world.Step();
        }

        public void Reset()
        {
            EnsureLive();
            world.Restore(snapshot.Ptr);
            Array.Clear(constraints, 0, constraints.Length);
            if (characters.Count != 0) characters.Restore(initial);
            profiles?.Reset();
            vehicles?.Reset();
            for (int row = 0; row < receivers.Length; row++)
            {
                ref var receiver = ref receivers[row];
                receiver.Commands.Active = 0;
                receiver.Requested = receiver.Applied = 0;
            }
            for (int i = 0; i < actors.Length; i++)
            {
                actors[i].Platform = default;
                actors[i].Commands.Active = 0;
                inputs[i] = default;
            }
        }

        public void Dispose()
        {
            profiles?.Dispose();
            snapshot.Dispose();
            inputs = Array.Empty<PhysicsInput>();
            constraints = Array.Empty<Constraint>();
            controls.Dispose();
            initial.Dispose();
            context.Dispose();
            characters.Dispose();
            world.Dispose();
        }
    }
}
