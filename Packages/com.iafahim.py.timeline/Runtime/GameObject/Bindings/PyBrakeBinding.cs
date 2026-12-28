using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Vehicle/Brake")]
    public sealed class PyBrakeBinding : PySceneBinding<BrakeClip>
    {
        internal override void Write(in TlFrame<BrakeClip> sample, ref PhysicsInput input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
