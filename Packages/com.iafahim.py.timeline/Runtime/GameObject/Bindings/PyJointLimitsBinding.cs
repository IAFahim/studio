using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Joint/Limits")]
    public sealed class PyJointLimitsBinding : PyJointBinding<JointLimitsClip>
    {
        internal override void Write(in TlFrame<JointLimitsClip> sample, ref JointCommand input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
