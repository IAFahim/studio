using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Inputs/Collider")]
    public sealed class PyColliderBinding : PySceneBinding<ColliderClip>
    {
        internal override void Write(in TlFrame<ColliderClip> sample, ref PhysicsInput input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
