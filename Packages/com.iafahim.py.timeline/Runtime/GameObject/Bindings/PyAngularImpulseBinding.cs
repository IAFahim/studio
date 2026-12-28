using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Inputs/Angular Impulse")]
    public sealed class PyAngularImpulseBinding : PySceneBinding<AngularImpulseClip>
    {
        internal override void Write(in TlFrame<AngularImpulseClip> sample, ref PhysicsInput input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
