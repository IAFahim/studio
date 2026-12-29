using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Inputs/Movement")]
    public sealed class PyMovementBinding : PySceneBinding<MovementClip>
    {
        internal override void Write(in TlFrame<MovementClip> sample, ref PhysicsInput input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
