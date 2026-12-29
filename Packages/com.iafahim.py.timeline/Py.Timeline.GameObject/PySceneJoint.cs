using System;
using UnityEngine;

namespace Py.Timeline
{
    [ExecuteAlways, DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Scene Joint")]
    public sealed class PySceneJoint : MonoBehaviour
    {
        [Tooltip("First Scene Body. Place this joint at the world pivot and point its red X axis along the hinge or rail.")]
        public PySceneBody BodyA;
        [Tooltip("Second Scene Body. At least one of the two bodies must be dynamic.")]
        public PySceneBody BodyB;
        [Tooltip("Slide along local X in metres. Clear for a hinge rotating about local X in degrees.")]
        public bool Slider;

        internal PySceneWorld Scene;
        internal int Index;
        internal PySceneBody BoundA, BoundB;
        internal bool BoundSlider;

        internal bool Valid => BodyA == BoundA && BodyB == BoundB && Slider == BoundSlider;

        internal PhysicsJoint Describe(PySceneBody[] bodies)
        {
            var p = transform.position;
            var q = transform.rotation;
            return new PhysicsJoint
            {
                BodyA = BodyA == null ? -1 : Array.IndexOf(bodies, BodyA),
                BodyB = BodyB == null ? -1 : Array.IndexOf(bodies, BodyB),
                Slider = Slider,
                Pivot = new Pose(new Q(q.x, q.y, q.z, q.w), new V3(p.x, p.y, p.z))
            };
        }

        void OnDisable()
        {
            if (Scene != null) Scene.Unload();
        }

        void OnTransformParentChanged()
        {
            if (Scene != null) Scene.Unload();
        }
    }
}
