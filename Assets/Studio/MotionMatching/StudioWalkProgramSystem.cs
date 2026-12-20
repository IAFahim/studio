using SA.Layers;
using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;

namespace Studio.MotionMatching
{
    [InternalBufferCapacity(8)]
    public struct StudioWalkStep : IBufferElementData
    {
        internal const float MinimumSeconds = 0.1f;

        public float SpeedMetresPerSecond;
        public float Seconds;

        internal static float FiniteNonNegativeOrZero(float value) =>
            math.isfinite(value) && value > 0f ? value : 0f;

        internal static float ValidDuration(float seconds) =>
            math.isfinite(seconds) && seconds >= MinimumSeconds ? seconds : MinimumSeconds;
    }

    public struct StudioWalkClock : IComponentData
    {
        public int StepIndex;
        public float SecondsIntoStep;
        public bool Manual;
        public float Speed;
    }

    [BurstCompile]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateBefore(typeof(LayersSystemGroup))]
    public partial struct StudioWalkProgramSystem : ISystem
    {
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.Dependency = new AskForTheStepsSpeedJob
            {
                SecondsThisFrame = StudioWalkStep.FiniteNonNegativeOrZero(SystemAPI.Time.DeltaTime)
            }.ScheduleParallel(state.Dependency);
        }

        [BurstCompile]
        partial struct AskForTheStepsSpeedJob : IJobEntity
        {
            public float SecondsThisFrame;

            void Execute(ref StudioWalkClock clock, ref MotionBlackboard board, in DynamicBuffer<StudioWalkStep> steps)
            {
                if (clock.Manual)
                {
                    Ask(ref board, clock.Speed);
                    return;
                }
                var stepCount = steps.Length;
                if (stepCount == 0)
                    return;

                var stepIndex = math.clamp(clock.StepIndex, 0, stepCount - 1);
                var step = steps[stepIndex];
                var stepSeconds = StudioWalkStep.ValidDuration(step.Seconds);
                double previousSeconds = StudioWalkStep.FiniteNonNegativeOrZero(clock.SecondsIntoStep);
                var seconds = previousSeconds + SecondsThisFrame;
                if (seconds >= stepSeconds)
                {
                    var cycleSeconds = 0d;
                    for (var index = 0; index < stepCount; index++)
                        cycleSeconds += StudioWalkStep.ValidDuration(steps[index].Seconds);

                    seconds = previousSeconds % cycleSeconds + SecondsThisFrame % cycleSeconds;
                    if (seconds >= cycleSeconds)
                        seconds -= cycleSeconds;
                    for (var crossedSteps = 0; crossedSteps < stepCount && seconds >= stepSeconds; crossedSteps++)
                    {
                        seconds -= stepSeconds;
                        stepIndex = stepIndex + 1 == stepCount ? 0 : stepIndex + 1;
                        step = steps[stepIndex];
                        stepSeconds = StudioWalkStep.ValidDuration(step.Seconds);
                    }
                }

                clock.StepIndex = stepIndex;
                var storedSeconds = (float)seconds;
                clock.SecondsIntoStep = storedSeconds < stepSeconds
                    ? storedSeconds
                    : math.asfloat(math.asuint(stepSeconds) - 1u);

                Ask(ref board, step.SpeedMetresPerSecond);
            }

            static void Ask(ref MotionBlackboard board, float speed)
            {
                var askedSpeed = StudioWalkStep.FiniteNonNegativeOrZero(speed);
                board.MoveInput = askedSpeed > 0f ? new float2(0f, 1f) : float2.zero;
                board.DesiredSpeed = askedSpeed;
                board.DesiredFacingRadians = 0f;
            }
        }
    }
}
