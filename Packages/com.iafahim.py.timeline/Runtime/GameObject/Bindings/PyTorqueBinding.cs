using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Inputs/Torque")]
    public sealed class PyTorqueBinding : PySceneBinding<TorqueClip>
    {
        internal override void Write(in TlFrame<TorqueClip> sample, ref PhysicsInput input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
