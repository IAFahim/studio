using System.Linq;
using NUnit.Framework;

namespace Studio.Editor.Tests
{
    public sealed class StudioPyDemoListTests
    {
        [Test]
        public void TimeLabHasAPyCardAndAPlayableScene()
        {
            var scene = StudioTimeLabBuilder.ScenePath;
            Assert.That(StudioManifest.Load(".").Match("Time Lab", scene), Is.Not.Null);
            if (!StudioTimeLabBuilder.IsBuilt) return;
            var demo = StudioDemos.All(StudioSettings.LoadOrCreate()).Single(d => d.Scenes.Contains(scene));
            Assert.That(demo.Library, Is.EqualTo("py"));
            Assert.That(demo.Title, Is.EqualTo("Time Lab"));
            Assert.That(demo.Description, Is.Not.Empty);
        }

        [Test]
        public void ParcelFactoryHasAPyCardAndAPlayableScene()
        {
            var scene = StudioParcelFactoryBuilder.ScenePath;
            Assert.That(StudioManifest.Load(".").Match("Parcel Factory", scene), Is.Not.Null);
            if (!StudioParcelFactoryBuilder.IsBuilt) return;
            var demo = StudioDemos.All(StudioSettings.LoadOrCreate()).Single(d => d.Scenes.Contains(scene));
            Assert.That(demo.Library, Is.EqualTo("py"));
            Assert.That(demo.Title, Is.EqualTo("Parcel Factory"));
            Assert.That(demo.Description, Is.Not.Empty);
        }

        [Test]
        public void StuntDummiesHasAPyCardAndAPlayableScene()
        {
            var scene = StudioStuntDummiesBuilder.ScenePath;
            Assert.That(StudioManifest.Load(".").Match("Stunt Dummies", scene), Is.Not.Null);
            if (!StudioStuntDummiesBuilder.IsBuilt) return;
            var demo = StudioDemos.All(StudioSettings.LoadOrCreate()).Single(d => d.Scenes.Contains(scene));
            Assert.That(demo.Library, Is.EqualTo("py"));
            Assert.That(demo.Title, Is.EqualTo("Stunt Dummies"));
            Assert.That(demo.Description, Is.Not.Empty);
        }

        [Test]
        public void PinballAppearsOnThePyShelf()
        {
            var scene = StudioPinballBuilder.ScenePath;
            var card = StudioManifest.Load(".").Match("Pinball", scene);
            Assert.That(card, Is.Not.Null);
            if (!StudioPinballBuilder.IsBuilt) return;
            var demo = StudioDemos.All(StudioSettings.LoadOrCreate()).Single(d => d.Scenes.Contains(scene));
            Assert.That(demo.Library, Is.EqualTo("py"));
            Assert.That(demo.Title, Is.EqualTo("Pinball"));
            Assert.That(demo.Description, Is.Not.Empty);
        }

        [Test]
        public void StampedeAppearsOnThePyShelf()
        {
            var scene = StudioStampedeBuilder.ScenePath;
            var card = StudioManifest.Load(".").Match("Stampede", scene);
            Assert.That(card, Is.Not.Null);
            if (!StudioStampedeBuilder.IsBuilt) return;
            var demo = StudioDemos.All(StudioSettings.LoadOrCreate()).Single(d => d.Scenes.Contains(scene));
            Assert.That(demo.Library, Is.EqualTo("py"));
            Assert.That(demo.Title, Is.EqualTo("Stampede"));
            Assert.That(demo.Description, Is.Not.Empty);
        }

        [Test]
        public void SmashYardAppearsOnThePyShelf()
        {
            var scene = StudioSmashYardBuilder.ScenePath;
            var card = StudioManifest.Load(".").Match("Smash Yard", scene);
            Assert.That(card, Is.Not.Null);
            if (!StudioSmashYardBuilder.IsBuilt) return;
            var demo = StudioDemos.All(StudioSettings.LoadOrCreate()).Single(d => d.Scenes.Contains(scene));
            Assert.That(demo.Library, Is.EqualTo("py"));
            Assert.That(demo.Title, Is.EqualTo("Smash Yard"));
            Assert.That(demo.Description, Is.Not.Empty);
        }

        [Test]
        public void LaggyRaceAppearsOnThePyShelf()
        {
            var scene = StudioLaggyRaceBuilder.ScenePath;
            var card = StudioManifest.Load(".").Match("Laggy Race", scene);
            Assert.That(card, Is.Not.Null);
            if (!StudioLaggyRaceBuilder.IsBuilt) return;
            var demo = StudioDemos.All(StudioSettings.LoadOrCreate()).Single(d => d.Scenes.Contains(scene));
            Assert.That(demo.Library, Is.EqualTo("py"));
            Assert.That(demo.Title, Is.EqualTo("Laggy Race"));
            Assert.That(demo.Description, Is.Not.Empty);
        }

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
