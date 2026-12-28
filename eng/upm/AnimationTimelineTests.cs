using System.Linq;
using NUnit.Framework;
using SA.Inbetween.Clips;
using SA.Inbetween.Timeline.Editor;
using SA.Inbetween.Timeline.Gen;
using SA.Tl.Editor;
using Tl.Unity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

namespace Studio.TimelineSurface.Tests
{
    public sealed class AnimationTimelineTests : TimelineAssetTest
    {
        AnimationClip Motion(string name)
        {
            var motion = new AnimationClip { name = name, frameRate = 30 };
            motion.SetCurve("", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0, 0, 1, 1));
            AssetDatabase.CreateAsset(motion, folder + "/" + name + ".anim");
            return motion;
        }

        [Test]
        public void PlayClipDeliversTheSelectedAssetToTheCharacterRequestOnce()
        {
            var track = AddTrack("SA.Tl.PlayClip", "SA/Play Clip");
            var motion = Motion("Reach");
            var clip = track.CreateClip<TlClip>();
            clip.start = 0.25;
            clip.duration = 1;
            using (var inspector = new SerializedObject(clip.asset))
            {
                inspector.FindProperty("Data.Clip").boxedValue = AnimationClipRefs.Of(motion);
                inspector.FindProperty("Data.BlendSeconds").floatValue = AnimationClipRefs.FirstBlendSeconds;
                Assert.IsTrue(inspector.ApplyModifiedPropertiesWithoutUndo());
            }
            EditorUtility.SetDirty(track);
            var saved = Reopen();
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var actor = new GameObject("Performer");
                SceneManager.MoveGameObjectToScene(actor, scene);
                var director = actor.AddComponent<PlayableDirector>();
                director.playOnAwake = true;
                director.playableAsset = saved;
                Assert.AreEqual(0, Sample<SA.Tl.TimelineClip>(actor, 0.1).Requests);
                var playing = Sample<SA.Tl.TimelineClip>(actor, 0.75);
                Assert.AreEqual(1, playing.Requests);
                Assert.AreEqual(motion, AnimationClipRefs.ClipOf(playing.Clip));
                Assert.AreEqual(AnimationClipRefs.FirstBlendSeconds, playing.BlendSeconds);
                Assert.AreEqual(0, Sample<SA.Tl.TimelineClip>(actor, 0.1).Requests);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void NativeGenerationTracksKeepTheirSourcesAndCharacterInTheBridgePlan()
        {
            var steps = timeline.CreateTrack<GenTrack>(null, "Steps");
            var bake = timeline.CreateTrack<GenTrack>(null, "Bake");
            var chain = timeline.CreateTrack<ChainTrack>(null, "Chain");
            chain.Chain.AutoBake = false;
            EditorUtility.SetDirty(chain);
            var first = Motion("Approach");
            var last = Motion("Wait");
            PlaceSource(steps, first, 0);
            var generate = steps.CreateClip<GenerateClip>();
            generate.start = 1;
            generate.duration = 1;
            PlaceSource(steps, last, 2);
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var actor = new GameObject("Performer");
                SceneManager.MoveGameObjectToScene(actor, scene);
                actor.AddComponent<Animator>();
                var character = PrefabUtility.SaveAsPrefabAsset(actor, folder + "/Performer.prefab");
                var retarget = bake.CreateClip<RetargetClip>();
                retarget.start = 0;
                retarget.duration = 3;
                ((RetargetClip)retarget.asset).Payload.Character = character;
                EditorUtility.SetDirty(retarget.asset);
                EditorUtility.SetDirty(steps);
                EditorUtility.SetDirty(bake);
                var saved = Reopen();
                Assert.IsFalse(saved.GetOutputTracks().OfType<ChainTrack>().Single().Chain.AutoBake);
                var plan = GenPlanner.Plan(saved, null);
                Assert.IsTrue(plan.Ready, string.Join("\n", plan.Faults.Select(fault => fault.Message)));
                var job = plan.Jobs.Single();
                Assert.AreEqual(first, job.StartSource.Payload.Motion);
                Assert.AreEqual(last, job.GoalSource.Payload.Motion);
                Assert.AreEqual(character, job.Character);
                Assert.AreEqual(1, job.MoveSeconds);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static void PlaceSource(GenTrack track, AnimationClip motion, double start)
        {
            var clip = track.CreateClip<SourceClip>();
            clip.start = start;
            clip.duration = motion.length;
            var source = (SourceClip)clip.asset;
            source.Payload = new SourcePayload { Kind = SourceKind.UnityClip, Motion = motion };
            EditorUtility.SetDirty(source);
        }

        [Test]
        public void NativeGenerationStepsHaveEditableSettingsAndAPlanner()
        {
            var track = timeline.CreateTrack<GenTrack>();
            Step<StartPoseClip>(track, "Start Pose");
            Step<GoalPoseClip>(track, "Goal Pose");
            var label = Step<LabelClip>(track, "Label");
            label.Payload.Label = "Traversal";
            EditorUtility.SetDirty(label);
            Step<ExportClip>(track, "Export");
            EditorUtility.SetDirty(track);
            var clips = Reopen().GetOutputTracks().Single().GetClips().Select(clip => clip.asset).ToArray();
            CollectionAssert.AreEquivalent(new[] { typeof(StartPoseClip), typeof(GoalPoseClip), typeof(LabelClip), typeof(ExportClip) },
                clips.Select(asset => asset.GetType()));
            Assert.AreEqual("Traversal", clips.OfType<LabelClip>().Single().Payload.Label);
        }

        static T Step<T>(GenTrack track, string name) where T : GenClip
        {
            Assert.IsTrue(GenPlanner.Steps.ContainsKey(typeof(T)), name);
            var clip = track.CreateClip<T>();
            Assert.AreEqual(name, clip.displayName);
            using var inspector = new SerializedObject(clip.asset);
            Assert.IsNotNull(inspector.FindProperty("Payload"));
            return (T)clip.asset;
        }
    }
}
