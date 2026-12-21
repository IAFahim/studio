using System;
using NUnit.Framework;
using Py.Unity;
using Py.Vehicles;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using EcsWorld = Unity.Entities.World;
using Object = UnityEngine.Object;

namespace Py.Timeline
{
    public sealed unsafe class PyWheelVisualTests
    {
        static void Near(float3 expected, float3 actual)
        {
            Assert.Less(math.distance(expected, actual), 0.00001f);
        }

        [Test]
        public void TiltedSuspensionSteersBeforeRollingAndUsesTheRecordedAngleWithoutAllocation()
        {
            var wheel = new PyWheel
            {
                Spec = new WheelSpec
                {
                    SuspensionPosition = new V3(1f, 2f, -1f),
                    SuspensionRotation = M.AxisAngle(V3.Forward, M.HalfPi)
                },
                State = new WheelState
                {
                    SuspensionLength = 0.18f, SteerAngle = M.HalfPi, RotationAngle = M.HalfPi, AngularVelocity = 100f
                }
            };
            var pose = PyWheelPose.Local(wheel);
            Near(new float3(1.18f, 2, -1), pose.pos.ToUnity());
            Near(new float3(1, 0, 0), (pose.rot * V3.Forward).ToUnity());
            Near(new float3(0, 0, -1), (pose.rot * V3.Right).ToUnity());
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 2048; i++) pose = PyWheelPose.Local(wheel);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0, allocated);
            Near(new float3(1, 0, 0), (pose.rot * V3.Forward).ToUnity());
        }

        static Entity Hub(EntityManager entities, Entity owner, int slot)
        {
            var target = entities.CreateEntity();
            entities.AddComponentData(target, new Parent { Value = owner });
            entities.AddComponentData(target, LocalTransform.FromPositionRotationScale(new float3(4, 5, 6), quaternion.identity, 0.75f));
            entities.GetBuffer<PyWheelHub>(owner).Add(new PyWheelHub { Wheel = slot, Target = target });
            return target;
        }

        static Entity Vehicle(EntityManager entities, PyVehicleAsset asset)
        {
            var owner = entities.CreateEntity();
            entities.AddComponentData(owner, LocalTransform.FromPosition(new float3(3, 0.8f, -2)));
            entities.AddComponentData(owner, asset.ToDefinition());
            entities.AddComponentData(owner, new PyVehicleInput { Throttle = 1f, Steering = 0.4f });
            entities.AddComponent<PyVehicleState>(owner);
            entities.AddBuffer<PyWheelHub>(owner);
            var table = entities.AddBuffer<PyVehicleTable>(owner);
            for (int i = 0; i < asset.TableLength; i++) table.Add(new PyVehicleTable { Value = asset.TableValue(i) });
            var wheels = entities.AddBuffer<PyWheel>(owner);
            for (int i = 0; i < asset.Wheels.Length; i++) wheels.Add(new PyWheel { Spec = asset.ToWheel(i) });
            return owner;
        }

        [Test]
        public void AllHubsFollowTheLiveSuspensionSteerAndRollWithoutChangingChassisPhysics()
        {
            var asset = ScriptableObject.CreateInstance<PyVehicleAsset>();
            var py = PyWorld.Create(16, 1);
            try
            {
                using var ecs = new EcsWorld("Wheel visuals");
                var entities = ecs.EntityManager;
                entities.AddComponentData(entities.CreateEntity(), py);
                entities.AddComponentData(entities.CreateEntity(), new PyBodyDefinition
                {
                    Mode = PyBodyMode.Static, Shape = PyShapeKind.Box, Filter = Filter.Default, Material = Material.Default,
                    Size = new V3(50, 0.5f, 50), Pose = new Pose(Q.Identity, new V3(0, -0.5f, 0))
                });
                var owner = Vehicle(entities, asset);
                var hubs = new Entity[4];
                for (int i = hubs.Length - 1; i >= 0; i--) hubs[i] = Hub(entities, owner, i);
                var spawn = ecs.CreateSystem<PyBodySpawnSystem>();
                var drive = ecs.CreateSystem<PyVehicleSystem>();
                var step = ecs.CreateSystem<PyStepSystem>();
                var visuals = ecs.CreateSystem<PyWheelVisualSystem>();
                for (int tick = 0; tick < 72; tick++)
                {
                    ecs.SetTime(new global::Unity.Core.TimeData(tick / 60d, 1f / 60f));
                    spawn.Update(ecs.Unmanaged);
                    drive.Update(ecs.Unmanaged);
                    step.Update(ecs.Unmanaged);
                    entities.CompleteAllTrackedJobs();
                    ulong before = py.Value->Digest();
                    visuals.Update(ecs.Unmanaged);
                    entities.CompleteAllTrackedJobs();
                    Assert.AreEqual(before, py.Value->Digest());
                    var wheels = entities.GetBuffer<PyWheel>(owner, true);
                    for (int i = 0; i < hubs.Length; i++)
                    {
                        var wheel = wheels[i];
                        var expected = PyWheelPose.Local(wheel);
                        var local = entities.GetComponentData<LocalTransform>(hubs[i]);
                        Near(expected.pos.ToUnity(), local.Position);
                        Near((expected.rot * V3.Forward).ToUnity(), math.forward(local.Rotation));
                        Near((expected.rot * V3.Right).ToUnity(), math.mul(local.Rotation, new float3(1, 0, 0)));
                        Assert.AreEqual(0.75f, local.Scale);
                    }
                }
                var front = entities.GetBuffer<PyWheel>(owner, true)[0];
                Assert.AreEqual(1, front.State.Grounded);
                Assert.Greater(front.State.SteerAngle, 0.1f);
                Assert.Greater(Mathf.Abs(front.State.AngularVelocity), 2f);
                Assert.Less(front.State.SuspensionLength, front.Spec.SuspensionMaxLength);
            }
            finally
            {
                py.Dispose();
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void MissingDisabledAndReparentedHubsCannotOverwriteAnotherTransform()
        {
            using var ecs = new EcsWorld("Wheel ownership");
            var entities = ecs.EntityManager;
            var asset = ScriptableObject.CreateInstance<PyVehicleAsset>();
            try
            {
                var owner = Vehicle(entities, asset);
                entities.AddComponent<PyBody>(owner);
                var detached = Hub(entities, owner, 0);
                var disabled = Hub(entities, owner, 1);
                var removed = Hub(entities, owner, 2);
                var invalid = Hub(entities, owner, 4);
                var newParent = entities.CreateEntity();
                entities.SetComponentData(detached, new Parent { Value = newParent });
                entities.SetEnabled(disabled, false);
                entities.DestroyEntity(removed);
                var replacement = entities.CreateEntity();
                entities.AddComponentData(replacement, new Parent { Value = owner });
                entities.AddComponentData(replacement, LocalTransform.FromPosition(new float3(4, 5, 6)));
                var visuals = ecs.CreateSystem<PyWheelVisualSystem>();
                visuals.Update(ecs.Unmanaged);
                entities.CompleteAllTrackedJobs();
                foreach (var target in new[] { detached, disabled, invalid, replacement })
                    Near(new float3(4, 5, 6), entities.GetComponentData<LocalTransform>(target).Position);
                entities.SetEnabled(disabled, true);
                visuals.Update(ecs.Unmanaged);
                entities.CompleteAllTrackedJobs();
                Near(asset.ToWheel(1).SuspensionPosition.ToUnity(), entities.GetComponentData<LocalTransform>(disabled).Position);
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void InspectorAcceptsPartialSlotsAndRejectsConflictingHubs()
        {
            var owner = new GameObject("Car");
            var asset = ScriptableObject.CreateInstance<PyVehicleAsset>();
            try
            {
                owner.AddComponent<PyVehicleAuthoring>().Vehicle = asset;
                var visuals = owner.AddComponent<PyWheelVisuals>();
                var pivot = new GameObject("Axle").transform;
                pivot.SetParent(owner.transform, false);
                visuals.Hubs = new[] { pivot, null, null, null };
                Assert.IsNull(visuals.Problem(asset));
                visuals.Hubs[1] = pivot;
                StringAssert.Contains("share a pivot", visuals.Problem(asset));
                visuals.Hubs[1] = owner.transform;
                StringAssert.Contains("direct child", visuals.Problem(asset));
                visuals.Hubs[1] = null;
                pivot.gameObject.AddComponent<PyBodyAuthoring>();
                StringAssert.Contains("physics body", visuals.Problem(asset));
                visuals.Hubs = Array.Empty<Transform>();
                StringAssert.Contains("number of hub slots", visuals.Problem(asset));
            }
            finally
            {
                Object.DestroyImmediate(owner);
                Object.DestroyImmediate(asset);
            }
        }
    }
}
