using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Studio.Editor.Tests
{
    public sealed class StudioBondElementsListTests
    {
        const string ScenePath = "Assets/BondElements/ElementsPlayground.unity";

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
