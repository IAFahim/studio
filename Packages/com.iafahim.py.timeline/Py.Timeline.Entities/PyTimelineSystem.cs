using System;
using Py.Unity;
using Tl;
using Unity.Burst;
using Unity.Burst.Intrinsics;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Jobs;

namespace Py.Timeline
{
    [BurstCompile(FloatMode = FloatMode.Strict)]
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    [UpdateAfter(typeof(TlSimulationGroup))]
    [UpdateAfter(typeof(PyBodySpawnSystem))]
    [UpdateAfter(typeof(PyDrivingSystem))]
    [UpdateBefore(typeof(PyCharacterSystem))]
    [UpdateBefore(typeof(PyVehicleSystem))]
    [UpdateBefore(typeof(PyStepSystem))]
    public unsafe partial struct PyTimelineSystem : ISystem
    {
        const int MaxPresets = (ushort.MaxValue + 1) / 4;
        EntityQuery worlds;
        CharacterShapes shapes;
        EntityQuery pushes;
        EntityQuery options;
        EntityQuery edited;
        EntityQuery retired;
        ComponentTypeHandle<PyBody> bodies;
        ComponentTypeHandle<BodyForces> forces;
        ComponentTypeHandle<BodyOptions> values;
        ComponentTypeHandle<PyTimelineBinding> bindings;
        BufferTypeHandle<PyTimelinePreset> presets;
        ComponentLookup<PyBody> bodyLookup;
        ComponentLookup<PyBodyCleanup> spawnLookup;
        ComponentLookup<PyTimelineBinding> bindingLookup;
        BufferLookup<PyTimelinePreset> presetLookup;
        int preparedGeneration;
        int preparedVersion;
        int retiredBodyOrder;
        bool prepared;

        public void OnCreate(ref SystemState state)
        {
            worlds = state.GetEntityQuery(ComponentType.ReadWrite<PyWorld>());
            pushes = state.GetEntityQuery(ComponentType.ReadWrite<BodyForces>(), ComponentType.ReadOnly<PyBody>());
            options = state.GetEntityQuery(ComponentType.ReadWrite<BodyOptions>(), ComponentType.ReadOnly<PyBody>(),
                ComponentType.ReadWrite<PyTimelineBinding>(), ComponentType.ReadWrite<PyTimelinePreset>());
            edited = state.GetEntityQuery(ComponentType.ReadOnly<BodyOptions>(), ComponentType.ReadOnly<PyBody>(),
                ComponentType.ReadOnly<PyTimelineBinding>(), ComponentType.ReadOnly<PyTimelinePreset>());
            edited.SetChangedVersionFilter(ComponentType.ReadOnly<PyTimelinePreset>());
            retired = state.GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadWrite<PyTimelineBinding>() },
                None = new[] { ComponentType.ReadOnly<PyBody>() },
                Options = EntityQueryOptions.IncludeDisabledEntities
            });
            bodies = state.GetComponentTypeHandle<PyBody>(true);
            forces = state.GetComponentTypeHandle<BodyForces>();
            values = state.GetComponentTypeHandle<BodyOptions>();
            bindings = state.GetComponentTypeHandle<PyTimelineBinding>();
            presets = state.GetBufferTypeHandle<PyTimelinePreset>(true);
            bodyLookup = state.GetComponentLookup<PyBody>(true);
            spawnLookup = state.GetComponentLookup<PyBodyCleanup>(true);
            bindingLookup = state.GetComponentLookup<PyTimelineBinding>();
            presetLookup = state.GetBufferLookup<PyTimelinePreset>();
            shapes.OnCreate(ref state);
            state.RequireAnyForUpdate(pushes, options, shapes.Receivers, retired);
            state.RequireForUpdate(worlds);
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        public void OnUpdate(ref SystemState state)
        {
            if (worlds.CalculateEntityCount() != 1)
            {
                prepared = false;
                shapes.Reset();
                return;
            }
            var instance = worlds.GetSingleton<PyWorld>();
            if (instance.Value == null)
            {
                prepared = false;
                shapes.Reset();
                return;
            }
            bool hasOptions = !options.IsEmptyIgnoreFilter;
            bool hasForces = !pushes.IsEmptyIgnoreFilter;
            bool hasShapes = !shapes.Receivers.IsEmptyIgnoreFilter;
            int bodyOrder = state.EntityManager.GetComponentOrderVersion<PyBody>();
            bool hasRetired = bodyOrder != retiredBodyOrder && !retired.IsEmptyIgnoreFilter;
            retiredBodyOrder = bodyOrder;
            if (hasOptions || hasForces) bodies.Update(ref state);
            if (hasOptions || hasShapes) values.Update(ref state);
            if (hasOptions || hasRetired) bindings.Update(ref state);
            if (hasRetired)
                state.Dependency = new RetireBindings { Bindings = bindings }.Schedule(retired, state.Dependency);
            if (hasOptions)
            {
                int version = options.GetCombinedComponentOrderVersion(false);
                bool rebuild = !prepared || instance.Generation != preparedGeneration || version != preparedVersion;
                if (rebuild || !edited.IsEmpty)
                {
                    bodyLookup.Update(ref state);
                    spawnLookup.Update(ref state);
                    bindingLookup.Update(ref state);
                    presetLookup.Update(ref state);
                    state.Dependency = new PrepareOptions
                    {
                        World = instance.Value, Generation = instance.Generation,
                        Actors = (rebuild ? options : edited).ToEntityArray(Allocator.TempJob),
                        Bodies = bodyLookup, Spawns = spawnLookup, Bindings = bindingLookup, Presets = presetLookup
                    }.Schedule(state.Dependency);
                    preparedGeneration = instance.Generation;
                    preparedVersion = version;
                    prepared = true;
                }
                presets.Update(ref state);
                state.Dependency = new ApplyOptions
                {
                    World = instance.Value, Generation = instance.Generation, Bodies = bodies,
                    Values = values, Bindings = bindings, Presets = presets
                }.Schedule(options, state.Dependency);
            }
            if (hasForces)
            {
                forces.Update(ref state);
                state.Dependency = new ApplyForces
                {
                    World = instance.Value, Bodies = bodies, Values = forces
                }.Schedule(pushes, state.Dependency);
            }
            if (hasShapes)
                shapes.Schedule(ref state, instance, bodyLookup, values);
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct RetireBindings : IJobChunk
        {
            public ComponentTypeHandle<PyTimelineBinding> Bindings;

            public void Execute(in ArchetypeChunk chunk, int index, bool useEnabledMask, in v128 mask)
            {
                var bindings = chunk.GetComponentDataPtrRW(ref Bindings);
                for (int i = 0; i < chunk.Count; i++)
                {
                    ref var binding = ref bindings[i];
                    if (!binding.Initialized || binding.Body < 0) continue;
                    binding.Body = -1;
                    binding.ActiveShape = 0;
                }
            }
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct ApplyForces : IJobChunk
        {
            [NativeDisableUnsafePtrRestriction] public World* World;
            [ReadOnly] public ComponentTypeHandle<PyBody> Bodies;
            public ComponentTypeHandle<BodyForces> Values;

            public void Execute(in ArchetypeChunk chunk, int index, bool useEnabledMask, in v128 mask)
            {
                var bodies = chunk.GetComponentDataPtrRO(ref Bodies);
                var forces = chunk.GetComponentDataPtrRW(ref Values);
                for (int i = 0; i < chunk.Count; i++)
                    ForceCommands.Submit(ref *World, bodies[i].Id, ref forces[i]);
            }
        }

        struct Candidate : IComparable<Candidate>
        {
            public Entity Entity;
            public int Body;
            public readonly int CompareTo(Candidate other) => Body.CompareTo(other.Body);
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct PrepareOptions : IJob
        {
            [NativeDisableUnsafePtrRestriction] public World* World;
            public int Generation;
            [DeallocateOnJobCompletion, ReadOnly] public NativeArray<Entity> Actors;
            [ReadOnly] public ComponentLookup<PyBody> Bodies;
            [ReadOnly] public ComponentLookup<PyBodyCleanup> Spawns;
            public ComponentLookup<PyTimelineBinding> Bindings;
            public BufferLookup<PyTimelinePreset> Presets;

            public void Execute()
            {
                var pending = new NativeList<Candidate>(Actors.Length, Allocator.Temp);
                foreach (var actor in Actors)
                {
                    int id = Bodies[actor].Id;
                    if ((uint)id >= (uint)World->BodyCount || !World->Bodies[id].IsAlive) continue;
                    pending.Add(new Candidate { Entity = actor, Body = id });
                }
                pending.Sort();
                foreach (var entry in pending)
                {
                    var actor = entry.Entity;
                    var binding = Bindings[actor];
                    bool fresh = !binding.Initialized || binding.Generation != Generation;
                    int spawn = Spawns.TryGetComponent(actor, out var spawned) ? spawned.Generation : 0;
                    var slots = Presets[actor];
                    if (!fresh)
                    {
                        Refresh(slots);
                        if (binding.Body == entry.Body && binding.BodyGeneration == spawn &&
                            binding.Commands.CurrentShape == World->Bodies[entry.Body].Shape) continue;
                    }
                    binding.Initialized = binding.Commands.Capture(ref *World, entry.Body) && (!fresh || Preload(slots));
                    binding.InvalidPreset = !binding.Initialized;
                    binding.Generation = Generation;
                    binding.Body = entry.Body;
                    binding.BodyGeneration = spawn;
                    binding.ActiveShape = 0;
                    Bindings[actor] = binding;
                }
                pending.Dispose();
            }

            void Refresh(DynamicBuffer<PyTimelinePreset> slots)
            {
                if (slots.Length > MaxPresets) return;
                for (int i = 0; i < slots.Length; i++)
                {
                    ref var slot = ref slots.ElementAt(i);
                    ref var value = ref slot.Value;
                    ref var definition = ref slot.Definition;
                    if ((uint)definition.Material.Response > 3 || (uint)definition.Shape > (uint)PyShapeKind.Cylinder)
                    {
                        value.Shape = -1;
                        continue;
                    }
                    bool surface = value.Surface == value.WithResponse(definition.Material.Response) &&
                        Matches(value.Solid, definition.Material, CollisionResponse.Collide) &&
                        Matches(value.Events, definition.Material, CollisionResponse.CollideRaiseEvents) &&
                        Matches(value.Trigger, definition.Material, CollisionResponse.RaiseTriggerEvents) &&
                        Matches(value.Ghost, definition.Material, CollisionResponse.None);
                    if (!surface && World->Materials.Length > ushort.MaxValue - 3)
                    {
                        value.Shape = -1;
                        continue;
                    }
                    int shape = value.Shape;
                    if ((uint)shape >= (uint)World->Shapes.Shapes.Length || !SameShape(World->Shapes[shape], definition))
                    {
                        shape = 0;
                        while (shape < World->Shapes.Shapes.Length && !SameShape(World->Shapes[shape], definition)) shape++;
                        if (shape == World->Shapes.Shapes.Length) shape = PyBodies.AddShape(ref World->Shapes, definition);
                    }
                    if (surface)
                    {
                        value.Shape = shape;
                        value.Filter = definition.Filter;
                    }
                    else if (!ColliderPreset.TryCreate(ref *World, shape, definition.Filter, definition.Material, out value))
                        value.Shape = -1;
                }
            }

            bool Matches(ushort id, Material material, CollisionResponse response)
            {
                material.Response = response;
                return id < World->Materials.Length && World->Materials[id].Equals(material);
            }

            static bool SameShape(in Shape shape, in PyBodyDefinition definition)
            {
                var size = definition.Size;
                var center = definition.Center;
                switch (definition.Shape)
                {
                    case PyShapeKind.Sphere:
                        return shape.Type == ShapeType.Sphere && shape.Radius == size.x && shape.A.Equals(center);
                    case PyShapeKind.Capsule:
                        var half = new V3(0, size.y, 0);
                        return shape.Type == ShapeType.Capsule && shape.Radius == size.x &&
                            shape.A.Equals(center - half) && shape.B.Equals(center + half);
                    case PyShapeKind.Cylinder:
                        return shape.Type == ShapeType.Cylinder && shape.C.Equals(new V3(size.x, size.y, 20)) &&
                            shape.Radius == 0 && shape.A.Equals(center) && shape.Orientation.Equals(Q.Identity);
                    default:
                        return shape.Type == ShapeType.Box && shape.B.Equals(size) && shape.Radius == 0 &&
                            shape.A.Equals(center) && shape.Orientation.Equals(Q.Identity);
                }
            }

            bool Preload(DynamicBuffer<PyTimelinePreset> slots)
            {
                if (slots.Length > (ushort.MaxValue + 1 - World->Materials.Length) / 4) return false;
                for (int i = 0; i < slots.Length; i++)
                {
                    var slot = slots[i];
                    int shape = PyBodies.AddShape(ref World->Shapes, slot.Definition);
                    if (!ColliderPreset.TryCreate(ref *World, shape, slot.Definition.Filter, slot.Definition.Material, out slot.Value))
                        return false;
                    slots[i] = slot;
                }
                return true;
            }
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct ApplyOptions : IJobChunk
        {
            [NativeDisableUnsafePtrRestriction] public World* World;
            public int Generation;
            [ReadOnly] public ComponentTypeHandle<PyBody> Bodies;
            public ComponentTypeHandle<BodyOptions> Values;
            public ComponentTypeHandle<PyTimelineBinding> Bindings;
            [ReadOnly] public BufferTypeHandle<PyTimelinePreset> Presets;

            public void Execute(in ArchetypeChunk chunk, int index, bool useEnabledMask, in v128 mask)
            {
                var bodies = chunk.GetComponentDataPtrRO(ref Bodies);
                var options = chunk.GetComponentDataPtrRW(ref Values);
                var bindings = chunk.GetComponentDataPtrRW(ref Bindings);
                var slots = chunk.GetBufferAccessor(ref Presets);
                bool changed = false;
                for (int i = 0; i < chunk.Count; i++)
                {
                    int id = bodies[i].Id;
                    var next = options[i].Value;
                    options[i] = default;
                    if ((uint)id >= (uint)World->BodyCount || !World->Bodies[id].IsAlive) continue;
                    ref var binding = ref bindings[i];
                    var presets = slots[i];
                    if (!binding.Initialized || binding.Generation != Generation) continue;
                    if (binding.Body != id || binding.Commands.CurrentShape != World->Bodies[id].Shape)
                    {
                        if (!binding.Commands.Capture(ref *World, id)) continue;
                        binding.Body = id;
                        binding.ActiveShape = 0;
                    }
                    if ((binding.Commands.Active | next.Channels) == 0) continue;
                    binding.InvalidPreset = false;
                    var shape = Pick(next.Shape, presets, ref binding);
                    int selected = binding.InvalidPreset ? 0 : next.Shape;
                    var surface = Pick(next.Surface, presets, ref binding);
                    var layers = Pick(next.Layers, presets, ref binding);
                    if (!binding.Commands.Apply(ref *World, id, next, shape, surface, layers, out bool dirty)) continue;
                    changed |= dirty;
                    binding.ActiveShape = selected;
                }
                if (changed) World->UpdateBroadphase();
            }

            static ColliderPreset Pick(int index, DynamicBuffer<PyTimelinePreset> presets, ref PyTimelineBinding binding)
            {
                if (index == 0) return binding.Commands.Original;
                if (presets.Length <= MaxPresets && (uint)(index - 1) < (uint)presets.Length)
                {
                    var value = presets[index - 1].Value;
                    if (value.Shape >= 0) return value;
                }
                binding.InvalidPreset = true;
                return binding.Commands.Original;
            }
        }
    }
}
