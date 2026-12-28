using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using Tl.Generated;
using Tl.Unity;
using Tl.Unity.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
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
        Object[] selected;
        Scene originalScene;
        (Scene Scene, bool Dirty)[] originalScenes;
        Scene preview;
        int undoGroup;

        static (Scene Scene, bool Dirty)[] OpenScenes() =>
            Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Select(scene => (scene, scene.isDirty)).ToArray();

        [SetUp]
        public void SetUp()
        {
            selected = Selection.objects;
            originalScene = SceneManager.GetActiveScene();
            originalScenes = OpenScenes();
            Undo.IncrementCurrentGroup();
            undoGroup = Undo.GetCurrentGroup();
            preview = EditorSceneManager.NewPreviewScene();
            directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            root = Spawn("Physics");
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
            try
            {
                Undo.FlushUndoRecordObjects();
                Undo.RevertAllDownToGroup(undoGroup);
            }
            finally
            {
                Undo.IncrementCurrentGroup();
                Selection.objects = selected;
                if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
                Object.DestroyImmediate(timeline);
                Directory.Delete(directory, true);
            }
            Assert.AreEqual(originalScene, SceneManager.GetActiveScene());
            CollectionAssert.AreEqual(originalScenes, OpenScenes());
        }

        GameObject Spawn(string label)
        {
            var actor = new GameObject(label);
            SceneManager.MoveGameObjectToScene(actor, preview);
            Assert.AreEqual(preview, actor.scene);
            return actor;
        }

        PlayableDirector Director(string label)
        {
            var child = Spawn(label);
            child.transform.SetParent(root.transform, false);
            var player = child.AddComponent<PlayableDirector>();
            player.playOnAwake = false;
            player.playableAsset = timeline;
            return player;
        }

        PySceneBody Body(string label, Vector3 position)
        {
            var child = Spawn(label);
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
        public void VehicleInspectorAndRecordingReplayFourVehicleControlsOnTheBoundChassis()
        {
            box.transform.position = Vector3.up * 0.8f;
            box.Presets = Array.Empty<PhysicsPreset>();
            var vehicle = box.gameObject.AddComponent<PySceneVehicle>();
            vehicle.ApplyCarPreset();
            vehicle.Settings.EngineMaxTorque *= 1.25f;
            vehicle.Settings.Wheels[2].SpringStiffness *= 0.96f;
            Author(new Py_Timeline_AccelerationClip_TlData { Throttle = 1 }, 1 / 37d, 37 / 37d);
            Author(new Py_Timeline_SteeringClip_TlData { Turn = 0.23f }, 14 / 37d, 13 / 37d);
            Author(new Py_Timeline_HandbrakeClip_TlData { Pressure = 1 }, 41 / 37d, 5 / 37d);
            Author(new Py_Timeline_BrakeClip_TlData { Pressure = 0.7f }, 49 / 37d, 12 / 37d);
            director.gameObject.AddComponent<TlDirector>();
            foreach (var output in timeline.GetOutputTracks())
            {
                if (!(output is TlTrack track)) continue;
                Assert.IsNotNull(TlTargetTrackEditor.Problem(director, track, out var missing));
                Assert.IsNotNull(missing);
                Undo.AddComponent(TlTrack.TargetOf(director, track), missing);
                Assert.IsNull(TlTargetTrackEditor.Problem(director, track, out _));
            }
            var json = Export();
            using var document = JsonDocument.Parse(json);
            Assert.AreEqual(4, document.RootElement.GetProperty("version").GetInt32());
            var recording = PhysicsRecording.Read(json);
            var expected = new ulong[recording.Duration];
            using (var reader = new CharacterTimeline(scene, director, recording.Rate))
            {
                for (int tick = 0; tick < expected.Length; tick++)
                {
                    Assert.IsTrue(reader.Seek(tick));
                    expected[tick] = scene.Digest;
                    if (tick == 25)
                    {
                        Assert.Greater(vehicle.Steering, 0.05f);
                        Assert.Greater(vehicle.ForwardSpeed, 0.1f);
                        Assert.AreNotEqual(0, scene.Playback.ContactsAt(box.Index)[0].Grounded);
                    }
                    if (tick == 35) Assert.Greater(box.transform.position.z, 0.1f);
                }
            }
            recording.Replay((tick, world) => Assert.AreEqual(expected[tick], world.Digest, "Vehicle tick " + tick));
            vehicle.enabled = false;
            Assert.Throws<ArgumentException>(() => new CharacterTimeline(scene, director, 37));
            vehicle.enabled = true;
            vehicle.Settings.ForwardGears = Array.Empty<float>();
            Assert.Throws<ArgumentException>(() => new CharacterTimeline(scene, director, 37));
            SaveEvidence(json, expected, "vehicle");
        }

        [Test]
        public void PlatformerInspectorAndRecordingReplayAllSevenClipsOnOneBoundCharacter()
        {
            box.transform.position = Vector3.zero;
            box.Role = PhysicsRole.Character;
            box.Size = new Vector3(1, 2, 1);
            box.Platformer = true;
            box.UseAnchor = true;
            box.Anchor = Vector3.up * 7;
            Author(new Py_Timeline_LookClip_TlData { Right = 2 }, 0 / 37d, 21 / 37d);
            Author(new Py_Timeline_CrouchClip_TlData(), 3 / 37d, 6 / 37d);
            Author(new Py_Timeline_RollClip_TlData(), 11 / 37d, 3 / 37d);
            Author(new Py_Timeline_HoldJumpClip_TlData(), 35 / 37d, 9 / 37d);
            Author(new Py_Timeline_InteractClip_TlData(), 41 / 37d, 3 / 37d);
            Author(new Py_Timeline_ToggleFlightClip_TlData(), 55 / 37d, 2 / 37d);
            Author(new Py_Timeline_DashClip_TlData(), 68 / 37d, 4 / 37d);
            director.gameObject.AddComponent<TlDirector>();
            foreach (var output in timeline.GetOutputTracks())
            {
                if (!(output is TlTrack track)) continue;
                Assert.IsNotNull(TlTargetTrackEditor.Problem(director, track, out var missing));
                Assert.IsNotNull(missing);
                Undo.AddComponent(TlTrack.TargetOf(director, track), missing);
                Assert.IsNull(TlTargetTrackEditor.Problem(director, track, out _));
            }
            var json = Export();
            using var document = JsonDocument.Parse(json);
            Assert.AreEqual(3, document.RootElement.GetProperty("version").GetInt32());
            var recording = PhysicsRecording.Read(json);
            var expected = new ulong[recording.Duration];
            using (var reader = new CharacterTimeline(scene, director, recording.Rate))
            {
                for (int tick = 0; tick < expected.Length; tick++)
                {
                    Assert.IsTrue(reader.Seek(tick));
                    expected[tick] = scene.Digest;
                    if (tick == 8) Assert.Greater(Mathf.Abs(box.transform.rotation.y), 0.05f);
                    if (tick == 38) Assert.Greater(box.transform.position.y, 0.1f);
                    if (tick == 40) Assert.IsFalse(scene.Playback.OnRope(box.Index));
                    if (tick == 42) Assert.IsTrue(scene.Playback.OnRope(box.Index), "Interact must attach to the overhead rope.");
                }
            }
            recording.Replay((tick, world) => Assert.AreEqual(expected[tick], world.Digest, "Platformer tick " + tick));
            box.Anchor = Vector3.down;
            using (var below = new CharacterTimeline(scene, director, recording.Rate))
            {
                Assert.IsTrue(below.Seek(42));
                Assert.IsFalse(scene.Playback.OnRope(box.Index), "A point under the feet cannot catch the character.");
            }
            SaveEvidence(json, expected, "platformer");
        }

        [Test]
        public void JointReferencesAndClipTargetsSurviveAStoredPrefab()
        {
            string folder = "Assets/" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(folder));
            try
            {
                var asset = ScriptableObject.CreateInstance<TimelineAsset>();
                AssetDatabase.CreateAsset(asset, folder + "/Drive.playable");
                var owner = Spawn("Saved rig");
                GameObject loaded = null;
                try
                {
                    owner.AddComponent<PySceneWorld>();
                    var player = owner.AddComponent<PlayableDirector>();
                    player.playOnAwake = false;
                    player.playableAsset = asset;
                    var anchor = Child("Base").AddComponent<PySceneBody>();
                    anchor.Role = PhysicsRole.Static;
                    var weight = Child("Weight").AddComponent<PySceneBody>();
                    weight.Role = PhysicsRole.Dynamic;
                    weight.transform.position = Vector3.down * 2;
                    var link = Child("Pin").AddComponent<PySceneJoint>();
                    link.BodyA = anchor;
                    link.BodyB = weight;
                    link.gameObject.AddComponent<PyJointMotorBinding>();
                    var track = asset.CreateTrack<TlTrack>(null, "Motor");
                    var motor = new Py_Timeline_JointMotorClip_TlData { Speed = 100, MaxEffort = 120 };
                    track.Template = motor.CreateDefault();
                    var item = track.CreateClip<TlClip>();
                    ((TlClip)item.asset).Data = motor;
                    item.duration = 1;
                    player.SetGenericBinding(track, link.gameObject);
                    EditorUtility.SetDirty(track);
                    EditorUtility.SetDirty(item.asset);
                    AssetDatabase.SaveAssetIfDirty(asset);
                    string path = folder + "/Rig.prefab";
                    Assert.IsNotNull(PrefabUtility.SaveAsPrefabAsset(owner, path));
                    Object.DestroyImmediate(owner);
                    loaded = PrefabUtility.LoadPrefabContents(path);
                    var saved = loaded.GetComponent<PlayableDirector>();
                    var receiver = loaded.GetComponentInChildren<PySceneJoint>();
                    Assert.AreSame(receiver.gameObject, TlTrack.TargetOf(saved, track));
                    Assert.AreSame(loaded.transform.Find("Base").gameObject, receiver.BodyA.gameObject);
                    Assert.AreSame(loaded.transform.Find("Weight").gameObject, receiver.BodyB.gameObject);
                    using var pass = new CharacterTimeline(loaded.GetComponent<PySceneWorld>(), saved, 60);
                    Assert.IsTrue(pass.Seek(18));
                    Assert.Greater(Mathf.Abs(receiver.BodyB.transform.position.z), 0.05f);
                }
                finally
                {
                    if (loaded != null) PrefabUtility.UnloadPrefabContents(loaded);
                    if (owner != null) Object.DestroyImmediate(owner);
                }

                GameObject Child(string label)
                {
                    var child = Spawn(label);
                    child.transform.SetParent(owner.transform, false);
                    return child;
                }
            }
            finally
            {
                AssetDatabase.DeleteAsset(folder);
            }
        }

        TlTrack Motor(out PySceneJoint joint)
        {
            var pivot = Spawn("Pin");
            pivot.transform.SetParent(root.transform, false);
            pivot.transform.position = box.transform.position + Vector3.up * 2;
            joint = pivot.AddComponent<PySceneJoint>();
            joint.BodyA = root.transform.Find("Floor").GetComponent<PySceneBody>();
            joint.BodyB = box;
            var track = Author(new Py_Timeline_JointMotorClip_TlData { Speed = 100, MaxEffort = 120 });
            director.SetGenericBinding(track, pivot);
            return track;
        }

        static void SaveEvidence(string json, ulong[] digests, string child = null)
        {
            var arguments = Environment.GetCommandLineArgs();
            int option = Array.IndexOf(arguments, "-pySceneProof");
            if (option < 0) return;
            string destination = arguments[option + 1];
            if (child != null) destination = Path.Combine(destination, child);
            Directory.CreateDirectory(destination);
            using (var output = new StreamWriter(new FileStream(Path.Combine(destination, PySceneJson.FileName),
                FileMode.CreateNew, FileAccess.Write)))
                output.Write(json);
            using var proof = new StreamWriter(new FileStream(Path.Combine(destination, "py.scene.digests"),
                FileMode.CreateNew, FileAccess.Write));
            foreach (var digest in digests) proof.WriteLine(digest.ToString("x16", System.Globalization.CultureInfo.InvariantCulture));
        }

        [Test]
        public void JointInspectorOffersMotorOnTheBoundPivotAndUndoPreservesTheConnection()
        {
            var track = Motor(out var joint);
            var pivot = joint.gameObject;
            director.gameObject.AddComponent<TlDirector>();
            Assert.IsNotNull(TlTargetTrackEditor.Problem(director, track, out var missing));
            Assert.AreEqual(typeof(PyJointMotorBinding), missing);
            Undo.IncrementCurrentGroup();
            Undo.AddComponent(TlTrack.TargetOf(director, track), missing);
            Assert.IsNull(TlTargetTrackEditor.Problem(director, track, out _));
            Assert.AreSame(scene, pivot.GetComponent<PyJointMotorBinding>().TickEnd);
            Assert.IsNull(box.GetComponent<PyJointMotorBinding>());
            Undo.PerformUndo();
            Assert.IsNull(pivot.GetComponent<PyJointMotorBinding>());
            Assert.AreSame(joint, pivot.GetComponent<PySceneJoint>());
            Assert.AreSame(box, joint.BodyB);
            Assert.IsNotNull(TlTargetTrackEditor.Problem(director, track, out missing));
            Assert.AreEqual(typeof(PyJointMotorBinding), missing);
            Undo.PerformRedo();
            Assert.IsNull(TlTargetTrackEditor.Problem(director, track, out _));
        }

        [Test]
        public void JointPathsAndPivotsReplayTheAuthoredMotor()
        {
            Motor(out _);
            var json = Export();
            using var document = JsonDocument.Parse(json);
            Assert.AreEqual(2, document.RootElement.GetProperty("version").GetInt32());
            Assert.AreEqual("Pin", document.RootElement.GetProperty("joints")[0].GetProperty("key").GetString());
            var recording = PhysicsRecording.Read(json);
            var expected = new ulong[recording.Duration];
            using (var session = new CharacterTimeline(scene, director, recording.Rate))
            {
                for (int tick = 0; tick < expected.Length; tick++)
                {
                    Assert.IsTrue(session.Seek(tick));
                    expected[tick] = scene.Digest;
                    if (tick == 12) Assert.Greater(Mathf.Abs(box.transform.position.z), 0.05f);
                }
            }
            recording.Replay((tick, world) => Assert.AreEqual(expected[tick], world.Digest, "Joint tick " + tick));
            SaveEvidence(json, expected, "joint");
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
            Assert.AreEqual(1, document.RootElement.GetProperty("version").GetInt32());
            Assert.IsFalse(document.RootElement.TryGetProperty("joints", out _));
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
            SaveEvidence(json, live);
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
