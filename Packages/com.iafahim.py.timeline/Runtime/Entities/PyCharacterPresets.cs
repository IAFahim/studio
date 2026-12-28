using System;
using Py.Unity;
using Tl.Unity;
using Unity.Burst;
using Unity.Burst.Intrinsics;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Jobs;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, RequireComponent(typeof(PyCharacterAuthoring))]
    [AddComponentMenu("py/Character Presets")]
    public sealed class PyCharacterPresets : MonoBehaviour
    {
        [Tooltip("Shape 0 uses the original Character. Shape 1 uses the first asset below. Only radius and height in metres are read.")]
        public PyCharacterAsset[] Presets = Array.Empty<PyCharacterAsset>();

        public string Problem()
        {
            if (!enabled) return "Enable Character Presets.";
            if (Presets == null) return "Set the Character Presets list size.";
            for (int i = 0; i < Presets.Length; i++)
            {
                var asset = Presets[i];
                if (!asset || !(asset.Radius > 0 && float.IsFinite(asset.Height) && asset.Height >= 2 * asset.Radius))
                    return $"Assign a Character with a positive radius and height of at least two radii to preset {i + 1}.";
            }
            return null;
        }
    }

    [InternalBufferCapacity(0)]
    public struct PyCharacterPreset : IBufferElementData
    {
        public float Radius;
        public float Height;
        public int Shape;
        public int Generation;
        public bool Prepared;
    }

    public struct PyCharacterShapeBinding : IComponentData
    {
        public int RequestedSlot;
        public bool InvalidPreset;
    }

    [BurstCompile(FloatMode = FloatMode.Strict)]
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    [UpdateAfter(typeof(PyTimelineSystem))]
    [UpdateAfter(typeof(PyDrivingSystem))]
    [UpdateBefore(typeof(PyCharacterSystem))]
    public unsafe partial struct PyCharacterShapeSystem : ISystem
    {
        EntityQuery worlds;
        EntityQuery receivers;
        EntityQuery edited;
        ComponentLookup<PyBody> bodies;
        ComponentLookup<PySpawnOrder> orders;
        ComponentLookup<Disabled> disabledActors;
        BufferLookup<PyCharacterPreset> writablePresets;
        ComponentTypeHandle<BodyOptions> commands;
        BufferTypeHandle<PyCharacterPreset> presets;
        ComponentTypeHandle<PyCharacterShapeBinding> bindings;
        ComponentTypeHandle<PyCharacterCapsuleRequest> requests;
        BufferTypeHandle<TlTimelineSet> timelines;
        ComponentTypeHandle<Disabled> disabled;
        int generation;
        int version;
        bool prepared;

        public void OnCreate(ref SystemState state)
        {
            worlds = state.GetEntityQuery(ComponentType.ReadWrite<PyWorld>());
            receivers = state.GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadWrite<PyCharacterCapsuleRequest>(),
                    ComponentType.ReadOnly<PyCharacterDefinition>() },
                Any = new[] { ComponentType.ReadOnly<PyCharacterPreset>(), ComponentType.ReadWrite<PyCharacterShapeBinding>() },
                Options = EntityQueryOptions.IncludeDisabledEntities
            });
            edited = state.GetEntityQuery(ComponentType.ReadOnly<PyCharacterPreset>(),
                ComponentType.ReadOnly<PyCharacterDefinition>(), ComponentType.ReadOnly<PyCharacterCapsuleRequest>());
            edited.SetChangedVersionFilter(ComponentType.ReadOnly<PyCharacterPreset>());
            bodies = state.GetComponentLookup<PyBody>(true);
            orders = state.GetComponentLookup<PySpawnOrder>(true);
            disabledActors = state.GetComponentLookup<Disabled>(true);
            writablePresets = state.GetBufferLookup<PyCharacterPreset>();
            commands = state.GetComponentTypeHandle<BodyOptions>();
            presets = state.GetBufferTypeHandle<PyCharacterPreset>(true);
            bindings = state.GetComponentTypeHandle<PyCharacterShapeBinding>();
            requests = state.GetComponentTypeHandle<PyCharacterCapsuleRequest>();
            timelines = state.GetBufferTypeHandle<TlTimelineSet>(true);
            disabled = state.GetComponentTypeHandle<Disabled>(true);
            state.RequireForUpdate(worlds);
            state.RequireForUpdate(receivers);
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        public void OnUpdate(ref SystemState state)
        {
            if (worlds.CalculateEntityCount() != 1)
            {
                prepared = false;
                return;
            }
            var instance = worlds.GetSingleton<PyWorld>();
            if (instance.Value == null)
            {
                prepared = false;
                return;
            }
            int order = receivers.GetCombinedComponentOrderVersion(false);
            bool rebuild = !prepared || generation != instance.Generation || order != version;
            if (rebuild || !edited.IsEmpty)
            {
                bodies.Update(ref state);
                orders.Update(ref state);
                disabledActors.Update(ref state);
                writablePresets.Update(ref state);
                state.Dependency = new PrepareShapes
                {
                    World = instance.Value,
                    Generation = instance.Generation,
                    Actors = (rebuild ? receivers : edited).ToEntityArray(Allocator.TempJob),
                    Bodies = bodies,
                    Orders = orders,
                    Disabled = disabledActors,
                    Presets = writablePresets
                }.Schedule(state.Dependency);
                generation = instance.Generation;
                version = order;
                prepared = true;
            }
            commands.Update(ref state);
            presets.Update(ref state);
            bindings.Update(ref state);
            requests.Update(ref state);
            timelines.Update(ref state);
            disabled.Update(ref state);
            state.Dependency = new SelectShapes
            {
                Commands = commands,
                Presets = presets,
                Bindings = bindings,
                Requests = requests,
                Timelines = timelines,
                Disabled = disabled
            }.Schedule(receivers, state.Dependency);
        }

        struct Candidate : IComparable<Candidate>
        {
            public Entity Actor;
            public int Body;
            public int Order;

            public readonly int CompareTo(Candidate other)
            {
                int body = Body.CompareTo(other.Body);
                if (body != 0) return body;
                int order = Order.CompareTo(other.Order);
                return order != 0 ? order : Actor.Index.CompareTo(other.Actor.Index);
            }
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct PrepareShapes : IJob
        {
            [NativeDisableUnsafePtrRestriction] public World* World;
            public int Generation;
            [ReadOnly, DeallocateOnJobCompletion] public NativeArray<Entity> Actors;
            [ReadOnly] public ComponentLookup<PyBody> Bodies;
            [ReadOnly] public ComponentLookup<PySpawnOrder> Orders;
            [ReadOnly] public ComponentLookup<Disabled> Disabled;
            public BufferLookup<PyCharacterPreset> Presets;

            public void Execute()
            {
                var pending = new NativeList<Candidate>(Actors.Length, Allocator.Temp);
                foreach (var actor in Actors)
                {
                    if (Disabled.HasComponent(actor) || !Presets.HasBuffer(actor)) continue;
                    pending.Add(new Candidate
                    {
                        Actor = actor,
                        Body = Bodies.TryGetComponent(actor, out var body) ? body.Id : int.MaxValue,
                        Order = Orders.TryGetComponent(actor, out var order) ? order.Value : int.MaxValue
                    });
                }
                pending.Sort();
                foreach (var entry in pending)
                {
                    var slots = Presets[entry.Actor];
                    for (int j = 0; j < slots.Length; j++)
                    {
                        ref var slot = ref slots.ElementAt(j);
                        slot.Shape = Prepare(slot);
                        slot.Generation = Generation;
                        slot.Prepared = true;
                    }
                }
                pending.Dispose();
            }

            int Prepare(in PyCharacterPreset slot)
            {
                float radius = slot.Radius;
                float height = slot.Height;
                if (!(radius > 0 && height >= 2 * radius && float.IsFinite(height))) return -1;
                var mid = new V3(0, height * 0.5f, 0);
                var half = new V3(0, M.Max(0, height * 0.5f - radius), 0);
                var a = mid - half;
                var b = mid + half;
                ref var shapes = ref World->Shapes;
                if (slot.Prepared && slot.Generation == Generation && (uint)slot.Shape < (uint)shapes.Shapes.Length &&
                    Matches(shapes.Shapes.Ptr[slot.Shape], radius, a, b)) return slot.Shape;
                for (int i = 0; i < shapes.Shapes.Length; i++)
                    if (Matches(shapes.Shapes.Ptr[i], radius, a, b)) return i;
                return shapes.AddCapsule(a, b, radius);
            }

            static bool Matches(in Shape capsule, float radius, V3 a, V3 b)
            {
                return capsule.Type == ShapeType.Capsule && capsule.Radius == radius &&
                    capsule.A.Equals(a) && capsule.B.Equals(b);
            }
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct SelectShapes : IJobChunk
        {
            public ComponentTypeHandle<BodyOptions> Commands;
            [ReadOnly] public BufferTypeHandle<PyCharacterPreset> Presets;
            [ReadOnly] public ComponentTypeHandle<Disabled> Disabled;
            [ReadOnly] public BufferTypeHandle<TlTimelineSet> Timelines;
            public ComponentTypeHandle<PyCharacterShapeBinding> Bindings;
            public ComponentTypeHandle<PyCharacterCapsuleRequest> Requests;

            public void Execute(in ArchetypeChunk chunk, int chunkIndex, bool useEnabledMask, in v128 enabledMask)
            {
                var options = chunk.Has(ref Commands) ? chunk.GetComponentDataPtrRW(ref Commands) : null;
                var bindings = chunk.Has(ref Bindings) ? chunk.GetComponentDataPtrRW(ref Bindings) : null;
                var requests = chunk.GetComponentDataPtrRW(ref Requests);
                bool disabled = chunk.Has(ref Disabled);
                bool available = options != null && chunk.Has(ref Presets) && !disabled;
                var lists = available ? chunk.GetBufferAccessor(ref Presets) : default;
                bool usesTimeline = bindings != null && chunk.Has(ref Timelines);
                var timelines = usesTimeline ? chunk.GetBufferAccessor(ref Timelines) : default;
                for (int i = 0; i < chunk.Count; i++)
                {
                    var next = options == null ? default : options[i].Value;
                    if (options != null && next.Channels != 0) options[i] = default;
                    bool bound = available && (bindings == null || (usesTimeline && timelines[i].Length != 0));
                    var slots = bound ? lists[i] : default;
                    int index = bound ? next.CharacterSlot(slots.Length) : 0;
                    int shape = index == 0 ? -1 : slots[index - 1].Shape;
                    if (requests[i].Shape != shape) requests[i].Shape = shape;
                    if (disabled && requests[i].Applied != -1) requests[i].Applied = -1;
                    if (bindings != null)
                    {
                        bindings[i].RequestedSlot = index;
                        bindings[i].InvalidPreset = bound && next.Channels != 0 && (next.Channels != BodyChannel.Shape ||
                            next.Shape != index || (index != 0 && shape < 0));
                    }
                }
            }
        }
    }

    [WorldSystemFilter(WorldSystemFilterFlags.BakingSystem)]
    [UpdateInGroup(typeof(BakingSystemGroup), OrderLast = true)]
    public partial struct PyCharacterShapeBakingSystem : ISystem
    {
        EntityQuery receivers;

        public void OnCreate(ref SystemState state)
        {
            receivers = state.GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<PyCharacterPreset>(), ComponentType.ReadOnly<BodyOptions>(),
                    ComponentType.ReadOnly<TlTimelineSet>(), ComponentType.ReadOnly<PyCharacterDefinition>() },
                None = new[] { ComponentType.ReadOnly<PyCharacterCapsuleRequest>() },
                Options = EntityQueryOptions.IncludePrefab | EntityQueryOptions.IncludeDisabledEntities
            });
            state.RequireForUpdate(receivers);
        }

        public void OnUpdate(ref SystemState state)
        {
            var manager = state.EntityManager;
            using var actors = receivers.ToEntityArray(Allocator.Temp);
            foreach (var actor in actors)
            {
                manager.AddComponent<PyCharacterShapeBinding>(actor);
                manager.AddComponentData(actor, new PyCharacterCapsuleRequest { Shape = -1, Applied = -1 });
            }
        }
    }

    public sealed class PyCharacterPresetBaker : Baker<PyCharacterPresets>
    {
        public override void Bake(PyCharacterPresets palette)
        {
            var character = GetComponent<PyCharacterAuthoring>();
            if (!palette.enabled || !character || !character.enabled || !DependsOn(character.Character)) return;
            foreach (var asset in palette.Presets ?? Array.Empty<PyCharacterAsset>())
                if (asset) DependsOn(asset);
            var problem = palette.Problem();
            if (problem != null)
            {
                Debug.LogError($"{palette.name} · {problem}", palette);
                return;
            }
            if (palette.Presets.Length == 0) return;
            var entity = GetEntity(TransformUsageFlags.Dynamic);
            var slots = AddBuffer<PyCharacterPreset>(entity);
            foreach (var asset in palette.Presets)
                slots.Add(new PyCharacterPreset { Radius = asset.Radius, Height = asset.Height });
        }
    }
}
