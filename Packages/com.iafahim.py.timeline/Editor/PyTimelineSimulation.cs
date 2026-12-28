using System;
using System.Collections.Generic;
using Py.Unity;
using Tl.Unity;
using Tl.Unity.Editor;
using Unity.Collections;
using Unity.Core;
using Unity.Entities;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using EcsWorld = Unity.Entities.World;

namespace Py.Timeline
{
    public struct PyPreviewFrame
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Velocity;
        internal int ShapeSlot;
        ushort preset;
        public CollisionResponse Response;
        public bool InvalidPreset;

        public int Preset
        {
            readonly get => preset;
            set => preset = checked((ushort)value);
        }
    }

    public readonly struct PyPreviewShape
    {
        public readonly PyShapeKind Kind;
        public readonly V3 Size;
        public readonly Vector3 LocalCenter;
        public readonly Quaternion LocalRotation;
        internal readonly bool Supported;

        public PyPreviewShape(in Shape native)
        {
            this = default;
            LocalCenter = PyAuthoringMath.ToVector(native.A);
            LocalRotation = Quaternion.identity;
            switch (native.Type)
            {
                case ShapeType.Box:
                    Kind = PyShapeKind.Box;
                    Size = native.BoxHalfExtents;
                    LocalRotation = Rotation(native.Orientation);
                    break;
                case ShapeType.Cylinder:
                    Kind = PyShapeKind.Cylinder;
                    Size = new V3(native.C.x, native.C.y, 0f);
                    LocalRotation = Rotation(native.Orientation);
                    break;
                case ShapeType.Sphere:
                    Kind = PyShapeKind.Sphere;
                    Size = new V3(native.Radius, 0f, 0f);
                    break;
                case ShapeType.Capsule:
                    Kind = PyShapeKind.Capsule;
                    var half = PyAuthoringMath.ToVector(native.CapsuleV1 - native.CapsuleV0) * 0.5f;
                    LocalCenter += half;
                    Size = new V3(native.Radius, half.magnitude, 0f);
                    if (half.sqrMagnitude > 0f) LocalRotation = Quaternion.FromToRotation(Vector3.up, half);
                    break;
                default:
                    return;
            }
            Supported = true;
        }

        static Quaternion Rotation(Q q) => new Quaternion(q.x, q.y, q.z, q.w);

        public void WorldPose(in PyPreviewFrame frame, out Vector3 center, out Quaternion rotation)
        {
            center = frame.Position + frame.Rotation * LocalCenter;
            rotation = frame.Rotation * LocalRotation;
        }
    }

    public struct PyPreviewStats
    {
        public int Tick;
        public int Bodies;
        public int Contacts;
        public int Triggers;
        public int Signals;
        public int FirstSignalId;
        public ulong Digest;
    }

    [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed unsafe class PyTimelineSimulation : IDisposable
    {
        static readonly Type[] Additional =
        {
            typeof(PyWorldBootstrapSystem), typeof(PyBodySpawnSystem), typeof(PyTimelineMotionSystem),
            typeof(PyTimelineSystem), typeof(PyCharacterShapeSystem), typeof(PyDrivingSystem), typeof(PyAbilitySystem), typeof(PyCharacterSystem),
            typeof(PyAbilityRestoreSystem), typeof(PyVehicleSystem),
            typeof(PyDrivingRestoreSystem), typeof(PyJointTimelineSystem), typeof(PyContactCueReportSystem),
            typeof(PyStepSystem), typeof(PyContactCueSystem)
        };

        public struct Actor
        {
            public Entity Entity;
            public Transform Transform;
            public PyBodyAsset Asset;
            public PyTimelinePresets Presets;
            public bool Binding;
            public bool CapsuleRequests;
            public bool ReportsSignals;
        }

        readonly PlayableDirector director;
        readonly float delta;
        BlobAssetStore blobs;
        BlobAssetReference<TlTimelineBlob> replacement;
        NativeArray<Entity> copies;
        internal int WorldReuses { get; private set; }
        readonly uint rate;
        public int TimelineRepacks { get; private set; }
        EcsWorld source;
        EcsWorld world;
        EntityQuery py;
        InitializationSystemGroup init;
        FixedStepSimulationSystemGroup fixedStep;
        readonly List<PyPreviewShape> shapes = new List<PyPreviewShape>();
        Actor[] actors;
        public Actor[] Actors => actors;
        internal static bool HasPhysics(PlayableDirector owner)
        {
            if (owner.TryGetComponent<PyBodyAuthoring>(out _) || owner.TryGetComponent<PyCharacterAuthoring>(out _) ||
                owner.TryGetComponent<PyVehicleAuthoring>(out _) || owner.TryGetComponent<PyContactCueAuthoring>(out _)) return true;
            if (!(owner.playableAsset is TimelineAsset timeline)) return false;
            foreach (var track in timeline.GetOutputTracks())
                if (track is TlTrack tl && tl.Template != null && tl.Template.ClipType.Assembly == typeof(MovementClip).Assembly)
                    return true;
            return false;
        }

        public int DirectorIndex { get; private set; }
        public int Ticks { get; private set; }
        public int TotalSteps { get; private set; }
        public EcsWorld Simulation => world;

        public PyTimelineSimulation(PyTimelineScene scene, PlayableDirector owner)
        {
            director = owner;
            rate = TlProjectSettings.instance.TicksPerSecond;
            delta = 1f / rate;
            if (scene == null || owner == null || !owner.transform.IsChildOf(scene.transform))
                throw new ArgumentException("The Timeline director must be under the py Timeline Scene.");
            if (!scene.TryGetComponent<PyWorldAuthoring>(out var settings) || settings.Settings == null)
                throw new InvalidOperationException("Assign py World Settings on the Timeline Scene before previewing.");
            CheckReceivers(scene);
            try
            {
                blobs = new BlobAssetStore(128);
                source = new EcsWorld("Py Timeline Bake", WorldFlags.Editor);
                TlPreview.Bake(source, scene.gameObject, blobs, true);
                Restart(scene);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        static void CheckReceivers(PyTimelineScene scene)
        {
            var owners = new Dictionary<GameObject, PlayableDirector>();
            foreach (var owner in scene.GetComponentsInChildren<PlayableDirector>())
            {
                if (!owner.isActiveAndEnabled || !(owner.playableAsset is TimelineAsset timeline)) continue;
                foreach (var track in timeline.GetOutputTracks())
                {
                    if (!(track is TlTrack tl) || tl.mutedInHierarchy) continue;
                    var template = tl.Template?.ClipType;
                    foreach (var clip in tl.GetClips())
                    {
                        var type = (clip.asset as TlClip)?.Data?.ClipType;
                        if (type != template && (type == typeof(ShapeClip) || template == typeof(ShapeClip)))
                            throw new InvalidOperationException($"Repair the Shape template on {timeline.name} / {tl.name}.");
                    }
                    if (template?.Assembly != typeof(MovementClip).Assembly) continue;
                    var target = PyPhysicsBlocks.Receiver(owner, tl);
                    if (owners.TryGetValue(target, out var previous) && previous != owner)
                        throw new InvalidOperationException($"Use one director for {target.name}. Both {previous.name} and {owner.name} drive it.");
                    owners[target] = owner;
                }
            }
        }

        internal PyTimelineSimulation Repack(PyTimelineScene scene, TimelineAsset timeline, bool reuseSystems)
        {
            if (rate != TlProjectSettings.instance.TicksPerSecond) return null;
            foreach (var owner in scene.GetComponentsInChildren<PlayableDirector>())
                if (owner.playableAsset is TimelineAsset root)
                    foreach (var track in root.GetOutputTracks())
                        if (track is TlTrack tl && (owner.GetGenericBinding(tl) || PyPhysicsBlocks.TargetOf(owner, tl) != owner.gameObject))
                            return null;
            var entities = world.EntityManager;
            var set = entities.GetBuffer<TlTimelineSet>(actors[DirectorIndex].Entity, true);
            var asset = TlTimelinePacker.AssetOf(timeline);
            if (set.Length == 0 || !set[0].Blob.IsCreated || !asset.Equals(set[0].Blob.Value.Asset)) return null;
            var baker = default(global::Tl.TlBaker);
            var blob = TlTimelinePacker.Pack(timeline, rate, TlTimelinePacker.Catalog, ref baker, director, out _);
            return new PyTimelineSimulation(scene, this, blob, reuseSystems);
        }

        PyTimelineSimulation(PyTimelineScene scene, PyTimelineSimulation previous, BlobAssetReference<TlTimelineBlob> blob, bool reuseSystems)
        {
            director = previous.director;
            rate = previous.rate;
            delta = previous.delta;
            replacement = blob;
            TimelineRepacks = previous.TimelineRepacks + 1;
            try
            {
                if (reuseSystems && previous.TryRetireActors())
                {
                    world = previous.world;
                    copies = previous.copies;
                    init = previous.init;
                    fixedStep = previous.fixedStep;
                    py = previous.py;
                    WorldReuses = previous.WorldReuses + 1;
                    previous.world = null;
                    previous.copies = default;
                }
                previous.DisposePlayback();
                source = previous.source;
                blobs = previous.blobs;
                previous.source = null;
                previous.blobs = default;
                if (world == null) Restart(scene);
                else CopyActors(scene);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        bool TryRetireActors()
        {
            if (Ticks == 0 || !copies.IsCreated) return false;
            var entities = world.EntityManager;
            entities.CompleteAllTrackedJobs();
            foreach (var actor in actors)
                if (!entities.HasComponent<PyBodyDefinition>(actor.Entity) ||
                    !entities.HasComponent<PySpawnOrder>(actor.Entity)) return false;
            foreach (var entity in copies)
                if (!entities.Exists(entity)) return false;
            entities.DestroyEntity(copies);
            using var remaining = entities.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<TlTimelineSet>() },
                Options = EntityQueryOptions.IncludeDisabledEntities | EntityQueryOptions.IncludePrefab
            });
            if (!remaining.IsEmptyIgnoreFilter) return false;
            using var library = entities.CreateEntityQuery(ComponentType.ReadOnly<global::Tl.Unity.TimelineLibrary>());
            if (library.CalculateEntityCount() != 1) return false;
            var holder = library.GetSingletonEntity();
            if (entities.HasBuffer<ClosedPlayback>(holder)) entities.GetBuffer<ClosedPlayback>(holder).Clear();
            return true;
        }

        void ReplaceTimeline(EntityManager entities)
        {
            using var query = entities.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadWrite<TlTimelineSet>() },
                Options = EntityQueryOptions.IncludeDisabledEntities | EntityQueryOptions.IncludePrefab
            });
            using var rows = query.ToEntityArray(Allocator.Temp);
            foreach (var entity in rows)
            {
                var slots = entities.GetBuffer<TlTimelineSet>(entity);
                for (int i = 0; i < slots.Length; i++)
                {
                    var slot = slots[i];
                    if (!slot.Blob.IsCreated || !slot.Blob.Value.Asset.Equals(replacement.Value.Asset)) continue;
                    slot.Blob = replacement;
                    slots[i] = slot;
                }
            }
        }

        static bool Finite(V3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);

        static void CheckBody(in PyBodyDefinition body, Transform actor, int slot)
        {
            InvalidOperationException Invalid(string problem)
            {
                string label = slot == 0 ? actor.name : $"{actor.name} preset {slot}";
                return new InvalidOperationException($"{label} has {problem}.");
            }

            var size = body.Size;
            if ((uint)body.Shape > (uint)PyShapeKind.Cylinder)
                throw Invalid("an unsupported collider. Choose Box, Sphere, Capsule or Cylinder");
            if (!Finite(body.Center) || !Finite(size) || size.x <= 0 ||
                (body.Shape == PyShapeKind.Box && (size.y <= 0 || size.z <= 0)) ||
                (body.Shape == PyShapeKind.Cylinder && size.y <= 0) ||
                (body.Shape == PyShapeKind.Capsule && size.y < 0))
                throw Invalid("invalid collider dimensions. Check the shape, center and Transform scale");
            var material = body.Material;
            if (!float.IsFinite(material.Friction) || material.Friction < 0 ||
                !float.IsFinite(material.Restitution) || material.Restitution < 0 || material.Restitution > 1 ||
                (uint)material.Response > (uint)CollisionResponse.None ||
                (uint)material.FrictionCombine > (uint)CombinePolicy.ArithmeticMean ||
                (uint)material.RestitutionCombine > (uint)CombinePolicy.ArithmeticMean)
                throw Invalid("an invalid surface. Check friction, restitution, combine modes and collision response");
            if (slot != 0) return;
            if ((uint)body.Mode > (uint)PyBodyMode.Kinematic || !float.IsFinite(body.Mass) ||
                !Finite(body.InitialLinearVelocity) || !Finite(body.InitialAngularVelocity) ||
                !float.IsFinite(body.LinearDamping) || !float.IsFinite(body.AngularDamping) ||
                !float.IsFinite(body.GravityFactor) || (body.Mode == PyBodyMode.Dynamic && body.Mass <= 0))
                throw Invalid("invalid motion settings. Check the body mode, mass, velocities, damping and gravity");
        }

        public void Restart(PyTimelineScene scene)
        {
            if (world != null && world.IsCreated) world.Dispose();
            world = new EcsWorld("Py Timeline Preview", WorldFlags.Editor);
            TlPreview.InstallSystems(world, Additional);
            init = world.GetExistingSystemManaged<InitializationSystemGroup>();
            fixedStep = world.GetExistingSystemManaged<FixedStepSimulationSystemGroup>();
            fixedStep.RateManager = null;
            py = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<PyWorld>());
            CopyActors(scene);
        }

        void CopyActors(PyTimelineScene scene)
        {
            var entities = world.EntityManager;
            using (var all = source.EntityManager.UniversalQuery.ToEntityArray(Allocator.Temp))
            {
                if (!copies.IsCreated) copies = new NativeArray<Entity>(all.Length, Allocator.Persistent);
                TimelineTicks.CopyEntitiesFrom(entities, source.EntityManager, all, copies);
            }
            if (replacement.IsCreated) ReplaceTimeline(entities);
            using var settings = entities.CreateEntityQuery(ComponentType.ReadOnly<PyWorldSettings>());
            if (settings.CalculateEntityCount() != 1)
                throw new InvalidOperationException("Preview one py World per Timeline Scene. Keep the other worlds outside this hierarchy.");
            var transforms = new Dictionary<EntityId, Transform>();
            foreach (var t in scene.GetComponentsInChildren<Transform>())
                transforms.Add(t.gameObject.GetEntityId(), t);
            var targets = new List<Actor>();
            DirectorIndex = -1;
            using var query = entities.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<EntityGuid>() },
                Any = new[]
                {
                    ComponentType.ReadOnly<PyBodyDefinition>(), ComponentType.ReadOnly<PyCharacterDefinition>(),
                    ComponentType.ReadOnly<PyVehicleDefinition>()
                }
            });
            using var rows = query.ToEntityArray(Allocator.Temp);
            foreach (var e in rows)
            {
                var guid = entities.GetComponentData<EntityGuid>(e);
                if (!transforms.TryGetValue(guid.OriginatingEntityId, out var target)) continue;
                if (entities.HasComponent<PyBodyDefinition>(e))
                    CheckBody(entities.GetComponentData<PyBodyDefinition>(e), target, 0);
                if (entities.HasBuffer<PyTimelinePreset>(e))
                {
                    var slots = entities.GetBuffer<PyTimelinePreset>(e, true);
                    for (int i = 0; i < slots.Length; i++) CheckBody(slots[i].Definition, target, i + 1);
                }
                if (target == director.transform) DirectorIndex = targets.Count;
                targets.Add(new Actor
                {
                    Entity = e, Transform = target,
                    Asset = target.TryGetComponent<PyBodyAuthoring>(out var body) ? body.Body :
                        target.TryGetComponent<PyContactCueAuthoring>(out var cue) ? cue.Sensor : null,
                    Presets = target.GetComponent<PyTimelinePresets>(),
                    Binding = entities.HasComponent<PyTimelineBinding>(e),
                    CapsuleRequests = entities.HasComponent<PyCharacterShapeBinding>(e),
                    ReportsSignals = entities.HasBuffer<PyContactSignal>(e)
                });
            }
            actors = targets.ToArray();
            if (director.playableAsset is TimelineAsset timeline)
            {
                int first = -1;
                foreach (var track in timeline.GetOutputTracks())
                {
                    if (!(track is TlTrack tl) || tl.mutedInHierarchy || tl.Template == null ||
                        tl.Template.ClipType.Assembly != typeof(MovementClip).Assembly) continue;
                    var receiver = PyPhysicsBlocks.Receiver(director, tl);
                    int index = targets.FindIndex(actor => actor.Transform == receiver.transform);
                    if (index < 0 && receiver.TryGetComponent<PyJointAuthoring>(out var joint))
                    {
                        if (!joint.BodyA || !joint.BodyB)
                            throw new InvalidOperationException($"Assign Body A and Body B on {joint.name}.");
                        if (first < 0) first = targets.FindIndex(actor => actor.Transform == joint.BodyA.transform);
                        continue;
                    }
                    if (index < 0 || !entities.HasBuffer<TlTimelineSet>(actors[index].Entity))
                        throw new InvalidOperationException($"Check the baked physics Target {receiver.name} on {tl.name}.");
                    if (tl.Template.ClipType == typeof(ShapeClip) && receiver.TryGetComponent<PyCharacterAuthoring>(out _) &&
                        !actors[index].CapsuleRequests && (!receiver.TryGetComponent<PyCharacterPresets>(out var palette) ||
                            palette.Presets?.Length != 0))
                        throw new InvalidOperationException($"Check the baked Character Presets on {receiver.name} for {tl.name}.");
                    if (first < 0 || receiver == director.gameObject) first = index;
                    var entity = actors[index].Entity;
                    if (!entities.HasComponent<TlPlayOnAwake>(entity))
                        entities.AddComponentData(entity, new TlPlayOnAwake { Slot = 0 });
                }
                if (first >= 0) DirectorIndex = first;
            }
            if (DirectorIndex < 0) throw new InvalidOperationException("Choose a physics Target on a Timeline track.");
            var owner = actors[DirectorIndex].Entity;
            if (actors[DirectorIndex].Transform == director.transform && !entities.HasBuffer<TlTimelineSet>(owner))
                throw new InvalidOperationException("Add a Tl track and at least one clip to this Timeline.");
            if (actors[DirectorIndex].Transform == director.transform && !entities.HasComponent<TlPlayOnAwake>(owner))
                entities.AddComponentData(owner, new TlPlayOnAwake { Slot = 0 });
            shapes.Clear();
            Ticks = 0;
        }

        public bool TryShape(in PyPreviewFrame frame, out PyPreviewShape shape)
        {
            int index = frame.ShapeSlot - 1;
            shape = (uint)index < (uint)shapes.Count ? shapes[index] : default;
            return shape.Supported;
        }

        public PyPreviewStats Step(PyPreviewFrame[] frames, int first, bool digest = false)
        {
            if (frames == null || first < 0 || first > frames.Length - actors.Length) throw new ArgumentOutOfRangeException(nameof(first));
            world.SetTime(new TimeData((double)Ticks * delta, delta));
            if (Ticks == 0) init.Update();
            fixedStep.Update();
            var entities = world.EntityManager;
            entities.CompleteAllTrackedJobs();
            var value = py.GetSingleton<PyWorld>().Value;
            if (value == null) throw new InvalidOperationException("The physics world did not start.");
            ref var geometry = ref value->Shapes.Shapes;
            if (geometry.Length > shapes.Capacity) shapes.Capacity = Math.Max(geometry.Length, shapes.Capacity * 2);
            while (shapes.Count < geometry.Length) shapes.Add(new PyPreviewShape(geometry.Ptr[shapes.Count]));
            var stats = new PyPreviewStats { Tick = Ticks, Bodies = actors.Length, Digest = digest ? value->Digest() : 0 };
            for (int i = 0; i < actors.Length; i++)
            {
                ref var actor = ref actors[i];
                var e = actor.Entity;
                if (!entities.HasComponent<PyBody>(e))
                    throw new InvalidOperationException("Check the py asset on " + actor.Transform.name + ". Its physics body failed to spawn.");
                int id = entities.GetComponentData<PyBody>(e).Id;
                ref var body = ref value->Bodies[id];
                var pose = body.Pose;
                var binding = actor.Binding ? entities.GetComponentData<PyTimelineBinding>(e) : default;
                if (actor.CapsuleRequests)
                {
                    var selection = entities.GetComponentData<PyCharacterShapeBinding>(e);
                    binding.InvalidPreset = selection.InvalidPreset;
                    int applied = entities.GetComponentData<PyCharacterCapsuleRequest>(e).Applied;
                    if (applied >= 0)
                    {
                        var slots = entities.GetBuffer<PyCharacterPreset>(e, true);
                        int requested = selection.RequestedSlot;
                        if (requested > 0 && requested <= slots.Length && slots[requested - 1].Shape == applied)
                            binding.ActiveShape = requested;
                        else
                        {
                            for (int j = 0; j < slots.Length; j++)
                            {
                                if (slots[j].Shape != applied) continue;
                                binding.ActiveShape = j + 1;
                                break;
                            }
                        }
                    }
                }
                var velocity = value->MotionRef(id).Linear;
                if (actor.ReportsSignals)
                {
                    var signals = entities.GetBuffer<PyContactSignal>(e, true);
                    if (stats.Signals == 0 && signals.Length > 0) stats.FirstSignalId = signals[0].Value.Id;
                    stats.Signals += signals.Length;
                }
                frames[first + i] = new PyPreviewFrame
                {
                    Position = new Vector3(pose.pos.x, pose.pos.y, pose.pos.z),
                    Rotation = new Quaternion(pose.rot.x, pose.rot.y, pose.rot.z, pose.rot.w),
                    Velocity = new Vector3(velocity.x, velocity.y, velocity.z),
                    ShapeSlot = body.Shape + 1,
                    Preset = binding.ActiveShape,
                    Response = value->Materials[body.Material].Response,
                    InvalidPreset = binding.InvalidPreset
                };
            }
            for (int i = 0; i < value->Events.Length; i++)
            {
                if (value->Events[i].IsTrigger != 0) stats.Triggers++;
                else stats.Contacts++;
            }
            Ticks++;
            TotalSteps++;
            return stats;
        }

        void DisposePlayback()
        {
            if (world != null && world.IsCreated) world.Dispose();
            if (copies.IsCreated) copies.Dispose();
            copies = default;
            if (replacement.IsCreated) replacement.Dispose();
            replacement = default;
        }

        public void Dispose()
        {
            DisposePlayback();
            if (source != null && source.IsCreated) source.Dispose();
            if (blobs.IsCreated) blobs.Dispose();
        }
    }
}
