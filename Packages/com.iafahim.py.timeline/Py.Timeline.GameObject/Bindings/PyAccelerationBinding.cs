using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Vehicle/Acceleration")]
    public sealed class PyAccelerationBinding : PySceneBinding<AccelerationClip>
    {
        internal override void Write(in TlFrame<AccelerationClip> sample, ref PhysicsInput input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
