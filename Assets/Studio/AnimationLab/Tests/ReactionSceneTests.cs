#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SA.Reactions;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Studio.AnimationLab.Tests
{
    public sealed class ReactionSceneTests
    {
        const string Stage = "Assets/Samples/Studio Animation/Showcase.unity";

        [UnityTest]
        public IEnumerator ReturnToAnimationAfterHitsAndOpenReactionsAgain()
        {
            var scene = AssetDatabase.FindAssets("ReactionsDemoUAL t:Scene", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(path => path.EndsWith("/ReactionsDemoUAL.unity"));
            if (!File.Exists(scene) || !File.Exists(Stage)) Assert.Ignore("Set up both Studio animation demos before testing their transitions.");
            yield return OpenStage();
            var world = World.DefaultGameObjectInjectionWorld;
            var group = world.GetExistingSystemManaged<FixedStepSimulationSystemGroup>();
            var manager = world.EntityManager;
            var frameRate = Application.targetFrameRate;
            var sync = QualitySettings.vSyncCount;
            var timestep = group.Timestep;
            using var settings = manager.CreateEntityQuery(ComponentType.ReadOnly<PhysicsStep>());
            using var colliders = manager.CreateEntityQuery(ComponentType.ReadOnly<RagdollRefitTag>());
            using var ragdolls = manager.CreateEntityQuery(ComponentType.ReadOnly<Ragdoll>());
            var original = settings.CalculateEntityCount();
            var originalColliders = colliders.CalculateEntityCount();
            var previous = original == 1 ? settings.GetSingleton<PhysicsStep>() : PhysicsStep.Default;
            for (int visit = 0; visit < 2; visit++)
            {
                var value = previous;
                if (visit == 1 && original == 0)
                {
                    value.SolverIterationCount = 3;
                    manager.CreateSingleton(value);
                }
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scene, new LoadSceneParameters(LoadSceneMode.Single));
                var controller = SceneManager.GetActiveScene().GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>())
                    .Single(component => component && component.GetType().FullName == "ReactionsDemo");
                var type = controller.GetType();
                type.GetField("WriteTelemetry").SetValue(controller, false);
                type.GetField("Scripted").SetValue(controller, false);
                var hit = type.GetMethod("ApplyHit", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(hit, "The Reactions sample needs its touch controls. Update the imported sample.");
                var deadline = Time.realtimeSinceStartup + 40;
                while ((ragdolls.IsEmpty || ragdolls.GetSingleton<Ragdoll>().Spawned != 1) && Time.realtimeSinceStartup < deadline)
                    yield return null;
                yield return null;
                Assert.AreEqual(1, ragdolls.GetSingleton<Ragdoll>().Spawned);
                Assert.AreEqual(1, settings.CalculateEntityCount());
                Assert.Greater(colliders.CalculateEntityCount(), originalColliders);
                var rig = ragdolls.GetSingletonEntity();
                var impulses = new[] { 150f, 240f, 160f, 330f };
                for (int i = 0; i < impulses.Length; i++)
                {
                    hit.Invoke(controller, new object[] { i });
                    var pending = manager.GetBuffer<RagdollHit>(rig, true);
                    Assert.AreEqual(1, pending.Length);
                    Assert.AreEqual(impulses[i], math.length(pending[0].Impulse), .01f);
                    yield return new WaitForSeconds(.1f);
                    Assert.IsEmpty(manager.GetBuffer<RagdollHit>(rig, true).AsNativeArray().ToArray());
                }
                yield return OpenStage();
                Assert.AreEqual(math.max(visit, original), settings.CalculateEntityCount());
                Assert.IsTrue(ragdolls.IsEmpty);
                Assert.AreEqual(originalColliders, colliders.CalculateEntityCount());
                Assert.AreEqual(frameRate, Application.targetFrameRate);
                Assert.AreEqual(sync, QualitySettings.vSyncCount);
                Assert.AreEqual(timestep, group.Timestep);
                if (!settings.IsEmpty)
                {
                    Assert.AreEqual(value, settings.GetSingleton<PhysicsStep>());
                    if (original == 0) manager.DestroyEntity(settings.GetSingletonEntity());
                }
            }
        }

        static IEnumerator OpenStage()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Stage, new LoadSceneParameters(LoadSceneMode.Single));
            var stage = SceneManager.GetActiveScene().GetRootGameObjects()
                .Select(root => root.GetComponent<AnimationStage>()).Single(component => component != null);
            var deadline = Time.realtimeSinceStartup + 40;
            while (!stage.Ready && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(stage.Ready);
            yield return new WaitForSeconds(.25f);
        }
    }
}
#endif
