using NUnit.Framework;
using SA.Layers;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;

namespace Studio.MotionMatching.Tests
{
    public sealed class StudioWalkProgramTests
    {
        [Test]
        public void TheWalkProgramAsksForEachStepsSpeedInTurnThenStartsAgain()
        {
            using var world = new World("Studio walk program");
            var manager = world.EntityManager;
            var character = manager.CreateEntity(typeof(MotionBlackboard), typeof(StudioWalkClock));
            manager.SetComponentData(character, MotionBlackboard.Default);
            var steps = manager.AddBuffer<StudioWalkStep>(character);
            steps.Add(new StudioWalkStep { SpeedMetresPerSecond = 0f, Seconds = 1f });
            steps.Add(new StudioWalkStep { SpeedMetresPerSecond = 1.4f, Seconds = 0.5f });
            var walkProgram = world.CreateSystem<StudioWalkProgramSystem>();
            var elapsedSeconds = 0.0;

            MotionBlackboard BoardAfter(float frameSeconds)
            {
                elapsedSeconds += frameSeconds;
                world.SetTime(new TimeData(elapsedSeconds, frameSeconds));
                walkProgram.Update(world.Unmanaged);
                manager.CompleteAllTrackedJobs();
                return manager.GetComponentData<MotionBlackboard>(character);
            }

            var standing = BoardAfter(0.25f);
            Assert.That(standing.DesiredSpeed, Is.EqualTo(0f), "the first step stands still");
            Assert.That(standing.MoveInput, Is.EqualTo(float2.zero), "standing still asks for no direction");

            var walking = BoardAfter(0.75f);
            Assert.That(walking.DesiredSpeed, Is.EqualTo(1.4f), "after the first step's second the walk step starts");
            Assert.That(walking.MoveInput, Is.EqualTo(new float2(0f, 1f)), "walking asks to move forward");
            Assert.That(manager.GetComponentData<StudioWalkClock>(character).StepIndex, Is.EqualTo(1));

            var startedAgain = BoardAfter(0.5f);
            Assert.That(startedAgain.DesiredSpeed, Is.EqualTo(0f), "after the last step the program starts again from the first");
            Assert.That(manager.GetComponentData<StudioWalkClock>(character).StepIndex, Is.EqualTo(0));
        }
    }
}
