using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using Py.Character;
using Py.Unity;
using Tl.Generated;
using Tl.Unity;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Object = UnityEngine.Object;

namespace Py.Timeline
{
    public sealed class PyShapePreviewTests
    {
        readonly List<Object> made = new List<Object>();

        T Asset<T>(string name) where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = name;
            made.Add(asset);
            return asset;
        }

        PyTimelineScene Scene()
        {
            var root = new GameObject("Preview geometry");
            made.Add(root);
            var scene = root.AddComponent<PyTimelineScene>();
            var settings = Asset<PyWorldAsset>("Settings");
            settings.Capacity = 64;
            root.GetComponent<PyWorldAuthoring>().Settings = settings;
            return scene;
        }

        static GameObject Actor(PyTimelineScene scene, string name, Vector3 position)
        {
            var actor = new GameObject(name);
            actor.transform.SetParent(scene.transform, false);
            actor.transform.localPosition = position;
            return actor;
        }

        PlayableDirector Director(GameObject actor)
        {
            var director = actor.AddComponent<PlayableDirector>();
            director.playableAsset = Asset<TimelineAsset>("Motion");
            director.playOnAwake = true;
            return director;
        }

        void Clip(PlayableDirector director, TlClipData data, int start, int length)
        {
            var timeline = (TimelineAsset)director.playableAsset;
            var track = timeline.CreateTrack<TlTrack>(null, data.MenuName);
            made.Add(track);
            track.Template = data.CreateDefault();
            var clip = track.CreateClip<TlClip>();
            made.Add(clip.asset);
            ((TlClip)clip.asset).Data = data;
            clip.start = start / 60d;
            clip.duration = (start + length) / 60d - clip.start;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = made.Count - 1; i >= 0; i--)
                if (made[i] != null) Object.DestroyImmediate(made[i]);
            made.Clear();
        }

        [Test]
        public unsafe void NativeShapeSlotsPreserveTheFrameSizeAndPresetRange()
        {
            Assert.AreEqual(48, sizeof(PyPreviewFrame));
            var frame = new PyPreviewFrame { Response = CollisionResponse.None, InvalidPreset = true };
            foreach (int slot in new[] { 0, 1, 16384, ushort.MaxValue })
            {
                frame.Preset = slot;
                Assert.AreEqual(slot, frame.Preset);
                Assert.AreEqual(CollisionResponse.None, frame.Response);
                Assert.IsTrue(frame.InvalidPreset);
            }
            Assert.Throws<OverflowException>(() => frame.Preset = -1);
            Assert.Throws<OverflowException>(() => frame.Preset = ushort.MaxValue + 1);
        }

        [Test]
        public void ColliderCullingKeepsGrazingShapesAndUsesTheOffsetWorldCenter()
        {
            var plane = new[] { new UnityEngine.Plane(Vector3.right, 0) };
            void Check(Shape native, float radius)
            {
                var shape = new PyPreviewShape(native);
                Assert.IsTrue(PyPreviewFrustum.Intersects(shape, Vector3.left * radius, plane));
                Assert.IsFalse(PyPreviewFrustum.Intersects(shape, Vector3.left * (radius + 0.1f), plane));
            }
            Check(new Shape { Type = ShapeType.Box, B = new V3(2, 3, 6), Orientation = Q.Identity }, 7f);
            Check(new Shape { Type = ShapeType.Capsule, A = V3.Up * -4, B = V3.Up * 4, Radius = 3f }, 7f);
            Check(new Shape { Type = ShapeType.Cylinder, C = new V3(3, 4, 20), Orientation = Q.Identity }, 5f);
            Check(new Shape { Type = ShapeType.Sphere, Radius = 3f }, 3f);
            var offset = new PyPreviewShape(new Shape { Type = ShapeType.Sphere, A = V3.Forward * 10f, Radius = 1f });
            var frame = new PyPreviewFrame { Position = Vector3.left * 10f, Rotation = Quaternion.Euler(0f, 90f, 0f) };
            offset.WorldPose(frame, out var center, out _);
            Assert.IsTrue(PyPreviewFrustum.Intersects(offset, center, plane));
            Assert.IsFalse(PyPreviewFrustum.Intersects(offset, frame.Position, plane));
        }

        [Test]
        public void DenseSceneOnlySubmitsCylinderGizmosNearTheView()
        {
            var frustum = GeometryUtility.CalculateFrustumPlanes(Matrix4x4.Ortho(-6, 6, -4, 4, 1, 120));
            var shape = new PyPreviewShape(new Shape
            {
                Type = ShapeType.Cylinder, C = new V3(0.5f, 0.5f, 20f), Orientation = Q.Identity
            });
            int visible = 0;
            for (int x = -32; x < 32; x++)
            for (int y = -32; y < 32; y++)
                if (PyPreviewFrustum.Intersects(shape, new Vector3(x, y, -20), frustum)) visible++;
            Assert.AreEqual(13 * 9, visible);
        }

        [Test]
        public void RotatedOffAxisCapsulesAndOffsetBoxesKeepTheirNativeOrigins()
        {
            var frame = new PyPreviewFrame { Position = new Vector3(-3, 4, 6), Rotation = Quaternion.Euler(17, 32, 65) };
            var a = new V3(1, 0, -2);
            var b = new V3(-2, 4, 1);
            var capsule = new PyPreviewShape(new Shape { Type = ShapeType.Capsule, A = a, B = b, Radius = 0.375f });
            capsule.WorldPose(frame, out var center, out var rotation);
            var axis = rotation * Vector3.up * capsule.Size.y;
            Assert.Less(Vector3.Distance(frame.Position + frame.Rotation * PyAuthoringMath.ToVector(a), center - axis), 0.00001f);
            Assert.Less(Vector3.Distance(frame.Position + frame.Rotation * PyAuthoringMath.ToVector(b), center + axis), 0.00001f);
            var sphere = new PyPreviewShape(new Shape { Type = ShapeType.Capsule, A = a, B = a, Radius = 0.375f });
            Assert.AreEqual(0, sphere.Size.y);
            Assert.AreEqual(Quaternion.identity, sphere.LocalRotation);
            var slope = Quaternion.Euler(0, 0, 32);
            var wall = new PyPreviewShape(new Shape
            {
                Type = ShapeType.Box, A = a, B = new V3(1, 2, 3), Orientation = PyAuthoringMath.ToPy(slope)
            });
            wall.WorldPose(frame, out center, out rotation);
            Assert.AreEqual(frame.Position + frame.Rotation * PyAuthoringMath.ToVector(a), center);
            Assert.AreEqual(frame.Rotation * slope, rotation);
            Assert.AreEqual(new V3(1, 2, 3), wall.Size);
        }

        [Test]
        public void CachedCharacterAndChassisShowTheGeometryFromTheRequestedTick()
        {
            var scene = Scene();
            var floor = Asset<PyBodyAsset>("Floor");
            floor.Mode = PyBodyMode.Static;
            floor.BoxSize = new Vector3(30f, 1f, 30f);
            Actor(scene, "Floor", Vector3.down * 0.5f).AddComponent<PyBodyAuthoring>().Body = floor;
            var actor = Actor(scene, "Runner", new Vector3(-4, 0.01f, 0)).AddComponent<PyCharacterAuthoring>();
            actor.Character = Asset<PyCharacterAsset>("Standing");
            actor.Character.Height = 1.875f;
            actor.Character.Radius = 0.375f;
            actor.Platformer = Asset<PyPlatformerAsset>("Low");
            actor.Platformer.Abilities = PlatformerAbilities.Crouch;
            actor.Platformer.CrouchHeight = 1.125f;
            var director = Director(actor.gameObject);
            Clip(director, new Py_Timeline_CrouchClip_TlData(), 12, 12);
            var car = Actor(scene, "Car", new Vector3(4, 0.85f, 0)).AddComponent<PyVehicleAuthoring>();
            car.Vehicle = Asset<PyVehicleAsset>("Chassis");
            car.Vehicle.CenterOfMass = new Vector3(0, -0.22f, 0.12f);
            using var cache = new PyPreviewCache(scene, director);
            cache.Seek(35, false, false);
            Assert.IsFalse(cache.TryShape(default, out _));
            int chassis = Array.FindIndex(cache.Actors, item => item.Transform == car.transform);
            Assert.GreaterOrEqual(chassis, 0);
            var body = cache.Frame(16, chassis);
            Assert.IsTrue(cache.TryShape(body, out var box));
            Assert.AreEqual(PyShapeKind.Box, box.Kind);
            Assert.AreEqual(PyAuthoringMath.ToPy(car.Vehicle.Size) * 0.5f, box.Size);
            box.WorldPose(body, out var center, out _);
            Assert.AreEqual(body.Position, center);
            long before = GC.GetAllocatedBytesForCurrentThread();
            int drawn = 0;
            for (int i = 0; i < 1000; i++)
                if (cache.TryShape(cache.Frame(i % 36, cache.DirectorIndex), out _)) drawn++;
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(1000, drawn);
            Assert.AreEqual(0, bytes);
            foreach (int tick in new[] { 35, 16, 8, 20 })
            {
                Assert.AreEqual(0, cache.Seek(tick, false, false).Steps);
                var frame = cache.Frame(tick, cache.DirectorIndex);
                Assert.IsTrue(cache.TryShape(frame, out var capsule));
                Assert.AreEqual(PyShapeKind.Capsule, capsule.Kind);
                float expected = tick >= 12 && tick < 24 ? 1.125f : 1.875f;
                Assert.AreEqual(0.375f, capsule.Size.x);
                Assert.AreEqual(expected, 2f * (capsule.Size.y + capsule.Size.x));
                capsule.WorldPose(frame, out center, out var rotation);
                Assert.Less(Vector3.Distance(frame.Position, center - rotation * Vector3.up * (expected * 0.5f)), 0.00001f);
            }
        }

        [TestCase("dimensions")]
        [TestCase("material")]
        [TestCase("motion")]
        [TestCase("preset")]
        [TestCase("shape")]
        public void InvalidBodyDataFailsBeforePreviewOrOverwritingAnExport(string problem)
        {
            var scene = Scene();
            var actor = Actor(scene, "Payload", Vector3.up);
            var original = Asset<PyBodyAsset>("Original");
            var alternate = Asset<PyBodyAsset>("Alternate");
            actor.AddComponent<PyBodyAuthoring>().Body = original;
            actor.AddComponent<PyTimelinePresets>().Presets = new[] { alternate };
            var director = Director(actor);
            Clip(director, new Py_Timeline_ShapeClip_TlData { Preset = 1 }, 3, 5);
            switch (problem)
            {
                case "dimensions": original.BoxSize = new Vector3(1, 0, 2); break;
                case "material": original.Restitution = 1.5f; break;
                case "motion": original.Mass = 0; break;
                case "preset": alternate.Shape = PyShapeKind.Cylinder; alternate.Height = -2; break;
                case "shape": alternate.Shape = (PyShapeKind)255; break;
            }
            string label = problem == "preset" || problem == "shape" ? "Payload preset 1" : "Payload";
            var error = Assert.Throws<InvalidOperationException>(() =>
            {
                using var preview = new PyTimelineSimulation(scene, director);
            });
            StringAssert.Contains(label, error.Message);
            var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var timeline = Path.Combine(directory, "Bad.tlib");
                var rig = Path.ChangeExtension(timeline, ".pyrig");
                File.WriteAllText(timeline, "saved library");
                File.WriteAllText(rig, "saved rig");
                var failure = Assert.Throws<InvalidOperationException>(() => PyTimelineExport.Export(scene, director, timeline));
                StringAssert.Contains(label, failure.Message);
                Assert.AreEqual("saved library", File.ReadAllText(timeline));
                Assert.AreEqual("saved rig", File.ReadAllText(rig));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [Test]
        public void ScaledColliderClipsMixWithMotionAndRestoreEachChannelAtItsOwnEnd()
        {
            var scene = Scene();
            var actor = Actor(scene, "Payload", Vector3.up);
            actor.transform.localScale = new Vector3(2f, 1f, 0.5f);
            var box = Asset<PyBodyAsset>("Original");
            box.BoxSize = new Vector3(2, 1, 1);
            box.GravityFactor = 0f;
            box.LinearDamping = 0f;
            actor.AddComponent<PyBodyAuthoring>().Body = box;
            var capsule = Asset<PyBodyAsset>("Short");
            capsule.Shape = PyShapeKind.Capsule;
            capsule.Radius = 0.5f;
            capsule.Height = 1f;
            capsule.Center = new Vector3(0.25f, 0.5f, -1f);
            capsule.Response = CollisionResponse.RaiseTriggerEvents;
            var sphere = Asset<PyBodyAsset>("Ball");
            sphere.Shape = PyShapeKind.Sphere;
            sphere.Radius = 0.375f;
            var drum = Asset<PyBodyAsset>("Drum");
            drum.Shape = PyShapeKind.Cylinder;
            drum.Radius = 0.625f;
            drum.Height = 3f;
            actor.AddComponent<PyTimelinePresets>().Presets = new[] { capsule, sphere, drum };
            var director = Director(actor);
            Clip(director, new Py_Timeline_ColliderClip_TlData { Preset = 1 }, 4, 8);
            Clip(director, new Py_Timeline_CollisionClip_TlData { Response = CollisionResponse.None }, 8, 8);
            Clip(director, new Py_Timeline_ShapeClip_TlData { Preset = 2 }, 12, 8);
            Clip(director, new Py_Timeline_ShapeClip_TlData { Preset = 3 }, 20, 8);
            Clip(director, new Py_Timeline_ImpulseClip_TlData { NewtonSeconds = new Tl.Mathematics.float3(1, 0, 0) }, 0, 1);
            const string path = "Library/Py Timeline/ScaledShapes";
            PyTimelineExport.Export(scene, director, path + ".tlib");
            using var preview = new PyTimelineSimulation(scene, director);
            var frames = new PyPreviewFrame[1];
            var trace = new StringBuilder("tick,digest\n");
            for (int tick = 0; tick < 36; tick++)
            {
                var stats = preview.Step(frames, 0, true);
                trace.Append(tick + 1).Append(',').Append(stats.Digest.ToString("X16")).Append('\n');
                var frame = frames[0];
                Assert.IsFalse(frame.InvalidPreset);
                Assert.IsTrue(preview.TryShape(frame, out var shape));
                int slot = tick < 4 || tick >= 28 ? 0 : tick < 12 ? 1 : tick < 20 ? 2 : 3;
                Assert.AreEqual(slot, frame.Preset);
                Assert.AreEqual(tick >= 8 && tick < 16 ? CollisionResponse.None :
                    slot == 1 ? CollisionResponse.RaiseTriggerEvents : CollisionResponse.Collide, frame.Response);
                switch (slot)
                {
                    case 0:
                        Assert.AreEqual(PyShapeKind.Box, shape.Kind);
                        Assert.AreEqual(new V3(2, 0.5f, 0.25f), shape.Size);
                        break;
                    case 1:
                        Assert.AreEqual(PyShapeKind.Capsule, shape.Kind);
                        Assert.AreEqual(new V3(1f, 0f, 0f), shape.Size);
                        Assert.AreEqual(new Vector3(0.5f, 0.5f, -0.5f), shape.LocalCenter);
                        break;
                    case 2:
                        Assert.AreEqual(PyShapeKind.Sphere, shape.Kind);
                        Assert.AreEqual(0.75f, shape.Size.x);
                        break;
                    case 3:
                        Assert.AreEqual(PyShapeKind.Cylinder, shape.Kind);
                        Assert.AreEqual(new V3(1.25f, 1.5f, 0f), shape.Size);
                        break;
                }
            }
            Assert.Greater(frames[0].Position.x, 0f);
            File.WriteAllText(path + ".csv", trace.ToString());
        }

        [Test]
        public void PresetsAndResponsesUseRecordedGeometryAfterARewind()
        {
            var scene = Scene();
            var wall = Actor(scene, "Wall", new Vector3(-2f, 3f, 4f));
            wall.transform.localRotation = Quaternion.Euler(0, 0, 24);
            var box = Asset<PyBodyAsset>("Wall");
            box.Mode = PyBodyMode.Static;
            box.BoxSize = new Vector3(3, 0.35f, 1.8f);
            box.Center = new Vector3(0.25f, 0.75f, 0);
            wall.AddComponent<PyBodyAuthoring>().Body = box;
            var drum = Asset<PyBodyAsset>("Drum");
            drum.Shape = PyShapeKind.Cylinder;
            drum.Radius = 0.625f;
            drum.Height = 1.75f;
            drum.Center = new Vector3(0.25f, -0.5f, 0);
            var ball = Asset<PyBodyAsset>("Ball");
            ball.Shape = PyShapeKind.Sphere;
            ball.Radius = 0.375f;
            wall.AddComponent<PyTimelinePresets>().Presets = new[] { drum, ball };
            var director = Director(wall);
            Clip(director, new Py_Timeline_ShapeClip_TlData { Preset = 1 }, 8, 14);
            Clip(director, new Py_Timeline_CollisionClip_TlData { Response = CollisionResponse.RaiseTriggerEvents }, 13, 5);
            Clip(director, new Py_Timeline_ShapeClip_TlData { Preset = 2 }, 24, 5);
            using var cache = new PyPreviewCache(scene, director);
            cache.Seek(34, false, false);
            drum.Radius = 8;
            foreach (int tick in new[] { 34, 25, 15, 10, 6 })
            {
                var frame = cache.Frame(tick, cache.DirectorIndex);
                Assert.IsTrue(cache.TryShape(frame, out var shape));
                Assert.AreEqual(tick == 15 ? CollisionResponse.RaiseTriggerEvents : CollisionResponse.Collide, frame.Response);
                if (tick == 25)
                {
                    Assert.AreEqual(PyShapeKind.Sphere, shape.Kind);
                    Assert.AreEqual(0.375f, shape.Size.x);
                }
                else if (tick == 10 || tick == 15)
                {
                    Assert.AreEqual(PyShapeKind.Cylinder, shape.Kind);
                    Assert.AreEqual(new V3(0.625f, 0.875f, 0), shape.Size);
                    Assert.AreEqual(drum.Center, shape.LocalCenter);
                }
                else
                {
                    Assert.AreEqual(PyShapeKind.Box, shape.Kind);
                    shape.WorldPose(frame, out var center, out _);
                    Assert.Less(Vector3.Distance(wall.transform.TransformPoint(box.Center), center), 0.00001f);
                }
            }
        }
    }
}
