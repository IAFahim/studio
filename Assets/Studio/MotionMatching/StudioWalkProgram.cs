using System;
using System.Collections.Generic;
using UnityEngine;

namespace Studio.MotionMatching
{
    [CreateAssetMenu(menuName = "Studio/Walk Program", fileName = "Walk Program")]
    public sealed class StudioWalkProgram : ScriptableObject
    {
        [Serializable]
        public struct Step
        {
            [Tooltip("The requested forward speed in metres per second. 0 asks the character to stand still. Motion matching uses this speed to choose a clip from the Motion Database.")]
            [Min(0f)] public float Speed;
            [Tooltip("How long this speed is asked for, in seconds, before the next step.")]
            [Min(StudioWalkStep.MinimumSeconds)] public float Seconds;
        }

        [Tooltip("The speeds asked for, in order. After the last step the program starts again from the first.")]
        public List<Step> Steps = new List<Step>();
    }
}
