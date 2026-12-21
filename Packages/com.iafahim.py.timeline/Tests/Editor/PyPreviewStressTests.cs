using System.Collections.Generic;
using NUnit.Framework;
using Py.Unity;
using Tl.Generated;
using Tl.Unity;
using Tl.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Float3 = Tl.Mathematics.float3;

namespace Py.Timeline
{
    public sealed class PyPreviewStressTests
    {
        const int FarTick = 30000;
        readonly List<Object> made = new List<Object>();

        sealed class Rig
        {
            public PyTimelineScene Scene;
            public PlayableDirector Director;
            public PyBodyAsset Body;
            public Vector3 Rest;
        }

        T Asset<T>(string name) where T : ScriptableObject
        {
            var item = ScriptableObject.CreateInstance<T>();
            item.name = name;
            made.Add(item);
            return item;
        }

        TimelineAsset Force(string name, double seconds, Float3 newtons, out TlClip payload)
        {
            var timeline = Asset<TimelineAsset>(name);
            timeline.editorSettings.frameRate = 60;
            var track = timeline.CreateTrack<TlTrack>(null, "Force");
            made.Add(track);
            track.Template = new Py_Timeline_ForceClip_TlData();
            var clip = track.CreateClip<TlClip>();
            made.Add(clip.asset);
            clip.start = 0d;
            clip.duration = seconds;
            payload = (TlClip)clip.asset;
            payload.Data = new Py_Timeline_ForceClip_TlData { Newtons = newtons };
            return timeline;
        }

        TlTimelineSettings Link(TimelineAsset from, TimelineAsset to)
        {
            from.CreateMarkerTrack();
            made.Add(from.markerTrack);
            var settings = from.markerTrack.CreateMarker<TlTimelineSettings>(0d);
            made.Add(settings);
            settings.End = TlEnd.Next;
            settings.Next = to;
            return settings;
        }

        Rig Create(string name, float origin, int background = 0, double duration = 520d)
        {
            var root = new GameObject(name);
            made.Add(root);
            root.transform.position = Vector3.right * origin;
            var scene = root.AddComponent<PyTimelineScene>();
            scene.HistoryMiB = 1;
            scene.SeekMilliseconds = 1;
            var settings = Asset<PyWorldAsset>(name + " settings");
            settings.Capacity = 128;
            root.GetComponent<PyWorldAuthoring>().Settings = settings;
            if (background > 0)
            {
                var obstacle = Asset<PyBodyAsset>(name + " obstacle");
                obstacle.Mode = PyBodyMode.Static;
                for (int i = 0; i < background; i++)
                {
                    var prop = new GameObject("Prop " + i);
                    prop.transform.SetParent(root.transform, false);
                    prop.transform.localPosition = new Vector3(2f * i, -20f, 0f);
                    prop.AddComponent<PyBodyAuthoring>().Body = obstacle;
                }
            }
            var body = Asset<PyBodyAsset>(name + " mover");
            body.GravityFactor = 0f;
            body.LinearDamping = 0f;
            var mover = new GameObject(name + " actor");
            mover.transform.SetParent(root.transform, false);
            mover.transform.localPosition = new Vector3(1f, 3f, 2f);
            mover.AddComponent<PyBodyAuthoring>().Body = body;
            var director = mover.AddComponent<PlayableDirector>();
            director.playableAsset = Force(name + " motion", duration, new Float3(4f, 0f, 0f), out _);
            director.playOnAwake = true;
            return new Rig { Scene = scene, Director = director, Body = body, Rest = mover.transform.localPosition };
        }

        [TearDown]
        public void TearDown()
        {
            PyTimelinePreview.Clear();
            TlPreview.Clear();
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            for (int i = made.Count - 1; i >= 0; i--)
                if (made[i]) Object.DestroyImmediate(made[i]);
            made.Clear();
        }

        static PyPreviewCache Show(Rig rig, int tick, bool finish = true)
        {
            rig.Director.time = tick / 60d;
            rig.Director.Evaluate();
            if (finish)
                for (int i = 0; i <= tick && PyTimelinePreview.IsSeeking; i++) PyTimelinePreview.Continue();
            Assert.IsNull(PyTimelinePreview.Error);
            var cache = PyTimelinePreview.Current;
            Assert.IsNotNull(cache);
            Assert.AreSame(rig.Director, cache.Director);
            Assert.AreEqual(tick, cache.Requested);
            Assert.AreEqual(!finish, PyTimelinePreview.IsSeeking);
            if (finish) Assert.AreEqual(tick, cache.Displayed);
            else Assert.Less(cache.Displayed, tick);
            return cache;
        }

        [Test]
        public void NestedActorsUseTheirOwnWorldFrameAndTheSampledParentForHiddenReads()
        {
            var rig = Create("Nested", -3f);
            var child = rig.Director.transform;
            var platform = new GameObject("Moving frame");
            var parent = platform.transform;
            parent.SetParent(rig.Scene.transform, false);
            parent.localScale = new Vector3(1.5f, 1f, 0.75f);
            var body = platform.AddComponent<PyBodyAuthoring>();
            body.Body = Asset<PyBodyAsset>("Moving platform");
            body.Body.Mode = PyBodyMode.Kinematic;
            body.Body.CollidesWith = 0;
            var driver = platform.AddComponent<PlayableDirector>();
            var timeline = Asset<TimelineAsset>("Platform");
            driver.playableAsset = timeline;
            driver.playOnAwake = true;
            void Motion(TlClipData data)
            {
                var track = timeline.CreateTrack<TlTrack>(null, data.MenuName);
                made.Add(track);
                track.Template = data.CreateDefault();
                var clip = track.CreateClip<TlClip>();
                made.Add(clip.asset);
                ((TlClip)clip.asset).Data = data;
                clip.duration = 1d;
            }
            Motion(new Py_Timeline_PlatformMoveClip_TlData { ToOffset = new Float3(4f, 1f, 0f) });
            Motion(new Py_Timeline_PlatformRotateClip_TlData { ToDegrees = new Float3(0f, 80f, 0f) });
            var spacer = new GameObject("Offset pivot").transform;
            spacer.SetParent(parent, false);
            spacer.localPosition = Vector3.forward;
            spacer.localRotation = Quaternion.Euler(0f, 20f, 0f);
            child.SetParent(spacer, false);
            child.localScale = new Vector3(0.8f, 1.25f, 0.8f);
            var rest = child.localPosition;
            var restScale = child.localScale;
            var restRotation = child.localRotation;
            TlPreview.Result isolated;
            using (var offline = new PyPreviewCache(rig.Scene, rig.Director))
                isolated = offline.Seek(12, false, false);
            Assert.AreEqual(rest, child.localPosition);
            Assert.AreEqual(Vector3.zero, parent.localPosition);
            AnimationMode.StartAnimationMode();
            var cache = Show(rig, 12);
            var atTwelve = child.localPosition;
            var rotation = child.localRotation;
            Assert.That(Vector3.Distance(isolated.Position, atTwelve), Is.LessThan(0.0001f));
            Assert.That(Quaternion.Angle(isolated.Rotation, rotation), Is.LessThan(0.05f));
            Assert.That(Vector3.Distance(child.position, cache.Frame(12, cache.DirectorIndex).Position), Is.LessThan(0.0001f));
            Assert.AreSame(cache, Show(rig, 47));
            Assert.That(parent.localPosition.x, Is.GreaterThan(2f));
            Assert.That(Vector3.Distance(child.localPosition, atTwelve), Is.GreaterThan(0.1f));
            var visibleChild = child.position;
            var visibleParent = parent.position;
            var world = cache.Frame(47, cache.DirectorIndex);
            Assert.That(Vector3.Distance(visibleChild, world.Position), Is.LessThan(0.0001f));
            Assert.That(Quaternion.Angle(child.rotation, world.Rotation), Is.LessThan(0.05f));
            var hidden = TlPreview.Evaluate(rig.Director, 12 / 60d);
            Assert.IsTrue(hidden.Ran);
            Assert.AreEqual(0, hidden.Steps);
            Assert.That(Vector3.Distance(hidden.Position, atTwelve), Is.LessThan(0.0001f));
            Assert.That(Quaternion.Angle(hidden.Rotation, rotation), Is.LessThan(0.05f));
            Assert.AreEqual(visibleChild, child.position);
            Assert.AreEqual(visibleParent, parent.position);
            Assert.AreEqual(47, cache.Displayed);
            var other = new Rig { Scene = rig.Scene, Director = driver };
            Show(other, 34);
            visibleChild = child.position;
            visibleParent = parent.position;
            var fresh = TlPreview.Evaluate(rig.Director, 12 / 60d);
            Assert.IsTrue(fresh.Ran);
            Assert.Greater(fresh.Steps, 0);
            Assert.That(Vector3.Distance(fresh.Position, atTwelve), Is.LessThan(0.0001f));
            Assert.That(Quaternion.Angle(fresh.Rotation, rotation), Is.LessThan(0.05f));
            Assert.That(Vector3.Distance(visibleChild, child.position), Is.LessThan(0.0001f));
            Assert.That(Vector3.Distance(visibleParent, parent.position), Is.LessThan(0.0001f));
            TlPreview.Clear();
            Assert.AreEqual(rest, child.localPosition);
            Assert.AreEqual(restScale, child.localScale);
            Assert.That(Quaternion.Angle(restRotation, child.localRotation), Is.LessThan(0.05f));
            Assert.AreEqual(Vector3.zero, parent.localPosition);
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void HiddenReadsKeepTheVisibleSeekAndSampleFromRest(bool alternateDirector, bool sharedScene)
        {
            var visible = Create("Visible", -6f);
            var reader = alternateDirector ? Create("Reader", 13f) : visible;
            if (alternateDirector) reader.Body.Mass = 2f;
            if (sharedScene)
            {
                reader.Scene = visible.Scene;
                reader.Director.transform.SetParent(visible.Scene.transform, false);
                reader.Rest = new Vector3(14f, 3f, 2f);
                reader.Director.transform.localPosition = reader.Rest;
            }
            const int sample = 6;
            TlPreview.Result expected;
            using (var isolated = new PyPreviewCache(reader.Scene, reader.Director))
                expected = isolated.Seek(sample, false, false);
            Assert.Greater(expected.Position.x, reader.Rest.x);

            AnimationMode.StartAnimationMode();
            var cache = Show(visible, 18);
            var start = visible.Director.transform.localPosition;
            Assert.AreSame(cache, Show(visible, FarTick, false));
            int displayed = cache.Displayed;
            var visiblePosition = visible.Director.transform.localPosition;
            var readerPosition = reader.Director.transform.localPosition;
            Assert.Greater(visiblePosition.x, visible.Rest.x);
            if (sharedScene) Assert.Greater(readerPosition.x, reader.Rest.x);
            var result = TlPreview.Evaluate(reader.Director, sample / 60d);

            Assert.IsNull(PyTimelinePreview.Error);
            Assert.IsTrue(result.Ran);
            Assert.AreEqual((uint)sample, result.Tick);
            Assert.AreEqual(expected.Position, result.Position);
            Assert.AreSame(cache, PyTimelinePreview.Current);
            Assert.AreEqual(FarTick, cache.Requested);
            Assert.AreEqual(displayed, cache.Displayed);
            Assert.IsTrue(cache.Pending);
            Assert.IsTrue(PyTimelinePreview.IsSeeking);
            Assert.AreEqual(visiblePosition, visible.Director.transform.localPosition);
            Assert.AreEqual(readerPosition, reader.Director.transform.localPosition);
            PyTimelinePreview.Continue();
            Assert.Greater(cache.Displayed, displayed);
            Assert.AreSame(cache, Show(visible, 18));
            Assert.AreEqual(start, visible.Director.transform.localPosition);
            TlPreview.Clear();
            Assert.AreEqual(visible.Rest, visible.Director.transform.localPosition);
            Assert.AreEqual(reader.Rest, reader.Director.transform.localPosition);
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator MutingTheLastTlTrackRestoresTheSceneAndUnmutingStartsFromRest()
        {
            var rig = Create("Mute", 3f);
            var timeline = (TimelineAsset)rig.Director.playableAsset;
            var track = timeline.GetOutputTrack(0);
            AnimationMode.StartAnimationMode();
            var original = Show(rig, 18);
            var posed = rig.Director.transform.localPosition;
            Assert.Greater(posed.x, rig.Rest.x);
            track.muted = true;
            EditorUtility.SetDirty(track);
            rig.Director.RebuildGraph();
            rig.Director.Evaluate();
            for (int i = 0; i < 5 && PyTimelinePreview.Current != null; i++) yield return null;

            Assert.IsTrue(AnimationMode.InAnimationMode());
            Assert.IsFalse(PyTimelinePreview.IsSeeking);
            Assert.IsNull(PyTimelinePreview.Current);
            Assert.IsNull(PyTimelinePreview.Error);
            Assert.AreEqual(rig.Rest, rig.Director.transform.localPosition);
            track.muted = false;
            EditorUtility.SetDirty(track);
            rig.Director.RebuildGraph();
            Assert.AreNotSame(original, Show(rig, 18));
            Assert.AreEqual(posed, rig.Director.transform.localPosition);
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator UndoingAMassEditUpdatesThePausedPoseWithoutMovingThePlayhead()
        {
            var rig = Create("Mass undo", 1f);
            AnimationMode.StartAnimationMode();
            var initial = Show(rig, 24);
            var expected = rig.Director.transform.localPosition;
            Undo.IncrementCurrentGroup();
            Undo.RegisterCompleteObjectUndo(rig.Body, "Edit py mass");
            rig.Body.Mass *= 4;
            EditorUtility.SetDirty(rig.Body);
            var changed = Show(rig, 24);
            Assert.AreNotSame(initial, changed);
            Assert.Less(rig.Director.transform.localPosition.x, expected.x);
            var started = EditorApplication.timeSinceStartup;
            Undo.PerformUndo();
            Assert.AreEqual(1f, rig.Body.Mass);
            int updates = 0;
            while (!rig.Director.transform.localPosition.Equals(expected) && EditorApplication.timeSinceStartup - started < 2)
            {
                updates++;
                yield return null;
            }
            UnityEngine.Debug.Log($"PY_TL undo_updates={updates} undo_ms={(EditorApplication.timeSinceStartup - started) * 1000:F2}");
            Assert.IsTrue(AnimationMode.InAnimationMode());
            Assert.AreEqual(expected, rig.Director.transform.localPosition);
            Assert.AreNotSame(changed, PyTimelinePreview.Current);
            Assert.AreEqual(24, PyTimelinePreview.Current.Displayed);
            Assert.IsFalse(PyTimelinePreview.IsSeeking);
        }

        static int Worlds(string name)
        {
            int count = 0;
            foreach (var world in global::Unity.Entities.World.All)
                if (world.IsCreated && world.Name == name) count++;
            return count;
        }

        [Test]
        public void RepackingSharedPyTimingAndPayloadMatchesAColdSceneAndReleasesBothWorlds()
        {
            int bakes = Worlds("Py Timeline Bake");
            int simulations = Worlds("Py Timeline Preview");
            var rig = Create("Repack", 2f, 95);
            var shared = new GameObject("Same Timeline");
            shared.transform.SetParent(rig.Scene.transform, false);
            shared.transform.localPosition = rig.Rest + Vector3.forward * 6f;
            shared.AddComponent<PyBodyAuthoring>().Body = rig.Body;
            var other = shared.AddComponent<PlayableDirector>();
            var timeline = (TimelineAsset)rig.Director.playableAsset;
            other.playableAsset = timeline;
            other.playOnAwake = true;
            var track = timeline.GetOutputTrack(0);
            TimelineClip clip = null;
            foreach (var entry in track.GetClips()) clip = entry;
            Assert.IsNotNull(clip);
            var payload = (TlClip)clip.asset;
            AnimationMode.StartAnimationMode();
            var cache = Show(rig, 20);
            Assert.AreEqual(0, cache.TimelineRepacks);
            var baseline = rig.Director.transform.localPosition;
            Assert.Greater(baseline.x, rig.Rest.x);
            for (int edit = 1; edit <= 4; edit++)
            {
                clip.start = 4 * edit / 60d;
                clip.duration = 1d;
                EditorUtility.SetDirty(track);
                var before = cache;
                cache = Show(rig, 20);
                Assert.AreNotSame(before, cache);
                Assert.AreEqual(edit, cache.TimelineRepacks);
                Assert.AreEqual(edit, cache.WorldReuses);
                var current = rig.Director.transform.localPosition;
                Assert.Less(current.x, baseline.x);
                Assert.Greater(current.x, rig.Rest.x);
                Assert.AreEqual(current.x, shared.transform.localPosition.x, 0.00001f);
                Assert.AreEqual(bakes + 1, Worlds("Py Timeline Bake"));
                Assert.AreEqual(simulations + 1, Worlds("Py Timeline Preview"));
                baseline = current;
            }
            payload.Data = new Py_Timeline_ForceClip_TlData { Newtons = new Float3(-8f, 0f, 0f) };
            EditorUtility.SetDirty(payload);
            cache = Show(rig, 20);
            Assert.AreEqual(5, cache.TimelineRepacks);
            var pose = rig.Director.transform.localPosition;
            var otherPose = shared.transform.localPosition;
            Assert.Less(pose.x, rig.Rest.x);
            Assert.AreEqual(pose.x, otherPose.x, 0.00001f);
            Assert.AreSame(cache, Show(rig, cache.Capacity + 30));
            Assert.AreSame(cache, Show(rig, 20));
            Assert.AreEqual(1, cache.Restarts);
            Assert.AreEqual(pose, rig.Director.transform.localPosition);
            Assert.AreEqual(otherPose, shared.transform.localPosition);
            PyTimelinePreview.Refresh(rig.Director);
            var cold = Show(rig, 20);
            Assert.AreEqual(0, cold.TimelineRepacks);
            Assert.AreEqual(pose, rig.Director.transform.localPosition);
            Assert.AreEqual(otherPose, shared.transform.localPosition);
            TlPreview.Clear();
            Assert.AreEqual(bakes, Worlds("Py Timeline Bake"));
            Assert.AreEqual(simulations, Worlds("Py Timeline Preview"));
            Assert.AreEqual(rig.Rest, rig.Director.transform.localPosition);
            Assert.AreEqual(rig.Rest + Vector3.forward * 6f, shared.transform.localPosition);
        }

        [Test]
        public void SimultaneousPhysicsAndTimingEditsOrNewTracksRebuildTheWholeScene()
        {
            var rig = Create("Fallback", 0f);
            var timeline = (TimelineAsset)rig.Director.playableAsset;
            var track = timeline.GetOutputTrack(0);
            TimelineClip clip = null;
            foreach (var entry in track.GetClips()) clip = entry;
            AnimationMode.StartAnimationMode();
            Show(rig, 15);
            clip.duration = 1d;
            Assert.AreEqual(1, Show(rig, 15).TimelineRepacks);
            var delta = rig.Director.transform.localPosition.x - rig.Rest.x;
            clip.duration = 2d;
            rig.Body.Mass = 2f;
            EditorUtility.SetDirty(rig.Body);
            Assert.AreEqual(0, Show(rig, 15).TimelineRepacks);
            Assert.AreEqual(delta * 0.5f, rig.Director.transform.localPosition.x - rig.Rest.x, 0.0001f);
            clip.duration = 3d;
            var gravity = timeline.CreateTrack<TlTrack>(null, "Gravity");
            made.Add(gravity);
            gravity.Template = new Py_Timeline_GravityClip_TlData();
            var extra = gravity.CreateClip<TlClip>();
            made.Add(extra.asset);
            ((TlClip)extra.asset).Data = new Py_Timeline_GravityClip_TlData { Factor = 1f };
            extra.duration = 1d;
            EditorUtility.SetDirty(timeline);
            Assert.AreEqual(0, Show(rig, 15).TimelineRepacks);
            Assert.Less(rig.Director.transform.localPosition.y, rig.Rest.y);
        }

        [Test]
        public void TimingRefreshReusesPagesButCannotExposePosesFromThePreviousTake()
        {
            var rig = Create("Pages", -2f, 30);
            var track = ((TimelineAsset)rig.Director.playableAsset).GetOutputTrack(0);
            TimelineClip clip = null;
            foreach (var entry in track.GetClips()) clip = entry;
            using var independent = new PyPreviewCache(rig.Scene, rig.Director);
            independent.Seek(76, false, false);
            var original = independent.Frame(76, independent.DirectorIndex);
            AnimationMode.StartAnimationMode();
            var old = Show(rig, 76);
            var bytes = old.AllocatedBytes;
            Assert.Greater(bytes, 0);
            clip.start = 1d;
            var fresh = Show(rig, 3);
            Assert.AreEqual(1, fresh.TimelineRepacks);
            Assert.AreEqual(0, old.AllocatedBytes);
            Assert.AreEqual(bytes, fresh.AllocatedBytes);
            Assert.AreEqual(3, fresh.LastSimulated);
            Assert.AreEqual(0, fresh.FirstAvailable);
            Assert.AreEqual(4, fresh.TotalSteps);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => old.Frame(3, old.DirectorIndex));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => old.Stats(76));
            Assert.Throws<System.ObjectDisposedException>(() => old.Seek(20, false, false));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => fresh.Frame(4, fresh.DirectorIndex));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => fresh.Stats(76));
            Assert.AreEqual(rig.Rest, rig.Director.transform.localPosition);
            Assert.AreSame(fresh, Show(rig, 76));
            Assert.AreEqual(77, fresh.TotalSteps);
            Assert.AreEqual(bytes, fresh.AllocatedBytes);
            for (int tick = 0; tick <= 76; tick++) Assert.AreEqual(tick, fresh.Stats(tick).Tick);
            var edited = fresh.Frame(76, fresh.DirectorIndex);
            Assert.Less(edited.Position.x, original.Position.x);
            Assert.AreEqual(original.Position, independent.Frame(76, independent.DirectorIndex).Position);
            Assert.AreEqual(original.Velocity, independent.Frame(76, independent.DirectorIndex).Velocity);
            var visible = rig.Director.transform.localPosition;
            old.Dispose();
            Assert.AreEqual(visible, rig.Director.transform.localPosition);
            TlPreview.Clear();
            Assert.AreEqual(rig.Rest, rig.Director.transform.localPosition);
        }

        [Test]
        public unsafe void ReusedSystemsRestartPhysicsAndPulseStateWithTheSameDigestAsEveryColdBake()
        {
            var rig = Create("Pulse edits", 0f, 12);
            var timeline = (TimelineAsset)rig.Director.playableAsset;
            TimelineClip Clip(TimelineAsset asset, TlClipData data, int start, int length)
            {
                var track = asset.CreateTrack<TlTrack>(null, data.MenuName);
                made.Add(track);
                track.Template = data.CreateDefault();
                var clip = track.CreateClip<TlClip>();
                made.Add(clip.asset);
                ((TlClip)clip.asset).Data = data;
                clip.start = start / 60d;
                clip.duration = (start + length) / 60d - clip.start;
                return clip;
            }
            var preset = Asset<PyBodyAsset>("Round");
            preset.Shape = PyShapeKind.Sphere;
            preset.Radius = 0.75f;
            rig.Director.gameObject.AddComponent<PyTimelinePresets>().Presets = new[] { preset };
            var impulse = Clip(timeline, new Py_Timeline_ImpulseClip_TlData { NewtonSeconds = new Float3(4, 0, 0) }, 0, 1);
            Clip(timeline, new Py_Timeline_ColliderClip_TlData { Preset = 1 }, 4, 8);
            var deck = new GameObject("Deck");
            deck.transform.SetParent(rig.Scene.transform, false);
            var body = Asset<PyBodyAsset>("Deck");
            body.Mode = PyBodyMode.Kinematic;
            deck.AddComponent<PyBodyAuthoring>().Body = body;
            var lift = Asset<TimelineAsset>("Lift");
            Clip(lift, new Py_Timeline_PlatformMoveClip_TlData { ToOffset = new Float3(1, 0, 0), Hold = true }, 0, 10);
            var driver = deck.AddComponent<PlayableDirector>();
            driver.playableAsset = lift;
            driver.playOnAwake = true;
            double[] starts = { 0, 0.0001, 4 / 60d, 0, 34 / 60d, 9 / 60d, 0 };
            var expected = new ulong[starts.Length];
            const int tick = 18;
            for (int i = 0; i < starts.Length; i++)
            {
                impulse.start = starts[i];
                using var cold = new PyTimelineSimulation(rig.Scene, rig.Director);
                var frames = new PyPreviewFrame[cold.Actors.Length];
                for (int j = 0; j <= tick; j++) expected[i] = cold.Step(frames, 0, true).Digest;
            }
            Assert.AreEqual(expected[0], expected[1]);
            Assert.AreNotEqual(expected[0], expected[4]);
            AnimationMode.StartAnimationMode();
            global::Unity.Entities.World preview = null;
            int generation = 0, count = 0;
            for (int i = 0; i < starts.Length; i++)
            {
                impulse.start = starts[i];
                var cache = Show(rig, tick);
                Assert.AreEqual(i, cache.WorldReuses);
                if (preview == null)
                {
                    foreach (var active in global::Unity.Entities.World.All)
                        if (active.Name == "Py Timeline Preview") preview = active;
                    Assert.IsNotNull(preview);
                    count = preview.EntityManager.UniversalQuery.CalculateEntityCount();
                }
                Assert.IsTrue(preview.IsCreated);
                var manager = preview.EntityManager;
                Assert.AreEqual(count, manager.UniversalQuery.CalculateEntityCount());
                using var query = manager.CreateEntityQuery(global::Unity.Entities.ComponentType.ReadOnly<PyWorld>());
                var state = query.GetSingleton<PyWorld>();
                Assert.AreNotEqual(generation, state.Generation);
                generation = state.Generation;
                Assert.AreEqual(tick + 1, state.Value->Tick);
                Assert.AreEqual(expected[i], state.Value->Digest(), $"Physics diverged on edit {i}");
                Assert.AreEqual(1, cache.Frame(8, cache.DirectorIndex).Preset);
                Assert.AreEqual(0, cache.Frame(tick, cache.DirectorIndex).Preset);
            }
            TlPreview.Clear();
            Assert.IsFalse(preview.IsCreated);
            Assert.AreEqual(rig.Rest, rig.Director.transform.localPosition);
            Assert.AreEqual(Vector3.zero, deck.transform.localPosition);
        }

        [Test]
        public void MeasureRepeatedTimingEditsAgainstFullBakesAtTheSameTick()
        {
            const int samples = 5;
            var rig = Create("Drag", -1f, 95);
            var track = ((TimelineAsset)rig.Director.playableAsset).GetOutputTrack(0);
            TimelineClip clip = null;
            foreach (var entry in track.GetClips()) clip = entry;
            AnimationMode.StartAnimationMode();
            Show(rig, 0);
            var full = new double[samples];
            var edited = new double[samples];
            var fullBytes = new long[samples];
            var editBytes = new long[samples];
            for (int i = -1; i < samples; i++)
            {
                clip.duration = (i + 10) / 60d;
                EditorUtility.SetDirty(track);
                long before = System.GC.GetAllocatedBytesForCurrentThread();
                double start = EditorApplication.timeSinceStartup;
                rig.Director.Evaluate();
                double end = EditorApplication.timeSinceStartup;
                long after = System.GC.GetAllocatedBytesForCurrentThread();
                var cache = PyTimelinePreview.Current;
                Assert.IsNotNull(cache);
                Assert.AreEqual(0, cache.Displayed);
                Assert.AreEqual(1, cache.TimelineRepacks);
                Assert.AreEqual(1, cache.WorldReuses);
                var pose = rig.Director.transform.localPosition;
                long prior = System.GC.GetAllocatedBytesForCurrentThread();
                double cold = EditorApplication.timeSinceStartup;
                PyTimelinePreview.Refresh(rig.Director);
                double stop = EditorApplication.timeSinceStartup;
                long allocated = System.GC.GetAllocatedBytesForCurrentThread() - prior;
                var rebuilt = PyTimelinePreview.Current;
                Assert.IsNotNull(rebuilt);
                Assert.AreEqual(0, rebuilt.TimelineRepacks);
                Assert.AreEqual(pose, rig.Director.transform.localPosition);
                if (i < 0) continue;
                edited[i] = 1000 * (end - start);
                full[i] = 1000 * (stop - cold);
                editBytes[i] = after - before;
                fullBytes[i] = allocated;
            }
            System.Array.Sort(full);
            System.Array.Sort(edited);
            System.Array.Sort(editBytes);
            System.Array.Sort(fullBytes);
            UnityEngine.Debug.Log($"PY_TL drag actors=96 samples={samples} full_median_ms={full[samples / 2]:F3} repack_median_ms={edited[samples / 2]:F3} full_median_bytes={fullBytes[samples / 2]} repack_median_bytes={editBytes[samples / 2]}");
        }

        [Test]
        public void CrossingTheHistoryLimitEvictsWholeTicksAndReplaysExactly()
        {
            var rig = Create("Ring", 10f, 95);
            using var cache = new PyPreviewCache(rig.Scene, rig.Director);
            Assert.AreEqual(96, cache.Actors.Length);
            Assert.AreEqual(0, cache.AllocatedBytes);
            const int early = 15;
            const int pageEnd = 63;
            int late = cache.Capacity + early;
            int actor = cache.DirectorIndex;
            Assert.AreEqual(early + 1, cache.Seek(early, false, false).Steps);
            var start = cache.Frame(early, actor);
            var firstPage = cache.AllocatedBytes;
            cache.Seek(pageEnd, false, false);
            var boundary = cache.Frame(pageEnd, actor);
            cache.Seek(late, false, false);
            int bytes = cache.AllocatedBytes;
            var last = cache.Frame(late, actor);
            Assert.Greater(bytes, firstPage);
            Assert.LessOrEqual(bytes, rig.Scene.HistoryMiB * 1024 * 1024);
            Assert.AreEqual(early + 1, cache.FirstAvailable);
            Assert.AreEqual(late, cache.LastSimulated);
            Assert.AreEqual(late, cache.Stats(late).Tick);
            Assert.AreEqual(cache.FirstAvailable, cache.Stats(cache.FirstAvailable).Tick);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => cache.Frame(early, actor));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => cache.Stats(early));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => cache.Frame(late, cache.Actors.Length));
            foreach (int tick in new[] { late - 3, pageEnd + 1, late, pageEnd, cache.FirstAvailable })
            {
                var result = cache.Seek(tick, false, false);
                Assert.AreEqual(0, result.Steps);
                Assert.AreEqual(tick, cache.Stats(tick).Tick);
                Assert.AreEqual(tick, cache.Displayed);
            }
            Assert.AreEqual(boundary.Position, cache.Frame(pageEnd, actor).Position);
            Assert.AreEqual(late + 1, cache.TotalSteps);
            Assert.AreEqual(0, cache.Restarts);
            Assert.AreEqual(early + 1, cache.Seek(early, false, false).Steps);
            Assert.AreEqual(1, cache.Restarts);
            Assert.AreEqual(0, cache.FirstAvailable);
            Assert.AreEqual(start.Position, cache.Frame(early, actor).Position);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => cache.Frame(late, actor));
            Assert.AreEqual(late - early, cache.Seek(late, false, false).Steps);
            Assert.AreEqual(2 * (late + 1), cache.TotalSteps);
            Assert.AreEqual(last.Position, cache.Frame(late, actor).Position);
            Assert.AreEqual(last.Velocity, cache.Frame(late, actor).Velocity);
            Assert.AreEqual(bytes, cache.AllocatedBytes);
            Assert.AreEqual(rig.Rest, rig.Director.transform.localPosition);
        }

        [Test]
        public void ScrubbingBackwardCancelsAnUnfinishedSeekWithoutExtraSimulation()
        {
            var rig = Create("Seek", -8f);
            AnimationMode.StartAnimationMode();
            var cache = Show(rig, 12);
            var first = rig.Director.transform.localPosition;
            Assert.Greater(first.x, rig.Rest.x);
            Assert.AreSame(cache, Show(rig, FarTick, false));
            int progress = cache.TotalSteps;
            PyTimelinePreview.Continue();
            Assert.Greater(cache.TotalSteps, progress);
            int before = cache.TotalSteps;
            Assert.AreSame(cache, Show(rig, 4));
            Assert.IsFalse(cache.Pending);
            Assert.AreEqual(before, cache.TotalSteps);
            PyTimelinePreview.Continue();
            Assert.AreEqual(4, cache.Displayed);
            Assert.AreEqual(before, cache.TotalSteps);
            Assert.AreSame(cache, Show(rig, 12));
            Assert.AreEqual(first, rig.Director.transform.localPosition);
            Assert.AreEqual(0, cache.Restarts);
        }

        [Test]
        public void SwitchingDirectorsDuringCatchUpRestoresOnlyThePreviousScope()
        {
            var a = Create("First", -6f);
            var b = Create("Second", 13f);
            AnimationMode.StartAnimationMode();
            var first = Show(a, 20);
            var moved = a.Director.transform.localPosition;
            Assert.Greater(moved.x, a.Rest.x);
            Assert.AreEqual(b.Rest, b.Director.transform.localPosition);
            Show(a, FarTick, false);
            var second = Show(b, 18);
            Assert.AreNotSame(first, second);
            Assert.AreEqual(a.Rest, a.Director.transform.localPosition);
            Assert.Greater(b.Director.transform.localPosition.x, b.Rest.x);
            PyTimelinePreview.Continue();
            Assert.AreEqual(18, second.Displayed);
            Assert.AreNotSame(first, Show(a, 20));
            Assert.AreEqual(moved, a.Director.transform.localPosition);
            Assert.AreEqual(b.Rest, b.Director.transform.localPosition);
            Show(a, FarTick, false);
            TlPreview.Clear();
            Assert.IsFalse(PyTimelinePreview.IsSeeking);
            Assert.IsNull(PyTimelinePreview.Current);
            Assert.AreEqual(a.Rest, a.Director.transform.localPosition);
            Assert.AreEqual(b.Rest, b.Director.transform.localPosition);
        }

        [Test]
        public void EditingAnAssetDuringCatchUpRebakesTheOutstandingRequestFromRest()
        {
            var rig = Create("Rebake", 0f);
            AnimationMode.StartAnimationMode();
            var before = Show(rig, 24);
            float travelled = rig.Director.transform.localPosition.x - rig.Rest.x;
            Assert.Greater(travelled, 0f);
            Show(rig, FarTick, false);
            rig.Body.Mass *= 2f;
            EditorUtility.SetDirty(rig.Body);
            PyTimelinePreview.Continue();
            Assert.IsNull(PyTimelinePreview.Error);
            var after = PyTimelinePreview.Current;
            Assert.AreNotSame(before, after);
            Assert.AreEqual(FarTick, after.Requested);
            Assert.AreSame(after, Show(rig, 24));
            Assert.AreEqual(travelled * 0.5f, rig.Director.transform.localPosition.x - rig.Rest.x, 0.0001f);
        }

        static PyPreviewCache RebuiltWithSibling(Rig rig, PyPreviewCache before, Transform sibling, Vector3 expected)
        {
            var cache = Show(rig, 18);
            Assert.AreNotSame(before, cache);
            Assert.AreEqual(2, cache.Actors.Length);
            int other = 1 - cache.DirectorIndex;
            Assert.AreSame(sibling, cache.Actors[other].Transform);
            Assert.AreEqual(expected, cache.Frame(18, other).Position);
            Assert.AreEqual(expected, sibling.position);
            return cache;
        }

        [Test]
        public void AddingMovingReparentingAndRemovingASiblingRebakesAtTheSameTick()
        {
            var rig = Create("Hierarchy", 4f);
            var group = new GameObject("Group").transform;
            group.SetParent(rig.Scene.transform, false);
            group.localPosition = new Vector3(0f, 0f, 6f);
            var obstacle = Asset<PyBodyAsset>("Static obstacle");
            obstacle.Mode = PyBodyMode.Static;
            AnimationMode.StartAnimationMode();
            var original = Show(rig, 18);
            var moved = rig.Director.transform.localPosition;
            Assert.Greater(moved.x, rig.Rest.x);
            Assert.AreEqual(1, original.Actors.Length);

            var sibling = new GameObject("Sibling").transform;
            sibling.SetParent(rig.Scene.transform, false);
            sibling.localPosition = new Vector3(3f, -4f, 2f);
            sibling.gameObject.AddComponent<PyBodyAuthoring>().Body = obstacle;
            var added = RebuiltWithSibling(rig, original, sibling, sibling.position);
            sibling.localPosition = new Vector3(-3f, -5f, 2f);
            var edited = RebuiltWithSibling(rig, added, sibling, sibling.position);
            sibling.SetParent(group, false);
            var reparented = RebuiltWithSibling(rig, edited, sibling, group.TransformPoint(new Vector3(-3f, -5f, 2f)));
            Assert.AreSame(reparented, Show(rig, 18));
            Object.DestroyImmediate(sibling.gameObject);
            var removed = Show(rig, 18);
            Assert.AreNotSame(reparented, removed);
            Assert.AreEqual(1, removed.Actors.Length);
            Assert.AreEqual(moved, rig.Director.transform.localPosition);
            TlPreview.Clear();
            AnimationMode.StopAnimationMode();
            Assert.AreEqual(rig.Rest, rig.Director.transform.localPosition);
            Assert.AreEqual(new Vector3(0f, 0f, 6f), group.localPosition);
        }

        [Test]
        public void MovingAnAncestorRebakesFromRestAndKeepsTheEditWhenPreviewStops()
        {
            var rig = Create("Ancestor", -4f);
            var group = new GameObject("Group").transform;
            group.SetParent(rig.Scene.transform, false);
            var actor = rig.Director.transform;
            actor.SetParent(group, false);
            AnimationMode.StartAnimationMode();
            var before = Show(rig, 20);
            var moved = actor.localPosition;
            Assert.Greater(moved.x, rig.Rest.x);
            var offset = new Vector3(0f, 5f, -2f);
            group.localPosition = offset;
            var after = Show(rig, 20);
            Assert.AreNotSame(before, after);
            Assert.AreEqual(group.TransformPoint(moved), after.Frame(20, after.DirectorIndex).Position);
            Assert.AreEqual(moved, actor.localPosition);
            Assert.AreSame(after, Show(rig, 20));
            AnimationMode.StopAnimationMode();
            TlPreview.Clear();
            Assert.AreEqual(offset, group.localPosition);
            Assert.AreEqual(rig.Rest, actor.localPosition);
            Assert.AreEqual(group.TransformPoint(rig.Rest), actor.position);
        }

        [Test]
        public void EditsToANestedNextClipAndItsSettingsMarkerChangeTheSamePreviewTick()
        {
            var rig = Create("Chain", 0f, duration: 0.1d);
            var middle = Force("Middle", 0.1d, new Float3(4f, 0f, 0f), out _);
            var tail = Force("Tail", 1d, new Float3(0f, 0f, 40f), out var payload);
            Link((TimelineAsset)rig.Director.playableAsset, middle);
            var marker = Link(middle, tail);
            var forward = TlPreview.Evaluate(rig.Director, 0.5d);
            Assert.IsNull(PyTimelinePreview.Error);
            Assert.IsTrue(forward.Ran);
            Assert.Greater(forward.Position.z, rig.Rest.z);
            var first = PyTimelinePreview.Current;
            Assert.IsNotNull(first);

            payload.Data = new Py_Timeline_ForceClip_TlData { Newtons = new Float3(0f, 0f, -40f) };
            EditorUtility.SetDirty(payload);
            var backward = TlPreview.Evaluate(rig.Director, 0.5d);
            Assert.IsNull(PyTimelinePreview.Error);
            var second = PyTimelinePreview.Current;
            Assert.AreNotSame(first, second);
            Assert.IsTrue(backward.Ran);
            Assert.Less(backward.Position.z, rig.Rest.z);

            marker.End = TlEnd.Stop;
            marker.Next = null;
            EditorUtility.SetDirty(marker);
            var stopped = TlPreview.Evaluate(rig.Director, 0.5d);
            Assert.IsNull(PyTimelinePreview.Error);
            Assert.AreNotSame(second, PyTimelinePreview.Current);
            Assert.IsTrue(stopped.Ran);
            Assert.AreEqual(rig.Rest.z, stopped.Position.z);
            Assert.AreEqual(0, TlPreview.Evaluate(rig.Director, 0.5d).Steps);
            Assert.AreEqual(rig.Rest, rig.Director.transform.localPosition);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DisablingPreviewMidSeekRestoresItsScopeAndStopsContinuation(bool disableComponent)
        {
            var rig = Create("Cancel", 3f);
            AnimationMode.StartAnimationMode();
            Show(rig, 12);
            Show(rig, FarTick, false);
            if (disableComponent) rig.Scene.enabled = false;
            else rig.Scene.Preview = false;
            EditorUtility.SetDirty(rig.Scene);
            PyTimelinePreview.Continue();
            Assert.IsFalse(PyTimelinePreview.IsSeeking);
            Assert.IsNull(PyTimelinePreview.Current);
            Assert.AreEqual(rig.Rest, rig.Director.transform.localPosition);
        }
    }
}
