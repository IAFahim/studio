using System.Linq;
using NUnit.Framework;

namespace Studio.Editor.Tests
{
    public sealed class StudioPyDemoListTests
    {
        [Test]
        public void PyGrabAndPySurfacesAreListedUnderPyWithTheirCards()
        {
            if (!StudioPyGrabBuilder.IsBuilt || !StudioPySurfacesBuilder.IsBuilt)
                Assert.Ignore("Set Up All Demos builds both scenes (./s d builds them).");
            var demos = StudioDemos.All(StudioSettings.LoadOrCreate());
            var manifest = StudioManifest.Load(".");
            Assert.That(manifest, Is.Not.Null, "studio-demos.json loads");
            foreach (var scene in new[] { StudioPyGrabBuilder.ScenePath, StudioPySurfacesBuilder.ScenePath })
            {
                var demo = demos.Single(d => d.Scenes.Contains(scene));
                Assert.That(demo.Library, Is.EqualTo("py"), scene + " is listed under py");
                Assert.That(demo.Description, Is.Not.Empty, scene + " shows its README's first paragraph");
                Assert.That(manifest.Match(demo.Title, scene), Is.Not.Null, demo.Title + " has a card in studio-demos.json");
            }
        }
    }
}
