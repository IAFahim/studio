#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SA;
using SA.Layers;
using SA.Tl;
using Studio.MotionMatching;
using Unity.Collections;
using Unity.Entities;
using TimelinePlayback = Tl.Unity.Playback;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Studio.Showcase.Tests
{
    public sealed class ClipSwitcherTests
    {
        const float GameSecondsPerRealSecond = 4f;

        static string ClipSwitcherScene() =>
            AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Samples" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(path => path.EndsWith("/Clip Switcher.unity"));

        static void AddLeadingClips(EntityManager entities, EntityQuery characters, HashSet<ushort> clipsSeen)
        {
            using var found = characters.ToEntityArray(Allocator.Temp);
            foreach (var character in found)
            {
                var leading = ClipId.None;
                var most = 0f;
                foreach (var state in entities.GetBuffer<ClipState>(character, true))
                    if (!state.Clip.IsNone && state.Weight * state.Fade > most)
                    {
                        most = state.Weight * state.Fade;
                        leading = state.Clip;
                    }
                if (!leading.IsNone)
                    clipsSeen.Add(leading.Index);
            }
        }

        [UnityTest]
        public IEnumerator TheTimelineSwitchesTheMannequinFromClipToClipNextToEverySample()
        {
            var scene = ClipSwitcherScene();
            if (scene == null)
                Assert.Ignore("The Clip Switcher is not built here. ./s d builds it.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scene, new LoadSceneParameters(LoadSceneMode.Single));
            var entities = World.DefaultGameObjectInjectionWorld.EntityManager;
            using var characters = entities.CreateEntityQuery(ComponentType.ReadOnly<Rig>(), ComponentType.ReadOnly<ClipState>());
            var clipsSeen = new HashSet<ushort>();
            Time.timeScale = GameSecondsPerRealSecond;
            try
            {
                var until = Time.realtimeSinceStartup + 30f;
                while (clipsSeen.Count < 3 && Time.realtimeSinceStartup < until)
                {
                    yield return null;
                    AddLeadingClips(entities, characters, clipsSeen);
                }
            }
            finally
            {
                Time.timeScale = 1f;
            }
            Assert.That(characters.CalculateEntityCount(), Is.GreaterThanOrEqualTo(1), "the mannequin streamed in from its SubScene");
            Assert.That(clipsSeen.Count, Is.GreaterThanOrEqualTo(3), "the timeline switched the mannequin from clip to clip");
        }

        static void Submit(Button button)
        {
            Assert.IsTrue(button.enabledInHierarchy);
            using var input = NavigationSubmitEvent.GetPooled();
            input.target = button;
            button.SendEvent(input);
        }

        [UnityTest]
        public IEnumerator PickingAnotherClipWhilePausedReplacesTheHeldPose()
        {
            var scene = ClipSwitcherScene();
            if (scene == null)
                Assert.Ignore("The Clip Switcher is not built here. ./s d builds it.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scene, new LoadSceneParameters(LoadSceneMode.Single));
            var entities = World.DefaultGameObjectInjectionWorld.EntityManager;
            using var rigs = entities.CreateEntityQuery(ComponentType.ReadOnly<Rig>(), ComponentType.ReadOnly<ClipState>());
            var root = Object.FindObjectsByType<UIDocument>().Select(d => d.rootVisualElement.Q("clip-switcher")).Single(item => item != null);
            var deadline = Time.realtimeSinceStartup + 60f;
            while ((rigs.IsEmpty || !root.enabledInHierarchy) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.AreEqual(1, rigs.CalculateEntityCount());
            var rig = rigs.GetSingletonEntity();
            var choices = root.Q("clips").Query<Button>().ToList();
            var pause = root.Q<Button>("pause");
            Button Pick(string name) => choices.Single(button => button.text == name);

            ClipState Leading(ClipId clip)
            {
                foreach (var state in entities.GetBuffer<ClipState>(rig, true))
                    if (state.Clip.Is(clip) && state.Weight * state.Fade > .99f)
                        return state;
                return new ClipState { Clip = ClipId.None };
            }

            IEnumerator SelectClip(string name)
            {
                var target = Names.Clip(entities.GetBuffer<ClipAsset>(rig, true), new FixedString64Bytes(name));
                Assert.IsFalse(target.IsNone, name);
                Submit(Pick(name));
                var start = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup < start + 5f)
                {
                    yield return null;
                    var state = Leading(target);
                    if (state.Clip.IsNone || state.Phase <= 0f) continue;
                    Assert.AreEqual(name, root.Q<Label>("playing").text);
                    Assert.AreEqual("Pause", pause.text);
                    yield break;
                }
                Assert.Fail(name + " did not advance to full weight");
            }

            yield return SelectClip("Walk_Loop");
            Submit(pause);
            yield return null;
            Assert.AreEqual("Resume", pause.text);
            yield return SelectClip("Zombie_Walk_Fwd_Loop");
        }

        [UnityTest]
        public IEnumerator EveryListedClipCanBePickedAndTakesOver()
        {
            var scene = ClipSwitcherScene();
            if (scene == null)
                Assert.Ignore("The Clip Switcher is not built here. ./s d builds it.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scene, new LoadSceneParameters(LoadSceneMode.Single));
            var entities = World.DefaultGameObjectInjectionWorld.EntityManager;
            using var rigs = entities.CreateEntityQuery(ComponentType.ReadOnly<Rig>(), ComponentType.ReadOnly<ClipState>());
            var root = Object.FindObjectsByType<UIDocument>().Select(d => d.rootVisualElement.Q("clip-switcher")).Single(item => item != null);
            var deadline = Time.realtimeSinceStartup + 60f;
            while ((rigs.IsEmpty || !root.enabledInHierarchy) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.AreEqual(1, rigs.CalculateEntityCount());
            var rig = rigs.GetSingletonEntity();
            var choices = root.Q("clips").Query<Button>().ToList();
            var motions = new[] { "UAL1_Standard.fbx", "UAL2_Standard.fbx" }
                .SelectMany(file => AssetDatabase.LoadAllAssetsAtPath("Packages/com.humanoid.clips/Models/" + file).OfType<AnimationClip>())
                .Select(clip => clip.name)
                .Where(name => !name.StartsWith("__preview__") && !name.Contains("TPose"))
                .ToList();
            Assert.AreEqual(84, motions.Count, "the two libraries hold 84 motions besides the T pose");
            CollectionAssert.AreEquivalent(motions, choices.Select(button => button.text).ToList(), "the panel lists each motion once");
            var failed = new List<string>();
            foreach (var choice in choices.Concat(choices.AsEnumerable().Reverse()))
            {
                var name = choice.text;
                var target = Names.Clip(entities.GetBuffer<ClipAsset>(rig, true), new FixedString64Bytes(name));
                if (target.IsNone)
                {
                    failed.Add(name + " is not on the rig");
                    continue;
                }
                Submit(choice);
                var until = Time.realtimeSinceStartup + 5f;
                var tookOver = false;
                while (!tookOver && Time.realtimeSinceStartup < until)
                {
                    yield return null;
                    foreach (var state in entities.GetBuffer<ClipState>(rig, true))
                        tookOver |= state.Clip.Is(target) && state.Weight * state.Fade > .99f && state.Phase > 0f;
                }
                if (!tookOver)
                    failed.Add(name + " never reached full weight");
                else if (root.Q<Label>("playing").text != name)
                    failed.Add(name + " is not named as playing");
            }
            Debug.Log($"Clip Switcher: picked {choices.Count} motions forwards and back, {failed.Count} failed");
            Assert.IsEmpty(failed, string.Join("; ", failed));
        }

        internal static float LargestChange(Matrix4x4[] before, Matrix4x4[] after)
        {
            Assert.AreEqual(before.Length, after.Length);
            var largest = 0f;
            for (var m = 0; m < before.Length; m++)
                for (var i = 0; i < 16; i++)
                {
                    float delta = Mathf.Abs(before[m][i] - after[m][i]);
                    if (!float.IsFinite(delta)) Assert.Fail($"non-finite GPU skin matrix {m}, entry {i}");
                    largest = Mathf.Max(largest, delta);
                }
            return largest;
        }

        static HashSet<Entity> LoadedRigs(World world)
        {
            var existing = new HashSet<Entity>();
            if (world == null || !world.IsCreated) return existing;
            using var query = world.EntityManager.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<Rig>() },
                Options = EntityQueryOptions.IncludeDisabledEntities
            });
            using var found = query.ToEntityArray(Allocator.Temp);
            foreach (var entity in found) existing.Add(entity);
            return existing;
        }

        static Entity StreamedCharacter(EntityManager entities, EntityQuery query, HashSet<Entity> previous,
            Unity.Entities.Hash128 expected)
        {
            var actor = Entity.Null;
            using var found = query.ToEntityArray(Allocator.Temp);
            foreach (var entity in found)
            {
                if (previous.Contains(entity)) continue;
                var section = entities.GetSharedComponent<SceneTag>(entity).SceneEntity;
                if (!entities.HasComponent<SceneSectionData>(section) ||
                    entities.GetComponentData<SceneSectionData>(section).SceneGUID != expected) continue;
                Assert.AreEqual(Entity.Null, actor, "one Timeline rig in the Clip Switcher Character SubScene");
                actor = entity;
            }
            return actor;
        }

        readonly struct PlaybackSample
        {
            readonly ushort timeline;
            public readonly ushort Tick;
            readonly uint restart;
            readonly ClipState pose;

            public PlaybackSample(ushort timeline, ushort tick, uint restart, ClipState pose)
            {
                this.timeline = timeline;
                Tick = tick;
                this.restart = restart;
                this.pose = pose;
            }

            public bool SameClip(PlaybackSample other) =>
                timeline == other.timeline && restart == other.restart && pose.Clip.Is(other.pose.Clip) && pose.Wrap == other.pose.Wrap;

            public bool AdvancesFrom(PlaybackSample prior) =>
                SameClip(prior) && Tick != prior.Tick &&
                (pose.Phase > prior.pose.Phase || pose.Wrap == SA.Wrap.Loop && pose.Phase < prior.pose.Phase);
        }

        static bool Playing(EntityManager entities, Entity actor, out PlaybackSample sample)
        {
            sample = default;
            var slots = entities.GetBuffer<TimelinePlayback>(actor, true);
            if (slots.Length != 1) return false;
            var slot = slots[0];
            if (slot.Timeline == 0 || (slot.Flags & (Tl.PlaybackFlags.Paused | Tl.PlaybackFlags.Ended | Tl.PlaybackFlags.Stopping)) != 0)
                return false;
            var timeline = entities.GetComponentData<TimelineClip>(actor);
            if (timeline.Requests != timeline.Played || timeline.AppliedRestarts == 0) return false;
            if (entities.HasComponent<TimelineScrubState>(actor))
            {
                var scrub = entities.GetComponentData<TimelineScrubState>(actor);
                if (scrub.Active || scrub.Scrubbing) return false;
            }
            var clip = TimelineClipSystem.Find(entities.GetBuffer<ClipSource>(actor, true),
                entities.GetBuffer<ClipAsset>(actor, true), timeline.Clip);
            if (clip.IsNone || timeline.AppliedClipIndex != clip.Index) return false;
            var states = entities.GetBuffer<ClipState>(actor, true);
            int index = Playback.Find(states, 0, clip);
            if (index < 0) return false;
            var pose = states[index];
            if (!(pose.Weight * pose.Fade > 0f) || pose.FadeRate < 0f || !(pose.Speed > 0f) ||
                !float.IsFinite(pose.Speed) || !(pose.Phase >= 0f && pose.Phase <= 1f)) return false;
            var clock = entities.HasComponent<Tl.Unity.TimelineClock>(actor)
                ? entities.GetComponentData<Tl.Unity.TimelineClock>(actor).Value : (ushort)0;
            var tick = Tl.Unity.TimelineTicks.Dense(entities).TickAt(slots, 0, clock);
            sample = new PlaybackSample(slot.Timeline, tick, timeline.AppliedRestarts, pose);
            return true;
        }

        internal static bool OwnsPalette(EntityManager entities, NativeArray<Entity> skins, Entity actor, Entity entry,
            int capacity, out int start, out int count)
        {
            start = count = 0;
            var skin = entities.GetComponentData<Skin>(entry);
            if (skin.Rig != actor || !skin.Value.IsCreated) return false;
            var address = entities.GetComponentData<SkinBinding>(entry).MatrixBase;
            count = skin.Value.Value.Bones.Length;
            if (count < 2 || address == 0 || address + (long)count > capacity) return false;
            start = (int)address;
            foreach (var other in skins)
            {
                if (entry == other) continue;
                var first = entities.GetComponentData<SkinBinding>(other).MatrixBase;
                if (first == 0 || first >= start + count) continue;
                var asset = entities.GetComponentData<Skin>(other).Value;
                if (asset.IsCreated && first + (long)asset.Value.Bones.Length > start) return false;
            }
            return true;
        }

        sealed class Palette
        {
            readonly GraphicsBuffer buffer;
            readonly BlobAssetReference<SkinBlob> asset;
            readonly int start;
            readonly Matrix4x4[] before;
            readonly Matrix4x4[] after;
            public int Samples { get; private set; }

            public Palette(GraphicsBuffer buffer, BlobAssetReference<SkinBlob> asset, int start, int count)
            {
                this.buffer = buffer;
                this.asset = asset;
                this.start = start;
                before = new Matrix4x4[count];
                after = new Matrix4x4[count];
            }

            public bool Matches(GraphicsBuffer buffer, BlobAssetReference<SkinBlob> asset, int start, int count) =>
                ReferenceEquals(this.buffer, buffer) && this.asset.Equals(asset) && this.start == start && before.Length == count;

            public bool TrySample(out float change)
            {
                change = 0f;
                var rows = Samples == 0 ? before : after;
                buffer.GetData(rows, 0, start, rows.Length);
                foreach (var row in rows)
                    if (row.Equals(Matrix4x4.zero)) return false;
                if (++Samples > 1) change = LargestChange(before, after);
                return true;
            }
        }

        [Test]
        public void AnUnrelatedMovingRigAndAnUnboundOrTruncatedRangeCannotSupplyTheSkin()
        {
            using var world = new World("Mannequin palette ownership");
            var manager = world.EntityManager;
            var actor = manager.CreateEntity();
            var other = manager.CreateEntity();
            var entry = manager.CreateEntity(typeof(Skin), typeof(SkinBinding));
            using var builder = new BlobBuilder(Allocator.Temp);
            ref var data = ref builder.ConstructRoot<SkinBlob>();
            builder.Allocate(ref data.Bones, 2);
            using var handle = builder.CreateBlobAssetReference<SkinBlob>(Allocator.Persistent);
            manager.SetComponentData(entry, new Skin { Rig = actor, Value = handle });
            var neighbor = manager.CreateEntity(typeof(Skin), typeof(SkinBinding));
            manager.SetComponentData(neighbor, new Skin { Rig = other, Value = handle });
            using var query = manager.CreateEntityQuery(ComponentType.ReadOnly<Skin>(), ComponentType.ReadOnly<SkinBinding>());
            using var skins = query.ToEntityArray(Allocator.Temp);
            Assert.IsFalse(OwnsPalette(manager, skins, actor, entry, 5, out _, out _), "zero is the sentinel");
            manager.SetComponentData(entry, new SkinBinding { MatrixBase = 3 });
            Assert.IsFalse(OwnsPalette(manager, skins, actor, entry, 4, out _, out _));
            Assert.IsTrue(OwnsPalette(manager, skins, actor, entry, 5, out var start, out var count));
            manager.SetComponentData(neighbor, new SkinBinding { MatrixBase = 2 });
            Assert.IsFalse(OwnsPalette(manager, skins, actor, entry, 5, out _, out _), "a neighbor overlaps the first bone");
            manager.SetComponentData(neighbor, new SkinBinding { MatrixBase = 1 });
            Assert.IsTrue(OwnsPalette(manager, skins, actor, entry, 5, out start, out count));
            Assert.AreEqual(3, start);
            Assert.AreEqual(2, count);
            manager.SetComponentData(entry, new Skin { Rig = other, Value = handle });
            Assert.IsFalse(OwnsPalette(manager, skins, actor, entry, 5, out _, out _), "even the same matrix slot now belongs to another rig");
        }

        [UnityTest]
        public IEnumerator OnAGpuTheMannequinsSkinMovesWhileTheTimelinePlays()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                Assert.Ignore("no graphics device (-nographics): SA skins the mannequin on the GPU");
            if (!SystemInfo.supportsComputeShaders)
                Assert.Ignore("compute shaders unavailable");
            var scene = ClipSwitcherScene();
            if (scene == null)
                Assert.Ignore("The Clip Switcher is not built here. ./s d builds it.");
            var subScene = System.IO.Path.GetDirectoryName(scene).Replace('\\', '/') + "/Clip Switcher Character.unity";
            var guid = AssetDatabase.AssetPathToGUID(subScene);
            Assert.IsNotEmpty(guid, "the Clip Switcher character SubScene is missing");
            var expected = new Unity.Entities.Hash128(guid);
            var previousWorld = World.DefaultGameObjectInjectionWorld;
            var previous = LoadedRigs(previousWorld);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scene, new LoadSceneParameters(LoadSceneMode.Single));
            var world = World.DefaultGameObjectInjectionWorld;
            if (world != previousWorld) previous.Clear();
            var entities = world.EntityManager;
            var skinning = world.GetExistingSystemManaged<SkinningSystem>();
            Assert.IsNotNull(skinning, "SA's skinning system runs in the default world");
            using var characters = entities.CreateEntityQuery(ComponentType.ReadOnly<Rig>(), ComponentType.ReadOnly<ClipState>(),
                ComponentType.ReadOnly<TimelinePlayback>(), ComponentType.ReadOnly<SceneTag>(), ComponentType.ReadOnly<TimelineClip>(),
                ComponentType.ReadOnly<ClipSource>(), ComponentType.ReadOnly<ClipAsset>());
            using var skins = entities.CreateEntityQuery(ComponentType.ReadOnly<Skin>(), ComponentType.ReadOnly<SkinBinding>());
            var loadDeadline = Time.realtimeSinceStartup + 60f;
            var actor = Entity.Null;
            var skin = Entity.Null;
            int start = 0, count = 0;
            PlaybackSample playback = default;
            bool playing = false;
            while (Time.realtimeSinceStartup < loadDeadline)
            {
                actor = StreamedCharacter(entities, characters, previous, expected);
                playing = actor != Entity.Null && Playing(entities, actor, out playback);
                var buffer = skinning.SkinMatrixBuffer;
                if (playing && buffer != null && buffer.IsValid())
                {
                    using var found = skins.ToEntityArray(Allocator.Temp);
                    foreach (var candidate in found)
                        if (OwnsPalette(entities, found, actor, candidate, buffer.count, out start, out count))
                        {
                            skin = candidate;
                            break;
                        }
                    if (skin != Entity.Null) break;
                }
                yield return null;
            }
            Assert.AreNotEqual(Entity.Null, actor, $"no fresh Clip Switcher rig from {subScene}. Previous rigs: {previous.Count}");
            Assert.IsTrue(playing, $"the new rig {actor} has no live Timeline slot or weighted clip");
            Assert.IsFalse(RigControl.IsCulled(entities, actor), $"the new rig {actor} is culled");
            Assert.AreNotEqual(Entity.Null, skin, $"the new rig {actor} never received an owned GPU skin range");

            var palettes = new Dictionary<Entity, Palette>();
            var scale = Time.timeScale;
            Time.timeScale = GameSecondsPerRealSecond;
            try
            {
                var moveDeadline = Time.realtimeSinceStartup + 30f;
                var startedAt = Time.time;
                var largest = 0f;
                var firstTick = playback.Tick;
                int samples = 0;
                bool timelineMoved = false, clipMoved = false;
                while (Time.time < startedAt + 1f && Time.realtimeSinceStartup < moveDeadline)
                {
                    yield return null;
                    Assert.AreSame(world, World.DefaultGameObjectInjectionWorld, "the ECS world changed during playback");
                    Assert.AreEqual(actor, StreamedCharacter(entities, characters, previous, expected), "the fresh rig lost its active scene binding");
                    Assert.IsFalse(RigControl.IsCulled(entities, actor), $"rig {actor} was culled during playback");
                    var prior = playback;
                    var buffer = skinning.SkinMatrixBuffer;
                    if (!Playing(entities, actor, out playback) || buffer == null || !buffer.IsValid())
                    {
                        palettes.Clear();
                        continue;
                    }
                    timelineMoved |= playback.Tick != prior.Tick;
                    var moving = playback.AdvancesFrom(prior);
                    clipMoved |= moving;
                    var current = new Dictionary<Entity, Palette>();
                    using var found = skins.ToEntityArray(Allocator.Temp);
                    foreach (var entry in found)
                    {
                        if (!OwnsPalette(entities, found, actor, entry, buffer.count, out var offset, out var length)) continue;
                        var asset = entities.GetComponentData<Skin>(entry).Value;
                        if (!palettes.TryGetValue(entry, out var range) || !range.Matches(buffer, asset, offset, length) ||
                            !playback.SameClip(prior))
                        {
                            current.Add(entry, new Palette(buffer, asset, offset, length));
                            continue;
                        }
                        if (!moving)
                        {
                            current.Add(entry, range);
                            continue;
                        }
                        if (!range.TrySample(out var change)) continue;
                        current.Add(entry, range);
                        if (range.Samples < 2 || change < largest) continue;
                        largest = change;
                        skin = entry;
                        start = offset;
                        count = length;
                        samples = range.Samples;
                    }
                    palettes = current;
                }
                Assert.That(Time.time - startedAt, Is.GreaterThanOrEqualTo(1f), "the game clock stalled");
                Assert.IsTrue(timelineMoved, $"rig {actor} stayed at Timeline tick {playback.Tick}");
                Assert.IsTrue(clipMoved, $"rig {actor} did not advance its applied Timeline clip");
                Assert.GreaterOrEqual(samples, 2, "the same live palette needs two independently advancing Timeline and clip samples");
                Debug.Log($"Clip Switcher: rig {actor}, skin {skin}, palette [{start}, {start + count}), TL ticks {firstTick} to {playback.Tick}, {samples} moving samples, largest change over one game second {largest}");
                Assert.That(largest, Is.GreaterThan(1e-3f), "SA animates the mannequin's skin on the GPU");
            }
            finally
            {
                Time.timeScale = scale;
            }
        }
    }

    public sealed class MotionMatchingPlaybackTests
    {
        const string ScenePath = "Assets/Motion Matching Demo/Motion Matching Demo.unity";

        static IEnumerator LoadDemo()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
                Assert.Ignore("The Motion Matching Demo is not built here. ./s d builds it.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
        }

        static EntityQuery Characters(EntityManager entities) =>
            entities.CreateEntityQuery(ComponentType.ReadOnly<Rig>(), ComponentType.ReadOnly<ClipState>(),
                ComponentType.ReadOnly<StudioWalkClock>(), ComponentType.ReadOnly<MotionBlackboard>(), ComponentType.ReadOnly<MotionDatabaseRef>());

        static IEnumerator WaitForCharacter(EntityQuery characters)
        {
            var until = Time.realtimeSinceStartup + 30f;
            while (characters.IsEmptyIgnoreFilter && Time.realtimeSinceStartup < until)
                yield return null;
            Assert.That(characters.CalculateEntityCount(), Is.EqualTo(1), "the Motion Matching Demo SubScene streamed its mannequin");
        }

        [UnityTest]
        public IEnumerator TheMotionMatchingDemoPlaysEveryRequestedGait()
        {
            yield return LoadDemo();
            var entities = World.DefaultGameObjectInjectionWorld.EntityManager;
            using var characters = Characters(entities);
            yield return WaitForCharacter(characters);
            var rig = characters.GetSingletonEntity();
            var speeds = new[] { 0f, 1.4f, 3.2f, 5.5f };
            var expected = ClipsAtSpeeds(entities.GetComponentData<MotionDatabaseRef>(rig), speeds);
            var seen = new HashSet<int>();
            var oldTimeScale = Time.timeScale;
            Time.timeScale = 4f;
            try
            {
                var until = Time.realtimeSinceStartup + 30f;
                while (seen.Count < speeds.Length && Time.realtimeSinceStartup < until)
                {
                    yield return null;
                    var board = entities.GetComponentData<MotionBlackboard>(rig);
                    foreach (var state in entities.GetBuffer<ClipState>(rig, true))
                        if (!state.Clip.IsNone && state.Layer == 0 && state.Weight * state.Fade > 0.5f && state.Clip.Index == board.ActiveClipIndex)
                            for (var gait = 0; gait < speeds.Length; gait++)
                                if (Mathf.Approximately(board.DesiredSpeed, speeds[gait]) && board.ActiveClipIndex == expected[gait])
                                    seen.Add(gait);
                }
            }
            finally
            {
                Time.timeScale = oldTimeScale;
            }
            Assert.That(seen, Is.EquivalentTo(new[] { 0, 1, 2, 3 }), "the requested idle, walk, jog and sprint all reached locomotion playback");
        }

        static int[] ClipsAtSpeeds(MotionDatabaseRef database, float[] speeds)
        {
            Assert.IsTrue(database.Value.IsCreated, "the character baked a motion database");
            ref var features = ref database.Value.Value.Features;
            var indices = new int[speeds.Length];
            for (var gait = 0; gait < speeds.Length; gait++)
            {
                indices[gait] = -1;
                for (var frame = 0; frame < features.Length; frame++)
                    if (Mathf.Approximately(features[frame].PlanarVelocity.Y, speeds[gait]))
                    {
                        indices[gait] = features[frame].ClipIndex;
                        break;
                    }
                Assert.That(indices[gait], Is.GreaterThanOrEqualTo(0), "the database baked a candidate at " + speeds[gait] + " m/s");
            }
            Assert.That(indices.Distinct().Count(), Is.EqualTo(speeds.Length), "each walk step has a different candidate clip");
            return indices;
        }

        [UnityTest]
        public IEnumerator TheLayeredMannequinPublishesAnAnimatedSkinPalette()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !SystemInfo.supportsComputeShaders)
                Assert.Ignore("the mannequin palette test needs a graphics device with compute shaders");
            yield return LoadDemo();
            var world = World.DefaultGameObjectInjectionWorld;
            var entities = world.EntityManager;
            var skinning = world.GetExistingSystemManaged<SkinningSystem>();
            Assert.IsNotNull(skinning, "SA's skinning system runs in the default world");
            using var characters = Characters(entities);
            yield return WaitForCharacter(characters);
            var rig = characters.GetSingletonEntity();
            using var skins = entities.CreateEntityQuery(ComponentType.ReadOnly<Skin>(), ComponentType.ReadOnly<SkinBinding>());
            var until = Time.realtimeSinceStartup + 30f;
            Matrix4x4[] before = null;
            while (before == null && Time.realtimeSinceStartup < until)
            {
                before = ReadPalette(entities, skins, rig, skinning.SkinMatrixBuffer);
                yield return null;
            }
            Assert.IsNotNull(before, "SA populated a skin matrix range belonging to the layered mannequin");
            var largest = 0f;
            until = Time.realtimeSinceStartup + 10f;
            while (largest <= 1e-3f && Time.realtimeSinceStartup < until)
            {
                yield return null;
                var after = ReadPalette(entities, skins, rig, skinning.SkinMatrixBuffer);
                if (after != null && after.Length == before.Length)
                    largest = Mathf.Max(largest, ClipSwitcherTests.LargestChange(before, after));
            }
            Assert.That(largest, Is.GreaterThan(1e-3f), "the layered mannequin's GPU skin matrices change while its clips play");
        }

        static Matrix4x4[] ReadPalette(EntityManager entities, EntityQuery skins, Entity rig, GraphicsBuffer buffer)
        {
            if (buffer == null)
                return null;
            using var found = skins.ToEntityArray(Allocator.Temp);
            foreach (var entity in found)
            {
                if (!ClipSwitcherTests.OwnsPalette(entities, found, rig, entity, buffer.count, out var start, out var count))
                    continue;
                var matrices = new Matrix4x4[count];
                buffer.GetData(matrices, 0, start, count);
                return matrices;
            }
            return null;
        }
    }
}
#endif
