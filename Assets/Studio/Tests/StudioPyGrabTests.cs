using System.Collections;
using System.Collections.Generic;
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
    public sealed class StudioPyGrabTests
    {
        const int LightCrate = 0;
        const int HeavyCrate = 1;
        GameObject root;
        StudioPyGrabSettings settings;

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
            if (settings != null) Object.DestroyImmediate(settings);
        }

        StudioPyGrab MakeDemo()
        {
            settings = ScriptableObject.CreateInstance<StudioPyGrabSettings>();
            settings.Crates = new List<StudioPyGrabCrate>
            {
                new StudioPyGrabCrate { Name = "Light", Position = new Vector3(-2f, 0.3f, 0f), Size = Vector3.one * 0.6f, Mass = 4f },
                new StudioPyGrabCrate { Name = "Heavy", Position = new Vector3(2f, 0.7f, 0f), Size = Vector3.one * 1.4f, Mass = 150f },
            };
            root = new GameObject("Py Grab Test");
            var demo = root.AddComponent<StudioPyGrab>();
            demo.Settings = settings;
            demo.enabled = false;
            demo.Begin();
            return demo;
        }

        static Ray DownOnto(StudioPyGrab demo, int crate) => new Ray(demo.CratePosition(crate) + Vector3.up * 5f, Vector3.down);

        static float HighestWhileHolding(StudioPyGrab demo, int crate, float lift, int ticks)
        {
            Assert.That(demo.BeginGrab(DownOnto(demo, crate)), Is.True, "the ray from above hits the crate");
            Assert.That(demo.HeldCrate, Is.EqualTo(crate));
            demo.DragTo(demo.Target + Vector3.up * lift);
            var highest = float.MinValue;
            for (var i = 0; i < ticks; i++)
            {
                demo.Step();
                highest = Mathf.Max(highest, demo.CratePosition(crate).y);
            }
            return highest;
        }

        [UnityTest]
        public IEnumerator TheGrabLiftsALightCrate()
        {
            var demo = MakeDemo();
            yield return null;
            Assert.That(demo.IsRunning, Is.True);
            Assert.That(demo.CrateCount, Is.EqualTo(2));
            demo.Step(20);
            var rest = demo.CratePosition(LightCrate).y;
            Assert.That(demo.CanLift(LightCrate), Is.True, "4 kg weighs about 39 N, below the 600 N cap");
            Assert.That(HighestWhileHolding(demo, LightCrate, 1.5f, 120), Is.GreaterThan(rest + 1f), "the light crate rises toward the target");
        }

        [UnityTest]
        public IEnumerator TheForceCapKeepsTheHeavyCrateDown()
        {
            var demo = MakeDemo();
            yield return null;
            demo.Step(20);
            var rest = demo.CratePosition(HeavyCrate).y;
            Assert.That(demo.WeightOf(HeavyCrate), Is.GreaterThan(settings.MaxForce), "150 kg weighs about 1,470 N, above the 600 N cap");
            Assert.That(demo.CanLift(HeavyCrate), Is.False);
            Assert.That(HighestWhileHolding(demo, HeavyCrate, 2f, 180), Is.LessThan(rest + 0.05f), "the heavy crate never leaves the floor");
        }

        [UnityTest]
        public IEnumerator RaisingTheCapInTheSettingsLiftsTheHeavyCrate()
        {
            var demo = MakeDemo();
            yield return null;
            settings.MaxForce = 2000f;
            settings.Stiffness = 2000f;
            demo.PutBack();
            demo.Step(20);
            var rest = demo.CratePosition(HeavyCrate).y;
            Assert.That(demo.CanLift(HeavyCrate), Is.True);
            Assert.That(HighestWhileHolding(demo, HeavyCrate, 2f, 180), Is.GreaterThan(rest + 0.5f), "the settings asset is the one the grab reads");
        }

        [UnityTest]
        public IEnumerator LettingGoDropsTheCrateBackToTheFloor()
        {
            var demo = MakeDemo();
            yield return null;
            demo.Step(20);
            var rest = demo.CratePosition(LightCrate).y;
            HighestWhileHolding(demo, LightCrate, 1.5f, 90);
            demo.EndGrab();
            Assert.That(demo.IsHolding, Is.False);
            demo.Step(240);
            Assert.That(demo.CratePosition(LightCrate).y, Is.EqualTo(rest).Within(0.05f), "the released crate falls and rests on the floor");
        }

        [UnityTest]
        public IEnumerator TheSameGrabGivesTheSameBits()
        {
            var demo = MakeDemo();
            yield return null;
            demo.Step(20);
            HighestWhileHolding(demo, LightCrate, 1.5f, 60);
            demo.EndGrab();
            demo.Step(60);
            var first = demo.Digest;

            demo.PutBack();
            demo.Step(20);
            HighestWhileHolding(demo, LightCrate, 1.5f, 60);
            demo.EndGrab();
            demo.Step(60);
            Assert.That(demo.Digest, Is.EqualTo(first), "py repeats the run bit for bit");
        }


        [UnityTest]
        public IEnumerator DisablingDuringAHoldReleasesOnlyThatGrabAndAllowsAnother()
        {
            var demo = MakeDemo();
            var neighborRoot = new GameObject("Neighbor Py Grab");
            try
            {
                var neighbor = neighborRoot.AddComponent<StudioPyGrab>();
                neighbor.Settings = settings;
                neighbor.enabled = false;
                neighbor.Begin();
                yield return null;

                demo.Step(20);
                neighbor.Step(20);
                float rest = demo.CratePosition(LightCrate).y;
                demo.enabled = neighbor.enabled = true;
                Assert.That(HighestWhileHolding(demo, LightCrate, 1.5f, 120), Is.GreaterThan(rest + 1f));
                Assert.That(HighestWhileHolding(neighbor, LightCrate, 1.5f, 120), Is.GreaterThan(rest + 1f));
                ulong neighborBefore = neighbor.Digest;
                long tick = demo.Tick;
                var heavy = demo.CratePosition(HeavyCrate);

                demo.enabled = false;
                bool released = !demo.IsHolding && demo.HeldCrate == -1;
                Assert.That(demo.IsRunning, Is.True);
                Assert.That(demo.Tick, Is.EqualTo(tick), "disabling does not advance or reset the world");
                Assert.That(demo.CratePosition(HeavyCrate), Is.EqualTo(heavy));
                Assert.That(neighbor.Digest, Is.EqualTo(neighborBefore), "only the disabled owner's joint changes");
                Assert.That(neighbor.IsHolding, Is.True);

                yield return null;
                demo.enabled = true;
                yield return null;
                bool releasedAfterEnable = !demo.IsHolding && demo.HeldCrate == -1;
                demo.enabled = false;
                demo.Step(240);
                float dropped = demo.CratePosition(LightCrate).y;
                Assert.That(neighbor.IsHolding, Is.True);
                demo.EndGrab();
                demo.Step(240);
                float settled = demo.CratePosition(LightCrate).y;
                Assert.That(settled, Is.EqualTo(rest).Within(0.05f));

                demo.enabled = true;
                Assert.That(HighestWhileHolding(demo, LightCrate, 1.5f, 120), Is.GreaterThan(settled + 1f));
                demo.enabled = false;
                bool releasedAgain = !demo.IsHolding && demo.HeldCrate == -1;
                Assert.That(demo.BeginGrab(DownOnto(demo, LightCrate)), Is.True);
                demo.EndGrab();
                Assert.That(demo.IsHolding, Is.False);
                Assert.IsTrue(released && releasedAfterEnable && releasedAgain && Mathf.Abs(dropped - rest) <= .05f,
                    $"Release at disable={released}, after re-enable={releasedAfterEnable}, second disable={releasedAgain}; " +
                    $"rest height={rest}, dropped height={dropped}.");
            }
            finally { Object.DestroyImmediate(neighborRoot); }
        }

        [UnityTest]
        public IEnumerator FailedBeginReleasesItsWorldAndViewsAndCanRetry()
        {
            var neighbor = MakeDemo();
            var origin = Py.PyMemory.Live;
            var neighborDigest = neighbor.Digest;
            var host = new GameObject("Rejected Py Grab");
            var invalid = ScriptableObject.CreateInstance<StudioPyGrabSettings>();
            try
            {
                invalid.Crates = new List<StudioPyGrabCrate> { settings.Crates[0], null };
                var demo = host.AddComponent<StudioPyGrab>();
                demo.enabled = false;
                demo.Settings = invalid;
                System.Exception failure = null;
                try { demo.Begin(); }
                catch (System.Exception error) { failure = error; }
                var retained = Py.PyMemory.Live - origin;
                var partialCrates = demo.CrateCount;
                if (retained > 0 && !demo.IsRunning)
                {
                    var field = typeof(StudioPyGrab).GetField("world", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    var owner = (Py.World)field.GetValue(demo);
                    if (owner.Bodies.Capacity > 0)
                    {
                        owner.Dispose();
                        field.SetValue(demo, default(Py.World));
                    }
                }
                Assert.That(failure, Is.TypeOf<System.NullReferenceException>());
                Assert.That(demo.IsRunning, Is.False);
                Assert.That(demo.IsHolding, Is.False);
                yield return null;
                var partialViews = host.transform.childCount;

                invalid.Crates.RemoveAt(1);
                demo.Begin();
                Assert.That(demo.IsRunning, Is.True);
                Assert.That(demo.CrateCount, Is.EqualTo(1));
                Assert.That(demo.Tick, Is.Zero);
                Assert.That(neighbor.Digest, Is.EqualTo(neighborDigest));
                Object.Destroy(host);
                yield return null;
                Assert.That(Py.PyMemory.Live, Is.EqualTo(origin));
                Assert.That(neighbor.Digest, Is.EqualTo(neighborDigest));
                Assert.That(retained, Is.Zero);
                Assert.That(partialCrates, Is.Zero);
                Assert.That(partialViews, Is.Zero);
            }
            finally
            {
                if (host != null) Object.DestroyImmediate(host);
                Object.DestroyImmediate(invalid);
            }
        }

#if UNITY_EDITOR
        const string ScenePath = "Assets/Py Grab/Py Grab.unity";

        [UnityTest]
        public IEnumerator TheBuiltSceneGrabsWithItsSettingsAsset()
        {
            if (!File.Exists(ScenePath)) Assert.Ignore("Studio > Build Py Grab Demo creates the scene (./s d builds it).");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var demo = Object.FindAnyObjectByType<StudioPyGrab>();
            Assert.That(demo, Is.Not.Null);
            Assert.That(demo.Settings, Is.Not.Null, "the builder assigns the settings asset");
            Assert.That(demo.View, Is.Not.Null, "the builder assigns the camera");
            Assert.That(demo.Settings.Point, Is.Not.Null);
            Assert.That(demo.Settings.Press, Is.Not.Null);
            Assert.That(demo.Settings.PutBack, Is.Not.Null);
            Assert.That(demo.Settings.CrateMaterial, Is.Not.Null);
            Assert.That(demo.IsRunning, Is.True);
            Assert.That(demo.CrateCount, Is.EqualTo(demo.Settings.Crates.Count));
            var start = demo.Tick;
            var end = Time.realtimeSinceStartup + 5f;
            while (demo.Tick < start + 10 && Time.realtimeSinceStartup < end) yield return null;
            Assert.That(demo.Tick, Is.GreaterThanOrEqualTo(start + 10), "the demo steps py while it plays");
            Assert.That(demo.Settings.Point.action.enabled || demo.Settings.Press.action.enabled || demo.Settings.PutBack.action.enabled,
                Is.False, "the demo reads its own copies and leaves the project's actions alone");

            var heaviest = 0;
            var lightest = 0;
            for (var i = 1; i < demo.CrateCount; i++)
            {
                if (demo.Settings.Crates[i].Mass > demo.Settings.Crates[heaviest].Mass) heaviest = i;
                if (demo.Settings.Crates[i].Mass < demo.Settings.Crates[lightest].Mass) lightest = i;
            }
            demo.enabled = false;
            Assert.That(demo.CanLift(lightest), Is.True, "the lightest crate of the built scene can be lifted");
            Assert.That(demo.CanLift(heaviest), Is.False, "the heaviest crate of the built scene is above the cap");
            var rest = demo.CratePosition(heaviest).y;
            Assert.That(HighestWhileHolding(demo, heaviest, 2f, 120), Is.LessThan(rest + 0.05f));
            demo.EndGrab();
            rest = demo.CratePosition(lightest).y;
            Assert.That(HighestWhileHolding(demo, lightest, 1.5f, 120), Is.GreaterThan(rest + 0.8f));
            Object.Destroy(demo.gameObject);
            yield return null;
        }
#endif
    }
}
