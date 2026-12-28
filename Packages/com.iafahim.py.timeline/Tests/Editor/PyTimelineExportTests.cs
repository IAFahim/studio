using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using NUnit.Framework;
using Py.Character;
using Py.Unity;
using Py.Vehicles;
using Tl;
using Tl.Generated;
using Tl.Unity;
using Tl.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Float3 = Tl.Mathematics.float3;
using Object = UnityEngine.Object;

namespace Py.Timeline
{
    public class PyTimelineExportTests : PyTimelineSceneFixture
    {
        const string Folder = "Library/Py Timeline/";
        readonly List<Object> made = new List<Object>();
        PyTimelineScene scene;
        PlayableDirector director;
        TimelineAsset action;
        TimelineAsset reaction;
        GameObject platform;

        T Asset<T>(string name) where T : ScriptableObject
        {
            var asset = CreateTransient<T>();
            asset.name = name;
            made.Add(asset);
            return asset;
        }

        GameObject Child(string name, Vector3 position)
        {
            var go = Spawn(name);
            go.transform.SetParent(scene.transform, false);
            go.transform.localPosition = position;
            return go;
        }

        void Clip(TimelineAsset timeline, TlClipData data, int start, int end)
        {
            var track = timeline.CreateTrack<TlTrack>(null, data.MenuName);
            made.Add(track);
            track.Template = data.CreateDefault();
            var clip = track.CreateClip<TlClip>();
            made.Add(clip.asset);
            ((TlClip)clip.asset).Data = data;
            clip.start = start / 60.0;
            clip.duration = (end - start) / 60.0;
        }

        [SetUp]
        public void Setup()
        {
            var root = Spawn("Yard");
            made.Add(root);
            scene = root.AddComponent<PyTimelineScene>();
            var settings = Asset<PyWorldAsset>("Yard world");
            settings.Capacity = 64;
            root.GetComponent<PyWorldAuthoring>().Settings = settings;
            var ball = Child("Ball", Vector3.up * 2);
            var body = Asset<PyBodyAsset>("Sphere");
            body.Shape = PyShapeKind.Sphere;
            ball.AddComponent<PyBodyAuthoring>().Body = body;
            var grippyBox = Asset<PyBodyAsset>("Box");
            grippyBox.Friction = 0.85f;
            grippyBox.BelongsTo = 2;
            ball.AddComponent<PyTimelinePresets>().Presets = new[] { grippyBox };
            action = Asset<TimelineAsset>("Launch");
            Clip(action, new Py_Timeline_ImpulseClip_TlData { NewtonSeconds = new Float3(1f, 0f, 0f) }, 0, 1);
            Clip(action, new Py_Timeline_ColliderClip_TlData { Preset = 1 }, 7, 18);
            Clip(action, new Py_Timeline_CollisionClip_TlData { Response = CollisionResponse.CollideRaiseEvents }, 9, 14);
            director = ball.AddComponent<PlayableDirector>();
            director.playableAsset = action;
            director.playOnAwake = true;
            reaction = Asset<TimelineAsset>("Rise");
            Clip(reaction, new Py_Timeline_VelocityChangeClip_TlData { MetresPerSecond = new Float3(0f, 4f, 0f) }, 0, 3);
            ball.AddComponent<TlAlsoPlays>().Timelines.Add(reaction);
            var sensor = Child("Sensor", ball.transform.position).AddComponent<PyContactCueAuthoring>();
            sensor.Sensor = Asset<PyBodyAsset>("Trigger");
            sensor.Sensor.Mode = PyBodyMode.Static;
            sensor.Sensor.BoxSize = new Vector3(6, 4, 6);
            sensor.Rules = new[] { new PyContactCueRule { Receiver = PyContactReceiver.Other, OnlyOther = ball, Timeline = reaction, InstanceKey = 2 } };
            platform = Child("Platform", Vector3.down);
            var floor = Asset<PyBodyAsset>("Lift");
            floor.Mode = PyBodyMode.Kinematic;
            floor.BoxSize = new Vector3(10, 1, 10);
            platform.AddComponent<PyBodyAuthoring>().Body = floor;
            var lift = Asset<TimelineAsset>("Lift");
            Clip(lift, new Py_Timeline_PlatformMoveClip_TlData { ToOffset = new Float3(0, 1, 0), Hold = true }, 0, 16);
            Clip(lift, new Py_Timeline_PlatformRotateClip_TlData { ToDegrees = new Float3(0, 45, 0) }, 4, 30);
            var mover = platform.AddComponent<PlayableDirector>();
            mover.playableAsset = lift;
            mover.playOnAwake = true;
        }

        [TearDown]
        public void TearDown()
        {
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            TlPreview.Clear();
            DestroyTransientObjects(made);
        }

        static string CheckJson(PyTimelineScene source, params string[] fields)
        {
            var folder = Path.Combine(Path.GetTempPath(), "py-json-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                PyTimelineJson.Write(source, folder);
                string json = File.ReadAllText(Path.Combine(folder, "py.rig.json"));
                foreach (string field in fields) StringAssert.Contains("\"" + field + "\"", json);
                return json;
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Test]
        public void SplitImpulseExportsTheReceivingActorInTheRigAndJson()
        {
            var receiver = Child("Remote", new Vector3(10f, 2f, 0f));
            receiver.AddComponent<PyBodyAuthoring>().Body = director.GetComponent<PyBodyAuthoring>().Body;
            director.SetGenericBinding(action.GetOutputTrack(0), receiver);
            Directory.CreateDirectory(Folder);
            string path = Folder + "Split-" + Guid.NewGuid().ToString("N") + ".tlib";
            try
            {
                PyTimelineExport.Export(scene, director, path);
                using var world = new TimelineWorld(File.ReadAllBytes(path));
                Assert.AreNotEqual(0, world.Find("Launch__tl_actor100"));
                Assert.AreNotEqual(0, world.Find("Launch__tl_root011"));
                CheckJson(scene, "Remote", "Launch__tl_actor100", "Launch__tl_root011");
            }
            finally
            {
                File.Delete(path);
                File.Delete(Path.ChangeExtension(path, ".pyrig"));
            }
        }

        [Test]
        public void JsonResolvesActorsAndClipsAndPreservesTheDestination()
        {
            var folder = Path.Combine(Path.GetTempPath(), "py-json-" + Guid.NewGuid().ToString("N"));
            var previous = Selection.objects;
            var previousActive = Selection.activeObject;
            int? selectionGroup = null;
            Directory.CreateDirectory(folder);
            try
            {
                Undo.FlushUndoRecordObjects();
                Undo.IncrementCurrentGroup();
                selectionGroup = Undo.GetCurrentGroup();
                Selection.activeGameObject = scene.gameObject;
                Assert.IsTrue(PyTimelineJson.CanExport);
                scene.enabled = false;
                Assert.IsFalse(PyTimelineJson.CanExport);
                Assert.Throws<InvalidOperationException>(() => PyTimelineJson.Write(folder));
                scene.enabled = true;
                scene.gameObject.SetActive(false);
                Assert.IsFalse(PyTimelineJson.CanExport);
                scene.gameObject.SetActive(true);
                var mover = platform.GetComponent<PlayableDirector>();
                director.playOnAwake = false;
                Assert.IsTrue(PyTimelineJson.CanExport);
                mover.playOnAwake = false;
                Assert.IsFalse(PyTimelineJson.CanExport);
                Assert.Throws<InvalidOperationException>(() => PyTimelineJson.Write(scene, folder));
                mover.playOnAwake = true;
                director.playOnAwake = true;
                Assert.IsTrue(PyTimelineJson.CanExport);
                PyTimelineJson.Write(folder);
                var files = new Dictionary<string, string>();
                foreach (var file in Directory.GetFiles(folder)) files.Add(Path.GetFileName(file), File.ReadAllText(file));
                CollectionAssert.AreEquivalent(new[] { "py.rig.json", "tl.project.json", "Launch.json", "Rise.json", "Lift.json" }, files.Keys);
                StringAssert.Contains("\"key\": \"Ball\"", files["py.rig.json"]);
                StringAssert.Contains("\"timeline\": \"Launch\"", files["py.rig.json"]);
                StringAssert.Contains("\"timeline\": \"Rise\"", files["py.rig.json"]);
                StringAssert.Contains("\"friction\": 0.85", files["py.rig.json"]);
                StringAssert.Contains("NewtonSeconds", files["Launch.json"]);
                StringAssert.Contains("Rise.json", files["tl.project.json"]);
                Assert.Throws<ArgumentException>(() => PyTimelineJson.Write(folder));
                foreach (var item in files)
                {
                    string path = Path.Combine(folder, item.Key);
                    Assert.AreEqual(item.Value, File.ReadAllText(path));
                    File.Delete(path);
                }
                PyTimelineJson.Write(scene, folder);
                foreach (var item in files) Assert.AreEqual(item.Value, File.ReadAllText(Path.Combine(folder, item.Key)));
                Object.DestroyImmediate(director.gameObject);
                Object.DestroyImmediate(platform);
                Assert.IsFalse(PyTimelineJson.CanExport);
            }
            finally
            {
                try
                {
                    if (selectionGroup.HasValue)
                    {
                        Selection.activeObject = previousActive;
                        if (previous.Length > 1) Selection.objects = previous;
                        Undo.FlushUndoRecordObjects();
                        Undo.RevertAllDownToGroup(selectionGroup.Value);
                    }
                }
                finally
                {
                    Directory.Delete(folder, true);
                }
            }
            CollectionAssert.AreEquivalent(previous, Selection.objects);
            Assert.AreEqual(previousActive, Selection.activeObject);
        }

        [Test]
        public void AmbiguousActorNamesLeaveTheJsonDirectoryEmpty()
        {
            var folder = Path.Combine(Path.GetTempPath(), "py-json-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                Child("Ball", Vector3.zero);
                StringAssert.Contains("Ball", Assert.Throws<InvalidOperationException>(() => PyTimelineJson.Write(scene, folder)).Message);
                Assert.IsEmpty(Directory.GetFileSystemEntries(folder));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Test]
        public void FieldSignalsEachPairAndStopsTheWindAfterExit()
        {
            var root = Spawn("Field");
            made.Add(root);
            var field = root.AddComponent<PyTimelineScene>();
            var settings = Asset<PyWorldAsset>("No gravity");
            settings.Capacity = 64;
            settings.Gravity = Vector3.zero;
            root.GetComponent<PyWorldAuthoring>().Settings = settings;
            var ball = Spawn("Ball");
            ball.transform.SetParent(root.transform, false);
            ball.transform.position = Vector3.left * 2;
            var body = ball.AddComponent<PyBodyAuthoring>().Body = Asset<PyBodyAsset>("Ball");
            body.Shape = PyShapeKind.Sphere;
            body.Radius = 0.25f;
            body.LinearDamping = 0;
            var roll = Asset<TimelineAsset>("Roll");
            Clip(roll, new Py_Timeline_ImpulseClip_TlData { NewtonSeconds = new Float3(4, 0, 0) }, 0, 1);
            var owner = ball.AddComponent<PlayableDirector>();
            owner.playableAsset = roll;
            owner.playOnAwake = true;
            var wind = Asset<TimelineAsset>("Wind");
            Clip(wind, new Py_Timeline_ImpulseClip_TlData { NewtonSeconds = new Float3(0, 3, 0) }, 0, 1);
            Clip(wind, new Py_Timeline_ForceClip_TlData { Newtons = new Float3(0, 6, 0) }, 0, 120);
            ball.AddComponent<TlAlsoPlays>().Timelines.Add(wind);
            var zone = Spawn("Fan").AddComponent<PyContactCueAuthoring>();
            zone.transform.SetParent(root.transform, false);
            zone.Sensor = Asset<PyBodyAsset>("Wind zone");
            zone.Sensor.Mode = PyBodyMode.Static;
            zone.Sensor.BoxSize = new Vector3(2, 12, 12);
            zone.Rules = new[]
            {
                new PyContactCueRule { Timeline = wind, Receiver = PyContactReceiver.Other, OnlyOther = ball },
                new PyContactCueRule { Timeline = wind, Action = PyContactAction.Stop, When = PyContactMoment.Exit,
                    Receiver = PyContactReceiver.Other, OnlyOther = ball },
                new PyContactCueRule { Action = PyContactAction.Signal, SignalId = 41, OnlyOther = ball,
                    When = PyContactMoment.Enter | PyContactMoment.Stay | PyContactMoment.Exit },
                new PyContactCueRule { Action = PyContactAction.Signal, SignalId = 42, OnlyOther = ball }
            };
            PyTimelineExport.Export(field, owner, Folder + "Field.tlib");
            CheckJson(field, "action", "signalId");
            var rig = File.ReadAllBytes(Folder + "Field.pyrig");
            Assert.AreEqual(0x36475950u, BitConverter.ToUInt32(rig, 0));
            using var preview = new PyTimelineSimulation(field, owner);
            var entities = preview.Simulation.EntityManager;
            int id = preview.DirectorIndex;
            var source = Array.Find(preview.Actors, a => a.Transform == zone.transform).Entity;
            var frames = new PyPreviewFrame[preview.Actors.Length];
            var physics = new StringBuilder("tick,digest\n");
            var signals = new StringBuilder("tick,digest\n");
            int enter = 0, exit = 0;
            float speed = 0;
            for (int tick = 1; tick <= 120; tick++)
            {
                var stats = preview.Step(frames, 0, true);
                var matches = entities.GetBuffer<PyContactSignal>(source, true);
                Assert.AreEqual(matches.Length, stats.Signals);
                Assert.AreEqual(matches.Length > 0 ? 41 : 0, stats.FirstSignalId);
                var hash = TlStateHash.Begin();
                hash.Int(matches.Length);
                for (int i = 0; i < matches.Length; i++)
                {
                    var signal = matches[i].Value;
                    Assert.AreEqual(tick, signal.Tick);
                    Assert.AreEqual(41 + i, signal.Id);
                    Assert.AreEqual(2 + i, signal.Rule);
                    Assert.AreEqual(entities.GetComponentData<PyBody>(source).Id, signal.Source);
                    Assert.AreEqual(entities.GetComponentData<PyBody>(preview.Actors[id].Entity).Id, signal.Other);
                    Assert.AreEqual(PyContactType.Trigger, signal.Type);
                    Assert.AreEqual(0f, signal.Impulse);
                    if (i == 0 && signal.When == PyContactMoment.Enter) enter = tick;
                    if (signal.When == PyContactMoment.Exit) exit = tick;
                    hash.Lane((ulong)signal.Tick);
                    hash.Int(signal.Source);
                    hash.Int(signal.Other);
                    hash.Int(signal.Id);
                    hash.Int(signal.Rule);
                    hash.Int((int)signal.When);
                    hash.Int((int)signal.Type);
                    hash.Float(signal.Impulse);
                }
                bool inside = enter > 0 && (exit == 0 || tick <= exit);
                Assert.AreEqual(inside ? tick == enter ? 2 : 1 : 0, matches.Length);
                float expected = inside && tick > enter ? tick == enter + 1 ? 3.1f : 0.1f : 0f;
                Assert.AreEqual(expected, frames[id].Velocity.y - speed, 0.0001f, "Wind change at tick " + tick);
                speed = frames[id].Velocity.y;
                physics.Append(tick).Append(',').Append(stats.Digest.ToString("X16")).Append('\n');
                signals.Append(tick).Append(',').Append(hash.Value.ToString("X16")).Append('\n');
            }
            Assert.Greater(enter, 0);
            Assert.Greater(exit, enter + 1);
            Assert.Less(exit, 120);
            using var cache = new PyPreviewCache(field, owner);
            cache.Seek(119, false, false);
            Assert.AreEqual(0, cache.Stats(119).Signals);
            Assert.AreEqual(0, cache.Seek(enter - 1, false, false).Steps);
            Assert.AreEqual(2, cache.Stats(enter - 1).Signals);
            Assert.AreEqual(41, cache.Stats(enter - 1).FirstSignalId);
            Assert.AreEqual(1, cache.Stats(exit - 1).Signals);
            Assert.AreEqual(0, cache.Stats(exit).Signals);
            File.WriteAllText(Folder + "Field.csv", physics.ToString());
            File.WriteAllText(Folder + "Field.signals.csv", signals.ToString());
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void OpposingActionsFollowContactThenRuleOrder(bool splitSensors, bool stopFirst)
        {
            var first = scene.GetComponentInChildren<PyContactCueAuthoring>();
            var second = first;
            PyContactCueRule Command(bool stop) => new PyContactCueRule
            {
                Action = stop ? PyContactAction.Stop : PyContactAction.Start,
                Receiver = PyContactReceiver.Other, OnlyOther = director.gameObject, Timeline = reaction
            };
            PyContactCueRule Signal(int id) => new PyContactCueRule
            {
                Action = PyContactAction.Signal, SignalId = id, OnlyOther = director.gameObject
            };
            if (splitSensors)
            {
                second = Child("Second", first.transform.position).AddComponent<PyContactCueAuthoring>();
                second.Sensor = first.Sensor;
                first.Rules = new[] { Command(stopFirst), Signal(11) };
                second.Rules = new[] { Command(!stopFirst), Signal(12) };
            }
            else first.Rules = new[] { Command(stopFirst), Signal(11), Command(!stopFirst), Signal(12) };

            using var preview = new PyTimelineSimulation(scene, director);
            var frames = new PyPreviewFrame[preview.Actors.Length];
            var stats = preview.Step(frames, 0, true);
            Assert.AreEqual(2, stats.Signals);
            var entities = preview.Simulation.EntityManager;
            var a = Array.Find(preview.Actors, actor => actor.Transform == first.transform).Entity;
            var b = Array.Find(preview.Actors, actor => actor.Transform == second.transform).Entity;
            var signalA = entities.GetBuffer<PyContactSignal>(a, true)[0].Value;
            var signalB = entities.GetBuffer<PyContactSignal>(b, true)[splitSensors ? 0 : 1].Value;
            Assert.AreEqual(11, signalA.Id);
            Assert.AreEqual(12, signalB.Id);
            Assert.AreEqual(signalA.Other, signalB.Other);
            Assert.AreEqual(splitSensors, signalA.Source != signalB.Source);
            bool starts = signalA.Source <= signalB.Source ? stopFirst : !stopFirst;
            Assert.AreEqual(0, preview.Step(frames, 0, true).Signals);
            float speed = frames[preview.DirectorIndex].Velocity.y;
            if (starts) Assert.Greater(speed, 3f);
            else Assert.Less(speed, 0f);
        }

        [Test]
        public void InvalidContactActionsFailBeforeBakingOrReplacingAnExport()
        {
            var rule = scene.GetComponentInChildren<PyContactCueAuthoring>().Rules[0];
            rule.Action = PyContactAction.Stop;
            StringAssert.Contains("Instance Key", Assert.Throws<InvalidOperationException>(() =>
                PyTimelineExport.Export(scene, director, Folder + "InvalidAction.tlib")).Message);
            rule.Action = PyContactAction.Signal;
            StringAssert.Contains("Signal Id", Assert.Throws<InvalidOperationException>(() =>
                PyTimelineExport.Export(scene, director, Folder + "InvalidAction.tlib")).Message);
            rule.SignalId = 21;
            StringAssert.Contains("Clear Timeline", Assert.Throws<InvalidOperationException>(() =>
                PyTimelineExport.Export(scene, director, Folder + "InvalidAction.tlib")).Message);
        }

        [Test]
        public void ExportIncludesContactReactionPlatformAndBodyPresets()
        {
            PyTimelineExport.Export(scene, director, Folder + "Yard.tlib");
            var first = File.ReadAllBytes(Folder + "Yard.pyrig");
            PyTimelineExport.Export(scene, director, Folder + "Yard.tlib");
            CollectionAssert.AreEqual(first, File.ReadAllBytes(Folder + "Yard.pyrig"));
            using var preview = new PyTimelineSimulation(scene, director);
            int lift = Array.FindIndex(preview.Actors, a => a.Transform == platform.transform);
            int ball = preview.DirectorIndex;
            Assert.AreEqual(3, preview.Actors.Length);
            Assert.GreaterOrEqual(lift, 0);
            var frames = new PyPreviewFrame[3];
            var trace = new StringBuilder("tick,digest\n");
            for (int i = 0; i < 120; i++)
            {
                var stats = preview.Step(frames, 0, true);
                if (i == 0) Assert.Greater(stats.Triggers, 0);
                if (i == 1) Assert.Greater(frames[ball].Velocity.y, 3f);
                Assert.AreEqual(i >= 7 && i < 18 ? 1 : 0, frames[ball].Preset);
                Assert.AreEqual(i >= 9 && i < 14 ? CollisionResponse.CollideRaiseEvents : CollisionResponse.Collide, frames[ball].Response);
                if (i == 15) Assert.Greater(frames[lift].Rotation.y, 0f);
                if (i >= 30)
                {
                    Assert.AreEqual(0f, frames[lift].Position.y, 0.0001f);
                    Assert.AreEqual(0f, frames[lift].Rotation.y, 0.0001f);
                }
                trace.Append(i + 1).Append(',').Append(stats.Digest.ToString("X16")).Append('\n');
            }
            File.WriteAllText(Folder + "Yard.csv", trace.ToString());
        }

        [Test]
        public void CarriesRunsJumpsDashesAndCrouchesOnAnAnimatedPlatform()
        {
            platform.GetComponent<PyBodyAuthoring>().Body.BoxSize = new Vector3(40, 1, 40);
            var basic = Child("Rider", new Vector3(-4, -0.49f, 0)).AddComponent<PyCharacterAuthoring>();
            basic.Character = Asset<PyCharacterAsset>("Rider capsule");
            var runner = Child("Runner", new Vector3(4, -0.49f, 0)).AddComponent<PyCharacterAuthoring>();
            runner.Character = Asset<PyCharacterAsset>("Runner capsule");
            runner.Character.Gravity = new Vector3(0, -31, 0);
            runner.Character.GroundMaxSpeed = 7;
            runner.Character.JumpSpeed = 8;
            runner.Platformer = Asset<PyPlatformerAsset>("Runner abilities");
            runner.Platformer.DashSpeed = 24;
            runner.Platformer.CrouchHeight = 1.35f;
            var run = Asset<TimelineAsset>("Run");
            Clip(run, new Py_Timeline_MovementClip_TlData { Forward = 1 }, 15, 74);
            Clip(run, new Py_Timeline_JumpClip_TlData(), 26, 29);
            Clip(run, new Py_Timeline_DashClip_TlData(), 38, 41);
            Clip(run, new Py_Timeline_CrouchClip_TlData(), 88, 100);
            var driver = runner.gameObject.AddComponent<PlayableDirector>();
            driver.playableAsset = run;
            driver.playOnAwake = true;
            PyTimelineExport.Export(scene, driver, Folder + "Runner.tlib");
            using var preview = new PyTimelineSimulation(scene, driver);
            var id = preview.DirectorIndex;
            var entity = preview.Actors[id].Entity;
            var rider = Array.FindIndex(preview.Actors, a => a.Transform == basic.transform);
            var frames = new PyPreviewFrame[preview.Actors.Length];
            var trace = new StringBuilder("tick,digest\n");
            var controllers = new StringBuilder("tick,digest\n");
            var entities = preview.Simulation.EntityManager;
            for (int i = 0; i < 120; i++)
            {
                var stats = preview.Step(frames, 0, true);
                var state = entities.GetComponentData<PyCharacterState>(entity);
                var profile = entities.GetComponentData<PyPlatformerState>(entity).Value;
                var hash = TlStateHash.Begin();
                CharacterHash(ref hash, entities.GetComponentData<PyCharacterState>(preview.Actors[rider].Entity));
                CharacterHash(ref hash, state);
                hash.Column(profile);
                controllers.Append(i + 1).Append(',').Append(hash.Value.ToString("X16")).Append('\n');
                if (i == 15)
                {
                    Assert.Greater(frames[rider].Position.y, 0.3f);
                    Assert.Greater(frames[id].Position.y, 0.3f);
                }
                if (i == 25)
                {
                    var opposite = entities.GetComponentData<PyCharacterState>(preview.Actors[rider].Entity);
                    Assert.Greater(state.Velocity.z + opposite.Velocity.z, 2f, "The rider at the opposite radius cancels the lift rotation.");
                }
                if (i == 26) Assert.Greater(state.Velocity.y, 5f);
                if (i == 38) Assert.AreEqual(PlatformerMode.Dash, profile.Mode);
                if (i == 95) Assert.IsTrue(profile.Crouched);
                if (i == 110) Assert.IsFalse(profile.Crouched);
                trace.Append(i + 1).Append(',').Append(stats.Digest.ToString("X16")).Append('\n');
            }
            File.WriteAllText(Folder + "Runner.csv", trace.ToString());
            File.WriteAllText(Folder + "Runner.controller.csv", controllers.ToString());
        }

        static void CharacterHash(ref TlStateHash hash, PyCharacterState state)
        {
            hash.Column(state.Velocity);
            hash.Column(state.GroundNormal);
            hash.Int(state.IsGrounded ? 1 : 0);
        }

        [Test]
        public void RejectsMissingPlatformerAndUnmappedEnvironment()
        {
            var runner = Child("Runner", Vector3.up).AddComponent<PyCharacterAuthoring>();
            runner.Character = Asset<PyCharacterAsset>("Runner");
            var run = Asset<TimelineAsset>("Run");
            Clip(run, new Py_Timeline_DashClip_TlData(), 1, 2);
            var driver = runner.gameObject.AddComponent<PlayableDirector>();
            driver.playableAsset = run;
            driver.playOnAwake = true;
            StringAssert.Contains("Platformer profile", Assert.Throws<InvalidOperationException>(() =>
                PyTimelineExport.Export(scene, driver, Folder + "BadDash.tlib")).Message);
            runner.Platformer = Asset<PyPlatformerAsset>("Abilities");
            Child("Gravity", Vector3.zero).AddComponent<PyPlatformerZoneAuthoring>();
            StringAssert.Contains(nameof(PyPlatformerZoneAuthoring), Assert.Throws<InvalidOperationException>(() =>
                PyTimelineExport.Export(scene, driver, Folder + "BadZone.tlib")).Message);
        }

        [Test]
        public void DrivesSteersSlidesAndBrakesOnFourWheels()
        {
            var road = Child("Road", new Vector3(45, -0.5f, 0)).AddComponent<PyBodyAuthoring>();
            road.Body = Asset<PyBodyAsset>("Asphalt");
            road.Body.Mode = PyBodyMode.Static;
            road.Body.BoxSize = new Vector3(80, 1, 120);
            var car = Child("Car", new Vector3(45, 0.8f, -10)).AddComponent<PyVehicleAuthoring>();
            car.Vehicle = Asset<PyVehicleAsset>("Four wheels");
            car.Vehicle.EngineMaxTorque = 420;
            car.Vehicle.LinearDamping = 0.04f;
            car.Vehicle.AngularDamping = 0.02f;
            var hub = Child("Hub", Vector3.zero).transform;
            hub.SetParent(car.transform, false);
            car.gameObject.AddComponent<PyWheelVisuals>().Hubs = new[] { hub, null, null, null };
            var drive = Asset<TimelineAsset>("Drive");
            Clip(drive, new Py_Timeline_AccelerationClip_TlData { Throttle = 1f }, 10, 138);
            Clip(drive, new Py_Timeline_SteeringClip_TlData { Turn = 0.35f }, 52, 117);
            Clip(drive, new Py_Timeline_HandbrakeClip_TlData { Pressure = 1f }, 138, 159);
            Clip(drive, new Py_Timeline_BrakeClip_TlData { Pressure = 0.85f }, 160, 213);
            var driver = car.gameObject.AddComponent<PlayableDirector>();
            driver.playableAsset = drive;
            driver.playOnAwake = true;
            PyTimelineExport.Export(scene, driver, Folder + "Drive.tlib");
            using var preview = new PyTimelineSimulation(scene, driver);
            var id = preview.DirectorIndex;
            var entity = preview.Actors[id].Entity;
            var frames = new PyPreviewFrame[preview.Actors.Length];
            var trace = new StringBuilder("tick,digest\n");
            var controllers = new StringBuilder("tick,digest\n");
            var entities = preview.Simulation.EntityManager;
            for (int i = 0; i < 240; i++)
            {
                var stats = preview.Step(frames, 0, true);
                var state = entities.GetComponentData<PyVehicleState>(entity);
                var wheels = entities.GetBuffer<PyWheel>(entity, true);
                Assert.AreEqual(4, wheels.Length);
                var hash = VehicleDigest.Mix(VehicleDigest.Start, state.State);
                foreach (var wheel in wheels)
                {
                    hash = VehicleDigest.Mix(hash, wheel.State);
                    hash = VehicleDigest.Mix(hash, wheel.Contact.MotorTorque);
                    hash = VehicleDigest.Mix(hash, wheel.Contact.BrakeTorque);
                }
                hash = VehicleDigest.Mix(hash, state.Telemetry.ThrottlePosition);
                hash = VehicleDigest.Mix(hash, state.Telemetry.BrakePosition);
                hash = VehicleDigest.Mix(hash, state.Telemetry.RelativeForwardSpeed);
                if (i == 45) Assert.Greater(state.Telemetry.ThrottlePosition, 0.9f);
                if (i == 90) Assert.Greater(Mathf.Abs(state.State.SteeringPosition), 0.05f);
                if (i == 137) Assert.Greater(frames[id].Position.z, -8);
                if (i == 148) Assert.Greater(wheels[2].Contact.BrakeTorque, wheels[0].Contact.BrakeTorque);
                if (i == 166) Assert.Greater(wheels[0].Contact.BrakeTorque, 100f);
                trace.Append(i + 1).Append(',').Append(stats.Digest.ToString("X16")).Append('\n');
                controllers.Append(i + 1).Append(',').Append(VehicleDigest.Finish(hash).ToString("X16")).Append('\n');
            }
            File.WriteAllText(Folder + "Drive.csv", trace.ToString());
            File.WriteAllText(Folder + "Drive.controller.csv", controllers.ToString());
        }

        [Test]
        public void RejectsInvalidVehicleInputsBeforePublishing()
        {
            var car = Child("Car", new Vector3(10, 1, 0)).AddComponent<PyVehicleAuthoring>();
            car.Vehicle = Asset<PyVehicleAsset>("Car");
            var drive = Asset<TimelineAsset>("Invalid Drive");
            Clip(drive, new Py_Timeline_JumpClip_TlData(), 1, 3);
            var driver = car.gameObject.AddComponent<PlayableDirector>();
            driver.playableAsset = drive;
            driver.playOnAwake = true;
            StringAssert.Contains("cannot run on the vehicle", Assert.Throws<InvalidOperationException>(() =>
                PyTimelineExport.Export(scene, driver, Folder + "BadDrive.tlib")).Message);
            var visuals = car.gameObject.AddComponent<PyWheelVisuals>();
            visuals.Hubs = Array.Empty<Transform>();
            StringAssert.Contains("wheel visuals", Assert.Throws<InvalidOperationException>(() =>
                PyTimelineExport.Export(scene, driver, Folder + "BadDrive.tlib")).Message);
            visuals.enabled = false;
            car.Vehicle.Wheels = Array.Empty<PyWheelPlacement>();
            StringAssert.Contains("wheels", Assert.Throws<InvalidOperationException>(() =>
                PyTimelineExport.Export(scene, driver, Folder + "BadDrive.tlib")).Message);
        }

        [Test]
        public void RestoresTwoDifferentWheelTablesAndCrouchCapsulesInOneScene()
        {
            var road = Child("Road", new Vector3(25, -0.5f, 0)).AddComponent<PyBodyAuthoring>();
            road.Body = Asset<PyBodyAsset>("Road");
            road.Body.Mode = PyBodyMode.Static;
            road.Body.BoxSize = new Vector3(30, 1, 60);
            var waiting = Child("Waiting", new Vector3(26, 0.8f, -4)).AddComponent<PyVehicleAuthoring>();
            waiting.Vehicle = Asset<PyVehicleAsset>("Waiting car");
            var left = Child("Left", new Vector3(14, 0.01f, 0)).AddComponent<PyCharacterAuthoring>();
            left.Character = Asset<PyCharacterAsset>("Left capsule");
            left.Platformer = Asset<PyPlatformerAsset>("Left stance");
            left.Platformer.CrouchHeight = 1.45f;
            var moving = Child("Moving", new Vector3(20, 0.8f, -4)).AddComponent<PyVehicleAuthoring>();
            moving.Vehicle = Asset<PyVehicleAsset>("Moving car");
            moving.Vehicle.TorqueCurve = new[] { 0.4f, 0.65f, 1f, 0.9f };
            moving.Vehicle.ForwardGears = new[] { 4.1f, 2.7f, 1.4f };
            var right = Child("Right", new Vector3(16, 0.01f, 0)).AddComponent<PyCharacterAuthoring>();
            right.Character = Asset<PyCharacterAsset>("Right capsule");
            right.Platformer = Asset<PyPlatformerAsset>("Right stance");
            right.Platformer.CrouchHeight = 1.1f;
            var drive = Asset<TimelineAsset>("Cruise");
            Clip(drive, new Py_Timeline_AccelerationClip_TlData { Throttle = 0.8f }, 5, 85);
            var driver = moving.gameObject.AddComponent<PlayableDirector>();
            driver.playableAsset = drive;
            driver.playOnAwake = true;
            var crouch = Asset<TimelineAsset>("Duck");
            Clip(crouch, new Py_Timeline_CrouchClip_TlData(), 10, 50);
            var duck = right.gameObject.AddComponent<PlayableDirector>();
            duck.playableAsset = crouch;
            duck.playOnAwake = true;
            PyTimelineExport.Export(scene, driver, Folder + "Mixed.tlib");
            CheckJson(scene, "character", "profile", "vehicle", "wheels", "table");
            using var preview = new PyTimelineSimulation(scene, driver);
            var frames = new PyPreviewFrame[preview.Actors.Length];
            var entities = preview.Simulation.EntityManager;
            var stance = Array.FindIndex(preview.Actors, a => a.Transform == right.transform);
            var parked = Array.FindIndex(preview.Actors, a => a.Transform == waiting.transform);
            var trace = new StringBuilder("tick,digest\n");
            for (int i = 0; i < 120; i++)
            {
                var stats = preview.Step(frames, 0, true);
                var profile = entities.GetComponentData<PyPlatformerState>(preview.Actors[stance].Entity).Value;
                if (i == 20) Assert.IsTrue(profile.Crouched);
                if (i == 70) Assert.IsFalse(profile.Crouched);
                trace.Append(i + 1).Append(',').Append(stats.Digest.ToString("X16")).Append('\n');
            }
            Assert.Greater(frames[preview.DirectorIndex].Position.z, -3);
            Assert.AreEqual(-4, frames[parked].Position.z, 0.25f);
            File.WriteAllText(Folder + "Mixed.csv", trace.ToString());
        }

        [Test]
        public void DefaultJointOrderUsesEndpointsThenHierarchyAndMatchesExplicitOrder()
        {
            PyBodyAuthoring Body(string name, float height)
            {
                var actor = Child(name, new Vector3(20, height, 0)).AddComponent<PyBodyAuthoring>();
                actor.Body = Asset<PyBodyAsset>(name);
                actor.Body.Mode = PyBodyMode.Dynamic;
                actor.Body.CollidesWith = 0;
                return actor;
            }
            PyJointAuthoring Joint(string name, PyBodyAuthoring a, PyBodyAuthoring b, float x)
            {
                var group = Child(name, Vector3.zero);
                var link = Child("Socket", Vector3.zero).AddComponent<PyJointAuthoring>();
                link.transform.SetParent(group.transform, false);
                link.Kind = PyJointKind.BallSocket;
                link.BodyA = a;
                link.BodyB = b;
                link.AnchorA = new Vector3(x, -0.5f, 0);
                link.AnchorB = new Vector3(x, 0.5f, 0);
                return link;
            }
            (byte[] Rig, string Trace) Capture()
            {
                PyTimelineExport.Export(scene, director, Folder + "OrderChain.tlib");
                using var simulation = new PyTimelineSimulation(scene, director);
                var frames = new PyPreviewFrame[simulation.Actors.Length];
                var trace = new StringBuilder("tick,digest\n");
                for (int i = 0; i < 60; i++)
                    trace.Append(i + 1).Append(',').Append(simulation.Step(frames, 0, true).Digest.ToString("X16")).Append('\n');
                return (File.ReadAllBytes(Folder + "OrderChain.pyrig"), trace.ToString());
            }

            var pivot = Body("Pivot", 4f);
            pivot.Body.Mode = PyBodyMode.Static;
            var upper = Body("Upper", 3f);
            var lower = Body("Lower", 2f);
            lower.Body.Mass = 2f;
            lower.Body.InitialLinearVelocity = Vector3.right * 2f;
            var tail = Joint("Tail", upper, lower, 0);
            var left = Joint("Left", pivot, upper, -0.2f);
            var right = Joint("Right", pivot, upper, 0.2f);
            var baseline = Capture();
            left.Order = -2;
            right.Order = -1;
            var explicitOrder = Capture();
            CollectionAssert.AreEqual(baseline.Rig, explicitOrder.Rig);
            Assert.AreEqual(baseline.Trace, explicitOrder.Trace);

            right.transform.parent.SetSiblingIndex(left.transform.parent.GetSiblingIndex());
            left.Order = right.Order = 0;
            var reordered = Capture();
            CollectionAssert.AreNotEqual(baseline.Rig, reordered.Rig);
            right.Order = -2;
            left.Order = -1;
            var explicitSwap = Capture();
            CollectionAssert.AreEqual(reordered.Rig, explicitSwap.Rig);
            Assert.AreEqual(reordered.Trace, explicitSwap.Trace);
            tail.Order = -3;
            var overridden = Capture();
            Assert.AreNotEqual(reordered.Trace, overridden.Trace);
            tail.Order = left.Order = right.Order = 0;
            var repeated = Capture();
            CollectionAssert.AreEqual(reordered.Rig, repeated.Rig);
            Assert.AreEqual(reordered.Trace, repeated.Trace);
            File.WriteAllText(Folder + "OrderChain.csv", repeated.Trace);
        }

        [Test]
        public void KeepsAuthoredJointsAndRestoresHeldDrives()
        {
            var frame = Child("Pivot", new Vector3(8, 5, 0)).AddComponent<PyBodyAuthoring>();
            frame.Body = Asset<PyBodyAsset>("Stand");
            frame.Body.Mode = PyBodyMode.Static;
            frame.Body.CollidesWith = 0;
            var weight = Child("Bob", new Vector3(8, 3, 0)).AddComponent<PyBodyAuthoring>();
            weight.Body = Asset<PyBodyAsset>("Pendulum");
            weight.Body.BoxSize = new Vector3(0.6f, 2.5f, 0.6f);
            var hinge = weight.gameObject.AddComponent<PyJointAuthoring>();
            hinge.BodyA = frame;
            hinge.BodyB = weight;
            hinge.Kind = PyJointKind.Hinge;
            hinge.AnchorB = Vector3.up * 2;
            hinge.AxisA = hinge.AxisB = Vector3.forward;
            hinge.ReferenceA = hinge.ReferenceB = Vector3.right;
            hinge.Order = -1;
            var turns = Asset<TimelineAsset>("Swing");
            Clip(turns, new Py_Timeline_JointMotorClip_TlData { Speed = 120, MaxEffort = 60, Hold = true }, 0, 8);
            Clip(turns, new Py_Timeline_JointLimitsClip_TlData { Minimum = -60, Maximum = 60 }, 0, 12);
            Clip(turns, new Py_Timeline_JointResetClip_TlData(), 16, 17);
            Clip(turns, new Py_Timeline_JointServoClip_TlData { Target = -15, Stiffness = 60, Damping = 10, MaxEffort = 30 }, 20, 40);
            Clip(turns, new Py_Timeline_JointEnabledClip_TlData { Enabled = false }, 42, 44);
            var pivot = weight.gameObject.AddComponent<PlayableDirector>();
            pivot.playableAsset = turns;
            pivot.playOnAwake = true;
            var rope = Child("Safety rope", Vector3.zero).AddComponent<PyJointAuthoring>();
            rope.Kind = PyJointKind.Rope;
            rope.BodyA = frame;
            rope.BodyB = weight;
            rope.Maximum = 3;
            PyTimelineExport.Export(scene, director, Folder + "Hinge.tlib");
            CheckJson(scene, "bodyA", "bodyB", "frameA", "motorSpeed");
            using var preview = new PyTimelineSimulation(scene, director);
            var frames = new PyPreviewFrame[preview.Actors.Length];
            int bob = Array.FindIndex(preview.Actors, a => a.Transform == weight.transform);
            Assert.GreaterOrEqual(bob, 0);
            var trace = new StringBuilder("tick,digest\n");
            for (int i = 0; i < 120; i++)
            {
                var stats = preview.Step(frames, 0, true);
                var joint = preview.Simulation.EntityManager.GetComponentData<PyJoint>(preview.Actors[bob].Entity).Constraint;
                Assert.AreEqual(i < 16 ? 1 : 0, joint.EnableMotor, $"Motor at {i}");
                Assert.AreEqual(i < 12 ? 1 : 0, joint.EnableLimit, $"Limit at {i}");
                Assert.AreEqual(i >= 20 && i < 40 ? 1 : 0, joint.EnableDrive, $"Servo at {i}");
                Assert.AreEqual(i == 42 || i == 43 ? 0 : 1, joint.Enabled, $"Enabled at {i}");
                if (i == 15) Assert.Greater(Mathf.Abs(frames[bob].Position.x - 8), 0.1f);
                trace.Append(i + 1).Append(',').Append(stats.Digest.ToString("X16")).Append('\n');
            }
            File.WriteAllText(Folder + "Hinge.csv", trace.ToString());
        }

        [Test]
        public void ExportDuringPreviewUsesTheRestPoseAndRestoresThePlayhead()
        {
            var rest = director.transform.position;
            PyTimelineExport.Export(scene, director, Folder + "Rest.tlib");
            AnimationMode.StartAnimationMode();
            try
            {
                director.time = 15 / 60d;
                director.Evaluate();
                FinishSeek();
                var shown = director.transform.position;
                Assert.Greater(Vector3.Distance(rest, shown), 0.1f);
                PyTimelineExport.Export(scene, director, Folder + "Scrubbed.tlib");
                FinishSeek();
                Assert.Less(Vector3.Distance(shown, director.transform.position), 0.000001f);
                CollectionAssert.AreEqual(File.ReadAllBytes(Folder + "Rest.pyrig"), File.ReadAllBytes(Folder + "Scrubbed.pyrig"));
                CollectionAssert.AreEqual(File.ReadAllBytes(Folder + "Rest.tlib"), File.ReadAllBytes(Folder + "Scrubbed.tlib"));
            }
            finally
            {
                AnimationMode.StopAnimationMode();
                TlPreview.Clear();
            }
            Assert.AreEqual(rest, director.transform.position);
        }

        static void FinishSeek()
        {
            for (int i = 0; i < 16 && PyTimelinePreview.IsSeeking; i++) PyTimelinePreview.Continue();
            Assert.IsNull(PyTimelinePreview.Error);
            Assert.AreEqual(15, PyTimelinePreview.Current.Displayed);
        }

        [Test]
        public void UnusedAndEmptyCharacterListsKeepTheOriginalRigLayout()
        {
            var actor = Child("Walker", new Vector3(12, 2, 0));
            var stand = Asset<PyCharacterAsset>("Standing");
            actor.AddComponent<PyCharacterAuthoring>().Character = stand;
            byte[] Bake()
            {
                PyTimelineExport.Export(scene, director, Folder + "Walker.tlib");
                return File.ReadAllBytes(Folder + "Walker.pyrig");
            }
            byte[] original = Bake();
            string originalJson = CheckJson(scene, "character");
            StringAssert.DoesNotContain("\"capsules\"", originalJson);
            var palette = actor.AddComponent<PyCharacterPresets>();
            CollectionAssert.AreEqual(original, Bake());
            Assert.AreEqual(originalJson, CheckJson(scene, "character"));
            palette.Presets = new[] { stand };
            CollectionAssert.AreEqual(original, Bake());
            Assert.AreEqual(originalJson, CheckJson(scene, "character"));
            palette.Presets = Array.Empty<PyCharacterAsset>();
            var originalOnly = Asset<TimelineAsset>("Original only");
            Clip(originalOnly, new Py_Timeline_ShapeClip_TlData(), 1, 5);
            var owner = actor.AddComponent<PlayableDirector>();
            owner.playableAsset = originalOnly;
            owner.playOnAwake = true;
            var plain = Bake();
            Assert.AreEqual(BitConverter.ToUInt32(original, 0), BitConverter.ToUInt32(plain, 0));
            StringAssert.DoesNotContain("\"capsules\"", CheckJson(scene, "character"));
            using var sample = new PyTimelineSimulation(scene, director);
            var baked = Array.Find(sample.Actors, item => item.Transform == actor.transform);
            Assert.IsFalse(baked.CapsuleRequests);
            Assert.IsFalse(sample.Simulation.EntityManager.HasComponent<PyCharacterCapsuleRequest>(baked.Entity));
        }

        [Test]
        public void ShapeExportChecksTheSelectedCharacterSlotBeforeReplacingFiles()
        {
            var actor = Child("Pilot", new Vector3(9, 1, 0));
            var character = actor.AddComponent<PyCharacterAuthoring>();
            character.Character = Asset<PyCharacterAsset>("Pilot capsule");
            var presets = actor.AddComponent<PyCharacterPresets>();
            presets.Presets = new[] { Asset<PyCharacterAsset>("Flight") };
            var flight = Asset<TimelineAsset>("Flight path");
            Clip(flight, new Py_Timeline_ShapeClip_TlData { Preset = 2 }, 10, 20);
            var player = actor.AddComponent<PlayableDirector>();
            player.playableAsset = flight;
            player.playOnAwake = true;
            string path = Folder + "BadCharacter.tlib";
            Directory.CreateDirectory(Folder);
            File.WriteAllText(path, "keep");
            StringAssert.Contains("Character preset", Assert.Throws<InvalidOperationException>(() =>
                PyTimelineExport.Export(scene, player, path)).Message);
            Assert.AreEqual("keep", File.ReadAllText(path));
            var track = (TlTrack)flight.GetOutputTrack(0);
            track.Template = new Py_Timeline_MovementClip_TlData();
            StringAssert.Contains("template", Assert.Throws<InvalidOperationException>(() =>
                PyTimelineExport.Export(scene, player, path)).Message);
            Assert.AreEqual("keep", File.ReadAllText(path));
            track.Template = new Py_Timeline_ShapeClip_TlData();
            presets.enabled = false;
            StringAssert.Contains("disabled", Assert.Throws<InvalidOperationException>(() =>
                PyTimelineExport.Export(scene, player, path)).Message);
            Assert.AreEqual("keep", File.ReadAllText(path));
        }

        [Test]
        public void BlockedCharacterReleaseWaitsForTheBarWhenSeekingBothWays()
        {
            var actor = Child("Glider", new Vector3(10, 2, 0));
            var runner = actor.AddComponent<PyCharacterAuthoring>();
            runner.Character = Asset<PyCharacterAsset>("Standing");
            runner.Character.Height = 2;
            runner.Character.Radius = 0.375f;
            runner.Character.Gravity = Vector3.zero;
            var low = Asset<PyCharacterAsset>("Gliding");
            low.Height = 1;
            low.Radius = 0.5f;
            actor.AddComponent<PyCharacterPresets>().Presets = new[] { low };
            var slide = Asset<TimelineAsset>("Glide");
            Clip(slide, new Py_Timeline_ShapeClip_TlData { Preset = 1 }, 3, 10);
            var player = actor.AddComponent<PlayableDirector>();
            player.playableAsset = slide;
            player.playOnAwake = true;
            var bar = Child("Bar", new Vector3(10, 7.75f, 0));
            var roof = bar.AddComponent<PyBodyAuthoring>();
            roof.Body = Asset<PyBodyAsset>("Bar");
            roof.Body.Mode = PyBodyMode.Kinematic;
            roof.Body.BoxSize = new Vector3(2, 0.5f, 2);
            var gate = Asset<TimelineAsset>("Gate");
            var down = new Float3(0, -4, 0);
            Clip(gate, new Py_Timeline_PlatformMoveClip_TlData { FromOffset = down, ToOffset = down }, 6, 17);
            var mover = bar.AddComponent<PlayableDirector>();
            mover.playableAsset = gate;
            mover.playOnAwake = true;
            using var cache = new PyPreviewCache(scene, player);
            foreach (int tick in new[] { 22, 14, 7, 1, 14, 22 })
            {
                cache.Seek(tick, false, false);
                var frame = cache.Frame(tick, cache.DirectorIndex);
                Assert.AreEqual(tick >= 3 && tick < 17 ? 1 : 0, frame.Preset, $"Tick {tick}");
                Assert.AreEqual(2f, frame.Position.y, 0.0001f);
            }
        }

        [Test]
        public void ShapeOverridesCrouchUntilTheClipEndsThenUsesTheCurrentStance()
        {
            var ground = Child("Ground", new Vector3(-12, -0.5f, 0));
            var road = ground.AddComponent<PyBodyAuthoring>();
            road.Body = Asset<PyBodyAsset>("Road");
            road.Body.Mode = PyBodyMode.Static;
            road.Body.BoxSize = new Vector3(8, 1, 8);
            var actor = Child("Skater", new Vector3(-12, 0.01f, 0));
            var runner = actor.AddComponent<PyCharacterAuthoring>();
            runner.Character = Asset<PyCharacterAsset>("Standing");
            runner.Character.Height = 2;
            runner.Character.Radius = 0.375f;
            runner.Platformer = Asset<PyPlatformerAsset>("Stances");
            runner.Platformer.CrouchHeight = 1.35f;
            var slide = Asset<PyCharacterAsset>("Sliding");
            slide.Height = 1;
            slide.Radius = 0.5f;
            actor.AddComponent<PyCharacterPresets>().Presets = new[] { slide };
            var duck = Asset<TimelineAsset>("Duck");
            Clip(duck, new Py_Timeline_CrouchClip_TlData(), 10, 50);
            Clip(duck, new Py_Timeline_ShapeClip_TlData { Preset = 1 }, 10, 30);
            var player = actor.AddComponent<PlayableDirector>();
            player.playableAsset = duck;
            player.playOnAwake = true;
            using var cache = new PyPreviewCache(scene, player);
            cache.Seek(70, false, false);
            foreach (int tick in new[] { 8, 10, 29, 30, 45, 65 })
            {
                Assert.IsTrue(cache.TryShape(cache.Frame(tick, cache.DirectorIndex), out var geometry));
                float height = tick < 10 || tick >= 50 ? 2 : tick < 30 ? slide.Height : runner.Platformer.CrouchHeight;
                Assert.AreEqual(height, 2 * (geometry.Size.x + geometry.Size.y), 0.00001f, $"Tick {tick}");
            }
        }

        [Test]
        public void SharedShapeTrackBakesSeparateCapsulesAndSeeksBackToTheOriginal()
        {
            var stand = Asset<PyCharacterAsset>("Standing");
            stand.Radius = 0.35f;
            stand.Height = 2;
            var slide = Asset<TimelineAsset>("Slide");
            Clip(slide, new Py_Timeline_ShapeClip_TlData { Preset = 1 }, 4, 12);
            Clip(slide, new Py_Timeline_ShapeClip_TlData { Preset = 2 }, 13, 15);

            PlayableDirector Runner(string label, float x, float radius)
            {
                var runner = Child(label, new Vector3(x, 3, 0));
                runner.AddComponent<PyCharacterAuthoring>().Character = stand;
                var low = Asset<PyCharacterAsset>(label + " low");
                low.Radius = radius;
                low.Height = 1.1f;
                runner.AddComponent<PyCharacterPresets>().Presets = new[] { low, low };
                var player = runner.AddComponent<PlayableDirector>();
                player.playableAsset = slide;
                player.playOnAwake = true;
                return player;
            }

            var left = Runner("Left", -6, 0.5f);
            var right = Runner("Right", 6, 0.25f);
            using var rig = JsonDocument.Parse(CheckJson(scene, "capsules", "height", "radius"));
            Assert.AreEqual(7, rig.RootElement.GetProperty("version").GetInt32());
            void CheckSlots(string key, float radius)
            {
                foreach (var actor in rig.RootElement.GetProperty("actors").EnumerateArray())
                {
                    if (actor.GetProperty("key").GetString() != key) continue;
                    var slots = actor.GetProperty("character").GetProperty("capsules");
                    Assert.AreEqual(2, slots.GetArrayLength());
                    foreach (var slot in slots.EnumerateArray())
                    {
                        Assert.AreEqual(radius, slot.GetProperty("radius").GetSingle());
                        Assert.AreEqual(1.1f, slot.GetProperty("height").GetSingle());
                    }
                    return;
                }
                Assert.Fail("Missing character " + key);
            }
            CheckSlots("Left", 0.5f);
            CheckSlots("Right", 0.25f);
            using var cache = new PyPreviewCache(scene, left);
            int other = Array.FindIndex(cache.Actors, a => a.Transform == right.transform);
            Assert.GreaterOrEqual(other, 0);
            foreach (int tick in new[] { 15, 9, 2, 4, 11, 12, 14, 3, 13 })
            {
                cache.Seek(tick, false, false);
                Check(cache.DirectorIndex, 0.5f);
                Check(other, 0.25f);

                void Check(int index, float radius)
                {
                    int preset = tick >= 13 && tick < 15 ? 2 : tick >= 4 && tick < 12 ? 1 : 0;
                    bool low = preset > 0;
                    var frame = cache.Frame(tick, index);
                    Assert.AreEqual(preset, frame.Preset, $"Frame {tick}");
                    Assert.IsTrue(cache.TryShape(frame, out var geometry));
                    Assert.AreEqual(PyShapeKind.Capsule, geometry.Kind);
                    Assert.AreEqual(low ? radius : stand.Radius, geometry.Size.x, 0.00001f);
                    Assert.AreEqual(low ? 1.1f : stand.Height, 2 * (geometry.Size.x + geometry.Size.y), 0.00001f);
                }
            }
        }

        [Test]
        public void RejectsMissingPresetsBeforeReplacingThePreviousExport()
        {
            var path = Folder + "BadPreset.tlib";
            Directory.CreateDirectory(Folder);
            File.WriteAllText(path, "existing");
            Clip(action, new Py_Timeline_ShapeClip_TlData { Preset = 2 }, 50, 70);
            StringAssert.Contains("Invalid preset", Assert.Throws<InvalidOperationException>(() => PyTimelineExport.Export(scene, director, path)).Message);
            Assert.AreEqual("existing", File.ReadAllText(path));
        }

        [Test]
        public void RejectsMotionClipsOnADynamicBody()
        {
            Clip(action, new Py_Timeline_PlatformMoveClip_TlData { ToOffset = new Float3(0, 1, 0) }, 4, 7);
            StringAssert.Contains("cannot run", Assert.Throws<InvalidOperationException>(() =>
                PyTimelineExport.Export(scene, director, Folder + "BadMotion.tlib")).Message);
        }
    }
}
