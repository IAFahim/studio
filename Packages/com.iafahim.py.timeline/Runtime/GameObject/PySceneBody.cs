using UnityEngine;

namespace Py.Timeline
{
    [ExecuteAlways, DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Scene Body")]
    public sealed class PySceneBody : MonoBehaviour
    {
        public PhysicsRole Role;
        [Tooltip("Full box size in world metres. Character X is the diameter and Y is height above the feet.")]
        public Vector3 Size = new Vector3(0.8f, 1.8f, 0.8f);
        [Min(0.001f)] public float Mass = 1f;

        internal PySceneWorld Scene;
        internal int Index;
        internal Pose Authored;
        internal PhysicsRole BoundRole;

        public bool Grounded => Scene != null && Scene.Running && Scene.Grounded(Index);

        internal PhysicsActor Describe()
        {
            var p = transform.position;
            var q = transform.rotation;
            return new PhysicsActor
            {
                Start = new Pose(new Q(q.x, q.y, q.z, q.w), new V3(p.x, p.y, p.z)),
                Role = Role,
                Size = new V3(Size.x, Size.y, Size.z),
                Mass = Mass
            };
        }

        internal void Present(in Pose value)
        {
            transform.SetPositionAndRotation(new Vector3(value.pos.x, value.pos.y, value.pos.z),
                new Quaternion(value.rot.x, value.rot.y, value.rot.z, value.rot.w));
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
