#if UNITY_EDITOR
using System.Collections;
using System.IO;
using NUnit.Framework;
using SA;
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

        static Entity CreatePanelActor(EntityManager manager, float speed, float x)
        {
            var actor = manager.CreateEntity(typeof(StudioWalkClock), typeof(FootLockState), typeof(FootLockConfig),
                typeof(MotionBlackboard), typeof(LocalTransform), typeof(MotionWarpTarget));
            manager.SetComponentData(actor, new StudioWalkClock { Speed = speed });
            manager.SetComponentData(actor, FootLockConfig.Default);
            manager.SetComponentData(actor, new MotionBlackboard { ActiveClipIndex = 0, ActiveCandidateIndex = -1 });
            manager.SetComponentData(actor, LocalTransform.FromPosition(new float3(x, 0, 0)));
            manager.SetComponentEnabled<MotionWarpTarget>(actor, false);
            manager.AddBuffer<ClipAsset>(actor).Add(default);
            return actor;
        }

        static IEnumerator WaitForActor(StudioFootContacts panel, Entity actor)
        {
            float deadline = Time.realtimeSinceStartup + 5;
            while ((!panel.Active || panel.Actor != actor) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.IsTrue(panel.Active);
            Assert.AreEqual(actor, panel.Actor);
        }

        static string ActionFailure(System.Action action)
        {
            try { action(); return string.Empty; }
            catch (System.Exception exception) { return exception.GetType().Name + "; "; }
        }

        [UnityTest]
        public IEnumerator CachedPanelControlsIgnoreAmbiguousAndRetiredActorsUntilRebound()
        {
            var defaultWorld = World.DefaultGameObjectInjectionWorld;
            bool defaultWasCreated = defaultWorld != null && defaultWorld.IsCreated;
            var world = new World("Foot Contacts ownership");
            var manager = world.EntityManager;
            var owner = new GameObject("Foot Contacts");
            try
            {
                var panel = owner.AddComponent<StudioFootContacts>();
                panel.Bind(world);
                var first = CreatePanelActor(manager, .75f, 1);
                yield return WaitForActor(panel, first);
                panel.AskFor(panel.Walk);
                panel.ToggleLock();
                panel.SetDestination(1);
                var before = manager.GetComponentData<StudioWalkClock>(first);
                var warp = manager.GetComponentData<MotionWarpTarget>(first);
                Assert.AreEqual(panel.Walk, before.Speed);
                Assert.IsTrue(before.Manual);
                Assert.AreEqual(0, manager.GetComponentData<FootLockConfig>(first).Enabled);
                Assert.IsTrue(manager.IsComponentEnabled<MotionWarpTarget>(first));
                Assert.AreEqual(1 + panel.Distance, warp.TargetPosition.x, .0001f);

                var neighbor = CreatePanelActor(manager, 2, 9);
                panel.AskFor(panel.Sprint);
                panel.ToggleLock();
                panel.SetDestination(-1);
                bool ambiguousUnchanged = before.Speed == manager.GetComponentData<StudioWalkClock>(first).Speed &&
                    manager.GetComponentData<FootLockConfig>(first).Enabled == 0 &&
                    warp.TargetPosition.Equals(manager.GetComponentData<MotionWarpTarget>(first).TargetPosition);
                Assert.AreEqual(2, manager.GetComponentData<StudioWalkClock>(neighbor).Speed);
                Assert.AreEqual(1, manager.GetComponentData<FootLockConfig>(neighbor).Enabled);
                Assert.IsFalse(manager.IsComponentEnabled<MotionWarpTarget>(neighbor));

                manager.DestroyEntity(first);
                string retiredFailures = ActionFailure(() => panel.AskFor(panel.Jog)) +
                    ActionFailure(() => panel.ToggleLock()) + ActionFailure(() => panel.SetDestination(1));
                Assert.AreEqual(2, manager.GetComponentData<StudioWalkClock>(neighbor).Speed);
                Assert.AreEqual(1, manager.GetComponentData<FootLockConfig>(neighbor).Enabled);
                Assert.IsFalse(manager.IsComponentEnabled<MotionWarpTarget>(neighbor));

                yield return WaitForActor(panel, neighbor);
                panel.AskFor(panel.Jog);
                panel.ToggleLock();
                panel.SetDestination(-1);
                Assert.AreEqual(panel.Jog, manager.GetComponentData<StudioWalkClock>(neighbor).Speed);
                Assert.AreEqual(0, manager.GetComponentData<FootLockConfig>(neighbor).Enabled);
                Assert.AreEqual(9 - panel.Distance,
                    manager.GetComponentData<MotionWarpTarget>(neighbor).TargetPosition.x, .0001f);

                manager.RemoveComponent<FootLockConfig>(neighbor);
                var beforeWarp = manager.GetComponentData<MotionWarpTarget>(neighbor).TargetPosition;
                string requiredFailures = ActionFailure(() => panel.AskFor(panel.Sprint)) +
                    ActionFailure(() => panel.ToggleLock()) + ActionFailure(() => panel.SetDestination(1));
                bool requiredUnchanged = manager.GetComponentData<StudioWalkClock>(neighbor).Speed == panel.Jog;
                bool requiredWarpUnchanged = beforeWarp.Equals(manager.GetComponentData<MotionWarpTarget>(neighbor).TargetPosition);

                world.Dispose();
                string disposedFailures = ActionFailure(() => panel.AskFor(panel.Walk)) +
                    ActionFailure(() => panel.ToggleLock()) + ActionFailure(() => panel.SetDestination(0));
                Assert.AreSame(defaultWorld, World.DefaultGameObjectInjectionWorld);
                Assert.IsTrue(!defaultWasCreated || defaultWorld.IsCreated);
                Assert.IsTrue(ambiguousUnchanged && retiredFailures.Length == 0 &&
                    requiredFailures.Length == 0 && requiredUnchanged && requiredWarpUnchanged &&
                    disposedFailures.Length == 0,
                    $"Ambiguous actor unchanged: {ambiguousUnchanged}; retired errors: {retiredFailures}; " +
                    $"missing required errors: {requiredFailures}; surviving speed unchanged: {requiredUnchanged}; " +
                    $"surviving warp unchanged: {requiredWarpUnchanged}; disposed world errors: {disposedFailures}.");
            }
            finally
            {
                Object.DestroyImmediate(owner);
                if (world.IsCreated) world.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator CachedWarpControlIgnoresAnOptionalComponentOrBufferThatDisappears()
        {
            using var world = new World("Foot Contacts optional targets");
            var manager = world.EntityManager;
            var owner = new GameObject("Foot Contacts");
            try
            {
                var panel = owner.AddComponent<StudioFootContacts>();
                panel.Bind(world);
                var actor = CreatePanelActor(manager, .75f, 3);
                yield return WaitForActor(panel, actor);

                manager.RemoveComponent<MotionWarpTarget>(actor);
                string missingWarpFailure = ActionFailure(() => panel.SetDestination(1));
                manager.AddComponentData(actor, default(MotionWarpTarget));
                manager.SetComponentEnabled<MotionWarpTarget>(actor, false);
                manager.RemoveComponent<ClipAsset>(actor);
                string missingClipFailure = ActionFailure(() => panel.SetDestination(1));
                Assert.IsFalse(manager.IsComponentEnabled<MotionWarpTarget>(actor));

                manager.AddBuffer<ClipAsset>(actor).Add(default);
                panel.SetDestination(1);
                Assert.IsTrue(manager.IsComponentEnabled<MotionWarpTarget>(actor));
                var beforeWarp = manager.GetComponentData<MotionWarpTarget>(actor);
                Assert.AreEqual(3 + panel.Distance, beforeWarp.TargetPosition.x, .0001f);
                Assert.AreEqual(0, beforeWarp.WatchClip.Index);

                manager.GetBuffer<ClipAsset>(actor).Add(default);
                var board = manager.GetComponentData<MotionBlackboard>(actor);
                board.ActiveClipIndex = 1;
                manager.SetComponentData(actor, board);
                float deadline = Time.realtimeSinceStartup + 5;
                while (manager.GetComponentData<MotionWarpTarget>(actor).WatchClip.Index != 1 &&
                    Time.realtimeSinceStartup < deadline) yield return null;
                var afterWarp = manager.GetComponentData<MotionWarpTarget>(actor);
                Assert.AreEqual(1, afterWarp.WatchClip.Index);
                Assert.AreEqual(beforeWarp.TargetPosition, afterWarp.TargetPosition);
                Assert.AreEqual(beforeWarp.TargetRotation, afterWarp.TargetRotation);
                Assert.IsTrue(manager.IsComponentEnabled<MotionWarpTarget>(actor));
                panel.AskFor(panel.Walk);
                Assert.AreEqual(panel.Walk, manager.GetComponentData<StudioWalkClock>(actor).Speed);
                Assert.IsEmpty(missingWarpFailure + missingClipFailure,
                    $"Missing warp errors: {missingWarpFailure}; missing clip errors: {missingClipFailure}.");
            }
            finally { Object.DestroyImmediate(owner); }
        }
    }
}
#endif
