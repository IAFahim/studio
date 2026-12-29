using Py.Unity;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, RequireComponent(typeof(PyWorldAuthoring))]
    [AddComponentMenu("py/Timeline Scene")]
    public sealed class PyTimelineScene : MonoBehaviour
    {
        [Tooltip("Scrub a Tl Timeline on a child to preview this hierarchy together in Edit Mode.")]
        public bool Preview = true;

        [Tooltip("Limit the stored pose history. Older frames can always be simulated again.")]
        [Range(1, 64)] public int HistoryMiB = 8;

        [Tooltip("Time budget for catching up with a long seek. A single simulation tick always finishes.")]
        [Range(1, 16)] public int SeekMilliseconds = 5;

        [Tooltip("Draw the active collider on each body, including temporary shape changes.")]
        public bool ShowShapes = true;

        [Tooltip("Draw the last two seconds of the selected body's path in Scene view.")]
        public bool ShowTrajectory = true;

        [Tooltip("Show the current tick, speed, collisions and trigger overlaps in the Scene view.")]
        public bool ShowReadout = true;

        public sealed class SceneBaker : Baker<PyTimelineScene>
        {
            public override void Bake(PyTimelineScene authoring)
            {
                var order = AddBuffer<PyTimelineMember>(GetEntity(TransformUsageFlags.None));
                foreach (var child in GetComponentsInChildren<Transform>())
                {
                    if (!GetComponent<PyBodyAuthoring>(child) && !GetComponent<PyCharacterAuthoring>(child) &&
                        !GetComponent<PyVehicleAuthoring>(child) && !GetComponent<PyContactCueAuthoring>(child)) continue;
                    order.Add(new PyTimelineMember { Actor = GetEntity(child, TransformUsageFlags.None) });
                }
            }
        }
    }

    [TemporaryBakingType]
    public struct PyTimelineMember : IBufferElementData
    {
        public Entity Actor;
    }

    [WorldSystemFilter(WorldSystemFilterFlags.BakingSystem)]
    [BurstCompile(FloatMode = FloatMode.Strict)]
    public partial struct PyTimelineOrderBakingSystem : ISystem
    {
        EntityQuery pending;

        public void OnCreate(ref SystemState state)
        {
            pending = state.GetEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<PyTimelineMember>() },
                Options = EntityQueryOptions.IncludeDisabledEntities | EntityQueryOptions.IncludePrefab
            });
            state.RequireForUpdate(pending);
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        public void OnUpdate(ref SystemState state)
        {
            var manager = state.EntityManager;
            var commands = new EntityCommandBuffer(Allocator.Temp);
            using var scenes = pending.ToEntityArray(Allocator.Temp);
            foreach (var scene in scenes)
            {
                var members = manager.GetBuffer<PyTimelineMember>(scene, true);
                for (int i = 0; i < members.Length; i++)
                    commands.AddComponent(members[i].Actor, new PySpawnOrder { Value = i });
            }
            commands.Playback(manager);
            commands.Dispose();
        }
    }
}
