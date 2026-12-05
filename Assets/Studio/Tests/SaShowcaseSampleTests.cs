#if UNITY_EDITOR
using System;
using NUnit.Framework;
using SA;
using Unity.Entities;

namespace Studio.Showcase.Tests
{
    public sealed class SaShowcaseSampleTests
    {
        static Entity CharacterPlayingOneClip(EntityManager entities)
        {
            var character = entities.CreateEntity();
            entities.AddBuffer<ClipAsset>(character);
            entities.AddBuffer<MaskAsset>(character);
            entities.AddBuffer<ClipState>(character).Add(new ClipState { Speed = 1f, Weight = 1f, Fade = 1f });
            return character;
        }

        static bool StillPlaysItsClip(EntityManager entities, Entity character)
        {
            var states = entities.GetBuffer<ClipState>(character);
            return states.Length == 1 && states[0].Fade == 1f && states[0].FadeRate == 0f && states[0].Weight == 1f;
        }

        [Test]
        public void TheSaShowcaseScriptDrivesOnlyItsOwnCharacters()
        {
            var showcaseSystem = Type.GetType("ShowcaseSystem, Assembly-CSharp");
            var showcaseActor = Type.GetType("ShowcaseActor, Assembly-CSharp");
            if (showcaseSystem == null || showcaseActor == null)
                Assert.Ignore("The SA Showcase sample is not imported here. ./s d imports it.");
            using var world = new World("SA showcase sample next to another character");
            var entities = world.EntityManager;
            var otherCharacter = CharacterPlayingOneClip(entities);
            var showcaseCharacter = CharacterPlayingOneClip(entities);
            entities.AddComponent(showcaseCharacter, ComponentType.ReadWrite(showcaseActor));
            world.CreateSystem(showcaseSystem).Update(world.Unmanaged);
            entities.CompleteAllTrackedJobs();
            Assert.IsTrue(StillPlaysItsClip(entities, otherCharacter), "a character without ShowcaseActor keeps its clip");
            Assert.IsFalse(StillPlaysItsClip(entities, showcaseCharacter), "the showcase script drives a ShowcaseActor");
        }
    }
}
#endif
