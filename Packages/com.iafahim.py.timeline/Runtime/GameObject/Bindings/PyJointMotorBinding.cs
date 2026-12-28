using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Joint/Motor")]
    public sealed class PyJointMotorBinding : PyJointBinding<JointMotorClip>
    {
        internal override void Write(in TlFrame<JointMotorClip> sample, ref JointCommand input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
