using SA.Layers;
using Unity.Entities;
using UnityEngine;

namespace Studio.MotionMatching
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Studio/Walk Program")]
    public sealed class StudioWalkProgramAuthoring : MonoBehaviour
    {
        [Tooltip("The speeds this character is asked to move at, step by step. Motion matching picks a clip for each speed. Put this beside a Layered Character Authoring.")]
        public StudioWalkProgram Program;

        public sealed class StudioWalkProgramBaker : Baker<StudioWalkProgramAuthoring>
        {
            public override void Bake(StudioWalkProgramAuthoring authoring)
            {
                DependsOn(authoring.Program);
                if (GetComponent<LayeredCharacterAuthoring>() == null)
                {
                    Debug.LogError("Walk Program on " + authoring.name + " drives motion matching, so it needs a Layered Character Authoring on the same object. Use Tools > SA > Setup Layered Motion Matching Character.", authoring);
                    return;
                }
                if (authoring.Program == null || authoring.Program.Steps is not { Count: > 0 })
                {
                    Debug.LogError("Walk Program on " + authoring.name + " needs a Walk Program asset with at least one step. Assign one in the Inspector.", authoring);
                    return;
                }

                var entity = GetEntity(TransformUsageFlags.Dynamic);
                var steps = AddBuffer<StudioWalkStep>(entity);
                foreach (var step in authoring.Program.Steps)
                    steps.Add(new StudioWalkStep
                    {
                        SpeedMetresPerSecond = StudioWalkStep.FiniteNonNegativeOrZero(step.Speed),
                        Seconds = StudioWalkStep.ValidDuration(step.Seconds),
                    });
                AddComponent(entity, new StudioWalkClock());
            }
        }
    }
}
