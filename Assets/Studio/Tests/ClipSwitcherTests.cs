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
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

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

        internal static float LargestChange(Matrix4x4[] before, Matrix4x4[] after)
        {
            var largest = 0f;
            for (var m = 0; m < Mathf.Min(before.Length, after.Length); m++)
                for (var i = 0; i < 16; i++)
                    largest = Mathf.Max(largest, Mathf.Abs(before[m][i] - after[m][i]));
            return largest;
        }

        // SkinMatrixBuffer is shared. Never read the sentinel at zero or a neighbour's palette.
        static T[] ReadBoundRange<T>(bool isOwner, uint first, int length, int capacity,
            System.Action<T[], int, int, int> read)
        {
            if (!isOwner || first == 0 || length < 2 || (long)first + length > capacity)
                return null;
            var rows = new T[length];
            read(rows, 0, (int)first, length);
            return rows;
        }

        [Test]
        public void MovingAnotherRigDoesNotMoveTheSelectedSkin()
        {
            var rows = new Matrix4x4[8];
            Matrix4x4[] Read(bool owner, uint first, int count) => ReadBoundRange<Matrix4x4>(
                owner, first, count, rows.Length, (dst, d, s, n) => System.Array.Copy(rows, s, dst, d, n));
            var before = Read(true, 3, 2);
            rows[2] = rows[5] = Matrix4x4.identity;
            Assert.That(LargestChange(before, Read(true, 3, 2)), Is.Zero);
            rows[4] = Matrix4x4.identity;
            Assert.That(LargestChange(before, Read(true, 3, 2)), Is.GreaterThan(1e-3f));
            Assert.IsNull(Read(false, 3, 2));
            Assert.IsNull(Read(true, 0, 2));
            Assert.IsNull(Read(true, 7, 2));
            Assert.IsNull(Read(true, uint.MaxValue, 2));
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        static bool HasFinitePose(Matrix4x4[] rows)
        {
            foreach (var row in rows)
            {
                var any = false;
                for (var i = 0; i < 16; i++)
                {
                    var value = row[i];
                    if (!Finite(value)) return false;
                    any |= value != 0f;
                }
                if (!any) return false;
            }
            return rows.Length > 0;
        }

        readonly struct PlaybackSample
        {
            public readonly ushort Clip;
            public readonly uint Request;
            public readonly uint Restart;
            public readonly Wrap WrapMode;
            public readonly float Phase;

            public PlaybackSample(ushort clip, uint request, uint restart, Wrap wrap, float phase)
            {
                Clip = clip;
                Request = request;
                Restart = restart;
                WrapMode = wrap;
                Phase = phase;
            }

            public bool SamePlayback(PlaybackSample previous) =>
                Clip == previous.Clip && Request == previous.Request &&
                Restart == previous.Restart && WrapMode == previous.WrapMode;

            public bool AdvancesFrom(PlaybackSample previous)
            {
                if (!SamePlayback(previous) || !Finite(Phase) || !Finite(previous.Phase) ||
                    Phase < 0f || Phase > 1f || previous.Phase < 0f || previous.Phase > 1f)
                    return false;
                var delta = Phase - previous.Phase;
                // TimelineClipSystem uses only Clamp and Loop with positive speed.
                if (WrapMode == Wrap.Loop && delta < 0f) delta += 1f;
                if (WrapMode != Wrap.Loop && WrapMode != Wrap.Clamp) return false;
                return delta > 1e-4f;
            }
        }

        readonly struct PaletteSample<TAsset>
        {
            public readonly object Buffer;
            public readonly TAsset Asset;
            public readonly uint First;
            public readonly Matrix4x4[] Rows;
            public readonly PlaybackSample Playback;

            public PaletteSample(object buffer, TAsset asset, uint first, Matrix4x4[] rows, PlaybackSample playback)
            {
                Buffer = buffer;
                Asset = asset;
                First = first;
                Rows = rows;
                Playback = playback;
            }

            public bool SameBinding(PaletteSample<TAsset> previous) =>
                object.ReferenceEquals(Buffer, previous.Buffer) &&
                EqualityComparer<TAsset>.Default.Equals(Asset, previous.Asset) &&
                First == previous.First && Rows.Length == previous.Rows.Length &&
                Playback.SamePlayback(previous.Playback);
        }

        readonly struct PaletteHistory<TAsset>
        {
            public readonly PaletteSample<TAsset> Baseline;
            readonly bool warm;

            PaletteHistory(PaletteSample<TAsset> baseline, bool warm)
            {
                Baseline = baseline;
                this.warm = warm;
            }

            public static PaletteHistory<TAsset> Observe(PaletteSample<TAsset> sample,
                PaletteHistory<TAsset>? previous, out bool compare)
            {
                compare = false;
                if (!previous.HasValue || !sample.SameBinding(previous.Value.Baseline))
                    return new PaletteHistory<TAsset>(sample, false);
                // Wait one additional completed presentation frame for a newly bound range.
                // GetData synchronizes submitted GPU work, but cannot prove a future dispatch.
                var history = previous.Value;
                if (!history.warm) return new PaletteHistory<TAsset>(sample, true);
                compare = sample.Playback.AdvancesFrom(history.Baseline.Playback);
                return history;
            }
        }

        static bool BoundPhase(EntityManager manager, Entity actor, out PlaybackSample sample)
        {
            sample = default;
            var timeline = manager.GetComponentData<TimelineClip>(actor);
            if (!timeline.Clip.IsSet || timeline.Requests != timeline.Played || timeline.AppliedRestarts == 0)
                return false;
            if (manager.HasComponent<TimelineScrubState>(actor))
            {
                var scrub = manager.GetComponentData<TimelineScrubState>(actor);
                if (scrub.Active || scrub.Scrubbing) return false;
            }
            var id = TimelineClipSystem.Find(manager.GetBuffer<ClipSource>(actor, true),
                manager.GetBuffer<ClipAsset>(actor, true), timeline.Clip);
            if (id.IsNone || timeline.AppliedClipIndex != id.Index) return false;
            var states = manager.GetBuffer<ClipState>(actor, true);
            var index = Playback.Find(states, 0, id);
            if (index < 0) return false;
            var state = states[index];
            if (state.FadeRate < 0f || !(state.Speed > 0f) || !Finite(state.Speed) ||
                !(state.Weight * state.Fade > 0f) || !Finite(state.Phase) || state.Phase < 0f || state.Phase > 1f ||
                (state.Wrap != Wrap.Loop && state.Wrap != Wrap.Clamp))
                return false;
            sample = new PlaybackSample(id.Index, timeline.Requests, timeline.AppliedRestarts, state.Wrap, state.Phase);
            return true;
        }

        [Test]
        public void OnlyTheSameLiveBindingAndAppliedPlaybackCanProveMovement()
        {
            var prior = new PlaybackSample(3, 4, 5, Wrap.Loop, .98f);
            var wrapped = new PlaybackSample(3, 4, 5, Wrap.Loop, .02f);
            Assert.IsTrue(wrapped.AdvancesFrom(prior));
            Assert.IsFalse(prior.AdvancesFrom(prior));
            Assert.IsFalse(new PlaybackSample(4, 4, 5, Wrap.Loop, .02f).AdvancesFrom(prior));
            Assert.IsFalse(new PlaybackSample(3, 5, 5, Wrap.Loop, .02f).AdvancesFrom(prior));
            Assert.IsFalse(new PlaybackSample(3, 4, 6, Wrap.Loop, .02f).AdvancesFrom(prior));
            Assert.IsFalse(new PlaybackSample(3, 4, 5, Wrap.Clamp, .02f).AdvancesFrom(prior));
            Assert.IsFalse(new PlaybackSample(3, 4, 5, Wrap.Loop, float.NaN).AdvancesFrom(prior));
            var buffer = new object();
            var rows = new[] { Matrix4x4.identity, Matrix4x4.identity };
            var baseline = new PaletteSample<int>(buffer, 7, 10, rows, prior);
            Assert.IsTrue(new PaletteSample<int>(buffer, 7, 10, rows, wrapped).SameBinding(baseline));
            Assert.IsFalse(new PaletteSample<int>(new object(), 7, 10, rows, wrapped).SameBinding(baseline));
            Assert.IsFalse(new PaletteSample<int>(buffer, 8, 10, rows, wrapped).SameBinding(baseline));
            Assert.IsFalse(new PaletteSample<int>(buffer, 7, 11, rows, wrapped).SameBinding(baseline));
            Assert.IsFalse(new PaletteSample<int>(buffer, 7, 10, new Matrix4x4[3], wrapped).SameBinding(baseline));
            Assert.IsFalse(new PaletteSample<int>(buffer, 7, 10, rows,
                new PlaybackSample(3, 5, 5, Wrap.Loop, .02f)).SameBinding(baseline));
            Assert.IsTrue(HasFinitePose(rows));
            Assert.IsFalse(HasFinitePose(new[] { rows[0], default(Matrix4x4) }));
            var history = PaletteHistory<int>.Observe(baseline, null, out var compare);
            Assert.IsFalse(compare);
            var sample = new PaletteSample<int>(buffer, 7, 10, rows, wrapped);
            history = PaletteHistory<int>.Observe(sample, history, out compare);
            Assert.IsFalse(compare, "an initialized range needs a completed frame for its baseline");
            var next = new PlaybackSample(3, 4, 5, Wrap.Loop, .05f);
            var nextSample = new PaletteSample<int>(buffer, 7, 10, rows, next);
            history = PaletteHistory<int>.Observe(nextSample, history, out compare);
            Assert.IsTrue(compare);
            var moved = new PaletteSample<int>(new object(), 7, 10, rows, next);
            PaletteHistory<int>.Observe(moved, history, out compare);
            Assert.IsFalse(compare, "new GPU buffer requires rebaselining");
            PaletteHistory<int>.Observe(nextSample, null, out compare);
            Assert.IsFalse(compare, "reappearing after an unobserved binding requires rebaselining");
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
            // The sample assembly is optional in an unbuilt checkout. Its baker puts this tag on its actor.
            var marker = System.Type.GetType("SA.Tl.ClipSwitcher.ClipSwitcherTimeline, SA.Tl.ClipSwitcher");
            Assert.NotNull(marker, "the installed sample's actor marker is required");
            var markerType = ComponentType.ReadOnly(marker);
            var priorWorld = World.DefaultGameObjectInjectionWorld;
            var oldActors = new HashSet<Entity>();
            if (priorWorld != null && priorWorld.IsCreated)
            {
                using var priorActors = priorWorld.EntityManager.CreateEntityQuery(new EntityQueryDesc
                {
                    All = new[] { markerType },
                    Options = EntityQueryOptions.IncludeDisabledEntities
                });
                using var ids = priorActors.ToEntityArray(Allocator.Temp);
                foreach (var id in ids) oldActors.Add(id);
            }

            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scene, new LoadSceneParameters(LoadSceneMode.Single));
            var world = World.DefaultGameObjectInjectionWorld;
            var manager = world.EntityManager;
            var system = world.GetExistingSystemManaged<SkinningSystem>();
            Assert.NotNull(system, "SA's skinning system runs in the default world");
            using var actors = manager.CreateEntityQuery(markerType, ComponentType.ReadOnly<Rig>(),
                ComponentType.ReadOnly<TimelineClip>(), ComponentType.ReadOnly<ClipState>(),
                ComponentType.ReadOnly<ClipSource>(), ComponentType.ReadOnly<ClipAsset>());
            using var skins = manager.CreateEntityQuery(ComponentType.ReadOnly<Skin>(), ComponentType.ReadOnly<SkinBinding>());
            var actor = Entity.Null;
            var deadline = Time.realtimeSinceStartup + 60f;
            while (actor == Entity.Null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                using var found = actors.ToEntityArray(Allocator.Temp);
                foreach (var id in found)
                {
                    if (world == priorWorld && oldActors.Contains(id)) continue;
                    Assert.That(actor, Is.EqualTo(Entity.Null), "expected exactly one new Clip Switcher actor");
                    actor = id;
                }
            }
            Assert.That(actor, Is.Not.EqualTo(Entity.Null), "no newly streamed Clip Switcher actor");

            var scale = Time.timeScale;
            PlaybackSample? previous = null;
            var advanced = false;
            var largest = 0f;
            var winner = Entity.Null;
            uint winnerBase = 0;
            var winnerCount = 0;
            var winnerStart = default(PlaybackSample);
            var winnerEnd = default(PlaybackSample);
            // Only a range whose binding is observed continuously can retain its baseline.
            var baselines = new Dictionary<Entity, PaletteHistory<BlobAssetReference<SkinBlob>>>();
            Time.timeScale = GameSecondsPerRealSecond;
            try
            {
                deadline = Time.realtimeSinceStartup + 30f;
                while (largest <= 1e-3f && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    Assert.IsTrue(manager.Exists(actor), $"new Clip Switcher actor {actor} disappeared");
                    var buffer = system.SkinMatrixBuffer;
                    if (!BoundPhase(manager, actor, out var playback))
                    {
                        previous = null;
                        baselines.Clear();
                        continue;
                    }
                    if (previous.HasValue && playback.AdvancesFrom(previous.Value)) advanced = true;
                    previous = playback;
                    if (buffer == null)
                    {
                        baselines.Clear();
                        continue;
                    }

                    var current = new Dictionary<Entity, PaletteHistory<BlobAssetReference<SkinBlob>>>();
                    using var found = skins.ToEntityArray(Allocator.Temp);
                    foreach (var entity in found)
                    {
                        var skin = manager.GetComponentData<Skin>(entity);
                        if (skin.Rig != actor || !skin.Value.IsCreated) continue;
                        var first = manager.GetComponentData<SkinBinding>(entity).MatrixBase;
                        var rows = ReadBoundRange<Matrix4x4>(skin.Rig == actor, first, skin.Value.Value.Bones.Length,
                            buffer.count, (dst, d, s, n) => buffer.GetData(dst, d, s, n));
                        if (rows == null || !HasFinitePose(rows)) continue;
                        var sample = new PaletteSample<BlobAssetReference<SkinBlob>>(buffer, skin.Value, first, rows, playback);
                        var history = PaletteHistory<BlobAssetReference<SkinBlob>>.Observe(sample,
                            baselines.TryGetValue(entity, out var old) ? old : (PaletteHistory<BlobAssetReference<SkinBlob>>?)null,
                            out var compare);
                        current.Add(entity, history);
                        if (!compare) continue;
                        advanced = true;
                        var baseline = history.Baseline;
                        var change = LargestChange(baseline.Rows, rows);
                        if (!Finite(change) || change <= largest) continue;
                        largest = change;
                        winner = entity;
                        winnerBase = first;
                        winnerCount = rows.Length;
                        winnerStart = baseline.Playback;
                        winnerEnd = playback;
                    }
                    baselines = current;
                }
            }
            finally { Time.timeScale = scale; }
            Assert.IsTrue(advanced, $"new actor {actor} never advanced a bound clip");
            Assert.That(baselines.Count, Is.GreaterThan(0), $"actor {actor} advanced without a valid live skin range");
            Debug.Log($"Clip Switcher actor {actor}, clip {winnerEnd.Clip}, applied restart {winnerEnd.Restart}, " +
                $"phase {winnerStart.Phase} -> {winnerEnd.Phase}: skin {winner}, base {winnerBase}, " +
                $"count {winnerCount}; largest owned change {largest}");
            Assert.That(largest, Is.GreaterThan(1e-3f), "SA animates the newly loaded mannequin's own skin on the GPU");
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
                var skin = entities.GetComponentData<Skin>(entity);
                if (skin.Rig != rig || !skin.Value.IsCreated)
                    continue;
                var binding = entities.GetComponentData<SkinBinding>(entity);
                var count = skin.Value.Value.Bones.Length;
                if (count < 2 || binding.MatrixBase == 0 || binding.MatrixBase + (long)count > buffer.count)
                    continue;
                var matrices = new Matrix4x4[count];
                buffer.GetData(matrices, 0, (int)binding.MatrixBase, count);
                return matrices;
            }
            return null;
        }
    }
}
#endif
