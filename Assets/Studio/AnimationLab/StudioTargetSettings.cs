using UnityEngine;

namespace Studio.AnimationLab
{
    public sealed class StudioTargetSettings : ScriptableObject
    {
        [Header("Hero targets")]
        [Tooltip("Initial world-space aim and reach target in metres.")]
        public Vector3 TargetPosition = new Vector3(0.34f, 1.36f, 0.31f);
        [Tooltip("World-space right elbow pole in metres.")]
        public Vector3 ElbowPolePosition = new Vector3(0.68f, 1.05f, -0.13f);
        [Range(0f, 180f)]
        [Tooltip("Maximum head turn from the animated pose in degrees.")]
        public float HeadAngle = 75f;

        [Header("Contact surfaces")]
        [Tooltip("Ground width, thickness and depth in metres. The top is at world Y = 0.")]
        public Vector3 GroundSize = new Vector3(4f, 0.10f, 4f);
        [Tooltip("Step centre in world X and Z, in metres.")]
        public Vector2 StepCenterXZ = new Vector2(0.25f, -0.15f);
        [Tooltip("Step width and depth in metres.")]
        public Vector2 StepFootprint = new Vector2(0.42f, 0.52f);
        [Range(0.01f, 0.10f)]
        [Tooltip("Maximum height of the moving step above the ground in metres.")]
        public float StepHeight = 0.08f;

        [Min(0.5f)]
        [Tooltip("Seconds for a full trip down and back up at regular speed.")]
        public float StepPeriod = 3f;

        public Vector3 GroundCenter => new Vector3(0f, -GroundSize.y * 0.5f, 0f);
        public Vector3 StepCenter => new Vector3(StepCenterXZ.x, StepHeight * 0.5f, StepCenterXZ.y);
        public Vector3 StepSize => new Vector3(StepFootprint.x, StepHeight, StepFootprint.y);
    }
}
