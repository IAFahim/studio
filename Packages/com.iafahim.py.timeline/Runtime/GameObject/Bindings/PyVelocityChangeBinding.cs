using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Inputs/Velocity Change")]
    public sealed class PyVelocityChangeBinding : PySceneBinding<VelocityChangeClip>
    {
        internal override void Write(in TlFrame<VelocityChangeClip> sample, ref PhysicsInput input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
