using System;
using Py.Character;

namespace Py.Timeline
{
    public enum PhysicsRole
    {
        Character,
        Static,
        Dynamic,
        Kinematic
    }

    public struct PhysicsActor
    {
        public PhysicsRole Role;
        public Pose Start;
        public V3 Size;
        public float Mass;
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

        readonly Actor[] actors;
        readonly PhysicsInput[] inputs;
        World world;
        CharacterSystem characters;
        CharacterContext context;
        CharacterSnapshot initial;
        Buf<BasicInput> controls;
        Buf<byte> snapshot;

        public PhysicsPlayback(ReadOnlySpan<PhysicsActor> definitions, uint rate)
        {
            if (rate == 0) throw new ArgumentOutOfRangeException(nameof(rate));
            actors = new Actor[definitions.Length];
            inputs = new PhysicsInput[definitions.Length];
            try
            {
                world = World.Create(definitions.Length);
                world.FixedDelta = 1f / rate;
                int count = 0;
                foreach (ref readonly var actor in definitions)
                    if (actor.Role == PhysicsRole.Character) count++;
                if (count > 0)
                {
                    characters = CharacterSystem.Create(count);
                    context = CharacterContext.Create();
                    controls = new Buf<BasicInput>(count);
                    controls.Resize(count);
                }
                for (int i = 0; i < actors.Length; i++) Add(i, definitions[i]);
                if (count > 0)
                {
                    characters.EnsureMaps(world);
                    for (int i = 0; i < actors.Length; i++)
                        if (actors[i].Role == PhysicsRole.Kinematic)
                            characters.AddPlatform(world, i);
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
                    world.AddDynamic(box, item.Start, actor.Mass, Filter.Default);
                    if (!item.Commands.Capture(ref world, index)) throw new InvalidOperationException("Py could not capture this body's settings.");
                    break;
                case PhysicsRole.Kinematic:
                    world.AddKinematic(box, item.Start, Filter.Default);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(actor.Role));
            }
        }

        void EnsureLive()
        {
            if (!snapshot.IsCreated) throw new ObjectDisposedException(nameof(PhysicsPlayback));
        }

        public long Tick => world.Tick;
        public ulong Digest
        {
            get
            {
                EnsureLive();
                return world.Digest();
            }
        }

        public Pose PoseAt(int index)
        {
            EnsureLive();
            if ((uint)index >= (uint)actors.Length) throw new ArgumentOutOfRangeException(nameof(index));
            return world.Bodies[index].Pose;
        }

        public bool Grounded(int index)
        {
            EnsureLive();
            int id = actors[index].Character;
            return id >= 0 && characters.States[id].IsGrounded;
        }

        public ref PhysicsInput Input(int index) => ref inputs[index];

        public void Step()
        {
            EnsureLive();
            bool moved = false;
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
                characters.UpdatePlatforms(world);
                var rules = BasicRules.Create(controls);
                rules.Base.GravityVector = world.Gravity;
                characters.Tick(ref world, ref rules, ref context, world.FixedDelta);
            }
            world.Step();
        }

        public void Reset()
        {
            EnsureLive();
            world.Restore(snapshot.Ptr);
            if (characters.Count != 0) characters.Restore(initial);
            for (int i = 0; i < actors.Length; i++)
            {
                actors[i].Platform = default;
                actors[i].Commands.Active = 0;
                inputs[i] = default;
            }
        }

        public void Dispose()
        {
            snapshot.Dispose();
            controls.Dispose();
            initial.Dispose();
            context.Dispose();
            characters.Dispose();
            world.Dispose();
        }
    }
}
