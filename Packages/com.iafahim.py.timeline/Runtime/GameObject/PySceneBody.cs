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

        [Header("Platformer")]
        [Tooltip("Enable Py Platformer on a Character to play Dash, Roll, Interact, Toggle Flight, Hold Jump, Crouch and Look.")]
        public bool Platformer;
        [Tooltip("Crouched capsule height in metres, between Size X and Size Y.")]
        [Min(0)] public float CrouchHeight = 1f;
        [Tooltip("Dash speed in metres per second.")]
        [Min(0)] public float DashSpeed = PhysicsProfile.DefaultDashSpeed;
        [Tooltip("Enable one fixed rope point for Interact. Py can grab it while airborne and within range.")]
        public bool UseAnchor;
        [Tooltip("Fixed rope point in world metres, sampled when the session starts.")]
        public Vector3 Anchor;

        internal PySceneWorld Scene;
        internal int Index;
        internal Pose Authored;
        internal PhysicsRole BoundRole;
        internal bool BoundPlatformer, BoundAnchor;
        internal bool ProfileValid => BoundPlatformer == Platformer &&
            (!BoundPlatformer || Role == BoundRole && UseAnchor == BoundAnchor);

        public bool Grounded => Scene != null && Scene.Running && Scene.Grounded(Index);

        static float Canonical(float value) => System.BitConverter.SingleToInt32Bits(value) == int.MinValue ? 0f : value;

        internal PhysicsActor Describe()
        {
            var p = transform.position;
            var q = transform.rotation;
            var actor = new PhysicsActor
            {
                Start = new Pose(new Q(Canonical(q.x), Canonical(q.y), Canonical(q.z), Canonical(q.w)),
                    new V3(Canonical(p.x), Canonical(p.y), Canonical(p.z))),
                Role = Role,
                Size = new V3(Size.x, Size.y, Size.z),
                Mass = Mass,
                Presets = Presets
            };
            if (TryGetComponent<PySceneVehicle>(out var vehicle) && vehicle.isActiveAndEnabled)
            {
                if (Platformer) throw new System.ArgumentException($"Py: choose Character or Scene Vehicle on {name}.");
                return vehicle.Describe(actor);
            }
            if (!Platformer) return actor;
            return actor.WithPlatformer(new PhysicsProfile
            {
                CrouchHeight = CrouchHeight,
                DashSpeed = DashSpeed,
                UseAnchor = UseAnchor,
                Anchor = UseAnchor ? new V3(Canonical(Anchor.x), Canonical(Anchor.y), Canonical(Anchor.z)) : default
            });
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
