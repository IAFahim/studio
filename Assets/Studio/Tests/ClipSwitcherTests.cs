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
    }
}
#endif
