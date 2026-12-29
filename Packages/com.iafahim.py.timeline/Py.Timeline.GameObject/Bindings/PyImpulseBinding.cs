using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Inputs/Impulse")]
    public sealed class PyImpulseBinding : PySceneBinding<ImpulseClip>
    {
        internal override void Write(in TlFrame<ImpulseClip> sample, ref PhysicsInput input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
