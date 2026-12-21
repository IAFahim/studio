using System;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Py.Unity;
using Py.Vehicles;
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
    public static class PyDriveProof
    {
        const string Path = "Library/Py Timeline/Slalom";
        const int Ticks = PyDriveDemo.Ticks;

        public static void Run()
        {
            Directory.CreateDirectory("Library/Py Timeline");
            PyDriveDemo.BuildMissing();
            var owner = PyDriveDemo.OpenForEditing();
            var scene = owner.GetComponentInParent<PyTimelineScene>();
            var start = owner.transform.position;
            var rotation = owner.transform.rotation;
            bool dirty = scene.gameObject.scene.isDirty;
            PyTimelineExport.Export(scene, owner, Path + ".tlib");
            var hubs = owner.GetComponent<PyWheelVisuals>().Hubs;
            Assert.AreEqual(4, hubs.Length);
            var origins = hubs.Select(h => (h.localPosition, h.localRotation)).ToArray();
            var poses = new PyPreviewFrame[Ticks, hubs.Length];
            var history = Verify(scene, owner, poses);
            Assert.AreEqual(start, owner.transform.position);
            AnimationMode.StartAnimationMode();
            try
            {
                foreach (int tick in new[] { 0, 45, 74, 93, 120, 145, 170, 185, 195, 218, 232, 246, 275, 299, 170, 45, 299 })
                {
                    Scrub(owner, tick);
                    Assert.Less(Vector3.Distance(history[tick].Position, owner.transform.position), 0.00001f, "Chassis position at " + tick);
                    Assert.Less(Quaternion.Angle(history[tick].Rotation, owner.transform.rotation), 0.1f, "Chassis rotation at " + tick);
                    for (int i = 0; i < hubs.Length; i++)
                    {
                        Assert.Less(Vector3.Distance(poses[tick, i].Position, hubs[i].localPosition), 0.00001f, $"Hub {i} position at {tick}");
                        Assert.Less(Quaternion.Angle(poses[tick, i].Rotation, hubs[i].localRotation), 0.1f, $"Hub {i} rotation at {tick}");
                    }
                    if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) continue;
                    Render(Camera.main, "-" + tick.ToString("D3"));
                    if (tick == 74 || tick == 145 || tick == 195 || tick == 275)
                        Render(Camera.main, "-Kart-" + tick.ToString("D3"), owner.transform);
                }
                Assert.AreEqual(Ticks, PyTimelinePreview.Current.TotalSteps);
                TryBrake(owner, history[Ticks - 1]);
            }
            finally
            {
                AnimationMode.StopAnimationMode();
                TlPreview.Clear();
            }
            Assert.AreEqual(start, owner.transform.position);
            Assert.AreEqual(rotation, owner.transform.rotation);
            for (int i = 0; i < hubs.Length; i++)
                Assert.AreEqual(origins[i], (hubs[i].localPosition, hubs[i].localRotation));
            Assert.AreEqual(dirty, scene.gameObject.scene.isDirty);
            Debug.Log("PY_TL slalom preview restored the SubScene");
        }

        static void Scrub(PlayableDirector owner, int tick, bool refresh = false)
        {
            owner.time = tick / 60d;
            if (refresh) PyTimelinePreview.Refresh(owner);
            else owner.Evaluate();
            for (int i = 0; PyTimelinePreview.IsSeeking && i <= tick + 1; i++) PyTimelinePreview.Continue();
            if (PyTimelinePreview.Error != null) throw new InvalidOperationException(PyTimelinePreview.Error);
            Assert.IsFalse(PyTimelinePreview.IsSeeking);
            Assert.AreEqual(tick, PyTimelinePreview.Current.Displayed);
        }

        static void TryBrake(PlayableDirector owner, PyPreviewFrame reference)
        {
            var timeline = (TimelineAsset)owner.playableAsset;
            var clip = timeline.GetOutputTracks().SelectMany(track => track.GetClips()).Select(item => item.asset)
                .OfType<TlClip>().Single(item => item.Data is Py_Timeline_BrakeClip_TlData);
            var brake = (Py_Timeline_BrakeClip_TlData)clip.Data;
            var original = brake.Pressure;
            bool dirty = EditorUtility.IsDirty(clip);
            Assert.AreEqual(0.96f, original);
            try
            {
                brake.Pressure = 0.24f;
                Scrub(owner, Ticks - 1, true);
                var cache = PyTimelinePreview.Current;
                var missed = cache.Frame(Ticks - 1, cache.DirectorIndex);
                float extra = missed.Position.z - reference.Position.z;
                Debug.Log($"PY_TL slalom softer brake extra_metres={extra:F3} speed={missed.Velocity.magnitude:F3}");
                Assert.Greater(extra, 2f);
                Assert.Greater(missed.Velocity.z, 2f);
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null) Render(Camera.main, "-Overshoot");
            }
            finally
            {
                brake.Pressure = original;
            }
            Scrub(owner, Ticks - 1, true);
            Assert.AreEqual(reference.Position, owner.transform.position);
            Assert.AreEqual(dirty, EditorUtility.IsDirty(clip));
        }

        static PyPreviewFrame[] Verify(PyTimelineScene scene, PlayableDirector owner, PyPreviewFrame[,] poses)
        {
            using var simulation = new PyTimelineSimulation(scene, owner);
            int driver = simulation.DirectorIndex;
            var entity = simulation.Actors[driver].Entity;
            var entities = simulation.Simulation.EntityManager;
            var frames = new PyPreviewFrame[simulation.Actors.Length];
            var history = new PyPreviewFrame[Ticks];
            var cones = Enumerable.Range(0, frames.Length).Where(i => simulation.Actors[i].Asset &&
                simulation.Actors[i].Asset.Mode == PyBodyMode.Dynamic).ToArray();
            Assert.AreEqual(6, cones.Length);
            var trace = new StringBuilder("tick,digest\n");
            var controllers = new StringBuilder("tick,digest\n");
            for (int tick = 0; tick < Ticks; tick++)
            {
                var stats = simulation.Step(frames, 0, true);
                var car = history[tick] = frames[driver];
                var state = entities.GetComponentData<PyVehicleState>(entity);
                var wheels = entities.GetBuffer<PyWheel>(entity, true);
                Assert.AreEqual(4, wheels.Length);
                for (int i = 0; i < wheels.Length; i++)
                {
                    var actual = PyWheelPose.Local(wheels[i]);
                    poses[tick, i] = new PyPreviewFrame
                    {
                        Position = new Vector3(actual.pos.x, actual.pos.y, actual.pos.z),
                        Rotation = new Quaternion(actual.rot.x, actual.rot.y, actual.rot.z, actual.rot.w)
                    };
                }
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
                controllers.Append(tick + 1).Append(',').Append(VehicleDigest.Finish(hash).ToString("X16")).Append('\n');
                trace.Append(tick + 1).Append(',').Append(stats.Digest.ToString("X16")).Append('\n');
                if (tick == 74)
                {
                    Assert.Greater(state.Telemetry.ThrottlePosition, 0.9f);
                    Assert.Greater(state.State.SteeringPosition, 0.25f);
                    Assert.Greater(Mathf.Abs(wheels[0].State.SteerAngle), 0.1f);
                    Assert.Greater(Mathf.Abs(wheels[2].State.AngularVelocity), 5f);
                    foreach (var wheel in wheels)
                    {
                        Assert.AreEqual(1, wheel.State.Grounded);
                        Assert.Greater(wheel.State.SuspensionLength, 0f);
                        Assert.Less(wheel.State.SuspensionLength, wheel.Spec.SuspensionMaxLength);
                    }
                }
                if (tick == 145)
                {
                    Assert.Greater(car.Position.x, 3.5f);
                    Assert.Less(state.State.SteeringPosition, -0.3f);
                }
                if (tick == 170) Assert.Greater(wheels[2].Contact.BrakeTorque, wheels[0].Contact.BrakeTorque + 2000f);
                if (tick == 235) Assert.Greater(wheels[0].Contact.BrakeTorque, wheels[2].Contact.BrakeTorque + 500f);
                if (tick % 60 == 0 || tick == 170 || tick == Ticks - 1)
                    Debug.Log($"PY_TL slalom frame={tick} position={car.Position:F3} speed={car.Velocity.magnitude:F3} steer={state.State.SteeringPosition:F2}");
            }
            foreach (int i in cones)
            {
                var rest = simulation.Actors[i].Transform.position;
                Assert.Less(Vector3.Distance(rest, frames[i].Position), 0.08f, simulation.Actors[i].Transform.name);
                Assert.Greater((frames[i].Rotation * Vector3.up).y, 0.98f);
            }
            var last = history[Ticks - 1];
            Assert.Less(Mathf.Abs(last.Position.x), 0.5f);
            Assert.Less(Mathf.Abs(last.Position.z - PyDriveDemo.Bay), 0.55f);
            Assert.Less(last.Velocity.magnitude, 0.4f);
            File.WriteAllText(Path + ".csv", trace.ToString());
            File.WriteAllText(Path + ".controller.csv", controllers.ToString());
            return history;
        }

        static void Render(Camera camera, string name, Transform kart = null)
        {
            var position = camera.transform.position;
            var rotation = camera.transform.rotation;
            float size = camera.orthographicSize;
            var target = camera.targetTexture;
            var active = RenderTexture.active;
            var buffer = RenderTexture.GetTemporary(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            try
            {
                if (kart)
                {
                    camera.transform.position = kart.TransformPoint(new Vector3(5.7f, 3.9f, 6.8f));
                    camera.transform.LookAt(kart.position);
                    camera.orthographicSize = 2.35f;
                }
                camera.targetTexture = buffer;
                camera.Render();
                RenderTexture.active = buffer;
                image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path + name + ".png", image.EncodeToPNG());
            }
            finally
            {
                camera.transform.SetPositionAndRotation(position, rotation);
                camera.orthographicSize = size;
                camera.targetTexture = target;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(buffer);
                Object.DestroyImmediate(image);
            }
        }
    }
}
