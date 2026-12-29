using Unity.Burst;
using Unity.Burst.Intrinsics;
using Unity.Collections;
using Unity.Entities;
using Unity.Rendering;

namespace Py.Timeline
{
    [BurstCompile(FloatMode = FloatMode.Strict)]
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    [UpdateAfter(typeof(PyTimelineSystem))]
    public partial struct PyPresetVisualSystem : ISystem
    {
        EntityQuery actors;
        ComponentTypeHandle<PyTimelineBinding> bindings;
        BufferTypeHandle<PyPresetRenderer> targets;
        ComponentLookup<MaterialMeshInfo> renderers;

        public void OnCreate(ref SystemState state)
        {
            actors = state.GetEntityQuery(ComponentType.ReadOnly<PyTimelineBinding>(), ComponentType.ReadOnly<PyPresetRenderer>());
            bindings = state.GetComponentTypeHandle<PyTimelineBinding>(true);
            targets = state.GetBufferTypeHandle<PyPresetRenderer>(true);
            renderers = state.GetComponentLookup<MaterialMeshInfo>();
            state.RequireForUpdate(actors);
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        public void OnUpdate(ref SystemState state)
        {
            bindings.Update(ref state);
            targets.Update(ref state);
            renderers.Update(ref state);
            state.Dependency = new ShowShape
            {
                Bindings = bindings, Targets = targets, Renderers = renderers
            }.Schedule(actors, state.Dependency);
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct ShowShape : IJobChunk
        {
            [ReadOnly] public ComponentTypeHandle<PyTimelineBinding> Bindings;
            [ReadOnly] public BufferTypeHandle<PyPresetRenderer> Targets;
            public ComponentLookup<MaterialMeshInfo> Renderers;

            public void Execute(in ArchetypeChunk chunk, int unfilteredChunkIndex, bool useEnabledMask, in v128 mask)
            {
                var bindings = chunk.GetNativeArray(ref Bindings);
                var links = chunk.GetBufferAccessor(ref Targets);
                for (int i = 0; i < chunk.Count; i++)
                {
                    int selected = 0;
                    int requested = bindings[i].ActiveShape;
                    var parts = links[i];
                    for (int n = 0; requested > 0 && n < parts.Length; n++)
                    {
                        var part = parts[n];
                        if (part.Slot != requested || !Renderers.HasComponent(part.Target)) continue;
                        selected = requested;
                        break;
                    }
                    for (int n = 0; n < parts.Length; n++)
                    {
                        var part = parts[n];
                        if (!Renderers.HasComponent(part.Target)) continue;
                        bool active = part.Slot == selected;
                        if (Renderers.IsComponentEnabled(part.Target) != active)
                            Renderers.SetComponentEnabled(part.Target, active);
                    }
                }
            }
        }
    }
}
