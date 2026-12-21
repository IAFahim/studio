using System;
using Py.Unity;
using Py.Vehicles;
using Unity.Burst;
using Unity.Burst.Intrinsics;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Transforms;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, RequireComponent(typeof(PyVehicleAuthoring))]
    [AddComponentMenu("py/Wheel Visuals")]
    public sealed class PyWheelVisuals : MonoBehaviour
    {
        [Tooltip("Direct children of this vehicle, in the Wheels order of the Vehicle asset. Each pivot is the wheel centre, with +X along the axle. Put any mesh orientation correction below that pivot. Leave individual entries empty to skip them.")]
        public Transform[] Hubs = Array.Empty<Transform>();

        void Reset()
        {
            var vehicle = GetComponent<PyVehicleAuthoring>().Vehicle;
            if (vehicle && vehicle.Wheels != null) Hubs = new Transform[vehicle.Wheels.Length];
        }

        public string Problem(PyVehicleAsset vehicle)
        {
            if (!vehicle || vehicle.Wheels == null || vehicle.Wheels.Length == 0 ||
                vehicle.Wheels.Length > VehicleSimulation.MaxWheelsPerVehicle)
                return "Assign a Vehicle asset with 1 to " + VehicleSimulation.MaxWheelsPerVehicle + " wheels.";
            if (Hubs == null || Hubs.Length != vehicle.Wheels.Length)
                return "Match the number of hub slots to the Wheels list on the Vehicle asset.";
            for (int i = 0; i < Hubs.Length; i++)
            {
                var hub = Hubs[i];
                if (!hub) continue;
                if (hub.parent != transform) return $"Wheel {i} must be a direct child of this vehicle.";
                if (hub.GetComponent<PyBodyAuthoring>() || hub.GetComponent<PyCharacterAuthoring>() || hub.GetComponent<PyVehicleAuthoring>())
                    return $"Wheel {i} needs a visual pivot without a separate physics body.";
                for (int j = 0; j < i; j++)
                    if (Hubs[j] == hub) return $"Wheels {j} and {i} share a pivot. Assign each wheel its own pivot.";
            }
            return null;
        }

        public sealed class VisualBaker : Baker<PyWheelVisuals>
        {
            public override void Bake(PyWheelVisuals source)
            {
                if (!source.enabled) return;
                var owner = GetComponent<PyVehicleAuthoring>();
                var vehicle = owner ? DependsOn(owner.Vehicle) : null;
                if (source.Hubs != null)
                    foreach (var hub in source.Hubs)
                    {
                        if (!hub) continue;
                        GetParent(hub);
                        GetComponent<PyBodyAuthoring>(hub);
                        GetComponent<PyCharacterAuthoring>(hub);
                        GetComponent<PyVehicleAuthoring>(hub);
                    }
                var problem = source.Problem(vehicle);
                if (problem != null)
                {
                    Debug.LogError(source.name + " wheel visuals. " + problem, source);
                    return;
                }
                DynamicBuffer<PyWheelHub> links = default;
                for (int i = 0; i < source.Hubs.Length; i++)
                {
                    var hub = source.Hubs[i];
                    if (!hub) continue;
                    if (!links.IsCreated) links = AddBuffer<PyWheelHub>(GetEntity(TransformUsageFlags.None));
                    links.Add(new PyWheelHub { Target = GetEntity(hub, TransformUsageFlags.Dynamic), Wheel = i });
                }
            }
        }
    }

    [InternalBufferCapacity(4)]
    public struct PyWheelHub : IBufferElementData
    {
        public Entity Target;
        public int Wheel;
    }

    public static class PyWheelPose
    {
        public static Pose Local(in PyWheel wheel)
        {
            var chassis = new VehicleBody { Rotation = Q.Identity };
            VehicleSimulation.WheelPose(chassis, wheel.Spec, wheel.State, out var position, out var rotation);
            return new Pose(rotation, position);
        }
    }

    [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    [UpdateAfter(typeof(PyVehicleSystem))]
    [UpdateAfter(typeof(PyStepSystem))]
    public partial struct PyWheelVisualSystem : ISystem
    {
        EntityQuery vehicles;
        EntityTypeHandle owners;
        BufferTypeHandle<PyWheel> wheels;
        BufferTypeHandle<PyWheelHub> hubs;
        ComponentLookup<Parent> parents;
        ComponentLookup<Disabled> disabled;
        ComponentLookup<LocalTransform> transforms;

        public void OnCreate(ref SystemState state)
        {
            vehicles = state.GetEntityQuery(ComponentType.ReadOnly<PyVehicleDefinition>(), ComponentType.ReadOnly<PyBody>(),
                ComponentType.ReadOnly<PyWheel>(), ComponentType.ReadOnly<PyWheelHub>());
            owners = state.GetEntityTypeHandle();
            wheels = state.GetBufferTypeHandle<PyWheel>(true);
            hubs = state.GetBufferTypeHandle<PyWheelHub>(true);
            parents = state.GetComponentLookup<Parent>(true);
            disabled = state.GetComponentLookup<Disabled>(true);
            transforms = state.GetComponentLookup<LocalTransform>();
            state.RequireForUpdate(vehicles);
        }

        [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
        public void OnUpdate(ref SystemState state)
        {
            owners.Update(ref state);
            wheels.Update(ref state);
            hubs.Update(ref state);
            parents.Update(ref state);
            disabled.Update(ref state);
            transforms.Update(ref state);
            state.Dependency = new PoseHubs
            {
                Owners = owners, Wheels = wheels, Hubs = hubs, Parents = parents, Disabled = disabled, Transforms = transforms
            }.ScheduleParallel(vehicles, state.Dependency);
        }

        [BurstCompile(FloatPrecision.High, FloatMode.Strict)]
        struct PoseHubs : IJobChunk
        {
            [ReadOnly] public EntityTypeHandle Owners;
            [ReadOnly] public BufferTypeHandle<PyWheel> Wheels;
            [ReadOnly] public BufferTypeHandle<PyWheelHub> Hubs;
            [ReadOnly] public ComponentLookup<Parent> Parents;
            [ReadOnly] public ComponentLookup<Disabled> Disabled;
            [NativeDisableParallelForRestriction] public ComponentLookup<LocalTransform> Transforms;

            public void Execute(in ArchetypeChunk chunk, int index, bool useEnabledMask, in v128 mask)
            {
                var actors = chunk.GetNativeArray(Owners);
                var wheels = chunk.GetBufferAccessor(ref Wheels);
                var hubs = chunk.GetBufferAccessor(ref Hubs);
                for (int i = 0; i < chunk.Count; i++)
                {
                    var states = wheels[i];
                    var links = hubs[i];
                    for (int j = 0; j < links.Length; j++)
                    {
                        var link = links[j];
                        var target = link.Target;
                        if ((uint)link.Wheel >= (uint)states.Length || !Parents.TryGetComponent(target, out var parent) ||
                            parent.Value != actors[i] || Disabled.HasComponent(target) || !Transforms.TryGetComponent(target, out var local)) continue;
                        var pose = PyWheelPose.Local(states[link.Wheel]);
                        local.Position = pose.pos.ToUnity();
                        local.Rotation = pose.rot.ToUnity();
                        Transforms[target] = local;
                    }
                }
            }
        }
    }
}
