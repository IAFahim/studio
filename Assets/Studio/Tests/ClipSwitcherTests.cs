#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SA;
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

        static float LargestChange(Matrix4x4[] before, Matrix4x4[] after)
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
}
#endif
