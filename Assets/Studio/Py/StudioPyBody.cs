using UnityEngine;

namespace Studio.PyDemo
{
    public enum StudioPyShape
    {
        Box,
        Sphere,
        Capsule,
    }

    [AddComponentMenu("Studio/Py Body"), DisallowMultipleComponent]
    public sealed class StudioPyBody : MonoBehaviour
    {
        [Tooltip("The shape py collides. Its size comes from the object's scale, the way Unity's Cube, Sphere and Capsule meshes are sized.")]
        public StudioPyShape Shape = StudioPyShape.Box;
        [Tooltip("Kilograms. 0 makes the body static: it never moves, and moving bodies hit it.")]
        [Min(0f)] public float Mass = 1f;
        [Tooltip("How much the surface grips. py combines the two bodies' values with a geometric mean.")]
        [Range(0f, 1f)] public float Friction = 0.5f;
        [Tooltip("How much the body bounces. py takes the larger of the two bodies' values.")]
        [Range(0f, 1f)] public float Restitution;

        public bool IsStatic => Mass <= 0f;

        /// <summary>The py body id while a <see cref="StudioPyDemo"/> runs, otherwise -1.</summary>
        public int Id { get; internal set; } = -1;
    }
}
