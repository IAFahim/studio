using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Joint/Servo")]
    public sealed class PyJointServoBinding : PyJointBinding<JointServoClip>
    {
        internal override void Write(in TlFrame<JointServoClip> sample, ref JointCommand input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
