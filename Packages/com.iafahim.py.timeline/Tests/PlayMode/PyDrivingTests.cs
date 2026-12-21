using System;
using NUnit.Framework;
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
    public sealed class PyDrivingTests
    {
        static TlFrame<T> FrameOf<T>(T clip, FrameFlags flags = 0) where T : unmanaged =>
            new TlFrame<T>(new Frame<TlNoSettings<T>, T>(default, clip, 5, 10, 5, 0, flags));

        [Test]
        public void CurvesAndOverlapsOnlyOverrideActiveChannelsDuringTheControllerPass()
        {
            var acceleration = new AccelerationClip { Throttle = 1, UseCurve = true, Strength = TlCurve.Constant(0.25f) };
            var total = AccelerationTrack.Evaluate(FrameOf(acceleration));
            DrivingKind.Combine(ref total, AccelerationTrack.Evaluate(FrameOf(acceleration)));
            DrivingKind.Combine(ref total, SteeringTrack.Evaluate(FrameOf(new SteeringClip { Turn = -2 })));
            DrivingKind.Combine(ref total, BrakeTrack.Evaluate(FrameOf(new BrakeClip { Pressure = 0 })));
            DrivingKind.Combine(ref total, HandbrakeTrack.Evaluate(FrameOf(new HandbrakeClip { Pressure = 1.6f })));
            var state = new DrivingState();
            DrivingKind.Apply(total, ref state);
            var input = new DrivingInput
            {
                Throttle = 0.1f,
                Steering = 0.6f,
                Brake = 0.25f,
                Handbrake = 0.75f,
                Move = new Tl.Mathematics.float3(0, 0, 1),
                Jump = true
            };
            state.BeforeController(ref input);
            Assert.AreEqual(0.5f, input.Throttle);
            Assert.AreEqual(-1f, input.Steering);
            Assert.AreEqual(0, input.Brake);
            Assert.AreEqual(1, input.Handbrake);
            Assert.AreEqual(1, input.Move.z);
            Assert.IsTrue(input.Jump);
            input.Jump = false;
            state.AfterController(ref input);
            Assert.AreEqual(0.1f, input.Throttle);
            Assert.AreEqual(0.6f, input.Steering);
            Assert.AreEqual(0.25f, input.Brake);
            Assert.AreEqual(0.75f, input.Handbrake);
            Assert.IsFalse(input.Jump);
            DrivingKind.Apply(total, ref state);
            DrivingKind.Idle(ref state);
            state.BeforeController(ref input);
            Assert.AreEqual(0.1f, input.Throttle);
            Assert.AreEqual(0.25f, input.Brake);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void JumpPulsesOnceAndCannotRearmAConsumedExternalPress(bool externalJump)
        {
            var move = MovementTrack.Evaluate(FrameOf(new MovementClip { Right = 3, Forward = 4 }));
            var jump = JumpTrack.Fire(FrameOf(new JumpClip()));
            DrivingKind.Combine(ref move, jump);
            var input = new DrivingInput { Jump = externalJump };
            var state = default(DrivingState);
            DrivingKind.Apply(move, ref state);
            state.BeforeController(ref input);
            Assert.AreEqual(0.6f, input.Move.x, 1e-5f);
            Assert.AreEqual(0.8f, input.Move.z, 1e-5f);
            Assert.IsTrue(input.Jump);
            input.Jump = false;
            state.AfterController(ref input);
            state.BeforeController(ref input);
            Assert.IsFalse(input.Jump);
            Assert.AreEqual(0f, input.Move.z);
            Assert.AreEqual((DrivingChannels)0, JumpTrack.Fire(FrameOf(new JumpClip(), FrameFlags.Reverse)).Channels);
            Assert.AreEqual(DrivingChannels.Jump, JumpTrack.Fire(FrameOf(new JumpClip { AlsoOnReverse = true }, FrameFlags.Reverse)).Channels);
        }

        static Entity Actor(EntityManager entities, float x, float height)
        {
            var entity = entities.CreateEntity();
            entities.AddComponentData(entity, LocalTransform.FromPositionRotation(new float3(x, height, 0), quaternion.identity));
            entities.AddComponentData(entity, default(DrivingState));
            return entity;
        }

        static Entity Car(EntityManager entities, PyVehicleAsset asset)
        {
            var car = Actor(entities, 5, 0.85f);
            entities.AddComponentData(car, asset.ToDefinition());
            entities.AddComponentData(car, new PyVehicleInput { Steering = 0.1f });
            entities.AddComponentData(car, default(PyVehicleState));
            var wheels = entities.AddBuffer<PyWheel>(car);
            for (int i = 0; i < asset.Wheels.Length; i++) wheels.Add(new PyWheel { Spec = asset.ToWheel(i) });
            var table = entities.AddBuffer<PyVehicleTable>(car);
            for (int i = 0; i < asset.TableLength; i++) table.Add(new PyVehicleTable { Value = asset.TableValue(i) });
            return car;
        }

        static Entity Runner(EntityManager entities, PyCharacterAsset asset)
        {
            var actor = Actor(entities, -5, 0.05f);
            entities.AddComponentData(actor, asset.ToDefinition());
            entities.AddComponentData(actor, asset.ToControl());
            entities.AddComponentData(actor, default(PyCharacterInput));
            entities.AddComponentData(actor, default(PyCharacterState));
            return actor;
        }

        static void Command(EntityManager entities, Entity target, DrivingCommand command)
        {
            var state = entities.GetComponentData<DrivingState>(target);
            DrivingKind.Apply(command, ref state);
            entities.SetComponentData(target, state);
        }

        [Test]
        public void GroundedCarAndRunnerUseTheRealFixedStepControllers()
        {
            long live = PyMemory.Live;
            var world = PyWorld.Create(16, 1);
            var carAsset = ScriptableObject.CreateInstance<PyVehicleAsset>();
            var runnerAsset = ScriptableObject.CreateInstance<PyCharacterAsset>();
            try
            {
                using var ecs = new EcsWorld("Py driving");
                var entities = ecs.EntityManager;
                entities.AddComponentData(entities.CreateEntity(), world);
                entities.AddComponentData(entities.CreateEntity(), new PyBodyDefinition
                {
                    Mode = PyBodyMode.Static,
                    Shape = PyShapeKind.Box,
                    Size = new V3(80, 0.5f, 80),
                    Pose = new Pose(Q.Identity, new V3(0, -0.5f, 0)),
                    Material = Material.Default,
                    Filter = Filter.Default
                });
                var car = Car(entities, carAsset);
                var runner = Runner(entities, runnerAsset);
                var systems = new[]
                {
                    ecs.CreateSystem<PyBodySpawnSystem>(),
                    ecs.CreateSystem<PyDrivingSystem>(),
                    ecs.CreateSystem<PyCharacterSystem>(),
                    ecs.CreateSystem<PyVehicleSystem>(),
                    ecs.CreateSystem<PyDrivingRestoreSystem>(),
                    ecs.CreateSystem<PyStepSystem>()
                };
                var drive = AccelerationTrack.Evaluate(FrameOf(new AccelerationClip { Throttle = 1 }));
                DrivingKind.Combine(ref drive, SteeringTrack.Evaluate(FrameOf(new SteeringClip { Turn = 0 })));
                var walk = MovementTrack.Evaluate(FrameOf(new MovementClip { Forward = 1 }));
                var jump = JumpTrack.Fire(FrameOf(new JumpClip()));
                const float dt = 1f / 60;
                float peak = 0;
                for (int i = 0; i < 120; i++)
                {
                    ecs.SetTime(new global::Unity.Core.TimeData((i + 1) * dt, dt));
                    var movement = walk;
                    if (i == 30) DrivingKind.Combine(ref movement, jump);
                    Command(entities, car, drive);
                    Command(entities, runner, movement);
                    foreach (var system in systems) system.Update(ecs.Unmanaged);
                    entities.CompleteAllTrackedJobs();
                    peak = Mathf.Max(peak, entities.GetComponentData<LocalTransform>(runner).Position.y);
                }

                Assert.Greater(entities.GetComponentData<LocalTransform>(car).Position.z, 2);
                Assert.Greater(entities.GetComponentData<LocalTransform>(runner).Position.z, 2);
                Assert.Greater(peak, 0.4f);
                Assert.AreEqual(0, entities.GetComponentData<PyVehicleInput>(car).Throttle);
                Assert.AreEqual(0.1f, entities.GetComponentData<PyVehicleInput>(car).Steering);
                Assert.AreEqual(0, entities.GetComponentData<PyCharacterInput>(runner).Move.z);
                Assert.IsFalse(entities.GetComponentData<PyCharacterInput>(runner).Jump);
            }
            finally
            {
                world.Dispose();
                Object.DestroyImmediate(carAsset);
                Object.DestroyImmediate(runnerAsset);
            }
            Assert.AreEqual(live, PyMemory.Live);
        }

        [Test]
        public void WarmCompositionDoesNotAllocate()
        {
            var state = new DrivingState();
            var input = new DrivingInput { Brake = 0.2f };
            var cue = BrakeTrack.Evaluate(FrameOf(new BrakeClip { Pressure = 0.8f }));
            float sum = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 1024; i++)
                {
                    DrivingKind.Apply(cue, ref state);
                    state.BeforeController(ref input);
                    sum += input.Brake;
                    state.AfterController(ref input);
                }
                long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
                if (pass == 1) Assert.AreEqual(0, bytes);
            }
            Assert.Greater(sum, 1500);
            Assert.AreEqual(0.2f, input.Brake);
        }
    }
}
