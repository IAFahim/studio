using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using Py.Unity;
using Tl.Generated;
using Tl.Unity;
using Tl.Unity.Editor;
using Unity.Transforms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.TestTools;
using UnityEngine.Timeline;
using Float3 = Tl.Mathematics.float3;

namespace Py.Timeline
{
    public class PyPreviewTests : PyTimelineSceneFixture
    {
        readonly List<Object> made = new List<Object>();
        PyTimelineScene scene;
        PyBodyAsset ball;
        PyBodyAsset box;
        TimelineAsset timeline;
        PlayableDirector director;
        TimelineClip impulse;

        T Asset<T>(string name) where T : ScriptableObject
        {
            var value = CreateTransient<T>();
            value.name = name;
            made.Add(value);
            return value;
        }

        GameObject Body(string name, PyBodyAsset asset, Vector3 position)
        {
            var go = Spawn(name);
            go.transform.SetParent(scene.transform, false);
            go.transform.localPosition = position;
            go.AddComponent<PyBodyAuthoring>().Body = asset;
            return go;
        }

        TimelineClip Add(TlClipData data, int start, int length)
        {
            var track = timeline.CreateTrack<TlTrack>(null, data.MenuName);
            made.Add(track);
            track.Template = data.CreateDefault();
            var clip = track.CreateClip<TlClip>();
            made.Add(clip.asset);
            ((TlClip)clip.asset).Data = data;
            clip.start = start / 60.0;
            clip.duration = length / 60.0;
            return clip;
        }

        [SetUp]
        public void SetUp()
        {
            var root = Spawn("Preview rig");
            made.Add(root);
            scene = root.AddComponent<PyTimelineScene>();
            var settings = Asset<PyWorldAsset>("Preview settings");
            settings.Capacity = 64;
            root.GetComponent<PyWorldAuthoring>().Settings = settings;
            ball = Asset<PyBodyAsset>("Ball");
            ball.Shape = PyShapeKind.Sphere;
            box = Asset<PyBodyAsset>("Box");
            var actor = Body("Ball", ball, Vector3.up * 2f);
            actor.AddComponent<PyTimelinePresets>().Presets = new[] { box };
            director = actor.AddComponent<PlayableDirector>();
            timeline = Asset<TimelineAsset>("Arc");
            director.playableAsset = timeline;
            director.playOnAwake = true;
            impulse = Add(new Py_Timeline_ImpulseClip_TlData { NewtonSeconds = new Float3(3f, 5f, 0f) }, 6, 4);
            Add(new Py_Timeline_ForceClip_TlData { Newtons = new Float3(-4f, 0f, 0f) }, 12, 24);
            Add(new Py_Timeline_ShapeClip_TlData { Preset = 1 }, 20, 30);
            Add(new Py_Timeline_CollisionClip_TlData { Response = CollisionResponse.RaiseTriggerEvents }, 25, 20);
            Add(new Py_Timeline_GravityClip_TlData { Factor = 0f }, 40, 20);
            Add(new Py_Timeline_DampingClip_TlData { Linear = 0.5f, Angular = 0.1f }, 60, 30);
            Add(new Py_Timeline_AngularImpulseClip_TlData { NewtonMetreSeconds = new Float3(0.1f, 0f, 0.5f) }, 70, 3);
            Add(new Py_Timeline_VelocityChangeClip_TlData { MetresPerSecond = new Float3(0f, 1f, 0f) }, 110, 10);
        }

        [TearDown]
        public void TearDown()
        {
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            TlPreview.Clear();
            DestroyTransientObjects(made);
        }

        [Test]
        public void WalkRunsTheSameMovementOnTwoCharactersAndRewindsWithoutMovingTheChild()
        {
            var rig = Spawn("Raider");
            rig.transform.SetParent(scene.transform, false);
            var walk = Spawn("Walk").AddComponent<PlayableDirector>();
            walk.transform.SetParent(rig.transform, false);
            walk.playableAsset = timeline = Asset<TimelineAsset>("Walk");
            walk.playOnAwake = true;
            var profile = Asset<PyCharacterAsset>("Runner");
            GameObject Character(Transform parent, float x)
            {
                var actor = Spawn("Character");
                actor.transform.SetParent(parent, false);
                actor.transform.localPosition = new Vector3(x, 2f, 0f);
                actor.AddComponent<PyCharacterAuthoring>().Character = profile;
                return actor;
            }
            var local = Character(rig.transform, 10f);
            var remote = Character(scene.transform, -10f);
            var neighbor = Character(rig.transform, 20f);
            var right = Add(new Py_Timeline_MovementClip_TlData { Right = 1f }, 0, 60);
            var left = Add(new Py_Timeline_MovementClip_TlData { Right = -1f }, 0, 60);
            walk.SetGenericBinding(right.GetParentTrack(), local);
            walk.SetGenericBinding(left.GetParentTrack(), remote);
            using var preview = new PyPreviewCache(scene, walk);
            int Slot(GameObject actor) => System.Array.FindIndex(preview.Actors, item => item.Transform == actor.transform);
            preview.Seek(25, false, false);
            var a = preview.Frame(25, Slot(local)).Position;
            var b = preview.Frame(25, Slot(remote)).Position;
            Assert.Greater(a.x, 10f);
            Assert.Less(b.x, -10f);
            Assert.AreEqual(20f, preview.Frame(25, Slot(neighbor)).Position.x);
            preview.Seek(0, false, false);
            preview.Seek(25, false, false);
            Assert.AreEqual(a, preview.Frame(25, Slot(local)).Position);
            Assert.AreEqual(b, preview.Frame(25, Slot(remote)).Position);
            Assert.AreEqual(Vector3.zero, walk.transform.position);
        }

        [Test]
        public void SharedImpulseUsesTheSecondDirectorsOwnBodyWhenOnlyTheFirstHasATarget()
        {
            director.playableAsset = timeline = Asset<TimelineAsset>("Shared impulse");
            var track = Add(new Py_Timeline_ImpulseClip_TlData { NewtonSeconds = new Float3(3f, 0f, 0f) }, 6, 4).GetParentTrack();
            var remote = Body("Remote", ball, new Vector3(10, 2, 0));
            director.SetGenericBinding(track, remote);
            var second = Body("Second", ball, new Vector3(-10, 2, 0)).AddComponent<PlayableDirector>();
            second.playableAsset = timeline;
            second.playOnAwake = true;
            using var preview = new PyPreviewCache(scene, second);
            preview.Seek(15, false, false);
            Assert.AreSame(second.transform, preview.Actors[preview.DirectorIndex].Transform);
            int Slot(Transform actor) => System.Array.FindIndex(preview.Actors, item => item.Transform == actor);
            Assert.Greater(preview.Frame(15, preview.DirectorIndex).Position.x, -10f);
            Assert.Greater(preview.Frame(15, Slot(remote.transform)).Position.x, 10f);
            Assert.AreEqual(0f, preview.Frame(15, Slot(director.transform)).Position.x);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MovementRejectsVehicleInputBeforeBaking(bool explicitTarget)
        {
            timeline = Asset<TimelineAsset>("Vehicle movement");
            var track = Add(new Py_Timeline_MovementClip_TlData { Forward = 1f }, 0, 60).GetParentTrack();
            var car = Spawn("Car");
            car.transform.SetParent(scene.transform, false);
            car.AddComponent<PyVehicleAuthoring>().Vehicle = Asset<PyVehicleAsset>("Vehicle");
            var driver = explicitTarget ? director : car.AddComponent<PlayableDirector>();
            driver.playableAsset = timeline;
            if (explicitTarget) driver.SetGenericBinding(track, car);
            var error = Assert.Throws<System.InvalidOperationException>(() =>
            {
                using var sample = new PyPreviewCache(scene, driver);
            });
            StringAssert.Contains(car.name, error.Message);
            StringAssert.Contains("Physics/Movement", error.Message);
            StringAssert.Contains("Physics/Acceleration", error.Message);
            StringAssert.Contains("Physics/Steering", error.Message);
        }

        [Test]
        public void BrokenImpulseBindingCannotFallBackToTheBodyOnTheDirector()
        {
            var track = impulse.GetParentTrack();
            var other = Body("Remote", ball, Vector3.right * 12);
            string Reject(string diagnostic)
            {
                var error = Assert.Throws<System.InvalidOperationException>(() =>
                {
                    using var sample = new PyPreviewCache(scene, director);
                });
                StringAssert.Contains(diagnostic, error.Message);
                StringAssert.Contains(track.name, error.Message);
                return error.Message;
            }
            director.SetGenericBinding(track, other);
            other.SetActive(false);
            Reject("active Target");
            other.SetActive(true);
            other.GetComponent<PyBodyAuthoring>().enabled = false;
            Reject("Remote");
            director.SetGenericBinding(track, scene.gameObject);
            Reject(scene.name);
            director.SetGenericBinding(track, other);
            Object.DestroyImmediate(other);
            Reject("active Target");
            director.SetGenericBinding(track, null);
            Reject("active Target");
            director.SetGenericBinding(track, director.gameObject);
            using var repaired = new PyPreviewCache(scene, director);
            repaired.Seek(15, false, false);
            Assert.Greater(repaired.Frame(15, repaired.DirectorIndex).Position.x, 0f);
            director.ClearGenericBinding(track);
            using var restored = new PyPreviewCache(scene, director);
            restored.Seek(15, false, false);
            Assert.Greater(restored.Frame(15, restored.DirectorIndex).Position.x, 0f);
            Assert.IsFalse(restored.Stale);
            director.SetGenericBinding(track, null);
            Assert.IsTrue(restored.Stale);
            var problem = Reject("active Target");
            LogAssert.Expect(LogType.Warning, "Py Timeline preview stopped. " + problem);
            TlPreview.Evaluate(director, 15.0 / 60.0);
            Assert.IsNull(PyTimelinePreview.Current);
            Assert.AreEqual(problem, PyTimelinePreview.Error);
            director.ClearGenericBinding(track);
            TlPreview.Evaluate(director, 15.0 / 60.0);
            Assert.IsNotNull(PyTimelinePreview.Current, PyTimelinePreview.Error);
            Assert.Greater(PyTimelinePreview.Current.Frame(15, PyTimelinePreview.Current.DirectorIndex).Position.x, 0f);
        }

        [Test]
        public void RebindingAnImpulseRebuildsThePreviewAndOnlyLaunchesTheSelectedBody()
        {
            director.playableAsset = timeline = Asset<TimelineAsset>("Impulse only");
            impulse = Add(new Py_Timeline_ImpulseClip_TlData { NewtonSeconds = new Float3(3f, 5f, 0f) }, 6, 4);
            var a = Body("A", ball, new Vector3(10, 2, 0));
            var b = Body("B", ball, new Vector3(-10, 2, 0));
            var track = impulse.GetParentTrack();
            director.SetGenericBinding(track, a);
            TlPreview.Evaluate(director, 15.0 / 60.0);
            var cache = PyTimelinePreview.Current;
            Assert.IsNotNull(cache, PyTimelinePreview.Error);
            Vector3 Position(PyPreviewCache preview, Transform actor)
            {
                int index = System.Array.FindIndex(preview.Actors, item => item.Transform == actor);
                Assert.GreaterOrEqual(index, 0);
                return preview.Frame(15, index).Position;
            }
            var launched = Position(cache, a.transform);
            var falling = Position(cache, director.transform);
            Assert.Greater(launched.x, 10f);
            Assert.Greater(launched.y, falling.y);
            Assert.Less(falling.y, 2f);
            Assert.AreEqual(0f, falling.x);
            Assert.AreEqual(falling + Vector3.left * 10f, Position(cache, b.transform));
            director.SetGenericBinding(track, b);
            Assert.IsTrue(cache.Stale);
            TlPreview.Evaluate(director, 15.0 / 60.0);
            var changed = PyTimelinePreview.Current;
            Assert.IsNotNull(changed, PyTimelinePreview.Error);
            Assert.AreNotSame(cache, changed);
            Assert.AreEqual(falling + Vector3.right * 10f, Position(changed, a.transform));
            Assert.Greater(Position(changed, b.transform).x, -10f);
            Assert.AreEqual(launched.y, Position(changed, b.transform).y);
            Assert.AreEqual(falling, Position(changed, director.transform));
            Assert.AreEqual(Vector3.up * 2f, director.transform.position);
        }

        [Test]
        public void DirectorWithoutBodyKeepsItsPoseWhileTheTargetMoves()
        {
            var walk = Spawn("Walk");
            walk.transform.SetParent(scene.transform, false);
            walk.transform.localPosition = Vector3.right * 6;
            var runner = director.gameObject;
            Object.DestroyImmediate(director);
            director = walk.AddComponent<PlayableDirector>();
            director.playableAsset = timeline;
            director.playOnAwake = true;
            foreach (var track in timeline.GetOutputTracks()) director.SetGenericBinding(track, runner);
            using var cache = new PyPreviewCache(scene, director);
            var pose = cache.Seek(15, false, false);
            Assert.AreEqual(Vector3.right * 6, (Vector3)pose.Position);
            Assert.AreEqual(Vector3.right * 6, walk.transform.localPosition);
            Assert.AreSame(runner.transform, cache.Actors[cache.DirectorIndex].Transform);
            Assert.Greater(cache.Frame(15, cache.DirectorIndex).Position.x, 0f);
        }

        [Test]
        public void ScrubbingTheDirectorReusesRecordedPosesAndReleasesAllTransforms()
        {
            var other = Body("Other", ball, new Vector3(1.4f, 3f, 0f));
            var rest = other.transform.position;
            AnimationMode.StartAnimationMode();
            var late = Scrub(35);
            var position = director.transform.position;
            var otherPosition = other.transform.position;
            Assert.Greater(otherPosition.x, rest.x, "the launched sphere transfers momentum to a second body");
            Assert.AreEqual(36, late.TotalSteps);
            Assert.AreEqual(1, late.Frame(35, late.DirectorIndex).Preset);
            Assert.AreEqual(CollisionResponse.RaiseTriggerEvents, late.Frame(35, late.DirectorIndex).Response);
            var early = Scrub(4);
            Assert.AreSame(late, early);
            Assert.AreEqual(36, early.TotalSteps);
            Assert.AreEqual(0, director.transform.position.x);
            Assert.AreEqual(rest.x, other.transform.position.x);
            Assert.AreEqual(0, early.Frame(4, early.DirectorIndex).Preset);
            Assert.AreSame(early, Scrub(35));
            Assert.AreEqual(position, director.transform.position);
            Assert.AreEqual(otherPosition, other.transform.position);
            Assert.AreEqual(36, early.TotalSteps);
            Assert.LessOrEqual(early.AllocatedBytes, scene.HistoryMiB * 1024 * 1024);
            Assert.IsFalse(PyTimelinePreview.IsSeeking);
            AnimationMode.StopAnimationMode();
            TlPreview.Clear();
            Assert.IsNull(PyTimelinePreview.Current);
            Assert.AreEqual(Vector3.up * 2f, director.transform.position);
            Assert.AreEqual(rest, other.transform.position);
        }

        [Test]
        public void ChangingTheClipOrBodyAtTheSameTickInvalidatesTheSimulation()
        {
            AnimationMode.StartAnimationMode();
            var first = Scrub(10);
            Assert.Greater(director.transform.position.x, 0.2f);
            impulse.start = 0.5;
            var later = Scrub(10);
            Assert.AreNotSame(first, later);
            Assert.AreEqual(0, director.transform.position.x);
            impulse.start = 0.1;
            var full = Scrub(10);
            float distance = director.transform.position.x;
            Assert.Greater(distance, 0.2f);
            ball.Mass = 2f;
            EditorUtility.SetDirty(ball);
            Assert.AreNotSame(full, Scrub(10));
            Assert.AreEqual(distance * 0.5f, director.transform.position.x, 0.00001f);
            AnimationMode.StopAnimationMode();
            TlPreview.Clear();
            Assert.AreEqual(Vector3.up * 2f, director.transform.position);
        }

        [Test]
        public void CachedSeeksDoNotStepTheSolverAndDoNotAlterTheAuthoredScene()
        {
            var rest = director.transform.position;
            var result = TlPreview.Evaluate(director, 119.0 / 60.0);
            Assert.AreEqual(119u, result.Tick);
            Assert.AreEqual(120, result.Steps);
            var run = PyTimelinePreview.Current;
            for (int i = 0; i < 50; i++) run.Seek(i, false, false);
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            long stamp = System.Diagnostics.Stopwatch.GetTimestamp();
            int steps = 0;
            for (int i = 0; i < 10000; i++) steps += run.Seek(i * 13 % 120, false, false).Steps;
            long elapsed = System.Diagnostics.Stopwatch.GetTimestamp() - stamp;
            long bytes = System.GC.GetAllocatedBytesForCurrentThread() - before;
            Debug.Log($"PY_TL poses us={elapsed * 100.0 / System.Diagnostics.Stopwatch.Frequency:F4} gc={bytes} stored={run.AllocatedBytes} steps={steps}");
            Assert.AreEqual(0, steps);
            Assert.AreEqual(0, bytes);
            Assert.AreEqual(120, run.TotalSteps);
            Assert.AreEqual(rest, director.transform.position);
        }

        PyPreviewCache Scrub(int tick)
        {
            director.time = tick / 60.0;
            director.Evaluate();
            for (int i = 0; i <= tick && PyTimelinePreview.IsSeeking; i++) PyTimelinePreview.Continue();
            Assert.IsNull(PyTimelinePreview.Error);
            var preview = PyTimelinePreview.Current;
            Assert.IsNotNull(preview);
            Assert.AreEqual(tick, preview.Displayed);
            return preview;
        }

        [Test]
        public void ExportedArcUsesRealBakedPhysicsAndRestartsExactly()
        {
            const string folder = "Library/Py Timeline";
            Directory.CreateDirectory(folder);
            CollectionAssert.AreEqual(new[] { "Arc" }, TlExport.Export(new[] { timeline }, folder + "/Arc.tlib"));
            PyTimelineExport.Export(scene, director, folder + "/ArcRig.tlib");
            using var simulation = new PyTimelineSimulation(scene, director);
            Assert.AreEqual(1, simulation.Actors.Length);
            var rotation = simulation.Simulation.EntityManager.GetComponentData<LocalTransform>(simulation.Actors[0].Entity).Rotation.value;
            using (var pose = new BinaryWriter(File.Create(folder + "/Arc.pose")))
            {
                pose.Write(rotation.x);
                pose.Write(rotation.y);
                pose.Write(rotation.z);
                pose.Write(rotation.w);
            }
            var frames = new PyPreviewFrame[120];
            var digests = new ulong[120];
            var csv = new StringBuilder("tick,digest\n");
            for (int i = 0; i < frames.Length; i++)
            {
                digests[i] = simulation.Step(frames, i, true).Digest;
                csv.Append(i + 1).Append(',').Append(digests[i].ToString("X16")).Append('\n');
            }
            File.WriteAllText(folder + "/Arc.csv", csv.ToString());
            Assert.AreEqual(Vector3.up * 2f, director.transform.position);
            Assert.Less(frames[0].Position.y, 2f);
            Assert.AreEqual(0f, frames[5].Velocity.x);
            Assert.Greater(frames[6].Velocity.x, 2.95f);
            Assert.Less(frames[7].Velocity.x, 3.01f);
            Assert.Less(frames[30].Velocity.x, 2.1f);
            Assert.AreEqual(0, frames[19].Preset);
            Assert.AreEqual(1, frames[20].Preset);
            Assert.AreEqual(1, frames[49].Preset);
            Assert.AreEqual(0, frames[50].Preset);
            Assert.AreEqual(CollisionResponse.Collide, frames[24].Response);
            Assert.AreEqual(CollisionResponse.RaiseTriggerEvents, frames[25].Response);
            Assert.AreEqual(CollisionResponse.Collide, frames[45].Response);
            Assert.AreEqual(frames[40].Velocity.y, frames[58].Velocity.y, 0.015f);
            Assert.AreNotEqual(Quaternion.identity, frames[94].Rotation);
            Assert.Greater(frames[110].Velocity.y, frames[109].Velocity.y);
            simulation.Restart(scene);
            for (int i = 0; i < frames.Length; i++)
                Assert.AreEqual(digests[i], simulation.Step(frames, i, true).Digest, $"Restart at {i}");
        }
    }
}
