#if UNITY_EDITOR
using System.Collections;
using System.IO;
using NUnit.Framework;
using SA.IK;
using SA.Layers;
using Studio.MotionMatching;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Studio.AnimationLab.Tests
{
    public sealed class MotionPanelTests
    {
        [UnityTest]
        public IEnumerator HoldAGaitReleaseAndRecoverAnchorsAndWarpDuringPlayback()
        {
            const string scene = "Assets/Motion Matching Demo/Motion Matching Demo.unity";
            if (!File.Exists(scene)) Assert.Ignore("Set up Motion Matching before checking the walking controls.");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(scene, new LoadSceneParameters(LoadSceneMode.Single));
            var panel = Camera.main.GetComponent<StudioFootContacts>();
            if (panel == null) Assert.Ignore("Use Enable Motion Matching Foot Lock to upgrade the existing scene.");
            float deadline = Time.realtimeSinceStartup + 35;
            while (!panel.Active && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(panel.Active);
            var manager = World.DefaultGameObjectInjectionWorld.EntityManager;
            var actor = panel.Actor;
            var config = manager.GetComponentData<FootLockConfig>(actor);
            panel.AskFor(0);
            yield return new WaitForSeconds(.8f);
            Assert.IsTrue(panel.Manual);
            Assert.IsTrue(panel.Locked);
            var standing = manager.GetComponentData<MotionBlackboard>(actor).ActiveClipIndex;
            float Weight(int slot) => manager.GetBuffer<TwoBoneConstraint>(actor, true)[slot].Weight;
            Assert.Greater(Weight(config.LeftFootConstraintIndex), .9f);
            panel.ToggleLock();
            yield return new WaitForSeconds(.15f);
            Assert.IsFalse(panel.Locked);
            Assert.AreEqual(0, Weight(config.LeftFootConstraintIndex));
            Assert.AreEqual(0, Weight(config.RightFootConstraintIndex));
            panel.ToggleLock();
            yield return new WaitForSeconds(.3f);
            Assert.Greater(Weight(config.RightFootConstraintIndex), .9f);
            panel.AskFor(panel.Walk);
            yield return new WaitForSeconds(1.2f);
            Assert.AreEqual(panel.Walk, panel.Speed);
            Assert.AreNotEqual(standing, manager.GetComponentData<MotionBlackboard>(actor).ActiveClipIndex);
            LocalTransform Pose() => manager.GetComponentData<LocalTransform>(actor);
            var original = Pose();
            panel.SetDestination(1);
            yield return new WaitForSeconds(1.8f);
            var goal = manager.GetComponentData<MotionWarpTarget>(actor);
            Assert.That(math.distance(Pose().Position, original.Position), Is.GreaterThan(.25f));
            Assert.That(math.distance(Pose().Position, goal.TargetPosition), Is.LessThan(.025f));
            Assert.That(math.abs(math.dot(Pose().Rotation, goal.TargetRotation)), Is.GreaterThan(.995f));
            panel.SetDestination(0);
            yield return new WaitForSeconds(1.8f);
            Assert.That(math.distance(Pose().Position, original.Position), Is.LessThan(.025f));
            panel.AskFor(-1);
            yield return new WaitForSeconds(.2f);
            Assert.IsFalse(panel.Manual);
        }
    }
}
#endif
