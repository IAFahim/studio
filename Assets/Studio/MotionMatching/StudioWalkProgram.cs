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
            [Tooltip("The speed the character is asked to move forward at, in metres per second. 0 asks it to stand still. Motion matching picks the clip whose speed in the Motion Database is closest.")]
            [Min(0f)] public float Speed;
            [Tooltip("How long this speed is asked for, in seconds, before the next step.")]
            [Min(0.1f)] public float Seconds;
        }

        [Tooltip("The speeds asked for, in order. After the last step the program starts again from the first.")]
        public List<Step> Steps = new List<Step>();
    }
}
