using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Tl.Unity;
using Tl.Unity.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

namespace Studio.TimelineSurface.Tests
{
    public sealed class PureTimelineTests
    {
        string folder;
        TimelineAsset timeline;

        [SetUp]
        public void CreateTemporaryTimeline()
        {
            var guid = AssetDatabase.CreateFolder("Assets", "PureTimelineSurface" + Guid.NewGuid().ToString("N"));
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

        [Test]
        public void EntitiesIsNotLoaded()
        {
            Assert.IsNull(Type.GetType("Unity.Entities.World, Unity.Entities"));
        }

        [Test]
        public void EveryInstalledTimelineOperationHasAnAuthoringCase()
        {
            MenuInventory.Check(Entries());
        }

        static string[][] Entries()
        {
            var file = Path.Combine(Application.dataPath, "../menus.json");
            return System.Text.Json.JsonSerializer.Deserialize<string[][]>(File.ReadAllText(file));
        }

        static IEnumerable<TestCaseData> GameObjectMenus()
        {
            foreach (var row in Entries())
            {
                var name = row[0] == "Tl.Unity.Lift" ? nameof(GameObjectLiftMenuCreatesEditablePersistentClipAndDrivesTlDirector) : row[0];
                yield return new TestCaseData(row[0], row[1], row[2]).SetName(name);
            }
        }

        [TestCaseSource(nameof(GameObjectMenus))]
        public void GameObjectLiftMenuCreatesEditablePersistentClipAndDrivesTlDirector(string operation, string menu, string field)
        {
            var stubName = "Tl.Generated." + operation.Replace('.', '_') + "_TlMenu";
            var entry = TypeCache.GetTypesDerivedFrom<TlMenuTrack>().SingleOrDefault(candidate => candidate.FullName == stubName);
            Assert.IsNotNull(entry, $"Missing Timeline + entry {menu} ({stubName}). Check TlMenuEntries and menu generation.");
            Assert.AreEqual("Tl.Generated.Menus.Editor", entry.Assembly.GetName().Name);
            Assert.IsTrue(entry.IsPublic && !entry.IsAbstract);
            Assert.IsFalse(entry.IsDefined(typeof(HideInMenuAttribute), false));
            Assert.AreEqual(menu, ((DisplayNameAttribute)Attribute.GetCustomAttribute(entry, typeof(DisplayNameAttribute))).DisplayName);

            var stub = timeline.CreateTrack(entry, null, "New Track");
            new TlMenuTrackEditor().OnCreate(stub, null);
            var track = (TlTrack)timeline.GetOutputTracks().Last();
            Assert.AreEqual(TlMenu.ShortName(menu), track.name);
            Assert.AreEqual(menu, track.Template.MenuName);
            Assert.AreEqual(operation, track.Template.ClipType.FullName);

            if (operation == "Tl.Unity.Visible" || operation.StartsWith("Py.Timeline.", StringComparison.Ordinal))
            {
                CheckPersistedInput(track, operation, field);
                return;
            }
            Assert.AreEqual("Tl.Unity.Lift", operation);
            Assert.AreEqual("Lift", track.name);
            CheckLift(track, operation, menu);
        }

        void CheckPersistedInput(TlTrack track, string operation, string field)
        {
            if (operation == "Tl.Unity.Visible")
                Assert.AreEqual("Visible", track.name);
            var clip = track.CreateClip<TlClip>();
            var asset = (TlClip)clip.asset;
            var original = Bytes(asset.Data);
            if (operation == "Tl.Unity.Visible")
            {
                using var inspector = new SerializedObject(asset);
                Assert.AreEqual(SerializedPropertyType.Boolean, inspector.FindProperty("Data." + field).propertyType);
            }
            var edited = MenuInventory.Edit(asset, field);
            CollectionAssert.AreNotEqual(original, Bytes(asset.Data));
            EditorUtility.SetDirty(asset);
            EditorUtility.SetDirty(track);
            EditorUtility.SetDirty(timeline);
            AssetDatabase.SaveAssetIfDirty(timeline);
            var copy = folder + "/Reopened.playable";
            Assert.IsTrue(AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(timeline), copy));
            var restored = AssetDatabase.LoadAssetAtPath<TimelineAsset>(copy).GetOutputTracks().Single();
            var data = ((TlClip)restored.GetClips().Single().asset).Data;
            Assert.AreEqual(operation, data.ClipType.FullName);
            Assert.AreNotSame(asset.Data, data);
            CollectionAssert.AreEqual(Bytes(asset.Data), Bytes(data));
            using var saved = new SerializedObject(restored.GetClips().Single().asset);
            var target = saved.FindProperty("Data." + field);
            Assert.IsNotNull(target, field);
            if (target.propertyType == SerializedPropertyType.Enum)
                Assert.AreEqual(edited, target.enumNames[target.enumValueIndex]);
            else
                Assert.AreEqual(edited, target.boxedValue);
        }

        void CheckLift(TlTrack track, string operation, string menu)
        {
            var first = PlaceLift(track, 0.5, 0.5, 10f);
            var second = PlaceLift(track, 0.75, 0.5, 100f);
            var firstBytes = Bytes(first.Data);
            var secondBytes = Bytes(second.Data);
            CollectionAssert.AreNotEqual(firstBytes, secondBytes);
            EditorUtility.SetDirty(first);
            EditorUtility.SetDirty(second);
            EditorUtility.SetDirty(track);
            EditorUtility.SetDirty(timeline);
            AssetDatabase.SaveAssetIfDirty(timeline);

            var path = folder + "/Reopened.playable";
            Assert.IsTrue(AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(timeline), path));
            var reopened = AssetDatabase.LoadAssetAtPath<TimelineAsset>(path);
            Assert.IsNotNull(reopened);
            Assert.AreNotSame(timeline, reopened);
            var savedTrack = (TlTrack)reopened.GetOutputTracks().Single();
            var savedClips = savedTrack.GetClips().OrderBy(clip => clip.start).ToArray();
            Assert.AreEqual(2, savedClips.Length);
            Assert.AreEqual(0.5, savedClips[0].start);
            Assert.AreEqual(0.5, savedClips[0].duration);
            Assert.AreEqual(0.75, savedClips[1].start);
            Assert.AreEqual(0.5, savedClips[1].duration);
            AssertHeight((TlClip)savedClips[0].asset, 10f, firstBytes);
            AssertHeight((TlClip)savedClips[1].asset, 100f, secondBytes);

            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var actor = new GameObject("Cube");
                SceneManager.MoveGameObjectToScene(actor, scene);
                var director = actor.AddComponent<PlayableDirector>();
                director.playOnAwake = false;
                director.timeUpdateMode = DirectorUpdateMode.Manual;
                director.playableAsset = reopened;
                var lift = actor.AddComponent<TlLift>();
                var host = actor.AddComponent<TlDirector>();
                host.Bind(lift);
                Assert.IsNull(host.BindingError);

                director.time = 52.0 / 60.0;
                director.Evaluate();
                Assert.AreEqual(52, host.Tick);
                Assert.AreEqual(55f, actor.transform.localPosition.y, 1e-4f);

                director.time = 20.0 / 60.0;
                director.Evaluate();
                Assert.AreEqual(20, host.Tick);
                Assert.AreEqual(0f, actor.transform.localPosition.y, 1e-4f);

                host.Stop();
                Assert.AreEqual(-1, host.Tick);
                Assert.AreEqual(0f, actor.transform.localPosition.y, 1e-4f);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static TlClip PlaceLift(TlTrack track, double start, double duration, float height)
        {
            var clip = track.CreateClip<TlClip>();
            clip.start = start;
            clip.duration = duration;
            var asset = (TlClip)clip.asset;
            using var inspector = new SerializedObject(asset);
            var property = inspector.FindProperty("Data.Height");
            Assert.IsNotNull(property, "Data.Height");
            property.floatValue = height;
            Assert.IsTrue(inspector.ApplyModifiedPropertiesWithoutUndo());
            return asset;
        }

        static void AssertHeight(TlClip asset, float expected, byte[] expectedBytes)
        {
            using var inspector = new SerializedObject(asset);
            Assert.AreEqual(expected, inspector.FindProperty("Data.Height").floatValue, 1e-4f);
            CollectionAssert.AreEqual(expectedBytes, Bytes(asset.Data));
        }

        static byte[] Bytes(TlClipData data)
        {
            var bytes = new byte[data.ClipSize];
            data.WriteClip(bytes, 0);
            return bytes;
        }
    }
}
