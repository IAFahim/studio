using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Studio.Editor.Tests
{
    public sealed class StudioBondElementsListTests
    {
        const string ScenePath = "Assets/BondElements/ElementsPlayground.unity";

        [Test]
        public void SvLegoBuilderOutputsMatchTheAvailableNeedleIntegration()
        {
            const string scene = "Assets/BondSvPlayground/BondSvPlayground.unity";
            const string words = "Assets/BondSvPlaygroundWords/BondSvPlaygroundWords.unity";
            var needleComponent = System.Type.GetType("Bond.Unity.SvLego.BondSvLegoNeedle, Bond.Unity.SvLego.Needle");
            var needleSettings = System.Type.GetType("Bond.Unity.SvLego.BondSvNeedleSettings, Bond.Unity.SvLego.Needle");
            string[] expected = needleComponent != null && needleSettings != null
                ? new[] { scene, words } : new[] { scene };
            Assert.That(StudioDemos.BuilderOutputs(StudioShowcaseBuilder.SvBuildMenu), Is.EqualTo(expected));
        }

        [Test]
        [Explicit("Runs only in a disposable, fully prepared Studio copy with the Return clip removed.")]
        public void APartialTimelineUnitPlaygroundReportsTheMissingAssetAndPreservesTheRest()
        {
            string root = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, ".."));
            string permitted = System.Environment.GetEnvironmentVariable("STUDIO_PARTIAL_BUILDER_DISPOSABLE");
            Assert.That(permitted, Is.EqualTo(root), "Run only on the explicitly nominated disposable project.");
            string marker = Path.Combine(root, ".studio-partial-builder-probe");
            Assert.That(File.Exists(marker), Is.True, "A disposable runner must create the marker before running this isolated test.");

            var settings = StudioSettings.LoadOrCreate();
            Assert.That(settings.MoreBuilders, Does.Contain(StudioSettings.TimelineUnitBuilder));
            const string missing = "Assets/BondTimelineUnit/Return.playable";
            string[] outputs = StudioDemos.BuilderOutputs(StudioSettings.TimelineUnitBuilder);
            Assert.That(outputs, Does.Contain(missing));
            Assert.That(outputs.Length, Is.EqualTo(6));
            Assert.That(File.Exists(missing), Is.False, "Precondition: the isolated runner removed the Return asset, not a normal project.");
            Assert.That(UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Timeline.TimelineAsset>(missing), Is.Null);
            var retained = outputs.Where(path => path != missing).ToArray();
            Assert.That(retained.All(File.Exists), Is.True);
            var bytes = retained.Select(File.ReadAllBytes).ToArray();
            var metas = retained.Select(path => File.ReadAllBytes(path + ".meta")).ToArray();

            var failures = StudioDemos.BuildAll();

            Assert.That(File.Exists(missing), Is.False, "A partial authored scene must not be silently rebuilt.");
            for (int i = 0; i < retained.Length; i++)
            {
                Assert.That(File.ReadAllBytes(retained[i]), Is.EqualTo(bytes[i]), retained[i]);
                Assert.That(File.ReadAllBytes(retained[i] + ".meta"), Is.EqualTo(metas[i]), retained[i] + ".meta");
            }
            Assert.That(failures, Has.Count.EqualTo(1), string.Join("\n", failures));
            Assert.That(failures[0], Does.Contain("Timeline Unit Playground").And.Contain(missing),
                "Set Up All Demos must report only the missing required Return clip rather than keep a partial playground.");
        }

        [Test]
        public void SetUpAllDemosBuildsTheElementsPlaygroundAndTheWindowShowsItsCard()
        {
            var settings = StudioSettings.LoadOrCreate();
            Assert.That(settings.MoreBuilders, Does.Contain(StudioSettings.ElementsBuilder), "Set Up All Demos runs the elements builder");
            Assert.That(StudioDemos.BuilderOutputs(StudioSettings.ElementsBuilder), Does.Contain(ScenePath));
            if (!File.Exists(ScenePath)) Assert.Ignore("Set Up All Demos builds the scene (./s d builds it).");
            var demo = StudioDemos.All(settings).Single(d => d.Scenes.Contains(ScenePath));
            var manifest = StudioManifest.Load(".");
            Assert.That(manifest, Is.Not.Null, "studio-demos.json loads");
            Assert.That(manifest.Match(demo.Title, ScenePath), Is.Not.Null, demo.Title + " has a card in studio-demos.json");
        }
    }
}
