using System;
using System.IO;
using System.Text.Json;
using NUnit.Framework;
using Tl.Generated;
using Tl.Unity;
using Tl.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Object = UnityEngine.Object;
using Float3 = Tl.Mathematics.float3;

namespace Py.Timeline.Tests
{
    public sealed class PySceneJsonTests
    {
        GameObject root;
        PySceneWorld scene;
        TimelineAsset timeline;
        PlayableDirector director;
        PySceneBody box, partner;
        string directory;
        GameObject[] selected;

        [SetUp]
        public void SetUp()
        {
            selected = Selection.gameObjects;
            directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            root = new GameObject("Physics");
            scene = root.AddComponent<PySceneWorld>();
            timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
            timeline.fixedDuration = 2;
            director = Director("First");
            box = Body("Box", Vector3.up * 3);
            partner = Body("Partner", box.transform.position + Vector3.forward * 6);
            var ground = Body("Floor", Vector3.down * 0.5f);
            ground.Role = PhysicsRole.Static;
            ground.Size = new Vector3(40, 1, 40);
            var surface = Py.Material.Default;
            surface.Friction = 0.15625f;
            surface.Response = CollisionResponse.None;
            box.Presets = new[] { new PhysicsPreset { Size = new V3(1, 2, 1), Layers = new Filter(0x80000000, 17, -4), Surface = surface } };
            partner.Presets = new[] { new PhysicsPreset { Size = new V3(1, 1.25f, 1) } };
        }

        [TearDown]
        public void TearDown()
        {
            Selection.objects = selected;
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(timeline);
            Directory.Delete(directory, true);
        }

        PlayableDirector Director(string label)
        {
            var child = new GameObject(label);
            child.transform.SetParent(root.transform, false);
            var player = child.AddComponent<PlayableDirector>();
            player.playOnAwake = false;
            player.playableAsset = timeline;
            return player;
        }

        PySceneBody Body(string label, Vector3 position)
        {
            var child = new GameObject(label);
            child.transform.SetParent(root.transform, false);
            child.transform.position = position;
            var body = child.AddComponent<PySceneBody>();
            body.Role = PhysicsRole.Dynamic;
            body.Size = Vector3.one;
            return body;
        }

        TlTrack Author(TlClipData data, double start = 0, double duration = 1)
        {
            var track = timeline.CreateTrack<TlTrack>(null, data.MenuName);
            track.Template = data.CreateDefault();
            var item = track.CreateClip<TlClip>();
            ((TlClip)item.asset).Data = data;
            item.start = start;
            item.duration = duration;
            director.SetGenericBinding(track, box.gameObject);
            return track;
        }

        string Export()
        {
            PySceneJson.Write(scene, director, 37, directory);
            Assert.IsFalse(scene.Running);
            return File.ReadAllText(Path.Combine(directory, PySceneJson.FileName));
        }

        [Test]
        public void InspectorOffersTheReceiverOnOnlyTheNamedActorAndUndoRemovesJustThatAddition()
        {
            var impulse = Author(new Py_Timeline_ImpulseClip_TlData { NewtonSeconds = new Float3(1, 0, 0) });
            var clock = director.gameObject.AddComponent<TlDirector>();
            partner.gameObject.AddComponent<PyImpulseBinding>();
            Assert.IsNotNull(TlTargetTrackEditor.Problem(director, impulse, out var missing));
            Assert.AreEqual(typeof(PyImpulseBinding), missing);
            Undo.IncrementCurrentGroup();
            Undo.AddComponent(TlTrack.TargetOf(director, impulse), missing);
            Assert.IsNull(TlTargetTrackEditor.Problem(director, impulse, out _));
            Assert.AreSame(scene, box.GetComponent<PyImpulseBinding>().TickEnd);
            Undo.PerformUndo();
            Assert.IsNull(box.GetComponent<PyImpulseBinding>());
            Assert.IsNotNull(partner.GetComponent<PyImpulseBinding>());
            Assert.IsNotNull(TlTargetTrackEditor.Problem(director, impulse, out missing));
            Assert.AreEqual(typeof(PyImpulseBinding), missing);
            Undo.PerformRedo();
            Assert.IsNotNull(box.GetComponent<PyImpulseBinding>());
            clock.Seek(0.25);
            Assert.Greater(box.transform.position.x, 0f);
            Assert.AreEqual(0f, partner.transform.position.x);
            clock.Stop();
            director.SetGenericBinding(impulse, partner.gameObject);
            director.RebuildGraph();
            clock.Seek(0.25);
            Assert.AreEqual(0f, box.transform.position.x);
            Assert.Greater(partner.transform.position.x, 0f);
            clock.Stop();
            director.SetGenericBinding(impulse, null);
            Assert.IsNull(TlTrack.TargetOf(director, impulse));
            Assert.IsFalse(scene.Running);
            Assert.AreEqual(0f, partner.transform.position.x);
        }

        [Test]
        public void DirectorAndNativeEvaluationMatchAllSeventyFourRecordedTicksAtTheAuthoredRate()
        {
            var field = typeof(TlPreviewHook).GetField("AuthoringRate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            Assert.IsNotNull(field);
            object saved = field.GetValue(null);
            try
            {
                field.SetValue(null, 37u);
                Author(new Py_Timeline_ColliderClip_TlData { Preset = 1 });
                Author(new Py_Timeline_ImpulseClip_TlData { NewtonSeconds = new Float3(1, 0, 0) }, 3d / 37, 0.5);
                var recording = PhysicsRecording.Read(Export());
                Assert.AreEqual(74, recording.Duration);
                var expected = new ulong[recording.Duration];
                recording.Replay((tick, sim) => expected[tick] = sim.Digest);
                box.gameObject.AddComponent<PyColliderBinding>();
                box.gameObject.AddComponent<PyImpulseBinding>();
                var clock = director.gameObject.AddComponent<TlDirector>();
                director.RebuildGraph();
                for (int tick = 0; tick < expected.Length; tick++)
                {
                    director.time = tick / 37d;
                    director.Evaluate();
                    Assert.IsNull(clock.BindingError);
                    Assert.AreEqual(tick, clock.Tick);
                    Assert.AreEqual(tick + 1, scene.Steps);
                    Assert.AreEqual(expected[tick], scene.Digest, "Asset tick " + tick);
                }
                Assert.Greater(box.transform.position.x, 0.5f);
                Assert.Less(box.transform.position.y, -2);
                foreach (int tick in new[] { 0, 2, 3, 3, 4, 37, 73, 20, 73 })
                {
                    clock.Seek(tick / 37d);
                    Assert.AreEqual(tick + 1, scene.Steps);
                    Assert.AreEqual(expected[tick], scene.Digest);
                }
                TestContext.Out.WriteLine($"Py Director replay: {scene.Steps} ticks, digest {scene.Digest:x16}.");
                clock.Stop();
                Assert.IsFalse(scene.Running);
                Assert.AreEqual(3f, box.transform.position.y);
            }
            finally
            {
                field.SetValue(null, saved);
            }
        }

        [Test]
        public void BoundSlotsLayersAndPulsesReplayEveryPoseIncludingTheEmptyTail()
        {
            Author(new Py_Timeline_ColliderClip_TlData { Preset = 1 });
            Author(new Py_Timeline_ImpulseClip_TlData { NewtonSeconds = new Float3(1, 0, 0) }, 3d / 37, 0.5);
            var json = Export();
            using var document = JsonDocument.Parse(json);
            foreach (var item in document.RootElement.GetProperty("actors").EnumerateArray())
            {
                var start = item.GetProperty("body").GetProperty("start");
                foreach (var vector in start.EnumerateObject())
                    foreach (var component in vector.Value.EnumerateObject())
                        Assert.AreNotEqual(int.MinValue, BitConverter.SingleToInt32Bits(component.Value.GetSingle()),
                            $"{item.GetProperty("key").GetString()} {vector.Name}.{component.Name} was negative zero.");
            }
            var actor = document.RootElement.GetProperty("actors")[0].GetProperty("body");
            Assert.AreEqual("Dynamic", actor.GetProperty("role").GetString());
            var row = actor.GetProperty("presets")[0];
            Assert.AreEqual(0x80000000u, row.GetProperty("layers").GetProperty("belongsTo").GetUInt32());
            Assert.AreEqual(17, row.GetProperty("layers").GetProperty("collidesWith").GetUInt32());
            Assert.AreEqual(-4, row.GetProperty("layers").GetProperty("groupIndex").GetInt32());
            Assert.AreEqual(0.15625f, row.GetProperty("surface").GetProperty("friction").GetSingle());
            var recording = PhysicsRecording.Read(json);
            var arguments = Environment.GetCommandLineArgs();
            int requested = Array.IndexOf(arguments, "-pySceneProof");
            if (requested >= 0) PySceneJson.Write(scene, director, recording.Rate, arguments[requested + 1]);
            Assert.AreEqual(37, recording.Rate);
            Assert.AreEqual(74, recording.Duration);
            CollectionAssert.AreEqual(new[] { "Box", "Partner", "Floor" }, recording.Keys);
            var expected = new Vector3[recording.Duration];
            var live = new ulong[recording.Duration];
            using (var reader = new CharacterTimeline(scene, director, recording.Rate))
                for (int tick = 0; tick < expected.Length; tick++)
                {
                    Assert.IsTrue(reader.Seek(tick));
                    expected[tick] = box.transform.position;
                    live[tick] = scene.Digest;
                }
            Assert.Greater(expected[73].x, 0.5f);
            Assert.Less(expected[73].y, -2);
            recording.Replay((tick, simulation) =>
            {
                Assert.AreEqual(live[tick], simulation.Digest, "Physics digest at tick " + tick);
                if (tick == recording.Duration - 1)
                    TestContext.Out.WriteLine($"Py Scene replay: {tick + 1} ticks, digest {simulation.Digest:x16}.");
                V3 at = simulation.PoseAt(0).pos;
                Assert.AreEqual(expected[tick], new Vector3(at.x, at.y, at.z), "Tick " + tick);
            });
            if (requested >= 0)
            {
                using var proof = new StreamWriter(new FileStream(Path.Combine(arguments[requested + 1], "py.scene.digests"),
                    FileMode.CreateNew, FileAccess.Write));
                foreach (var digest in live) proof.WriteLine(digest.ToString("x16", System.Globalization.CultureInfo.InvariantCulture));
            }
            Assert.Throws<IOException>(() => Export());
            Assert.AreEqual(json, File.ReadAllText(Path.Combine(directory, PySceneJson.FileName)));
        }

        [Test]
        public void SelectedDirectorResolvesSharedTimelineWithoutGuessingAtTheWorld()
        {
            var track = Author(new Py_Timeline_ColliderClip_TlData { Preset = 1 });
            var other = Director("Second");
            other.SetGenericBinding(track, partner.gameObject);
            Selection.activeGameObject = root;
            Assert.IsTrue(PySceneJson.CanExport);
            Assert.Throws<InvalidOperationException>(() => PySceneJson.Write(directory));
            Assert.IsEmpty(Directory.GetFiles(directory));
            Selection.activeGameObject = other.gameObject;
            PySceneJson.Write(directory);
            var second = PhysicsRecording.Read(File.ReadAllText(Path.Combine(directory, PySceneJson.FileName)));
            second.Replay((tick, physics) =>
            {
                if (tick + 1 != second.Rate) return;
                Assert.That(physics.PoseAt(0).pos.y, Is.InRange(0.4f, 0.6f));
                Assert.That(physics.PoseAt(1).pos.y, Is.InRange(0.58f, 0.75f));
            });
            var first = Directory.CreateDirectory(Path.Combine(directory, "other")).FullName;
            Selection.activeGameObject = director.gameObject;
            PySceneJson.Write(first);
            var original = PhysicsRecording.Read(File.ReadAllText(Path.Combine(first, PySceneJson.FileName)));
            original.Replay((tick, physics) =>
            {
                if (tick + 1 != original.Rate) return;
                Assert.Less(physics.PoseAt(0).pos.y, -1);
                Assert.Greater(physics.PoseAt(1).pos.y, 0.4f);
            });
            Assert.IsFalse(scene.Running);
        }

        [Test]
        public void DuplicateTracksAmbiguousNamesWrongRolesAndMissingRowsFailBeforePublication()
        {
            var lane = Author(new Py_Timeline_ColliderClip_TlData { Preset = 1 });
            var duplicate = Author(new Py_Timeline_ColliderClip_TlData(), 1);
            Reject<ArgumentException>();
            timeline.DeleteTrack(duplicate);
            partner.name = box.name;
            Reject<InvalidDataException>();
            partner.name = "Partner";
            box.Role = PhysicsRole.Character;
            Reject<ArgumentException>();
            box.Role = PhysicsRole.Dynamic;
            director.ClearGenericBinding(lane);
            Reject<ArgumentException>();
            director.SetGenericBinding(lane, box.gameObject);
            box.Presets = Array.Empty<PhysicsPreset>();
            Reject<ArgumentException>();
            Assert.IsFalse(scene.Running);
            using var session = scene.StartManual(37);
            Assert.IsTrue(session.Step());

            void Reject<T>() where T : Exception
            {
                Assert.Throws<T>(() => Export());
                Assert.IsEmpty(Directory.GetFileSystemEntries(directory));
                Assert.IsFalse(scene.Running);
            }
        }
    }
}
