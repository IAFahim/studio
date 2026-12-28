using System;
using Py.Character;

namespace Py.Timeline
{
    internal sealed unsafe class PlatformerHost : IDisposable
    {
        struct Slot
        {
            public PlatformerParams Settings;
            public bool UseAnchor;
            public V3 Anchor;
        }

        readonly Slot[] slots;
        internal readonly AbilityCommand[] Commands;
        PlatformerSystem system;
        Buf<PlatformerState> original;

        internal PlatformerHost(int count)
        {
            slots = new Slot[count];
            Commands = new AbilityCommand[count];
            system = PlatformerSystem.Create(count);
        }

        internal void Add(int index, in PhysicsActor actor, int stand, ref World world)
        {
            system.Add(actor.Start.rot * V3.Up);
            var profile = actor.Profile;
            if (profile == null) return;
            profile.Validate(actor);
            ref var slot = ref slots[index];
            slot.UseAnchor = profile.UseAnchor;
            slot.Anchor = profile.Anchor;
            ref var settings = ref slot.Settings;
            settings = PlatformerParams.Default;
            settings.DashSpeed = profile.DashSpeed;
            settings.Radius = actor.Size.x * 0.5f;
            settings.CenterHeight = actor.Size.y * 0.5f;
            settings.StandShape = stand;
            float radius = settings.Radius;
            settings.CrouchShape = world.Shapes.AddCapsule(new V3(0, radius, 0),
                new V3(0, profile.CrouchHeight - radius, 0), radius);
        }

        internal bool Enabled(int index) => slots[index].Settings.Radius > 0;
        internal PlatformerState State(int index) => system.States[index];
        internal ulong Digest() => system.Digest();
        internal void Save() => system.Save(ref original);

        internal void Tick(ref World world, ref CharacterSystem characters, ref CharacterContext context,
            ref BasicRules basic, Buf<BasicInput> controls)
        {
            characters.BeginTick(world);
            system.Base.GravityVector = world.Gravity;
            for (int i = 0; i < characters.Count; i++)
            {
                if (!Enabled(i))
                {
                    characters.UpdateRange(ref world, ref basic, ref context, i, i + 1, world.FixedDelta);
                    continue;
                }
                ref var slot = ref slots[i];
                AbilityState state = default;
                AbilityKind.Apply(Commands[i], ref state);
                Commands[i] = default;
                AbilityInput ability = default;
                state.BeforeController(ref ability);
                var move = controls[i];
                var pressed = ability.Pressed | (move.Jump ? PlatformerButtons.Jump : PlatformerButtons.None);
                system.States.Ptr[i].Held &= ~pressed;
                system.Inputs.Ptr[i] = new PlatformerInput
                {
                    Move = move.Move,
                    Look = new V3(ability.Look.x, ability.Look.y, ability.Look.z),
                    Buttons = pressed | ability.Held
                };
                system.Params = slot.Settings;
                V3 anchor = slot.Anchor;
                var env = new PlatformerEnv { Anchors = &anchor, AnchorCount = slot.UseAnchor ? 1 : 0 };
                system.UpdateRange(ref world, ref characters, ref context, env, i, i + 1, world.FixedDelta);
                ability.Pressed = default;
                state.AfterController(ref ability);
            }
            fixed (CharacterContext* ptr = &context) characters.ApplyDeferredOrdered(ref world, ptr, 1);
            for (int i = 0; i < characters.Count; i++)
            {
                if (!Enabled(i)) continue;
                system.Params = slots[i].Settings;
                system.ApplyShapes(ref world, characters, i, i + 1);
            }
            characters.WriteBack(ref world);
        }

        internal void Reset()
        {
            system.Restore(original);
            Array.Clear(Commands, 0, Commands.Length);
        }

        public void Dispose()
        {
            original.Dispose();
            system.Dispose();
        }
    }
}
