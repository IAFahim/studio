using System;
using Py.Unity;
using Unity.Entities;
using Unity.Collections;
using Tl.Unity;
using UnityEngine;
using UnityEngine.Playables;

namespace Py.Timeline
{
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(PyBodyAuthoring))]
    [AddComponentMenu("py/Timeline Presets")]
    public sealed class PyTimelinePresets : MonoBehaviour
    {
        [Tooltip("Preset 0 is the body's own shape and surface. The first extra asset is preset 1. A clip can select the whole collider or only its shape, surface or layers.")]
        public PyBodyAsset[] Presets = Array.Empty<PyBodyAsset>();

        [Tooltip("Optional child artwork for Shape and Collider clips. Put the original in slot 0 and each alternative in the corresponding preset slot. Empty slots keep the original artwork. Use enabled single-material Mesh Renderers.")]
        public Transform[] Visuals = Array.Empty<Transform>();

        public string VisualProblem()
        {
            if (Visuals == null || Visuals.Length == 0) return null;
            if (!Visuals[0]) return "Assign the original artwork to visual slot 0, or remove all visual slots.";
            if (Visuals.Length > (Presets?.Length ?? 0) + 1) return "Each extra visual slot needs a corresponding collider preset.";
            for (int i = 0; i < Visuals.Length; i++)
            {
                var root = Visuals[i];
                if (!root) continue;
                if (root.parent != transform) return $"Visual {i} must be a direct child of this body.";
                for (int j = 0; j < i; j++)
                    if (Visuals[j] == root) return $"Visuals {j} and {i} share a child. Give them separate artwork.";
                if (root.GetComponentInChildren<PyBodyAuthoring>(true) || root.GetComponentInChildren<PyCharacterAuthoring>(true) ||
                    root.GetComponentInChildren<PyVehicleAuthoring>(true) || root.GetComponentInChildren<PyContactCueAuthoring>(true))
                    return $"Visual {i} contains another physics actor. Use an artwork-only child.";
                var parts = root.GetComponentsInChildren<Renderer>(true);
                if (parts.Length == 0) return $"Visual {i} has no Mesh Renderer.";
                foreach (var part in parts)
                    if (!(part is MeshRenderer) || !part.enabled || !part.gameObject.activeInHierarchy ||
                        part.sharedMaterials.Length != 1 || !part.sharedMaterial || !part.TryGetComponent<MeshFilter>(out var mesh) || !mesh.sharedMesh)
                        return $"Visual {i} needs active Mesh Renderers with one mesh and one material each.";
            }
            return null;
        }

#if UNITY_EDITOR
        MeshRenderer[][] parts;
        bool[][] hidden;
        int shown = -1;

        void OnEnable() => RefreshVisuals();
        void OnDisable() => ReleaseVisuals();

        public void RefreshVisuals()
        {
            ReleaseVisuals();
            if (!isActiveAndEnabled || Visuals == null || Visuals.Length == 0 || VisualProblem() != null) return;
            parts = new MeshRenderer[Visuals.Length][];
            hidden = new bool[parts.Length][];
            for (int i = 0; i < parts.Length; i++)
            {
                if (!Visuals[i]) continue;
                var meshes = parts[i] = Visuals[i].GetComponentsInChildren<MeshRenderer>(true);
                hidden[i] = new bool[meshes.Length];
                for (int j = 0; j < meshes.Length; j++) hidden[i][j] = meshes[j].forceRenderingOff;
            }
            ShowShape(0);
        }

        public void ShowShape(int slot)
        {
            if (parts == null) return;
            if ((uint)slot >= (uint)parts.Length || parts[slot] == null) slot = 0;
            if (shown == slot) return;
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] == null) continue;
                for (int j = 0; j < parts[i].Length; j++)
                    if (parts[i][j]) parts[i][j].forceRenderingOff = i != slot || hidden[i][j];
            }
            shown = slot;
        }

        void ReleaseVisuals()
        {
            if (parts == null) return;
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] == null) continue;
                for (int j = 0; j < parts[i].Length; j++)
                    if (parts[i][j]) parts[i][j].forceRenderingOff = hidden[i][j];
            }
            shown = -1;
            parts = null;
            hidden = null;
        }
#endif
    }

    [InternalBufferCapacity(0)]
    public struct PyPresetRenderer : IBufferElementData
    {
        public Entity Target;
        public int Slot;
    }

    [InternalBufferCapacity(0)]
    public struct PyTimelinePreset : IBufferElementData
    {
        public PyBodyDefinition Definition;
        public ColliderPreset Value;
    }

    public struct PyTimelineBinding : IComponentData
    {
        public BodyCommands Commands;
        public int Generation;
        public int Body;
        public int BodyGeneration;
        public int ActiveShape;
        public bool Initialized;
        public bool InvalidPreset;
    }

    [WorldSystemFilter(WorldSystemFilterFlags.BakingSystem)]
    [UpdateInGroup(typeof(BakingSystemGroup), OrderLast = true)]
    public partial struct PyRemoteOptionsBakingSystem : ISystem
    {
        EntityQuery receivers;

        public void OnCreate(ref SystemState state)
        {
            receivers = state.GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<TlTimelineSet>(), ComponentType.ReadOnly<BodyOptions>(),
                    ComponentType.ReadOnly<PyBodyDefinition>() },
                None = new[] { ComponentType.ReadOnly<PyTimelineBinding>() },
                Options = EntityQueryOptions.IncludePrefab | EntityQueryOptions.IncludeDisabledEntities
            });
            state.RequireForUpdate(receivers);
        }

        public void OnUpdate(ref SystemState state)
        {
            var manager = state.EntityManager;
            using var bodies = receivers.ToEntityArray(Allocator.Temp);
            foreach (var body in bodies)
            {
                manager.AddComponent<PyTimelineBinding>(body);
                manager.AddBuffer<PyTimelinePreset>(body);
            }
        }
    }

    public sealed class PyTimelinePresetBaker : Baker<PyBodyAuthoring>
    {
        public override void Bake(PyBodyAuthoring authoring)
        {
            var palette = GetComponent<PyTimelinePresets>();
            if (palette == null && GetComponent<PlayableDirector>() == null) return;
            var entity = GetEntity(TransformUsageFlags.None);
            AddComponent(entity, new PyTimelineBinding());
            var slots = AddBuffer<PyTimelinePreset>(entity);
            if (palette == null || palette.Presets == null) return;
            if (palette.enabled && palette.Visuals != null && palette.Visuals.Length != 0)
            {
                var problem = palette.VisualProblem();
                if (problem != null) Debug.LogError(palette.name + " · " + problem, palette);
                else
                {
                    var visuals = AddBuffer<PyPresetRenderer>(entity);
                    for (int i = 0; i < palette.Visuals.Length; i++)
                    {
                        var root = palette.Visuals[i];
                        if (!root) continue;
                        GetParent(root);
                        foreach (var renderer in GetComponentsInChildren<MeshRenderer>(root))
                        {
                            DependsOn(renderer);
                            visuals.Add(new PyPresetRenderer { Target = GetEntity(renderer, TransformUsageFlags.Renderable), Slot = i });
                        }
                    }
                }
            }
            var source = GetComponent<Transform>();
            foreach (var asset in palette.Presets)
            {
                if (DependsOn(asset) == null)
                {
                    Debug.LogError($"Assign preset {slots.Length + 1} on {palette.name} or remove it from Timeline Presets.", palette);
                    slots.Add(default);
                    continue;
                }
                slots.Add(new PyTimelinePreset { Definition = asset.ToDefinition(source.position, source.rotation, source.lossyScale) });
            }
        }
    }
}
