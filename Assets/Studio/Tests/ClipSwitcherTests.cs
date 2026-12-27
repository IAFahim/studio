#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SA;
using SA.Layers;
using Studio.MotionMatching;
using Unity.Collections;
using Unity.Entities;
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

        internal static float LargestChange(Matrix4x4[] before, Matrix4x4[] after)
        {
            var largest = 0f;
            for (var m = 0; m < Mathf.Min(before.Length, after.Length); m++)
                for (var i = 0; i < 16; i++)
                    largest = Mathf.Max(largest, Mathf.Abs(before[m][i] - after[m][i]));
            return largest;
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
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scene, new LoadSceneParameters(LoadSceneMode.Single));
            var world = World.DefaultGameObjectInjectionWorld;
            var skinning = world.GetExistingSystemManaged<SkinningSystem>();
            Assert.IsNotNull(skinning, "SA's skinning system runs in the default world");
            using var characters = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Rig>(), ComponentType.ReadOnly<ClipState>());
            var loadDeadline = Time.realtimeSinceStartup + 60f;
            while ((characters.IsEmpty || skinning.SkinMatrixBuffer == null || skinning.SkinMatrixBuffer.count < 2) && Time.realtimeSinceStartup < loadDeadline)
                yield return null;
            Assert.IsFalse(characters.IsEmpty, "the mannequin streamed in from its SubScene");
            Assert.IsNotNull(skinning.SkinMatrixBuffer, "SA made its skin matrix buffer");
            var before = new Matrix4x4[skinning.SkinMatrixBuffer.count];
            skinning.SkinMatrixBuffer.GetData(before);
            Time.timeScale = GameSecondsPerRealSecond;
            try
            {
                var moveDeadline = Time.realtimeSinceStartup + 30f;
                var startedAt = Time.time;
                while (Time.time < startedAt + 1f && Time.realtimeSinceStartup < moveDeadline)
                    yield return null;
            }
            finally
            {
                Time.timeScale = 1f;
            }
            var after = new Matrix4x4[skinning.SkinMatrixBuffer.count];
            skinning.SkinMatrixBuffer.GetData(after);
            var largest = LargestChange(before, after);
            Debug.Log("Clip Switcher: " + after.Length + " skin matrices, largest change over one game second " + largest);
            Assert.That(largest, Is.GreaterThan(1e-3f), "SA animates the mannequin's skin on the GPU");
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
