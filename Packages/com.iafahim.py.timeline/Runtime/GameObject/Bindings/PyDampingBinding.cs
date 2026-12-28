using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Inputs/Damping")]
    public sealed class PyDampingBinding : PySceneBinding<DampingClip>
    {
        internal override void Write(in TlFrame<DampingClip> sample, ref PhysicsInput input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
