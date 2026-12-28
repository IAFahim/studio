using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Tl.Unity;
using Tl.Unity.Editor;
using Unity.Collections;
using Unity.Core;
using Unity.Entities;
using Unity.Scenes;
using Unity.Transforms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

namespace Studio.TimelineSurface.Tests
{
    public sealed class TargetTimelineTests : TimelineAssetTest
    {
        Scene scene;

        [SetUp]
        public void CreateStage()
        {
            scene = EditorSceneManager.NewPreviewScene();
        }

        [TearDown]
        public void CloseStage()
        {
            if (scene.IsValid())
                EditorSceneManager.ClosePreviewScene(scene);
        }

        GameObject Actor(string name, Transform parent = null)
        {
            var actor = new GameObject(name);
            SceneManager.MoveGameObjectToScene(actor, scene);
            if (parent != null)
                actor.transform.SetParent(parent, false);
            return actor;
        }

        PlayableDirector ChildDirector(GameObject actor)
        {
            var director = Actor("Action", actor.transform).AddComponent<PlayableDirector>();
            director.playableAsset = timeline;
            director.playOnAwake = true;
            return director;
        }

        TlTrack Push(float strength)
        {
            var track = AddTrack("Tl.Pack.Force.ForceClip", "Force/Force");
            var clip = track.CreateClip<TlClip>();
            clip.start = 0;
            clip.duration = 2;
            using var inspector = new SerializedObject(clip.asset);
            var direction = inspector.FindProperty("Data.Direction");
            direction.FindPropertyRelative("x").floatValue = 0;
            direction.FindPropertyRelative("y").floatValue = 0;
            direction.FindPropertyRelative("z").floatValue = 1;
            inspector.FindProperty("Data.Strength").floatValue = strength;
            inspector.FindProperty("Data.Falloff").animationCurveValue = AnimationCurve.Constant(0, 1, 1);
            Assert.IsTrue(inspector.ApplyModifiedPropertiesWithoutUndo());
            EditorUtility.SetDirty(track);
            return track;
        }

        static void ObjectHeader(TrackAsset track)
        {
            var output = track.outputs.Single();
            Assert.AreSame(track, output.sourceObject);
            Assert.AreEqual(typeof(GameObject), output.outputTargetType, track.name);
            var attribute = track.GetType().GetCustomAttribute<TrackBindingTypeAttribute>();
            Assert.IsNotNull(attribute, track.name);
            Assert.AreEqual(typeof(GameObject), attribute.type);
        }

        [Test]
        public void ForceAndActivationExposeIndependentNativeObjectFieldsOnTheSameDirector()
        {
            var force = Push(1.5f);
            var activation = timeline.CreateTrack<ActivationTrack>(null, "Visibility");
            activation.CreateDefaultClip();
            ObjectHeader(activation);
            ObjectHeader(force);
            var character = Actor("Character");
            var neighbor = Actor("Neighbor");
            var director = ChildDirector(character);
            Assert.AreSame(director.gameObject, TlTrack.TargetOf(director, force));
            director.SetGenericBinding(activation, neighbor);
            director.SetGenericBinding(force, character);
            Assert.AreSame(character, director.GetGenericBinding(force));
            Assert.AreSame(character, TlTrack.TargetOf(director, force));
            Assert.AreSame(neighbor, director.GetGenericBinding(activation));
            var replacement = Actor("Replacement");
            character.SetActive(false);
            Assert.IsNull(TlTrack.TargetOf(director, force));
            character.SetActive(true);
            Assert.AreSame(character, TlTrack.TargetOf(director, force));
            director.SetGenericBinding(force, replacement);
            Assert.AreSame(replacement, TlTrack.TargetOf(director, force));
            UnityEngine.Object.DestroyImmediate(replacement);
            Assert.IsNull(TlTrack.TargetOf(director, force));
            Assert.AreSame(neighbor, director.GetGenericBinding(activation));
            Assert.IsTrue(neighbor.activeSelf);
        }

        GameObject CharacterPrefab(out TlTrack force, float strength = 1.5f)
        {
            force = Push(strength);
            var character = Actor("Character");
            var director = ChildDirector(character);
            director.transform.localPosition = new Vector3(0, 1, 0.5f);
            director.SetGenericBinding(force, character);
            Assert.AreSame(character, TlTrack.TargetOf(director, force));
            EditorUtility.SetDirty(timeline);
            AssetDatabase.SaveAssetIfDirty(timeline);
            var path = folder + "/Character.prefab";
            Assert.IsNotNull(PrefabUtility.SaveAsPrefabAsset(character, path));
            UnityEngine.Object.DestroyImmediate(character);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        [Test]
        public void SavedPrefabInstancesResolveTheirOwnActorsForTheSameTrack()
        {
            var prefab = CharacterPrefab(out var force);
            var first = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var second = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            var a = first.GetComponentInChildren<PlayableDirector>();
            var b = second.GetComponentInChildren<PlayableDirector>();
            Assert.AreSame(timeline, a.playableAsset);
            Assert.AreSame(timeline, b.playableAsset);
            Assert.AreSame(first, a.GetGenericBinding(force));
            Assert.AreSame(second, b.GetGenericBinding(force));
            Assert.AreSame(first, TlTrack.TargetOf(a, force));
            Assert.AreSame(second, TlTrack.TargetOf(b, force));
            b.ClearGenericBinding(force);
            Assert.AreSame(b.gameObject, TlTrack.TargetOf(b, force));
            Assert.AreSame(first, TlTrack.TargetOf(a, force));
            b.SetGenericBinding(force, second);
            a.SetGenericBinding(force, null);
            Assert.IsNull(TlTrack.TargetOf(a, force));
            a.ClearGenericBinding(force);
            Assert.AreSame(a.gameObject, TlTrack.TargetOf(a, force));
            Assert.AreSame(second, TlTrack.TargetOf(b, force));
            UnityEngine.Object.DestroyImmediate(first);
            Assert.AreSame(second, TlTrack.TargetOf(b, force));
        }

        [Test]
        public void ClosedSubSceneStreamsTwoPrefabActorsWithoutMovingTheirChildDirectorsAndReloadsCleanly()
        {
            const float strength = 1.5f;
            var prefab = CharacterPrefab(out var force, strength);
            var path = folder + "/Cast.unity";
            var active = SceneManager.GetActiveScene();
            var single = Enumerable.Range(0, SceneManager.sceneCount).Any(i => string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path));
            if (single)
                Assert.IsTrue(Application.isBatchMode && SceneManager.sceneCount == 1 && !active.isDirty,
                    "Open a saved scene or run in a clean batch project to stream the cast.");
            var stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, single ? NewSceneMode.Single : NewSceneMode.Additive);
            try
            {
                foreach (int x in new[] { -4, 4 })
                {
                    var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab, stage);
                    actor.transform.localPosition = new Vector3(x, 0, 3);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(actor.transform);
                    var player = actor.GetComponentInChildren<PlayableDirector>();
                    Assert.AreSame(actor, TlTrack.TargetOf(player, force), $"Cast x={x}, director {player.GetEntityId()}");
                }
                Assert.IsTrue(EditorSceneManager.SaveScene(stage, path), path);
            }
            finally
            {
                if (single)
                    active = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                else
                {
                    SceneManager.SetActiveScene(active);
                    EditorSceneManager.CloseScene(stage, true);
                }
            }
            var host = Actor("Cast SubScene");
            host.SetActive(false);
            var subScene = host.AddComponent<SubScene>();
            subScene.AutoLoadScene = false;
            subScene.SceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            Assert.IsTrue(subScene.SceneGUID.IsValid, $"SubScene {host.GetEntityId()} failed to resolve {path}");
            using var world = new World("Timeline prefab streaming", WorldFlags.Game);
            var systems = DefaultWorldInitialization.GetAllSystemTypeIndices(WorldSystemFilterFlags.Default);
            var streaming = new List<Type>();
            for (int i = 0; i < systems.Length; i++)
            {
                var type = TypeManager.GetSystemType(systems[i]);
                if (type != null && type.Assembly == typeof(SceneSystem).Assembly)
                    streaming.Add(type);
            }
            TlPreview.InstallSystems(world, streaming.ToArray());
            var entities = world.EntityManager;
            var init = world.GetExistingSystemManaged<InitializationSystemGroup>();
            var simulation = world.GetExistingSystemManaged<Tl.TlSimulationGroup>();
            var rate = TlProjectSettings.instance.TicksPerSecond;
            var delta = 1f / rate;
            int frame = 0;
            void Step()
            {
                world.SetTime(new TimeData(frame++ * (double)delta, delta));
                init.Update();
                simulation.Update();
                entities.CompleteAllTrackedJobs();
            }

            using var players = entities.CreateEntityQuery(ComponentType.ReadOnly<TlTimelineSet>(), ComponentType.ReadOnly<LocalTransform>());
            string phase = "setup";
            string Context(Entity entity) => $"{phase}, frame {frame} at {rate} Hz, {entity}";

            LocalTransform TransformOf(Entity entity)
            {
                Assert.IsTrue(entities.HasComponent<LocalTransform>(entity), $"{Context(entity)} missing LocalTransform");
                return entities.GetComponentData<LocalTransform>(entity);
            }

            float Z(Entity entity) => TransformOf(entity).Position.z;

            Entity Load(string stageName, out Entity left, out Entity right)
            {
                phase = stageName;
                var request = new SceneSystem.LoadParameters { Flags = SceneLoadFlags.BlockOnImport | SceneLoadFlags.BlockOnStreamIn };
                var handle = SceneSystem.LoadSceneAsync(world.Unmanaged, subScene.SceneGUID, request);
                Assert.IsTrue(entities.Exists(handle), $"{Context(handle)} load {path}");
                for (int i = 0; i < 8 && !SceneSystem.IsSceneLoaded(world.Unmanaged, handle); i++)
                    Step();
                Assert.IsTrue(SceneSystem.IsSceneLoaded(world.Unmanaged, handle), $"{Context(handle)} stream {path}");
                using var all = players.ToEntityArray(Allocator.Temp);
                Assert.AreEqual(4, all.Length, $"{Context(handle)} cast with timelines");
                var roots = all.ToArray().Where(e => !entities.HasComponent<Parent>(e)).ToArray();
                Assert.AreEqual(2, roots.Length, $"{Context(handle)} cast roots");
                string RootState(Entity root)
                {
                    var p = TransformOf(root).Position;
                    var playing = entities.HasComponent<TimelinePlaying>(root) && entities.IsComponentEnabled<TimelinePlaying>(root);
                    return $"{root} at ({p.x:R}, {p.y:R}, {p.z:R}), playing={playing}";
                }

                Entity RootAt(int x)
                {
                    var matches = roots.Where(e => TransformOf(e).Position.x == x).ToArray();
                    Assert.AreEqual(1, matches.Length, $"{Context(handle)} root at x={x}, roots {string.Join("; ", roots.Select(RootState))}");
                    return matches[0];
                }
                left = RootAt(-4);
                right = RootAt(4);
                foreach (var entity in all)
                {
                    var context = Context(entity);
                    var set = entities.GetBuffer<TlTimelineSet>(entity, true);
                    Assert.AreEqual(1, set.Length, $"{context} timeline slots");
                    var blob = set[0].Blob;
                    var owner = entities.HasComponent<Parent>(entity);
                    string suffix = owner ? "root0" : "actor1";
                    Assert.IsTrue(blob.IsCreated, $"{context} missing {suffix} blob");
                    Assert.AreEqual(timeline.name + "__tl_" + suffix, TlTimelineBlobs.NameOf(ref blob.Value), context);
                    Assert.AreEqual(owner, entities.HasComponent<TlPlayOnAwake>(entity), $"{context} play on awake");
                    if (owner)
                    {
                        Assert.AreEqual(0, entities.GetComponentData<TlPlayOnAwake>(entity).Slot, $"{context} autoplay slot");
                        Assert.IsTrue(entities.HasBuffer<TlBoundActor>(entity), $"{context} missing bindings");
                        var actors = entities.GetBuffer<TlBoundActor>(entity, true);
                        Assert.AreEqual(1, actors.Length, $"{context} bound actors");
                        Assert.AreEqual(entities.GetComponentData<Parent>(entity).Value, actors[0].Target, $"{context} force target");
                    }
                }
                return handle;
            }

            Entity ActionOf(Entity parent)
            {
                using var all = players.ToEntityArray(Allocator.Temp);
                var children = all.ToArray().Where(e => entities.HasComponent<Parent>(e) && entities.GetComponentData<Parent>(e).Value == parent).ToArray();
                Assert.AreEqual(1, children.Length, $"{Context(parent)} child directors");
                return children[0];
            }

            void RunQuarterSecond(Action advance)
            {
                for (int i = 0; i < rate / 4; i++)
                    advance();
            }

            void AtRest(Entity child)
            {
                var local = TransformOf(child);
                var context = $"{Context(child)} child director at {local.Position}";
                Assert.AreEqual(0, local.Position.x, context);
                Assert.AreEqual(1, local.Position.y, context);
                Assert.AreEqual(0.5f, local.Position.z, context);
                Assert.AreEqual(1, local.Scale, $"{context} scale");
                Assert.AreEqual(1, local.Rotation.value.w, $"{context} rotation.w");
            }

            void CheckPair(Entity left, Entity right)
            {
                Assert.AreEqual(-4, TransformOf(left).Position.x, Context(left));
                Assert.AreEqual(4, TransformOf(right).Position.x, Context(right));
                Assert.AreEqual(0, TransformOf(left).Position.y, Context(left));
                Assert.AreEqual(0, TransformOf(right).Position.y, Context(right));
                Assert.AreEqual(3.375, Z(left), 0.06, $"{Context(left)} left actor Z after a quarter second");
                Assert.AreEqual(Z(left), Z(right), 0.0001, $"{Context(right)} right actor Z compared with {left}");
                AtRest(ActionOf(left));
                AtRest(ActionOf(right));
            }

            void Unload(Entity handle, Entity actor, Entity director)
            {
                phase += " unload";
                SceneSystem.UnloadScene(world.Unmanaged, handle, SceneSystem.UnloadParameters.DestroyMetaEntities);
                Step();
                using var remaining = players.ToEntityArray(Allocator.Temp);
                Assert.AreEqual(0, remaining.Length, $"{Context(handle)} remaining players {string.Join(", ", remaining.ToArray())}");
                Assert.IsFalse(entities.Exists(actor), $"{Context(actor)} actor survived unload");
                Assert.IsFalse(entities.Exists(director), $"{Context(director)} director survived unload");
            }

            var sceneEntity = Load("first load", out var a, out var b);
            var childA = ActionOf(a);
            var childB = ActionOf(b);
            RunQuarterSecond(Step);
            CheckPair(a, b);
            using var clock = new EntityQueryBuilder(Allocator.Temp).WithAll<TimelineKindClock>()
                .WithOptions(EntityQueryOptions.IncludeSystems).Build(entities);

            void StepSurvivor(Entity actor)
            {
                var tick = clock.GetSingleton<TimelineKindClock>().Now;
                var before = Z(actor);
                Step();
                var next = clock.GetSingleton<TimelineKindClock>().Now;
                var context = $"{Context(actor)} survivor ticks {tick} to {next}, initial Z={before:R}";
                Assert.AreEqual((tick + 1) & TimelineTicks.Mask, next, context);
                Assert.AreEqual(strength / (double)rate, Z(actor) - before, 0.0001, context);
            }

            phase = "destroy left pair";
            entities.DestroyEntity(childA);
            entities.DestroyEntity(a);
            RunQuarterSecond(() => StepSurvivor(b));
            Assert.IsFalse(entities.HasBuffer<TlTimelineSet>(a), $"{Context(a)} destroyed actor retained timelines");
            Assert.IsFalse(entities.HasBuffer<TlTimelineSet>(childA), $"{Context(childA)} destroyed director retained timelines");
            Assert.AreEqual(3.75, Z(b), 0.06, $"{Context(b)} survivor Z after destroying {a}");
            AtRest(childB);
            Unload(sceneEntity, b, childB);

            var reloaded = Load("reload", out var fresh, out var survivor);
            Assert.AreNotEqual(a, fresh, $"{Context(fresh)} stale left actor");
            Assert.AreNotEqual(b, survivor, $"{Context(survivor)} stale right actor");
            RunQuarterSecond(Step);
            CheckPair(fresh, survivor);
            var owner = ActionOf(fresh);
            var otherOwner = ActionOf(survivor);
            var id = entities.GetBuffer<TlTimelineSet>(owner, true)[0].Id;
            Assert.AreNotEqual(0, id, $"{Context(owner)} unregistered director for {fresh}");

            string State(Entity entity)
            {
                if (!entities.Exists(entity))
                    return $"{entity} destroyed";
                if (!entities.HasBuffer<TimelineRequest>(entity) || !entities.HasBuffer<Playback>(entity))
                    return $"{entity} requests present={entities.HasBuffer<TimelineRequest>(entity)}, playback present={entities.HasBuffer<Playback>(entity)}";
                var requests = entities.GetBuffer<TimelineRequest>(entity, true);
                var playback = entities.GetBuffer<Playback>(entity, true);
                var queued = requests.Length == 0 ? "none" : $"{requests[0].Op} timeline {requests[0].Timeline}";
                var playing = playback.Length == 0 ? "none" : $"timeline {playback[0].Timeline} flags {playback[0].Flags}";
                return $"{entity} Z={Z(entity):R}, requests={requests.Length} ({queued}), playback={playback.Length} ({playing})";
            }

            string Status() => $"{phase}, frame {frame} at {rate} Hz, slot 0 timeline {id}, director {State(owner)}, actor {State(fresh)}";

            Playback OnlySlot(Entity entity)
            {
                Assert.IsTrue(entities.HasBuffer<Playback>(entity), $"Missing playback on {entity}. {Status()}");
                var slots = entities.GetBuffer<Playback>(entity, true);
                Assert.AreEqual(1, slots.Length, $"Playback slots on {entity}. {Status()}");
                return slots[0];
            }

            void CheckStopping(Entity entity, ushort timelineId)
            {
                var slot = OnlySlot(entity);
                Assert.AreEqual(timelineId, slot.Timeline, Status());
                Assert.AreNotEqual(0, (int)(slot.Flags & global::Tl.PlaybackFlags.Stopping), Status());
            }

            void CheckStopped(Entity entity)
            {
                Assert.AreEqual(default(Playback), OnlySlot(entity), $"Uncleared slot on {entity}. {Status()}");
                Assert.IsFalse(entities.IsComponentEnabled<TimelinePlaying>(entity), $"Still playing on {entity}. {Status()}");
            }

            phase = "stop";
            var actorId = entities.GetBuffer<TlTimelineSet>(fresh, true)[0].Id;
            Assert.AreNotEqual(0, actorId, $"Unregistered actor. {Status()}");
            var stopped = Z(fresh);
            Assert.IsTrue(entities.HasBuffer<TimelineRequest>(owner), $"Missing director requests. {Status()}");
            entities.GetBuffer<TimelineRequest>(owner).Add(TimelineRequest.Stop(0, id));
            StepSurvivor(survivor);
            CheckStopping(owner, id);
            CheckStopping(fresh, actorId);
            Assert.AreEqual(stopped, Z(fresh), 0.0001, $"Actor moved on stop. {Status()}");
            phase = "clear stopped slots";
            StepSurvivor(survivor);
            CheckStopped(owner);
            CheckStopped(fresh);
            Assert.AreEqual(stopped, Z(fresh), 0.0001, $"Actor moved after stop. {Status()}");
            phase = "start while disabled";
            entities.AddComponent<Disabled>(fresh);
            entities.GetBuffer<TimelineRequest>(owner).Add(TimelineRequest.Start(0, id));
            RunQuarterSecond(() => StepSurvivor(survivor));
            Assert.AreEqual(stopped, Z(fresh), 0.0001, $"Disabled actor moved. {Status()}");
            Assert.IsTrue(entities.HasBuffer<TimelineRequest>(fresh), $"Missing disabled actor requests. {Status()}");
            Assert.AreEqual(0, entities.GetBuffer<TimelineRequest>(fresh, true).Length, $"Disabled actor requests. {Status()}");
            CheckStopped(fresh);
            AtRest(owner);
            AtRest(otherOwner);
            phase = "re-enable";
            entities.RemoveComponent<Disabled>(fresh);
            RunQuarterSecond(() => StepSurvivor(survivor));
            Assert.AreEqual(stopped, Z(fresh), 0.0001, $"Re-enabled actor moved. {Status()}");
            Unload(reloaded, survivor, otherOwner);
            Assert.IsFalse(entities.Exists(fresh), $"{Context(fresh)} re-enabled actor survived unload");
            Assert.IsFalse(entities.Exists(owner), $"{Context(owner)} restarted director survived unload");
            Assert.AreEqual(active, SceneManager.GetActiveScene(), $"{Context(reloaded)} active scene after unloading {path}");
        }

        [Test]
        public void UnavailableForceTargetsLeaveTheDirectorStillWhileItsOtherTrackPlays()
        {
            var unavailable = Push(1.5f);
            var valid = Push(-3f);
            var root = Actor("Cast");
            var director = ChildDirector(root);
            director.transform.localPosition = new Vector3(0, 1, 0.5f);
            var crate = Actor("Crate", root.transform);
            crate.transform.localPosition = new Vector3(0, 0, 9);
            director.SetGenericBinding(valid, crate);

            void Check(string lifecycle)
            {
                var context = $"{lifecycle}, director {director.GetEntityId()}, tracks {unavailable.name} and {valid.name}";
                Assert.IsNull(TlTrack.TargetOf(director, unavailable), context);
                Assert.AreSame(crate, TlTrack.TargetOf(director, valid), context);
                Sample(root, 0.25, entities =>
                {
                    using var query = entities.CreateEntityQuery(ComponentType.ReadOnly<TlBoundActor>());
                    Assert.AreEqual(1, query.CalculateEntityCount(), $"{context} bound directors at 0.25 s");
                    var owner = query.GetSingletonEntity();
                    var actors = entities.GetBuffer<TlBoundActor>(owner, true);
                    Assert.AreEqual(1, actors.Length, $"{context} bindings on {owner}");
                    var target = actors[0].Target;
                    var sample = $"{context} at 0.25 s, owner {owner}, crate {crate.GetEntityId()} bound to {target}";
                    Assert.IsTrue(entities.HasComponent<EntityGuid>(target), sample);
                    Assert.AreEqual(crate.GetEntityId(), entities.GetComponentData<EntityGuid>(target).OriginatingEntityId, sample);
                    Assert.AreEqual(8.25, entities.GetComponentData<LocalTransform>(target).Position.z, 0.11, $"{sample} crate Z");
                    var local = entities.GetComponentData<LocalTransform>(owner);
                    Assert.AreEqual(0.5f, local.Position.z, $"{sample} director Z");
                    Assert.AreEqual(1, local.Position.y, $"{sample} director Y");
                    return local;
                }, true);
            }

            var actor = Actor("Runner", root.transform);
            director.SetGenericBinding(unavailable, actor);
            actor.SetActive(false);
            Check("inactive runner");
            actor.SetActive(true);
            UnityEngine.Object.DestroyImmediate(actor);
            Check("destroyed runner");
            director.SetGenericBinding(unavailable, null);
            Check("explicit null");
        }

        [Test]
        public void TwoForceTracksMoveOnlyTheirAssignedActorsAndRewindIndependently()
        {
            var first = Push(1.5f);
            first.name = "Push character";
            var second = Push(-3f);
            EditorUtility.SetDirty(first);
            var saved = Reopen();
            var tracks = saved.GetOutputTracks().Cast<TlTrack>().ToArray();
            Assert.AreEqual(2, tracks.Length);
            var root = Actor("Cast");
            var character = Actor("Character", root.transform);
            character.transform.localPosition = new Vector3(0, 0, 3);
            var director = ChildDirector(character);
            director.playableAsset = saved;
            var crate = Actor("Crate", root.transform);
            crate.transform.localPosition = new Vector3(0, 0, 9);
            var neighbor = Actor("Spectator", root.transform);
            neighbor.transform.localPosition = new Vector3(8, 1, 5);
            director.SetGenericBinding(tracks[0], character);
            director.SetGenericBinding(tracks[1], crate);
            Assert.AreSame(character, TlTrack.TargetOf(director, tracks[0]));
            Assert.AreSame(crate, TlTrack.TargetOf(director, tracks[1]));

            void Check(double time)
            {
                Sample(root, time, entities =>
                {
                    using var players = entities.CreateEntityQuery(ComponentType.ReadOnly<TlTimelineSet>(), ComponentType.ReadOnly<EntityGuid>());
                    using var all = players.ToEntityArray(Allocator.Temp);
                    Assert.AreEqual(3, all.Length);
                    float Position(GameObject owner, string suffix)
                    {
                        var id = owner.GetEntityId();
                        var entity = all.ToArray().Single(e => entities.GetComponentData<EntityGuid>(e).OriginatingEntityId == id);
                        var library = entities.GetBuffer<TlTimelineSet>(entity, true);
                        Assert.AreEqual(1, library.Length, owner.name);
                        var blob = library[0].Blob;
                        Assert.AreEqual(saved.name + "__tl_" + suffix, TlTimelineBlobs.NameOf(ref blob.Value), owner.name);
                        Assert.AreEqual(owner == director.gameObject, entities.HasComponent<TlPlayOnAwake>(entity));
                        if (owner == director.gameObject)
                        {
                            Assert.AreEqual(0, entities.GetComponentData<TlPlayOnAwake>(entity).Slot);
                            var actors = entities.GetBuffer<TlBoundActor>(entity, true);
                            Assert.AreEqual(2, actors.Length);
                            var targets = new[]
                            {
                                entities.GetComponentData<EntityGuid>(actors[0].Target).OriginatingEntityId,
                                entities.GetComponentData<EntityGuid>(actors[1].Target).OriginatingEntityId
                            };
                            CollectionAssert.AreEquivalent(new[] { character.GetEntityId(), crate.GetEntityId() }, targets);
                        }
                        return entities.GetComponentData<LocalTransform>(entity).Position.z;
                    }
                    Assert.AreEqual(0, Position(director.gameObject, "root00"), 0.0001f);
                    var moved = Position(character, "actor10") - 3;
                    var pushed = Position(crate, "actor01") - 9;
                    Assert.AreEqual(1.5 * time, moved, 0.06);
                    Assert.AreEqual(-3 * time, pushed, 0.11);
                    return moved;
                }, true);
            }

            Check(0.25);
            Check(1);
            Check(0.25);
            Assert.AreEqual(new Vector3(8, 1, 5), neighbor.transform.localPosition);
            Assert.AreEqual(Vector3.zero, director.transform.localPosition);
        }

        [Test]
        public void MovementNamesTheBoundCharacterAndOffersItsMissingComponent()
        {
            var movement = AddTrack("Py.Timeline.MovementClip", "Physics/Movement");
            var clip = movement.CreateClip<TlClip>();
            clip.duration = 1;
            using (var data = new SerializedObject(clip.asset))
            {
                data.FindProperty("Data.Forward").floatValue = 1;
                Assert.IsTrue(data.ApplyModifiedPropertiesWithoutUndo());
            }
            ObjectHeader(movement);
            var actor = Actor("Runner");
            var director = ChildDirector(actor);
            var neighbor = Actor("Other runner");
            director.SetGenericBinding(movement, actor);
            var hint = TlTargetTrackEditor.Problem(director, movement, out var required);
            Assert.IsNotNull(required, "Physics/Movement needs a character on its bound object. Check the Py Timeline editor hook.");
            Assert.AreEqual("Py.Unity.PyCharacterAuthoring", required.FullName);
            StringAssert.Contains("Movement", hint);
            StringAssert.Contains(actor.name, hint);
            StringAssert.Contains(required.Name, hint);
            Assert.IsNull(actor.GetComponent(required));
            Undo.IncrementCurrentGroup();
            var group = Undo.GetCurrentGroup();
            try
            {
                var component = Undo.AddComponent(actor, required);
                Assert.AreSame(actor, component.gameObject);
                Assert.IsNull(TlTargetTrackEditor.Problem(director, movement, out var after), "The component was added to the bound actor.");
                Assert.IsNull(after);
                Assert.IsNull(neighbor.GetComponent(required));
                Assert.IsNull(director.GetComponent(required));
                director.SetGenericBinding(movement, neighbor);
                StringAssert.Contains(neighbor.name, TlTargetTrackEditor.Problem(director, movement, out var replacement));
                Assert.AreSame(required, replacement);
            }
            finally
            {
                Undo.FlushUndoRecordObjects();
                Undo.RevertAllDownToGroup(group);
                Undo.IncrementCurrentGroup();
            }
            Assert.IsNull(actor.GetComponent(required));
            Assert.AreSame(neighbor, TlTrack.TargetOf(director, movement));
            Assert.IsNull(neighbor.GetComponent(required));
        }

        [Test]
        public void MissingGameObjectReceiverNamesTheClipAndActorWithoutChangingOtherBindings()
        {
            var force = Push(1.5f);
            var character = Actor("Character");
            var child = ChildDirector(character);
            var other = Actor("Spectator");
            child.SetGenericBinding(force, character);
            child.gameObject.AddComponent<TlDirector>();
            var hint = TlTargetTrackEditor.Problem(child, force, out _);
            StringAssert.Contains("Force", hint);
            StringAssert.Contains(character.name, hint);
            Assert.AreEqual(1, character.GetComponents<Component>().Length);
            Assert.AreEqual(1, other.GetComponents<Component>().Length);
            force.muted = true;
            Assert.IsNull(TlTargetTrackEditor.Problem(child, force, out _));
            force.muted = false;
            child.SetGenericBinding(force, other);
            StringAssert.Contains(other.name, TlTargetTrackEditor.Problem(child, force, out _));
            Assert.AreSame(other, TlTrack.TargetOf(child, force));
        }
    }
}
