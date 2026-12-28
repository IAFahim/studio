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

        [Tooltip("Slot 0 restores this actor. Slot 1 uses the first row. Characters read diameter X and height Y only. Boxes use all three dimensions in metres, Surface and Layers.")]
        public PhysicsPreset[] Presets = System.Array.Empty<PhysicsPreset>();

        internal PySceneWorld Scene;
        internal int Index;
        internal Pose Authored;
        internal PhysicsRole BoundRole;

        public bool Grounded => Scene != null && Scene.Running && Scene.Grounded(Index);

        static float Canonical(float value) => System.BitConverter.SingleToInt32Bits(value) == int.MinValue ? 0f : value;

        internal PhysicsActor Describe()
        {
            var p = transform.position;
            var q = transform.rotation;
            return new PhysicsActor
            {
                Start = new Pose(new Q(Canonical(q.x), Canonical(q.y), Canonical(q.z), Canonical(q.w)),
                    new V3(Canonical(p.x), Canonical(p.y), Canonical(p.z))),
                Role = Role,
                Size = new V3(Size.x, Size.y, Size.z),
                Mass = Mass,
                Presets = Presets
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
