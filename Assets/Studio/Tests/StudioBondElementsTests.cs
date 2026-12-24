#if UNITY_EDITOR
using System.Collections;
using System.IO;
using Bond.Unity.Elements;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Studio.Showcase.Tests
{
    public sealed class StudioBondElementsTests
    {
        const string ScenePath = "Assets/BondElements/ElementsPlayground.unity";
        const uint SpreadFrames = 300;

        [UnityTest]
        public IEnumerator TheBuiltPlaygroundSpreadsFireAndKeepsTheSoakedCrateWet()
        {
            if (!File.Exists(ScenePath)) Assert.Ignore("Bond > Elements > Build Elements Playground creates the scene (./s d builds it).");
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var stage = Object.FindAnyObjectByType<BondElementsStage>();
            Assert.That(stage, Is.Not.Null);
            Assert.That(stage.Law, Is.Not.Null, "the builder assigns elements.sv.json");
            Assert.That(stage.Materials, Is.Not.Null, "the builder assigns the materials asset");
            Assert.That(stage.Tuning, Is.Not.Null, "the builder assigns the tuning asset");
            Assert.That(stage.World, Is.Not.Null, "the builder assigns the world asset");
            Assert.That(stage.Presentation, Is.Not.Null, "the builder assigns the presentation asset");
            Assert.That(stage.Things.Count, Is.GreaterThan(0), "the builder places the things of scene.json");
            var session = stage.Session;
            Assert.That(session, Is.Not.Null, "the stage starts its session when the scene plays");

            var before = session.Frame;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(session.Frame, Is.GreaterThan(before), "the stage ticks on the fixed step");

            var soaked = session.RowOf("crate.soaked");
            Assert.That(soaked, Is.GreaterThanOrEqualTo(0));
            Assert.That(session.Frame, Is.LessThan(SpreadFrames));
            while (session.Frame < SpreadFrames)
            {
                session.Tick();
                Assert.That(session.Level(soaked, session.Ids.OnFire), Is.False, "the soaked crate does not catch fire");
            }

            var burning = stage.CountWhere("grass", session.Ids.OnFire);
            var spent = stage.CountWhere("grass", session.Ids.BurnedOut);
            Assert.That(burning + spent, Is.GreaterThan(40), "fire spreads through the grass");
            Assert.That(session.Lane(soaked, session.Ids.Wet), Is.Positive, "the soaked crate stays wet");
            Assert.That(session.AdmitRefusals, Is.Zero);
            Object.Destroy(stage.gameObject);
            yield return null;
        }
    }
}
#endif
