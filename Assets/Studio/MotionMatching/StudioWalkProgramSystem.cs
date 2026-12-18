using SA.Layers;
using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;

namespace Studio.MotionMatching
{
    [InternalBufferCapacity(8)]
    public struct StudioWalkStep : IBufferElementData
    {
        public float SpeedMetresPerSecond;
        public float Seconds;
    }

    public struct StudioWalkClock : IComponentData
    {
        public int StepIndex;
        public float SecondsIntoStep;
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
                SecondsThisFrame = SystemAPI.Time.DeltaTime
            }.ScheduleParallel(state.Dependency);
        }

        [BurstCompile]
        partial struct AskForTheStepsSpeedJob : IJobEntity
        {
            public float SecondsThisFrame;

            void Execute(ref StudioWalkClock clock, ref MotionBlackboard board, in DynamicBuffer<StudioWalkStep> steps)
            {
                if (steps.Length == 0)
                    return;
                clock.StepIndex = math.clamp(clock.StepIndex, 0, steps.Length - 1);
                clock.SecondsIntoStep += SecondsThisFrame;
                while (clock.SecondsIntoStep >= steps[clock.StepIndex].Seconds)
                {
                    clock.SecondsIntoStep -= steps[clock.StepIndex].Seconds;
                    clock.StepIndex = (clock.StepIndex + 1) % steps.Length;
                }

                var askedSpeed = steps[clock.StepIndex].SpeedMetresPerSecond;
                board.MoveInput = askedSpeed > 0f ? new float2(0f, 1f) : float2.zero;
                board.DesiredSpeed = askedSpeed;
                board.DesiredFacingRadians = 0f;
            }
        }
    }
}
