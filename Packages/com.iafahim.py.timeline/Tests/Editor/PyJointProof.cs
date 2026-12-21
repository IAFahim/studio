using System;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Py.Unity;
using Tl.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using global::Unity.Entities;
using Object = UnityEngine.Object;

namespace Py.Timeline
{
    public static class PyJointProof
    {
        const string Folder = "Library/Py Timeline";
        const int Ticks = PyJointDemo.Ticks;

        public static void Run()
        {
            Directory.CreateDirectory(Folder);
            PyJointDemo.BuildMissing();
            var director = PyJointDemo.OpenForEditing();
            var scene = director.GetComponentInParent<PyTimelineScene>();
            var original = director.transform.position;
            var rotation = director.transform.rotation;
            bool dirty = scene.gameObject.scene.isDirty;
            PyTimelineExport.Export(scene, director, Folder + "/Joint.tlib");
            var frames = new PyPreviewFrame[Ticks];
            Verify(scene, director, frames);
            Assert.AreEqual(original, director.transform.position);
            AnimationMode.StartAnimationMode();
            try
            {
                foreach (int tick in new[] { 0, 28, 52, 82, 96, 100, 112, 135, 155, 172, 190, 207, 220, 235, 244, 299, 160, 49, 0 })
                {
                    director.time = tick / 60d;
                    director.Evaluate();
                    for (int i = 0; PyTimelinePreview.IsSeeking && i <= tick + 1; i++) PyTimelinePreview.Continue();
                    if (PyTimelinePreview.Error != null) throw new InvalidOperationException(PyTimelinePreview.Error);
                    Assert.AreEqual(tick, PyTimelinePreview.Current.Displayed);
                    Assert.Less(Vector3.Distance(frames[tick].Position, director.transform.position), 0.00001f, "Bob position at " + tick);
                    Assert.Less(Quaternion.Angle(frames[tick].Rotation, director.transform.rotation), 0.1f, "Bob angle at " + tick);
                    if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                        Render(Camera.main, Folder + "/Joint-" + tick.ToString("D3") + ".png");
                }
                Assert.AreEqual(Ticks, PyTimelinePreview.Current.TotalSteps);
            }
            finally
            {
                AnimationMode.StopAnimationMode();
                TlPreview.Clear();
            }
            Assert.AreEqual(original, director.transform.position);
            Assert.AreEqual(rotation, director.transform.rotation);
            Assert.AreEqual(dirty, scene.gameObject.scene.isDirty);
            Debug.Log("PY_TL joint preview restored the SubScene");
        }

        static unsafe void Verify(PyTimelineScene scene, PlayableDirector owner, PyPreviewFrame[] history)
        {
            using var simulation = new PyTimelineSimulation(scene, owner);
            var actors = simulation.Actors;
            var driver = simulation.DirectorIndex;
            var id = actors[driver].Entity;
            var entities = simulation.Simulation.EntityManager;
            using var worlds = entities.CreateEntityQuery(ComponentType.ReadOnly<PyWorld>());
            var tiles = Enumerable.Range(0, actors.Length)
                .Where(i => i != driver && actors[i].Asset.Mode == PyBodyMode.Dynamic)
                .OrderBy(i => actors[i].Transform.position.x).ToArray();
            Assert.AreEqual(PyJointDemo.TileCount, tiles.Length);
            Assert.IsTrue(entities.HasComponent<PyJoint>(id));
            var values = new PyPreviewFrame[actors.Length];
            int hit = -1, toppled = 0;
            float left = 0f, right = -10f;
            var records = new StringBuilder("tick,digest\n");
            for (int tick = 0; tick < Ticks; tick++)
            {
                var stats = simulation.Step(values, 0, true);
                records.Append(tick + 1).Append(',').Append(stats.Digest.ToString("X16")).Append('\n');
                var bob = history[tick] = values[driver];
                var constraint = entities.GetComponentData<PyJoint>(id).Constraint;
                left = Mathf.Min(left, bob.Position.x);
                right = Mathf.Max(right, bob.Position.x);
                if (tick == 52)
                {
                    Assert.AreEqual(1, constraint.EnableMotor);
                    Assert.AreEqual(1, constraint.EnableLimit);
                    Assert.AreEqual(-118 * Mathf.Deg2Rad, constraint.MotorSpeed, 0.0001f);
                }
                if (tick == 82 || tick == 155)
                {
                    Assert.AreEqual(1, constraint.EnableDrive);
                    Assert.AreEqual(0, constraint.EnableMotor);
                    Assert.AreEqual(tick == 82 ? Mathf.PI / 4 : 0f, constraint.Drive.TargetPosition, 0.0001f);
                }
                if (tick == 235)
                {
                    Assert.AreEqual(0, constraint.Enabled);
                    Assert.Less(bob.Position.y, 0.59f);
                }
                if (tick == 244)
                {
                    Assert.AreEqual(1, constraint.Enabled);
                    Assert.AreEqual(0, constraint.EnableLimit);
                    Assert.Greater(bob.Position.y, 0.85f);
                }
                if (hit < 0)
                {
                    var world = worlds.GetSingleton<PyWorld>().Value;
                    int a = entities.GetComponentData<PyBody>(id).Id;
                    int b = entities.GetComponentData<PyBody>(actors[tiles[0]].Entity).Id;
                    for (int i = 0; i < world->Events.Length; i++)
                    {
                        var contact = world->Events[i];
                        if (contact.IsTrigger == 0 && ((contact.BodyA == a && contact.BodyB == b) || (contact.BodyA == b && contact.BodyB == a)))
                            hit = tick;
                    }
                }
                toppled = 0;
                foreach (var index in tiles)
                    if ((values[index].Rotation * Vector3.up).y < 0.45f) toppled++;
                if (tick == 82) Assert.AreEqual(0, toppled);
                if (tick % 30 == 0) Debug.Log($"PY_TL joint frame={tick} bob={bob.Position:F3} toppled={toppled} contacts={stats.Contacts}");
            }
            File.WriteAllText(Folder + "/Joint.csv", records.ToString());
            Debug.Log($"PY_TL joint ticks={Ticks} wind={left:F3} strike={right:F3} first_hit={hit} toppled={toppled} released={history[235].Position.y:F3} reset={history[244].Position.y:F3}");
            Assert.Less(left, -4.7f);
            Assert.Greater(right, -0.7f);
            Assert.That(hit, Is.InRange(90, 109));
            Assert.AreEqual(PyJointDemo.TileCount, toppled);
            foreach (int tile in tiles) Assert.Greater(values[tile].Position.y, 0f);
        }

        static void Render(Camera camera, string path)
        {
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
                File.WriteAllBytes(path, image.EncodeToPNG());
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
