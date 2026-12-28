using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Inputs/Collision")]
    public sealed class PyCollisionBinding : PySceneBinding<CollisionClip>
    {
        internal override void Write(in TlFrame<CollisionClip> sample, ref PhysicsInput input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
