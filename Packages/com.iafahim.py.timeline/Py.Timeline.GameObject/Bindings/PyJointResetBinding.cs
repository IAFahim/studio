using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Joint/Reset")]
    public sealed class PyJointResetBinding : PyJointBinding<JointResetClip>
    {
        internal override void Write(in TlFrame<JointResetClip> sample, ref JointCommand input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
