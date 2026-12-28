using System.Linq;
using NUnit.Framework;
using SA.Inbetween.Clips;
using SA.Inbetween.Timeline.Editor;
using SA.Inbetween.Timeline.Gen;
using SA.Tl;
using SA.Tl.Editor;
using Tl.Unity;
using UnityEditor;
using UnityEditor.Animations;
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

        static (string Guid, long LocalId, EntityId NativeId) Identity(Object asset)
        {
            Assert.IsTrue(asset != null && EditorUtility.IsPersistent(asset), "Expected a persistent asset.");
            Assert.IsTrue(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long localId), asset.name);
            Assert.IsNotEmpty(guid);
            Assert.AreNotEqual(0L, localId);
            return (guid, localId, asset.GetEntityId());
        }

        static string Channels(Color color) => $"({color.r:R}, {color.g:R}, {color.b:R}, {color.a:R})";

        [TestCase("SA.Tl.PlayClip", "SA/Play Clip", 2f, 6f)]
        [TestCase("SA.Tl.ScrubClip", "SA/Scrub Clip", 6f, 2f)]
        public void SharedMenuDrivesTheBoundAnimatorAndItsVisibleWindowAfterReopening(string operation, string menu, float early, float late)
        {
            var motion = new AnimationClip { name = "Wave" };
            motion.SetCurve("Joint", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0, 0, 1, 8));
            AssetDatabase.CreateAsset(motion, folder + "/Wave.anim");
            var key = AnimationClipRefs.Of(motion);
            Assert.IsTrue(key.IsSet);
            var action = AddTrack(operation, menu);
            var move = action.CreateClip<TlClip>();
            move.start = 0;
            move.duration = 61d / 60;
            var clip = (TlClip)move.asset;
            using (var inspector = new SerializedObject(clip))
            {
                inspector.FindProperty("Data.Clip").boxedValue = key;
                if (operation == "SA.Tl.ScrubClip")
                {
                    inspector.FindProperty("Data.StartPhase").floatValue = 1;
                    inspector.FindProperty("Data.EndPhase").floatValue = 0;
                    inspector.FindProperty("Data.Weight").floatValue = 1;
                }
                Assert.IsTrue(inspector.ApplyModifiedPropertiesWithoutUndo());
            }
            var visible = AddTrack("Tl.Unity.Visible", "Object/Visible");
            var window = visible.CreateClip<TlClip>();
            window.start = 0.5;
            window.duration = 0.5;
            EditorUtility.SetDirty(clip);
            EditorUtility.SetDirty(action);
            EditorUtility.SetDirty(visible);
            var saved = Reopen();
            var tracks = saved.GetOutputTracks().OfType<TlTrack>().ToArray();
            Assert.AreEqual(2, tracks.Length);
            var exported = ExportData(saved)["tracks"][0]["clips"][0]["data"]["Clip"];
            Assert.AreEqual(key.LocalId, exported["LocalId"].GetValue<long>());
            Assert.AreEqual(key.AssetX, exported["AssetX"].GetValue<uint>());
            var controller = AnimatorController.CreateAnimatorControllerAtPath(folder + "/Performer.controller");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            Assert.IsNotNull(shader);
            var costume = new Material(shader);
            var dye = new Color(0.25f, 0.5f, 0.75f, 1f);
            costume.SetColor("_BaseColor", dye);
            costume.SetFloat("_Smoothness", 0.625f);
            var appliedDye = costume.GetColor("_BaseColor");
            AssetDatabase.CreateAsset(costume, folder + "/Costume.mat");
            var material = AssetDatabase.LoadAssetAtPath<Material>(folder + "/Costume.mat");
            Assert.IsTrue(material == costume);
            var savedDye = material.GetColor("_BaseColor");
            Assert.IsTrue(dye == appliedDye, $"{operation} authored {Channels(dye)}, applied {Channels(appliedDye)}");
            Assert.IsTrue(dye == savedDye, $"{operation} authored {Channels(dye)}, saved {Channels(savedDye)}");
            Assert.AreEqual(dye.a, savedDye.a, operation);
            TestContext.Out.WriteLine($"{operation}: authored {Channels(dye)}, applied {Channels(appliedDye)}, saved {Channels(savedDye)}");
            var materialKey = Identity(material);
            var controllerKey = Identity(controller);
            var shaderId = shader.GetEntityId();
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var stage = new GameObject("Stage");
                SceneManager.MoveGameObjectToScene(stage, scene);
                var player = stage.AddComponent<PlayableDirector>();
                player.playOnAwake = false;
                player.playableAsset = saved;
                var first = Actor("Lead", -3);
                var other = Actor("Stand-in", -7);
                Bind(first);
                Bind(first);
                var receiver = first.GetComponents<TlBinding>().Single();
                Assert.AreEqual(operation == "SA.Tl.PlayClip" ? typeof(AnimatorPlayClip) : typeof(AnimatorScrubClip), receiver.GetType());
                var host = stage.GetComponent<TlDirector>();
                Assert.IsNotNull(host);
                host.Seek(0.75);
                Check(first, late, false);
                Check(other, -7, false);
                host.Seek(0.25);
                Check(first, early, true);
                host.Stop();
                Check(first, -3, false);
                Bind(other);
                host.Play();
                host.Pause();
                host.Seek(0.25);
                Check(other, early, true);
                Check(first, -3, false);
                host.enabled = false;
                Check(other, -7, false);
                host.enabled = true;
                host.Seek(0.75);
                Check(other, late, false);
                host.Stop();
                Object.DestroyImmediate(other.GetComponent<TlBinding>());
                Check(other, -7, false);
                Check(first, -3, false);

                GameObject Actor(string name, float home)
                {
                    var actor = new GameObject(name, typeof(Animator));
                    SceneManager.MoveGameObjectToScene(actor, scene);
                    actor.GetComponent<Animator>().runtimeAnimatorController = controller;
                    var joint = new GameObject("Joint", typeof(MeshRenderer));
                    SceneManager.MoveGameObjectToScene(joint, scene);
                    joint.transform.SetParent(actor.transform, false);
                    joint.transform.localPosition = Vector3.right * home;
                    joint.GetComponent<MeshRenderer>().sharedMaterial = material;
                    Assert.AreEqual(materialKey, Identity(joint.GetComponent<MeshRenderer>().sharedMaterial), name);
                    return actor;
                }

                void Bind(GameObject actor)
                {
                    foreach (var track in tracks)
                        player.SetGenericBinding(track, actor);
                    Assert.AreEqual(1, AnimatorTrackSetup.Import(player, saved));
                }

                void Check(GameObject actor, float pose, bool hidden)
                {
                    var joint = actor.transform.GetChild(0);
                    Assert.AreEqual(pose, joint.localPosition.x, 0.001f, actor.name);
                    Assert.AreEqual(hidden, joint.GetComponent<MeshRenderer>().forceRenderingOff, actor.name);
                    var renderer = joint.GetComponent<MeshRenderer>();
                    var layers = renderer.sharedMaterials;
                    Assert.AreEqual(1, layers.Length, actor.name);
                    var worn = renderer.sharedMaterial;
                    var playing = actor.GetComponent<Animator>().runtimeAnimatorController;
                    var context = $"{operation} on {actor.name} at {pose}, hidden={hidden}";
                    Assert.AreEqual(materialKey, Identity(worn), context);
                    Assert.AreEqual(materialKey, Identity(layers[0]), context);
                    Assert.IsTrue(worn == material && worn == costume, context);
                    Assert.AreEqual(shaderId, worn.shader.GetEntityId(), context);
                    var tint = worn.GetColor("_BaseColor");
                    Assert.AreEqual(savedDye, tint, $"{context}: saved {Channels(savedDye)}, worn {Channels(tint)}");
                    Assert.AreEqual(0.625f, worn.GetFloat("_Smoothness"), context);
                    Assert.AreEqual(controllerKey, Identity(playing), context);
                    Assert.IsTrue(playing == controller, context);
                    TestContext.Out.WriteLine($"{context}: costume {materialKey}, same wrapper={ReferenceEquals(costume, worn)}");
                    Assert.IsTrue(actor.activeSelf);
                    Assert.IsNull(host.BindingError);
                }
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
