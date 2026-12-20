using NUnit.Framework;
using SA.Animation;
using SA.Layers;
using Studio.MotionMatching.Editor;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;

namespace Studio.MotionMatching.Tests
{
    public sealed class StudioWalkProgramTests
    {
        [Test]
        public void RestoredWeightsMatchTheMannequinLocomotionLadder()
        {
            var weights = StudioMotionMatchingBuilder.WalkProgramWeights;
            Assert.That(weights.TrajectoryPosition, Is.EqualTo(3f));
            Assert.That(weights.FootPosition, Is.EqualTo(0.5f));
            Assert.That(weights.FootVelocity, Is.EqualTo(0.5f));
            Assert.That(weights.PlanarVelocity, Is.EqualTo(MotionDatabaseWeights.Default.PlanarVelocity));
        }

        [Test]
        public void TheWalkProgramAsksForEachStepsSpeedInTurnThenStartsAgain()
        {
            using var world = new World("Studio walk program");
            var manager = world.EntityManager;
            var character = MakeCharacter(world, Step(0f, 1f), Step(1.4f, 0.5f));
            var walkProgram = world.CreateSystem<StudioWalkProgramSystem>();

            var standing = UpdateWalkProgram(world, character, walkProgram, 0.25f);
            Assert.That(standing.DesiredSpeed, Is.EqualTo(0f), "the first step stands still");
            Assert.That(standing.MoveInput, Is.EqualTo(float2.zero), "standing still asks for no direction");

            var walking = UpdateWalkProgram(world, character, walkProgram, 0.75f);
            Assert.That(walking.DesiredSpeed, Is.EqualTo(1.4f), "after the first step's second the walk step starts");
            Assert.That(walking.MoveInput, Is.EqualTo(new float2(0f, 1f)), "walking asks to move forward");
            Assert.That(manager.GetComponentData<StudioWalkClock>(character).StepIndex, Is.EqualTo(1));

            var startedAgain = UpdateWalkProgram(world, character, walkProgram, 0.5f);
            Assert.That(startedAgain.DesiredSpeed, Is.EqualTo(0f), "after the last step the program starts again from the first");
            Assert.That(manager.GetComponentData<StudioWalkClock>(character).StepIndex, Is.EqualTo(0));
        }

        [Test]
        public void SeveralWholeCyclesPreserveTheCurrentStepsElapsedTime()
        {
            using var world = new World("Studio walk program");
            var character = MakeCharacter(world, Step(1f, 1f), Step(2f, 0.5f));
            var walkProgram = world.CreateSystem<StudioWalkProgramSystem>();
            UpdateWalkProgram(world, character, walkProgram, 1.125f);

            var afterCycles = UpdateWalkProgram(world, character, walkProgram, 1536f);
            Assert.That(afterCycles.DesiredSpeed, Is.EqualTo(2f));
            Assert.That(world.EntityManager.GetComponentData<StudioWalkClock>(character).SecondsIntoStep, Is.EqualTo(0.125f));

            var afterRemainingTime = UpdateWalkProgram(world, character, walkProgram, 0.375f);
            Assert.That(afterRemainingTime.DesiredSpeed, Is.EqualTo(1f));
        }

        [Test]
        public void DurationsWhoseCycleExceedsTheFloatRangeStillAdvance()
        {
            using var world = new World("Studio walk program");
            var character = MakeCharacter(world, Step(1f, float.MaxValue), Step(2f, float.MaxValue));
            var walkProgram = world.CreateSystem<StudioWalkProgramSystem>();
            var halfStep = float.MaxValue / 2f;

            UpdateWalkProgram(world, character, walkProgram, halfStep);
            var afterLargeFrame = UpdateWalkProgram(world, character, walkProgram, float.MaxValue);
            Assert.That(afterLargeFrame.DesiredSpeed, Is.EqualTo(2f));
            Assert.That(world.EntityManager.GetComponentData<StudioWalkClock>(character).SecondsIntoStep, Is.EqualTo(halfStep));

            var afterRemainingTime = UpdateWalkProgram(world, character, walkProgram, halfStep);
            Assert.That(afterRemainingTime.DesiredSpeed, Is.EqualTo(1f));
        }

        [TestCase(0f, 0f)]
        [TestCase(-1f, -2f)]
        [TestCase(float.PositiveInfinity, float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity, float.NegativeInfinity)]
        [TestCase(float.NaN, float.NaN)]
        [TestCase(0.01f, 0f)]
        public void AnInvalidStepRequestsIdleForTheMinimumDuration(float seconds, float speed)
        {
            using var world = new World("Studio walk program");
            var character = MakeCharacter(world, Step(speed, seconds), Step(2f, 1f));
            var walkProgram = world.CreateSystem<StudioWalkProgramSystem>();

            var idle = UpdateWalkProgram(world, character, walkProgram, 0.0625f);
            Assert.That(idle.DesiredSpeed, Is.Zero);
            Assert.That(idle.MoveInput, Is.EqualTo(float2.zero));
            Assert.That(world.EntityManager.GetComponentData<StudioWalkClock>(character).StepIndex, Is.Zero);

            var walking = UpdateWalkProgram(world, character, walkProgram, 0.0625f);
            Assert.That(walking.DesiredSpeed, Is.EqualTo(2f));
            Assert.That(world.EntityManager.GetComponentData<StudioWalkClock>(character).SecondsIntoStep, Is.EqualTo(0.125f - 0.1f));
        }

        [TestCase(-1f)]
        [TestCase(float.NegativeInfinity)]
        [TestCase(float.NaN)]
        public void InvalidFrameTimeLeavesTheCurrentStepAndItsElapsedTimeAlone(float frameSeconds)
        {
            using var world = new World("Studio walk program");
            var character = MakeCharacter(world, Step(1f, 0.5f), Step(2f, 1f));
            var walkProgram = world.CreateSystem<StudioWalkProgramSystem>();
            UpdateWalkProgram(world, character, walkProgram, 0.625f);

            var stillWalking = UpdateWalkProgram(world, character, walkProgram, frameSeconds);
            Assert.That(stillWalking.DesiredSpeed, Is.EqualTo(2f));
            Assert.That(world.EntityManager.GetComponentData<StudioWalkClock>(character).SecondsIntoStep, Is.EqualTo(0.125f));
        }

        [Test]
        public void ACorruptClockRecoversOnTheNextUpdate()
        {
            using var world = new World("Studio walk program");
            var character = MakeCharacter(world, Step(1f, 0.5f), Step(2f, 1f));
            world.EntityManager.SetComponentData(character, new StudioWalkClock { StepIndex = -1, SecondsIntoStep = float.NaN });
            var walkProgram = world.CreateSystem<StudioWalkProgramSystem>();

            var walking = UpdateWalkProgram(world, character, walkProgram, 0.625f);
            Assert.That(walking.DesiredSpeed, Is.EqualTo(2f));
            Assert.That(world.EntityManager.GetComponentData<StudioWalkClock>(character).SecondsIntoStep, Is.EqualTo(0.125f));
        }

        static StudioWalkStep Step(float speed, float seconds) =>
            new StudioWalkStep { SpeedMetresPerSecond = speed, Seconds = seconds };

        static Entity MakeCharacter(World world, params StudioWalkStep[] program)
        {
            var manager = world.EntityManager;
            var character = manager.CreateEntity(typeof(MotionBlackboard), typeof(StudioWalkClock));
            manager.SetComponentData(character, MotionBlackboard.Default);
            var steps = manager.AddBuffer<StudioWalkStep>(character);
            foreach (var step in program)
                steps.Add(step);
            return character;
        }

        static MotionBlackboard UpdateWalkProgram(World world, Entity character, SystemHandle walkProgram, float frameSeconds)
        {
            world.SetTime(new TimeData(world.Time.ElapsedTime + frameSeconds, frameSeconds));
            walkProgram.Update(world.Unmanaged);
            world.EntityManager.CompleteAllTrackedJobs();
            return world.EntityManager.GetComponentData<MotionBlackboard>(character);
        }
    }
}
