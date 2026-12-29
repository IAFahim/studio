using System;
using NUnit.Framework;
using Py.Character;
using Py.Unity;
using Tl;
using UnityEngine;
using global::Unity.Entities;
using global::Unity.Mathematics;
using global::Unity.Transforms;
using EcsWorld = global::Unity.Entities.World;
using Object = UnityEngine.Object;

namespace Py.Timeline
{
    public sealed class PyAbilityTests
    {
        static TlFrame<T> FrameOf<T>(T clip, FrameFlags flags = 0) where T : unmanaged =>
            new TlFrame<T>(new Frame<TlNoSettings<T>, T>(default, clip, 0, 6, 0, 0, flags));

        [Test]
        public void RestoresHeldAndLookWithoutRearmingExternalPresses()
        {
            var input = new AbilityInput
            {
                Held = PlatformerButtons.Crouch,
                Pressed = PlatformerButtons.Dash | PlatformerButtons.Fly,
                Look = new Tl.Mathematics.float3(-1, 0, 0)
            };
            var combined = DashTrack.Fire(FrameOf(new DashClip()));
            AbilityKind.Combine(ref combined, RollTrack.Fire(FrameOf(new RollClip())));
            AbilityKind.Combine(ref combined, CrouchTrack.Evaluate(FrameOf(new CrouchClip())));
            AbilityKind.Combine(ref combined, HoldJumpTrack.Evaluate(FrameOf(new HoldJumpClip())));
            AbilityKind.Combine(ref combined, LookTrack.Evaluate(FrameOf(new LookClip { Right = 3 })));
            AbilityKind.Combine(ref combined, LookTrack.Evaluate(FrameOf(new LookClip { Forward = 4 })));
            var state = new AbilityState();
            AbilityKind.Apply(combined, ref state);
            state.BeforeController(ref input);
            Assert.AreEqual(PlatformerButtons.Crouch | PlatformerButtons.Jump, input.Held);
            Assert.AreEqual(PlatformerButtons.Dash | PlatformerButtons.Roll | PlatformerButtons.Fly, input.Pressed);
            Assert.AreEqual(0.6f, input.Look.x, 1e-6f);
            Assert.AreEqual(0.8f, input.Look.z, 1e-6f);
            input.Pressed = default;
            state.AfterController(ref input);
            Assert.AreEqual(PlatformerButtons.Crouch, input.Held);
            Assert.AreEqual(PlatformerButtons.None, input.Pressed);
            Assert.AreEqual(-1, input.Look.x);
            AbilityKind.Apply(combined, ref state);
            AbilityKind.Idle(ref state);
            state.BeforeController(ref input);
            Assert.AreEqual(PlatformerButtons.Crouch, input.Held);
            Assert.AreEqual(PlatformerButtons.None, input.Pressed);
        }

        [Test]
        public void ReverseClipsAndSkippedControllersCannotLatchSyntheticButtons()
        {
            const FrameFlags reverse = FrameFlags.Reverse;
            Assert.IsFalse(InteractTrack.Fire(FrameOf(new InteractClip(), reverse)).Any);
            Assert.IsFalse(HoldJumpTrack.Evaluate(FrameOf(new HoldJumpClip { ForwardOnly = true }, reverse)).Any);
            var pulse = ToggleFlightTrack.Fire(FrameOf(new ToggleFlightClip { AlsoOnReverse = true }, reverse));
            var state = new AbilityState();
            var input = new AbilityInput { Pressed = PlatformerButtons.Interact };
            AbilityKind.Apply(pulse, ref state);
            state.BeforeController(ref input);
            Assert.AreEqual(PlatformerButtons.Interact | PlatformerButtons.Fly, input.Pressed);
            state.AfterController(ref input);
            Assert.AreEqual(PlatformerButtons.Interact, input.Pressed);
            Assert.IsFalse(state.Active.Any);
            Assert.IsFalse(state.Saved.Any);
        }

        sealed class Runner : IDisposable
        {
            readonly EcsWorld ecs = new EcsWorld("Py ability inputs");
            readonly Entity actor;
            readonly SystemHandle[] systems;
            PyWorld world = PyWorld.Create(32, 2);
            int ticks;
            public EntityManager Entities => ecs.EntityManager;
            public PyCharacterState Character => Entities.GetComponentData<PyCharacterState>(actor);
            public PyPlatformerInput Input => Entities.GetComponentData<PyPlatformerInput>(actor);
            public PlatformerState State => Entities.GetComponentData<PyPlatformerState>(actor).Value;

            public Runner(PlatformerAbilities abilities = PlatformerAbilities.All)
            {
                Entities.AddComponentData(Entities.CreateEntity(), world);
                Box(new Vector3(0, -0.5f, 0), new Vector3(80, 1, 80));
                actor = Entities.CreateEntity();
                var asset = ScriptableObject.CreateInstance<PyCharacterAsset>();
                var profile = ScriptableObject.CreateInstance<PyPlatformerAsset>();
                try
                {
                    profile.Abilities = abilities;
                    var character = asset.ToDefinition();
                    var control = asset.ToControl();
                    Entities.AddComponentData(actor, LocalTransform.FromPositionRotation(new float3(0, 0.01f, 0), quaternion.identity));
                    Entities.AddComponentData(actor, character);
                    Entities.AddComponentData(actor, control);
                    Entities.AddComponentData(actor, profile.ToDefinition(character, control));
                    Entities.AddComponentData(actor, new PyCharacterInput());
                    Entities.AddComponentData(actor, new PyCharacterState());
                    Entities.AddComponentData(actor, new PyPlatformerInput());
                    Entities.AddComponentData(actor, new PyPlatformerState());
                    Entities.AddComponentData(actor, new DrivingState());
                    Entities.AddComponentData(actor, new AbilityState());
                }
                finally
                {
                    Object.DestroyImmediate(profile);
                    Object.DestroyImmediate(asset);
                }
                systems = new[]
                {
                    ecs.CreateSystem<PyBodySpawnSystem>(),
                    ecs.CreateSystem<PyDrivingSystem>(),
                    ecs.CreateSystem<PyAbilitySystem>(),
                    ecs.CreateSystem<PyCharacterSystem>(),
                    ecs.CreateSystem<PyAbilityRestoreSystem>(),
                    ecs.CreateSystem<PyDrivingRestoreSystem>(),
                    ecs.CreateSystem<PyStepSystem>()
                };
            }

            public void Box(Vector3 position, Vector3 size, bool climbable = false)
            {
                var asset = ScriptableObject.CreateInstance<PyBodyAsset>();
                try
                {
                    asset.Mode = PyBodyMode.Static;
                    asset.Shape = PyShapeKind.Box;
                    asset.BoxSize = size;
                    asset.Climbable = climbable;
                    Entities.AddComponentData(Entities.CreateEntity(), asset.ToDefinition(position, Quaternion.identity, Vector3.one));
                }
                finally { Object.DestroyImmediate(asset); }
            }

            public void Step(AbilityCommand ability = default, bool move = false, bool jump = false)
            {
                var drive = move ? MovementTrack.Evaluate(FrameOf(new MovementClip { Forward = 1 })) : default;
                if (jump) DrivingKind.Combine(ref drive, JumpTrack.Fire(FrameOf(new JumpClip())));
                var driving = Entities.GetComponentData<DrivingState>(actor);
                var commands = Entities.GetComponentData<AbilityState>(actor);
                DrivingKind.Apply(drive, ref driving);
                AbilityKind.Apply(ability, ref commands);
                Entities.SetComponentData(actor, driving);
                Entities.SetComponentData(actor, commands);
                ecs.SetTime(new global::Unity.Core.TimeData(++ticks / 60d, 1f / 60f));
                foreach (var system in systems) system.Update(ecs.Unmanaged);
                Entities.CompleteAllTrackedJobs();
            }

            public void Stand()
            {
                for (int i = 0; i < 8; i++) Step();
                Assert.IsTrue(Character.IsGrounded);
            }

            public void Dispose()
            {
                ecs.Dispose();
                world.Dispose();
            }
        }

        [TestCase(PlatformerMode.Roll)]
        [TestCase(PlatformerMode.Dash)]
        public void GroundActionsUseTheProfileAndReleaseInputs(PlatformerMode expected)
        {
            using var runner = new Runner();
            runner.Stand();
            runner.Step(CrouchTrack.Evaluate(FrameOf(new CrouchClip())));
            Assert.IsTrue(runner.State.Crouched);
            runner.Step();
            Assert.IsFalse(runner.State.Crouched);
            var press = expected == PlatformerMode.Dash ? DashTrack.Fire(FrameOf(new DashClip())) : RollTrack.Fire(FrameOf(new RollClip()));
            runner.Step(press, true);
            Assert.AreEqual(expected, runner.State.Mode);
            Assert.Greater(runner.Character.Velocity.z, 1f);
            Assert.AreEqual(PlatformerButtons.None, runner.Input.Pressed);
            Assert.AreEqual(PlatformerButtons.None, runner.Input.Held);
            runner.Step();
            Assert.AreEqual(PlatformerButtons.None, runner.State.Held);
        }

        [Test]
        public void DisabledActionsCannotForceTheirModes()
        {
            using var runner = new Runner(PlatformerAbilities.None);
            runner.Stand();
            var commands = DashTrack.Fire(FrameOf(new DashClip()));
            AbilityKind.Combine(ref commands, ToggleFlightTrack.Fire(FrameOf(new ToggleFlightClip())));
            runner.Step(commands, true);
            Assert.AreEqual(PlatformerMode.Ground, runner.State.Mode);
        }

        [Test]
        public void FlightTogglesAndHeldJumpDrivesAscent()
        {
            using var runner = new Runner();
            runner.Stand();
            var hold = HoldJumpTrack.Evaluate(FrameOf(new HoldJumpClip()));
            var toggle = ToggleFlightTrack.Fire(FrameOf(new ToggleFlightClip()));
            var initial = toggle;
            AbilityKind.Combine(ref initial, hold);
            runner.Step(initial);
            for (int i = 0; i < 8; i++) runner.Step(hold);
            Assert.AreEqual(PlatformerMode.Fly, runner.State.Mode);
            Assert.Greater(runner.Character.Velocity.y, 1f);
            runner.Step(toggle);
            Assert.AreNotEqual(PlatformerMode.Fly, runner.State.Mode);
        }

        [Test]
        public void SustainedJumpGlidesOnDescentAndReleases()
        {
            using var runner = new Runner();
            runner.Stand();
            var hold = HoldJumpTrack.Evaluate(FrameOf(new HoldJumpClip()));
            runner.Step(hold, jump: true);
            Assert.Greater(runner.Character.Velocity.y, 0f);
            for (int i = 0; i < 180 && runner.State.Mode != PlatformerMode.Glide; i++) runner.Step(hold);
            Assert.AreEqual(PlatformerMode.Glide, runner.State.Mode);
            runner.Step();
            Assert.AreNotEqual(PlatformerMode.Glide, runner.State.Mode);
        }

        [Test]
        public void InteractCatchesAndReleasesAnOverheadAnchor()
        {
            using var runner = new Runner();
            runner.Entities.AddComponentData(runner.Entities.CreateEntity(), new PyRopeAnchor { Point = V3.Up * 5f });
            runner.Stand();
            runner.Step(jump: true);
            runner.Step();
            var interact = InteractTrack.Fire(FrameOf(new InteractClip()));
            runner.Step(interact);
            Assert.AreEqual(PlatformerMode.Rope, runner.State.Mode);
            runner.Step();
            runner.Step(interact);
            Assert.AreNotEqual(PlatformerMode.Rope, runner.State.Mode);
        }

        [Test]
        public void ForwardMovementEntersClimbOnTaggedSurface()
        {
            using var runner = new Runner();
            runner.Box(new Vector3(0, 2, 3.5f), new Vector3(4, 4, 3), true);
            runner.Stand();
            for (int i = 0; i < 45 && runner.State.Mode != PlatformerMode.Climb; i++) runner.Step(move: true);
            Assert.AreEqual(PlatformerMode.Climb, runner.State.Mode);
            runner.Step(move: true);
            Assert.Greater(runner.Character.Velocity.y, 0f);
        }

        [Test]
        public void MovementAlongAWallThenJumpLaunchesAway()
        {
            using var runner = new Runner();
            runner.Box(new Vector3(1.3f, 5, 0), new Vector3(1, 10, 60));
            for (int i = 0; i < 40; i++) runner.Step(move: true);
            runner.Step(move: true, jump: true);
            for (int i = 0; i < 15; i++) runner.Step(move: true);
            Assert.AreEqual(PlatformerMode.WallRun, runner.State.Mode);
            runner.Step(move: true, jump: true);
            Assert.AreEqual(PlatformerMode.Air, runner.State.Mode);
            Assert.Less(runner.Character.Velocity.x, -1f);
        }
    }
}
