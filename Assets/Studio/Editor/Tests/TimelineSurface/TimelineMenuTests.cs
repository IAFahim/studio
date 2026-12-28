using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using NUnit.Framework;
using Tl.Unity;
using Tl.Unity.Editor;
using Unity.Collections;
using Unity.Core;
using Unity.Entities;
using Unity.Transforms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

namespace Studio.TimelineSurface.Tests
{
    public abstract class TimelineAssetTest
    {
        protected string folder;
        protected TimelineAsset timeline;

        [SetUp]
        public void CreateTemporaryTimeline()
        {
            var guid = AssetDatabase.CreateFolder("Assets", "TimelineSurface" + Guid.NewGuid().ToString("N"));
            folder = AssetDatabase.GUIDToAssetPath(guid);
            Assert.IsTrue(AssetDatabase.IsValidFolder(folder));
            timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            AssetDatabase.CreateAsset(timeline, folder + "/Source.playable");
            Undo.IncrementCurrentGroup();
        }

        [TearDown]
        public void DeleteTemporaryTimeline()
        {
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
            if (timeline != null && !AssetDatabase.Contains(timeline))
                UnityEngine.Object.DestroyImmediate(timeline);
            if (!string.IsNullOrEmpty(folder))
                Assert.IsTrue(AssetDatabase.DeleteAsset(folder), folder);
        }

        protected static Type Entry<T>(string operation, string menu, string suffix)
        {
            string name = "Tl.Generated." + operation.Replace('.', '_') + suffix;
            var type = TypeCache.GetTypesDerivedFrom<T>().SingleOrDefault(candidate => candidate.FullName == name);
            Assert.IsNotNull(type, $"Missing Timeline + entry {menu} ({name}). Check TlMenuEntries and menu generation.");
            Assert.AreEqual("Tl.Generated.Menus.Editor", type.Assembly.GetName().Name);
            Assert.IsTrue(type.IsPublic && !type.IsAbstract);
            Assert.IsFalse(type.IsDefined(typeof(HideInMenuAttribute), false));
            Assert.AreEqual(menu, ((DisplayNameAttribute)Attribute.GetCustomAttribute(type, typeof(DisplayNameAttribute))).DisplayName);
            return type;
        }

        protected TlTrack AddTrack(string operation, string menu)
        {
            var type = Entry<TlMenuTrack>(operation, menu, "_TlMenu");
            var existingNames = timeline.GetOutputTracks().Select(track => track.name).ToHashSet();
            var shortName = TlMenu.ShortName(menu);
            var expectedName = shortName;
            for (int suffix = 1; existingNames.Contains(expectedName); suffix++)
                expectedName = $"{shortName} ({suffix})";
            var stub = timeline.CreateTrack(type, null, "New Track");
            new TlMenuTrackEditor().OnCreate(stub, null);
            var track = (TlTrack)timeline.GetOutputTracks().Last();
            Assert.AreEqual(expectedName, track.name, menu);
            Assert.AreEqual(menu, track.Template.MenuName);
            Assert.AreEqual(operation, track.Template.ClipType.FullName);
            return track;
        }

        protected TimelineAsset Reopen()
        {
            EditorUtility.SetDirty(timeline);
            AssetDatabase.SaveAssetIfDirty(timeline);
            var path = folder + "/Reopened.playable";
            Assert.IsTrue(AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(timeline), path));
            var reopened = AssetDatabase.LoadAssetAtPath<TimelineAsset>(path);
            Assert.IsNotNull(reopened);
            Assert.AreNotSame(timeline, reopened);
            return reopened;
        }

        protected static JsonNode ExportData(TimelineAsset saved)
        {
            var baker = new Tl.TlBaker(null, Entity.Null, new HashSet<ComponentType>(), null);
            return JsonNode.Parse(TlTimelinePacker.Json(saved, TlProjectSettings.instance.TicksPerSecond, ref baker, out _));
        }

        protected static T Sample<T>(GameObject actor, double time) where T : unmanaged, IComponentData
        {
            return Sample(actor, time, entities =>
            {
                using var query = entities.CreateEntityQuery(ComponentType.ReadOnly<TlTimelineSet>(), ComponentType.ReadOnly<T>());
                return entities.GetComponentData<T>(query.GetSingletonEntity());
            });
        }

        protected static T Sample<T>(GameObject actor, double time, Func<EntityManager, T> read, bool includeGuids = false)
        {
            using var blobs = new BlobAssetStore(128);
            using var source = new World("Timeline surface bake", WorldFlags.Editor);
            TlPreview.Bake(source, actor, blobs, includeGuids);
            using var world = new World("Timeline surface playback", WorldFlags.Editor);
            TlPreview.InstallSystems(world);
            var entities = world.EntityManager;
            using (var all = source.EntityManager.UniversalQuery.ToEntityArray(Allocator.Temp))
                TimelineTicks.CopyEntitiesFrom(entities, source.EntityManager, all);
            var init = world.GetExistingSystemManaged<InitializationSystemGroup>();
            var group = world.GetExistingSystemManaged<Tl.TlSimulationGroup>();
            var rate = TlProjectSettings.instance.TicksPerSecond;
            var tick = TlTimelinePacker.Ticks(time, rate);
            var delta = 1f / rate;
            for (int step = 0; step <= tick; step++)
            {
                world.SetTime(new TimeData(step * (double)delta, delta));
                init.Update();
                group.Update();
            }
            entities.CompleteAllTrackedJobs();
            return read(entities);
        }
    }

    public sealed class TimelineMenuTests : TimelineAssetTest
    {
        [TestCase("Tl.Unity.Lift", "GameObject/Lift", "Height")]
        [TestCase("Tl.Unity.Visible", "Object/Visible", "TargetOnly")]

        [TestCase("SA.Tl.PlayClip", "SA/Play Clip", "BlendSeconds")]
        [TestCase("SA.Tl.LayeredClip", "SA/Play Layer", "Weight")]
        [TestCase("SA.Tl.ScrubClip", "SA/Scrub Clip", "EndPhase")]
        [TestCase("SA.Tl.TimelineActionMarkerClip", "SA/Event Marker", "ScalarValue")]
        [TestCase("SA.Tl.TimelineLookAtClip", "SA/Look At Weight", "Weight")]
        [TestCase("SA.Tl.TimelineReactionClip", "SA/Reaction Drive", "PhysicsWeight")]
        [TestCase("SA.Tl.TimelineMotionControlClip", "SA/Motion Control", "FullBodyActionWeight")]
        [TestCase("SA.Tl.TimelineMotionWarpClip", "SA/Motion Warp", "StartPhase")]

        [TestCase("Bond.Unity.Timeline.BondCommandClip", "Bond/Command", "Amount")]

        [TestCase("Inp.Timeline.InputWindowClip", "Input/Window", "Window")]

        [TestCase("ForceClip", "Force", "Strength")]

        [TestCase("Tl.Pack.Influence.AuraClip", "Influence/Aura", "Gain")]
        [TestCase("Tl.Pack.Influence.MarkClip", "Influence/Mark", "Ticks")]

        [TestCase("Tl.Pack.Inventory.CraftClip", "Inventory/Craft", "InputCount")]
        [TestCase("Tl.Pack.Inventory.GiveClip", "Inventory/Give", "Count")]

        [TestCase("Tl.Pack.Motion.MoveClip", "Motion/Move", "Priority")]
        [TestCase("Tl.Pack.Motion.StepClip", "Motion/Step", "By.x")]
        [TestCase("Tl.Pack.Motion.ScaleClip", "Motion/Scale", "To.x")]
        [TestCase("Tl.Pack.Motion.SpinClip", "Motion/Spin", "ToYaw")]
        [TestCase("Tl.Pack.Motion.TintClip", "Motion/Tint", "To.R")]

        [TestCase("Tl.Pack.Stats.BuffClip", "Stats/Buff", "AttackBonus")]
        [TestCase("Tl.Pack.Stats.HealClip", "Stats/Heal", "Amount")]
        [TestCase("Tl.Pack.Stats.HitClip", "Stats/Hit", "Amount")]
        [TestCase("Tl.Pack.Stats.PoisonClip", "Stats/Poison", "Every")]

        [TestCase("Tl.Ui.ShowClip", "UI/Show", "Target.Id")]
        [TestCase("Tl.Ui.HideClip", "UI/Hide", "KeepSpace")]
        [TestCase("Tl.Ui.EnableClip", "UI/Enable", "Target.Id")]
        [TestCase("Tl.Ui.DisableClip", "UI/Disable", "Target.Id")]
        [TestCase("Tl.Ui.AddClassClip", "UI/Add Class", "Target.Id")]
        [TestCase("Tl.Ui.RemoveClassClip", "UI/Remove Class", "Target.Id")]
        [TestCase("Tl.Ui.AttachClip", "UI/Attach", "Target.Id")]
        [TestCase("Tl.Ui.AnimateClip", "UI/Animate", "To")]
        [TestCase("Tl.Ui.TextClip", "UI/Text", "Target.Id")]
        [TestCase("Tl.Ui.SignalClip", "UI/Signal", "Code")]
        [TestCase("Tl.Ui.FocusClip", "UI/Focus", "Target.Id")]

        [TestCase("Py.Timeline.ImpulseClip", "Physics/Impulse", "NewtonSeconds.y")]
        [TestCase("Py.Timeline.AngularImpulseClip", "Physics/Angular impulse", "NewtonMetreSeconds.z")]
        [TestCase("Py.Timeline.VelocityChangeClip", "Physics/Velocity change", "MetresPerSecond.x")]
        [TestCase("Py.Timeline.ForceClip", "Physics/Force", "Newtons.y")]
        [TestCase("Py.Timeline.TorqueClip", "Physics/Torque", "NewtonMetres.x")]
        [TestCase("Py.Timeline.ColliderClip", "Physics/Collider", "Preset")]
        [TestCase("Py.Timeline.ShapeClip", "Physics/Shape", "Preset")]
        [TestCase("Py.Timeline.SurfaceClip", "Physics/Surface", "Preset")]
        [TestCase("Py.Timeline.LayersClip", "Physics/Layers", "Preset")]
        [TestCase("Py.Timeline.CollisionClip", "Physics/Collision", "Response")]
        [TestCase("Py.Timeline.GravityClip", "Physics/Gravity", "Factor")]
        [TestCase("Py.Timeline.DampingClip", "Physics/Damping", "Linear")]
        [TestCase("Py.Timeline.PlatformMoveClip", "Physics/Move", "ToOffset.x")]
        [TestCase("Py.Timeline.PlatformRotateClip", "Physics/Rotate", "ToDegrees.y")]
        [TestCase("Py.Timeline.MovementClip", "Physics/Movement", "Forward")]
        [TestCase("Py.Timeline.JumpClip", "Physics/Jump", "AlsoOnReverse")]
        [TestCase("Py.Timeline.AccelerationClip", "Physics/Acceleration", "Throttle")]
        [TestCase("Py.Timeline.BrakeClip", "Physics/Brake", "Pressure")]
        [TestCase("Py.Timeline.SteeringClip", "Physics/Steering", "Turn")]
        [TestCase("Py.Timeline.HandbrakeClip", "Physics/Handbrake", "Pressure")]
        [TestCase("Py.Timeline.DashClip", "Physics/Platformer/Dash", "AlsoOnReverse")]
        [TestCase("Py.Timeline.RollClip", "Physics/Platformer/Roll", "AlsoOnReverse")]
        [TestCase("Py.Timeline.InteractClip", "Physics/Platformer/Interact", "AlsoOnReverse")]
        [TestCase("Py.Timeline.ToggleFlightClip", "Physics/Platformer/Toggle Flight", "AlsoOnReverse")]
        [TestCase("Py.Timeline.HoldJumpClip", "Physics/Platformer/Hold Jump", "ForwardOnly")]
        [TestCase("Py.Timeline.CrouchClip", "Physics/Platformer/Crouch", "ForwardOnly")]
        [TestCase("Py.Timeline.LookClip", "Physics/Platformer/Look", "Forward")]
        [TestCase("Py.Timeline.JointEnabledClip", "Physics/Joint/Enabled", "Enabled")]
        [TestCase("Py.Timeline.JointMotorClip", "Physics/Joint/Motor", "Speed")]
        [TestCase("Py.Timeline.JointServoClip", "Physics/Joint/Servo", "Target")]
        [TestCase("Py.Timeline.JointLimitsClip", "Physics/Joint/Limits", "Maximum")]
        [TestCase("Py.Timeline.JointResetClip", "Physics/Joint/Reset", "AlsoOnReverse")]
        public void MenuCreatesEditablePersistentClip(string operation, string menu, string field)
        {
            var track = AddTrack(operation, menu);
            var clip = track.CreateClip<TlClip>();
            clip.start = 0.25;
            clip.duration = 1.5;
            var asset = (TlClip)clip.asset;
            Assert.AreEqual(track.name, clip.displayName);
            Assert.AreEqual(track.Template.GetType(), asset.Data.GetType());
            Assert.AreNotSame(track.Template, asset.Data);
            var original = Bytes(asset.Data);
            var expected = Edit(asset, field);
            CollectionAssert.AreNotEqual(original, Bytes(asset.Data), field);
            EditorUtility.SetDirty(asset);
            EditorUtility.SetDirty(track);
            var reopened = Reopen();
            var saved = (TlTrack)reopened.GetOutputTracks().Single();
            Assert.AreNotSame(track, saved);
            Assert.AreEqual(operation, saved.Template.ClipType.FullName);
            var restored = saved.GetClips().Single();
            Assert.AreEqual(clip.start, restored.start);
            Assert.AreEqual(clip.duration, restored.duration);
            var data = ((TlClip)restored.asset).Data;
            Assert.AreEqual(menu, data.MenuName);
            Assert.AreEqual(operation, data.ClipType.FullName);
            CollectionAssert.AreEqual(Bytes(asset.Data), Bytes(data));
            var exported = ExportData(reopened)["tracks"][0]["clips"][0];
            Assert.AreEqual(data.ClipType.Namespace ?? string.Empty, exported["namespace"].GetValue<string>());
            Assert.AreEqual(data.ClipType.Name, exported["type"].GetValue<string>());
            Assert.AreEqual(15, exported["start"].GetValue<int>());
            Assert.AreEqual(105, exported["end"].GetValue<int>());
            var output = exported["data"];
            foreach (var part in field.Split('.'))
                output = output[part];
            Assert.IsTrue(JsonNode.DeepEquals(JsonValue.Create(expected), output), $"{operation}.{field}: expected {expected}, got {output}");
            CollectionAssert.AreEqual(original, Bytes(((TlClip)saved.CreateClip<TlClip>().asset).Data));
        }

        static object Edit(TlClip asset, string field)
        {
            using var inspector = new SerializedObject(asset);
            var value = inspector.FindProperty("Data." + field);
            Assert.IsNotNull(value, field);
            object expected;
            switch (value.propertyType)
            {
                case SerializedPropertyType.Float:
                    expected = value.floatValue = 0.75f;
                    break;
                case SerializedPropertyType.Boolean:
                    expected = value.boolValue = !value.boolValue;
                    break;
                case SerializedPropertyType.Enum:
                    value.enumValueIndex = 1;
                    expected = value.enumNames[1];
                    break;
                default:
                    Assert.AreEqual(SerializedPropertyType.Integer, value.propertyType);
                    expected = value.intValue = 3;
                    break;
            }
            Assert.IsTrue(inspector.ApplyModifiedPropertiesWithoutUndo());
            return expected;
        }

        static byte[] Bytes(TlClipData data)
        {
            var bytes = new byte[data.ClipSize];
            data.WriteClip(bytes, 0);
            return bytes;
        }

        [Test]
        public void ExportAndReplayFollowTheReopenedMoveAfterRebinding()
        {
            var track = AddTrack("Tl.Pack.Motion.MoveClip", "Motion/Move");
            Place(track, 0, 7);
            Place(track, 1, 13);
            EditorUtility.SetDirty(track);
            var saved = Reopen();
            CheckExport(saved);
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var actor = new GameObject("Driver");
                SceneManager.MoveGameObjectToScene(actor, scene);
                var director = actor.AddComponent<PlayableDirector>();
                director.playOnAwake = true;
                director.playableAsset = saved;
                var neighbor = new GameObject("Neighbor");
                SceneManager.MoveGameObjectToScene(neighbor, scene);
                neighbor.transform.position = new Vector3(23, 4, 5);
                neighbor.transform.SetParent(actor.transform);
                CheckPosition(actor, 0.25, 7);
                CheckPosition(actor, 1.25, 13);
                CheckPosition(actor, 0.25, 7);
                director.enabled = false;
                director.playableAsset = null;
                director.enabled = true;
                director.playableAsset = saved;
                CheckPosition(actor, 1.25, 13);
                UnityEngine.Object.DestroyImmediate(director);
                Assert.IsNull(actor.GetComponent<PlayableDirector>());
                var replacement = actor.AddComponent<PlayableDirector>();
                replacement.playOnAwake = true;
                replacement.playableAsset = saved;
                CheckPosition(actor, 0.25, 7);
                Assert.AreEqual(new Vector3(23, 4, 5), neighbor.transform.position);
                Assert.AreEqual(Vector3.zero, actor.transform.position);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static void Place(TlTrack track, double start, float position)
        {
            var clip = track.CreateClip<TlClip>();
            clip.start = start;
            clip.duration = 1;
            using var inspector = new SerializedObject(clip.asset);
            inspector.FindProperty("Data.From.x").floatValue = position;
            inspector.FindProperty("Data.To.x").floatValue = position;
            Assert.IsTrue(inspector.ApplyModifiedPropertiesWithoutUndo());
        }

        static void CheckExport(TimelineAsset saved)
        {
            var directory = Directory.CreateTempSubdirectory("StudioTimeline");
            try
            {
                var timelines = new[] { saved };
                CollectionAssert.AreEqual(new[] { saved.name }, TlExport.ExportJson(timelines, directory.FullName));
                var json = File.ReadAllText(Path.Combine(directory.FullName, saved.name + ".json"));
                StringAssert.Contains("\"x\": 7", json);
                StringAssert.Contains("\"x\": 13", json);
                StringAssert.Contains("\"start\": 60", json);
                StringAssert.Contains("\"end\": 120", json);
                var path = Path.Combine(directory.FullName, "Moves.tlib");
                CollectionAssert.AreEqual(new[] { saved.name }, TlExport.Export(timelines, path));
                using var library = TlLibrary.FromBytes(File.ReadAllBytes(path));
                Assert.AreNotEqual(0, library.Find(saved.name));
                Assert.AreEqual(60u, library.TickRate);
                const int tickRateOffset = 24;
                Assert.AreEqual(60u, BinaryPrimitives.ReadUInt32LittleEndian(library.Bytes.AsSpan(tickRateOffset, sizeof(uint))));
            }
            finally
            {
                directory.Delete(true);
            }
        }

        static void CheckPosition(GameObject actor, double time, float expected)
        {
            Assert.AreEqual(expected, Sample<LocalTransform>(actor, time).Position.x, "Motion/Move at " + time);
        }

        [Test]
        public void InventoryPickupPersistsAsAMarker()
        {
            const string operation = "Tl.Pack.Inventory.PickupMarker";
            const string menu = "PickupMarker";
            timeline.CreateMarkerTrack();
            var stub = timeline.markerTrack.CreateMarker(Entry<TlMenuMarker>(operation, menu, "_TlMarkerMenu"), 0.5);
            new TlMenuMarkerEditor().OnCreate(stub, null);
            var marker = (TlMarker)timeline.markerTrack.GetMarkers().Single();
            using var inspector = new SerializedObject(marker);
            inspector.FindProperty("Data.Count").intValue = 4;
            Assert.IsTrue(inspector.ApplyModifiedPropertiesWithoutUndo());
            EditorUtility.SetDirty(timeline.markerTrack);
            var reopened = Reopen();
            var saved = (TlMarker)reopened.markerTrack.GetMarkers().Single();
            Assert.AreEqual(operation, saved.Data.ClipType.FullName);
            Assert.AreEqual(0.5, saved.time);
            using var restored = new SerializedObject(saved);
            Assert.AreEqual(4, restored.FindProperty("Data.Count").intValue);
            var exported = ExportData(reopened)["markers"][0];
            Assert.AreEqual(30, exported["tick"].GetValue<int>());
            Assert.AreEqual(4, exported["data"]["Count"].GetValue<int>());
        }
    }
}
