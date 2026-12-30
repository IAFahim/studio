using System.Collections;
using System.IO;
using NUnit.Framework;
using Studio.PyDemo;
using UnityEngine;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
#endif

namespace Studio.Showcase.Tests
{
    public sealed class StudioPySurfacesTests
    {
        const int Ice = 0;
        const int Mud = 1;
        const int Grass = 2;
        const int Wood = 0;
        const int Rubber = 1;
        const int SlideTicks = 420;
        GameObject root;
        StudioPySurfaceSettings settings;

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
            if (settings != null) Object.DestroyImmediate(settings);
        }

        StudioPySurfaces MakeDemo()
        {
            settings = ScriptableObject.CreateInstance<StudioPySurfaceSettings>();
            root = new GameObject("Py Surfaces Test");
            var demo = root.AddComponent<StudioPySurfaces>();
            demo.Settings = settings;
            demo.enabled = false;
            demo.Begin();
            return demo;
        }

        [UnityTest]
        public IEnumerator EveryWheelReadsTheSurfaceOfItsLane()
        {
            var demo = MakeDemo();
            yield return null;
            Assert.That(demo.IsRunning, Is.True);
            Assert.That(demo.LaneCount, Is.EqualTo(3));
            Assert.That(demo.HasCars, Is.True);
            demo.Step(30);
            for (var lane = 0; lane < demo.LaneCount; lane++)
                for (var wheel = 0; wheel < 4; wheel++)
                {
                    Assert.That(demo.WheelOnGround(lane, wheel), Is.True, settings.Surfaces[lane].Name + " wheel " + wheel + " touches the mesh");
                    Assert.That(demo.WheelSurface(lane, wheel), Is.EqualTo((uint)demo.SurfaceId(lane)), "the triangle under the wheel carries the lane's surface");
                }
        }

        [UnityTest]
        public IEnumerator WoodSlidesFurthestOnIceAndShortestInMud()
        {
            var demo = MakeDemo();
            yield return null;
            demo.Step(SlideTicks);
            var ice = demo.CrateDistance(Ice, Wood);
            var grass = demo.CrateDistance(Grass, Wood);
            var mud = demo.CrateDistance(Mud, Wood);
            Assert.That(ice, Is.GreaterThan(grass * 2f), "ice " + ice + " m, grass " + grass + " m");
            Assert.That(grass, Is.GreaterThan(mud), "grass " + grass + " m, mud " + mud + " m");
            Assert.That(mud, Is.GreaterThan(0.5f), "the mud crate still moved");
        }

        [UnityTest]
        public IEnumerator ThePairOverrideStopsRubberOnIce()
        {
            var demo = MakeDemo();
            yield return null;
            Assert.That(demo.UsesPairOverride(Ice, Rubber), Is.True);
            Assert.That(demo.UsesPairOverride(Ice, Wood), Is.False);
            demo.Step(SlideTicks);
            var paired = demo.CrateDistance(Ice, Rubber);
            Assert.That(paired, Is.LessThan(demo.CrateDistance(Ice, Wood) * 0.5f), "rubber grips the ice through the pair");

            settings.Pairs.Clear();
            demo.Relaunch();
            Assert.That(demo.UsesPairOverride(Ice, Rubber), Is.False);
            demo.Step(SlideTicks);
            Assert.That(demo.CrateDistance(Ice, Rubber), Is.GreaterThan(paired * 2f), "without the pair rubber slides on the ice too");
        }

        [UnityTest]
        public IEnumerator CarsStopShortestWhereTyresGripMost()
        {
            var demo = MakeDemo();
            yield return null;
            demo.Step(SlideTicks);
            var ice = demo.CarDistance(Ice);
            var mud = demo.CarDistance(Mud);
            var grass = demo.CarDistance(Grass);
            Assert.That(ice, Is.GreaterThan(mud), "ice " + ice + " m, mud " + mud + " m");
            Assert.That(mud, Is.GreaterThan(grass), "mud " + mud + " m, grass " + grass + " m");
            Assert.That(grass, Is.GreaterThan(0.5f), "the grass car still moved");
        }

        [UnityTest]
        public IEnumerator TheSameLaunchGivesTheSameBits()
        {
            var demo = MakeDemo();
            yield return null;
            demo.Step(120);
            var first = demo.Digest;
            demo.Relaunch();
            demo.Step(120);
            Assert.That(demo.Digest, Is.EqualTo(first), "py repeats the run bit for bit");
        }

        [UnityTest]
        public IEnumerator RejectedPairSetupReleasesItsWorldAndCanRetry()
        {
            var neighbor = MakeDemo();
            var blocks = Py.PyMemory.Live;
            var digest = neighbor.Digest;
            var host = new GameObject("Rejected Py Surfaces");
            var invalid = ScriptableObject.CreateInstance<StudioPySurfaceSettings>();
            try
            {
                invalid.Cars = false;
                invalid.Pairs.Add(null);
                var demo = host.AddComponent<StudioPySurfaces>();
                demo.enabled = false;
                demo.Settings = invalid;
                Assert.Throws<System.NullReferenceException>(() => demo.Begin());
                Assert.That(Py.PyMemory.Live, Is.EqualTo(blocks));
                Assert.That(demo.IsRunning, Is.False);
                Assert.That(demo.LaneCount, Is.Zero);
                Assert.That(demo.CrateKindCount, Is.Zero);
                Assert.That(host.transform.childCount, Is.Zero);

                invalid.Pairs.RemoveAt(invalid.Pairs.Count - 1);
                demo.Begin();
                Assert.That(demo.IsRunning, Is.True);
                Assert.That(demo.LaneCount, Is.EqualTo(3));
                Assert.That(demo.CrateKindCount, Is.EqualTo(2));
                Assert.That(demo.UsesPairOverride(Ice, Rubber), Is.True);
                Assert.That(demo.Tick, Is.Zero);
                Assert.That(neighbor.Digest, Is.EqualTo(digest));
                Object.Destroy(host);
                yield return null;
                Assert.That(Py.PyMemory.Live, Is.EqualTo(blocks));
                Assert.That(neighbor.Digest, Is.EqualTo(digest));
            }
            finally
            {
                if (host != null) Object.DestroyImmediate(host);
                Object.DestroyImmediate(invalid);
            }
        }

#if UNITY_EDITOR
        const string ScenePath = "Assets/Py Surfaces/Py Surfaces.unity";

        [UnityTest]
        public IEnumerator TheBuiltSceneRunsWithItsSettingsAsset()
        {
            if (!File.Exists(ScenePath)) Assert.Ignore("Studio > Build Py Surfaces Demo creates the scene (./s d builds it).");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var demo = Object.FindAnyObjectByType<StudioPySurfaces>();
            Assert.That(demo, Is.Not.Null);
            Assert.That(demo.Settings, Is.Not.Null, "the builder assigns the settings asset");
            Assert.That(demo.View, Is.Not.Null, "the builder assigns the camera");
            Assert.That(demo.Settings.Relaunch, Is.Not.Null);
            Assert.That(demo.Settings.SurfaceMaterial, Is.Not.Null);
            Assert.That(demo.Settings.BodyMaterial, Is.Not.Null);
            Assert.That(demo.IsRunning, Is.True);
            Assert.That(demo.LaneCount, Is.EqualTo(demo.Settings.Surfaces.Count));
            var start = demo.Tick;
            var end = Time.realtimeSinceStartup + 5f;
            while (demo.Tick < start + 10 && Time.realtimeSinceStartup < end) yield return null;
            Assert.That(demo.Tick, Is.GreaterThanOrEqualTo(start + 10), "the demo steps py while it plays");
            Assert.That(demo.Settings.Relaunch.action.enabled, Is.False, "the demo reads its own copy and leaves the project's action alone");
            demo.enabled = false;
            demo.Relaunch();
            demo.Step(30);
            for (var lane = 0; lane < demo.LaneCount; lane++)
                Assert.That(demo.WheelSurface(lane, 0), Is.EqualTo((uint)demo.SurfaceId(lane)));
            Object.Destroy(demo.gameObject);
            yield return null;
        }
#endif
    }
}
