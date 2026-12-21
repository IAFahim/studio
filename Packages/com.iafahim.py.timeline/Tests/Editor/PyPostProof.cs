using System;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Py.Unity;
using Tl.Generated;
using Tl.Unity;
using Tl.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Timeline;
using Object = UnityEngine.Object;

namespace Py.Timeline
{
    public static class PyPostProof
    {
        const string Path = "Library/Py Timeline/Post";
        const int Ticks = PyPostDemo.Ticks;

        public static void Run()
        {
            Directory.CreateDirectory("Library/Py Timeline");
            PyPostDemo.BuildMissing();
            var owner = PyPostDemo.OpenForEditing();
            var scene = owner.GetComponentInParent<PyTimelineScene>();
            var palette = owner.GetComponent<PyTimelinePresets>();
            Assert.IsNull(palette.VisualProblem());
            Assert.AreEqual(2, palette.Visuals.Length);
            var directors = scene.GetComponentsInChildren<PlayableDirector>();
            var flag = directors.Single(d => d.name == "Delivery flag");
            var positions = directors.Select(d => d.transform.position).ToArray();
            var rotations = directors.Select(d => d.transform.rotation).ToArray();
            bool dirty = scene.gameObject.scene.isDirty;
            PyTimelineExport.Export(scene, owner, Path + ".tlib");
            var frames = Verify(scene, owner);
            AnimationMode.StartAnimationMode();
            try
            {
                foreach (int frame in new[] { 0, 12, 29, 48, 67, 75, 76, 89, 97, 103, 112, 123, 124, 137, 155, 176, 188, 200, 239, 97, 75 })
                {
                    Scrub(owner, frame);
                    Assert.Less(Vector3.Distance(frames[frame].Position, owner.transform.position), 0.00001f);
                    Visible(palette, frames[frame].Preset);
                    Render("-" + frame.ToString("D3"));
                }
                Assert.AreEqual(Ticks, PyTimelinePreview.Current.TotalSteps);
                Retime(owner, flag, frames[200]);
            }
            finally
            {
                AnimationMode.StopAnimationMode();
                TlPreview.Clear();
            }
            for (int i = 0; i < directors.Length; i++)
            {
                Assert.AreEqual(positions[i], directors[i].transform.position);
                Assert.AreEqual(rotations[i], directors[i].transform.rotation);
            }
            Visible(palette, 0);
            Assert.AreEqual(dirty, scene.gameObject.scene.isDirty);
            Debug.Log("PY_TL Puff Post restored all directors and the original artwork");
        }

        static void Visible(PyTimelinePresets palette, int active)
        {
            for (int i = 0; i < palette.Visuals.Length; i++)
                foreach (var part in palette.Visuals[i].GetComponentsInChildren<MeshRenderer>(true))
                    Assert.AreEqual(i != active, part.forceRenderingOff, part.name);
        }

        static void Scrub(PlayableDirector owner, int frame, bool rebuild = false)
        {
            owner.time = frame / 60d;
            if (rebuild) PyTimelinePreview.Refresh(owner);
            else owner.Evaluate();
            for (int i = 0; PyTimelinePreview.IsSeeking && i <= frame + 1; i++) PyTimelinePreview.Continue();
            if (PyTimelinePreview.Error != null) throw new InvalidOperationException(PyTimelinePreview.Error);
            Assert.IsFalse(PyTimelinePreview.IsSeeking);
            Assert.AreEqual(frame, PyTimelinePreview.Current.Displayed);
        }

        static void Retime(PlayableDirector owner, PlayableDirector flag, in PyPreviewFrame expected)
        {
            var timeline = (TimelineAsset)owner.playableAsset;
            var shape = timeline.GetOutputTracks().SelectMany(track => track.GetClips())
                .Single(c => c.asset is TlClip action && action.Data is Py_Timeline_ShapeClip_TlData);
            double start = shape.start;
            double duration = shape.duration;
            var track = shape.GetParentTrack();
            bool dirty = EditorUtility.IsDirty(track);
            try
            {
                shape.start = PyPostDemo.Late / 60d;
                shape.duration = (PyPostDemo.Late + PyPostDemo.Span) / 60d - shape.start;
                Scrub(owner, 90, true);
                Assert.Less(owner.transform.position.x, -0.70f);
                Visible(owner.GetComponent<PyTimelinePresets>(), 0);
                Render("-Blocked");
                Scrub(owner, 200);
                var missed = owner.transform.position;
                Assert.That(missed.x, Is.InRange(-2.47f, -0.85f));
                Assert.AreEqual(1.02f, missed.y, 0.03f);
                Assert.AreEqual(1.1f, flag.transform.position.y, 0.005f);
                Assert.AreEqual(0, PyTimelinePreview.Current.Stats(176).Signals);
                Debug.Log($"PY_TL Puff Post frame=200 late={missed:F3} on_time={expected.Position:F3}");
                Render("-Miss");
            }
            finally
            {
                shape.start = start;
                shape.duration = duration;
            }
            Scrub(owner, 200, true);
            Assert.AreEqual(expected.Position, owner.transform.position);
            Assert.AreEqual(3.1f, flag.transform.position.y, 0.005f);
            Assert.AreEqual(77, PyTimelinePreview.Current.Stats(176).FirstSignalId);
            Assert.AreEqual(dirty, EditorUtility.IsDirty(track));
            Render("-Delivered");
        }

        static PyPreviewFrame[] Verify(PyTimelineScene scene, PlayableDirector owner)
        {
            using var run = new PyTimelineSimulation(scene, owner);
            var frames = new PyPreviewFrame[run.Actors.Length];
            var history = new PyPreviewFrame[Ticks];
            int id = run.DirectorIndex;
            int flag = Array.FindIndex(run.Actors, actor => actor.Transform.name == "Delivery flag");
            int fan = Array.FindIndex(run.Actors, actor => actor.Transform.name == "Fan blades");
            Assert.AreEqual(10, frames.Length);
            Assert.GreaterOrEqual(flag, 0);
            Assert.GreaterOrEqual(fan, 0);
            var trace = new StringBuilder("tick,digest\n");
            for (int i = 0; i < Ticks; i++)
            {
                var stats = run.Step(frames, 0, true);
                trace.Append(i + 1).Append(',').Append(stats.Digest.ToString("X16")).Append('\n');
                var fish = history[i] = frames[id];
                bool small = i >= PyPostDemo.Squeeze && i < PyPostDemo.Squeeze + PyPostDemo.Span;
                Assert.AreEqual(small ? 1 : 0, fish.Preset);
                Assert.IsFalse(fish.InvalidPreset);
                Assert.IsTrue(run.TryShape(fish, out var shape));
                Assert.AreEqual(PyShapeKind.Sphere, shape.Kind);
                Assert.AreEqual(small ? 0.31f : 0.72f, shape.Size.x, 0.0001f);
                int signal = i == 29 || i == 67 ? 31 : i == 176 ? 77 : 0;
                Assert.AreEqual(signal == 0 ? 0 : 1, stats.Signals, "Signal count at frame " + i);
                Assert.AreEqual(signal, stats.FirstSignalId);
                if (i == 12) Assert.Greater(Quaternion.Angle(Quaternion.identity, frames[fan].Rotation), 80f);
                if (i >= 30 && i <= 75)
                {
                    float delta = fish.Velocity.y - history[i - 1].Velocity.y;
                    Assert.AreEqual((i <= 67 ? 5f : -6f) / 60f, delta, 0.0001f, "Updraft at frame " + i);
                }
                if (i == 97)
                {
                    Assert.Less(Mathf.Abs(fish.Position.x), 0.07f);
                    Assert.Greater(fish.Position.y - shape.Size.x, 2.34f);
                    Assert.Less(fish.Position.y + shape.Size.x, 3.4f);
                }
                if (i <= 176) Assert.AreEqual(1.1f, frames[flag].Position.y, 0.005f);
                if (i >= 198) Assert.AreEqual(3.1f, frames[flag].Position.y, 0.005f);
            }
            var finish = history[Ticks - 1];
            Assert.AreEqual(5.55f, finish.Position.x, 0.025f);
            Assert.AreEqual(1.02f, finish.Position.y, 0.025f);
            Assert.Less(finish.Velocity.magnitude, 0.01f);
            File.WriteAllText(Path + ".csv", trace.ToString());
            Debug.Log($"PY_TL Puff Post ticks={Ticks} slot={history[97].Position:F3} delivered={finish.Position:F3} flag={frames[flag].Position:F3}");
            return history;
        }

        static void Render(string suffix)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var camera = Camera.main;
            var target = camera.targetTexture;
            var active = RenderTexture.active;
            var buffer = RenderTexture.GetTemporary(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = buffer;
                camera.Render();
                RenderTexture.active = buffer;
                image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path + suffix + ".png", image.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(image);
                camera.targetTexture = target;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(buffer);
            }
        }
    }
}
