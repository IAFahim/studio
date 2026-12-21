using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using NUnit.Framework;
using Py.Unity;
using Tl.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace Py.Timeline
{
    public static class PyRelayProof
    {
        const string Folder = "Library/Py Timeline";
        public const int Ticks = 300;

        public static void Run()
        {
            Directory.CreateDirectory(Folder);
            PyTimelineDemo.BuildMissing();
            var director = PyTimelineDemo.OpenForEditing();
            var scene = director.GetComponentInParent<PyTimelineScene>();
            Assert.IsNotNull(scene);
            var subScene = scene.gameObject.scene;
            bool dirty = subScene.isDirty;
            var rest = director.transform.position;
            PyTimelineExport.Export(scene, director, Folder + "/Relay.tlib");
            var records = new StringBuilder("tick,digest\n");
            var positions = new Vector3[Ticks];
            var before = Stopwatch.GetTimestamp();
            int contact = -1;
            float apex = 0f;
            float furthest = -10f;
            float shutter = 10f;
            float toppled = 0f;
            using (var simulation = new PyTimelineSimulation(scene, director))
            {
                double bake = (Stopwatch.GetTimestamp() - before) * 1000d / Stopwatch.Frequency;
                var frames = new PyPreviewFrame[simulation.Actors.Length];
                Assert.AreEqual(11, frames.Length);
                var starts = new Vector3[frames.Length];
                for (int i = 0; i < frames.Length; i++) starts[i] = simulation.Actors[i].Transform.position;
                var timer = Stopwatch.StartNew();
                for (int tick = 0; tick < Ticks; tick++)
                {
                    var step = simulation.Step(frames, 0, true);
                    records.Append(tick + 1).Append(',').Append(step.Digest.ToString("X16")).Append('\n');
                    var pos = positions[tick] = frames[simulation.DirectorIndex].Position;
                    apex = Mathf.Max(apex, pos.y);
                    furthest = Mathf.Max(furthest, pos.x);
                    if (step.Triggers > 0 && contact < 0) contact = tick;
                    for (int i = 0; i < frames.Length; i++)
                    {
                        var asset = simulation.Actors[i].Asset;
                        if (asset == null) continue;
                        if (asset.Mode == PyBodyMode.Kinematic) shutter = Mathf.Min(shutter, frames[i].Position.y);
                        if (asset.Mode == PyBodyMode.Dynamic && i != simulation.DirectorIndex)
                            toppled = Mathf.Max(toppled, Vector3.Distance(starts[i], frames[i].Position));
                    }
                    if (tick % 30 == 0)
                        Debug.Log($"PY_TL frame={tick} position={pos:F3} velocity={frames[simulation.DirectorIndex].Velocity:F3} contacts={step.Contacts} triggers={step.Triggers}");
                }
                timer.Stop();
                Debug.Log($"PY_TL relay bake_ms={bake:F2} sim_ms={timer.Elapsed.TotalMilliseconds:F2} contact={contact} peak={apex:F3} shutter={shutter:F3} right={furthest:F3} displaced={toppled:F3}");
            }
            File.WriteAllText(Folder + "/Relay.csv", records.ToString());
            Assert.That(contact, Is.InRange(30, 80));
            Assert.Greater(apex, 2f);
            Assert.Less(shutter, -1f);
            Assert.Greater(furthest, 2.6f);
            Assert.Greater(toppled, 0.4f);
            Assert.AreEqual(rest, director.transform.position);
            AnimationMode.StartAnimationMode();
            try
            {
                foreach (int tick in new[] { 0, 36, 54, 74, 86, 105, 121, 133, 144, 160, 186, 220, 299, 134, 76, 34, 0 })
                {
                    Seek(director, tick);
                    Assert.Less(Vector3.Distance(director.transform.position, positions[tick]), 0.000001f, "Preview diverged at " + tick);
                    if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                        Render(Camera.main, Folder + "/Relay-" + tick.ToString("D3") + ".png");
                }
                var cache = PyTimelinePreview.Current;
                Assert.AreEqual(Ticks, cache.TotalSteps);
                Measure(director);
                Assert.AreEqual(Ticks, cache.TotalSteps);
                Assert.AreSame(cache, PyTimelinePreview.Current);
            }
            finally
            {
                AnimationMode.StopAnimationMode();
                TlPreview.Clear();
            }
            Assert.AreEqual(rest, director.transform.position);
            Assert.AreEqual(dirty, subScene.isDirty);
            Debug.Log("PY_TL relay preview restored the SubScene");
        }

        static void Seek(PlayableDirector director, int tick)
        {
            director.time = tick / 60.0;
            director.Evaluate();
            for (int i = 0; PyTimelinePreview.IsSeeking && i <= tick + 1; i++) PyTimelinePreview.Continue();
            if (PyTimelinePreview.Error != null) throw new InvalidOperationException(PyTimelinePreview.Error);
            Assert.AreEqual(tick, PyTimelinePreview.Current.Displayed);
        }

        static void Measure(PlayableDirector director)
        {
            var times = new long[1000];
            for (int i = 0; i < 25; i++) Seek(director, i);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < times.Length; i++)
            {
                long start = Stopwatch.GetTimestamp();
                director.time = (i * 23 % Ticks) / 60d;
                director.Evaluate();
                times[i] = Stopwatch.GetTimestamp() - start;
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Array.Sort(times);
            double conversion = 1e6 / Stopwatch.Frequency;
            Debug.Log($"PY_TL mixed_seeks=1000 median_us={times[500] * conversion:F3} p95_us={times[950] * conversion:F3} gc={allocated} history={PyTimelinePreview.Current.AllocatedBytes}");
            Assert.AreEqual(0L, allocated, "Cached Timeline seeks should not allocate on the calling thread.");
        }

        static void Render(Camera camera, string path)
        {
            var original = camera.targetTexture;
            var prior = RenderTexture.active;
            var buffer = RenderTexture.GetTemporary(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            var texture = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = buffer;
                camera.Render();
                RenderTexture.active = buffer;
                texture.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(texture);
                camera.targetTexture = original;
                RenderTexture.active = prior;
                RenderTexture.ReleaseTemporary(buffer);
            }
        }
    }
}
