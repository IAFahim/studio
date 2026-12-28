using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Joint/Enabled")]
    public sealed class PyJointEnabledBinding : PyJointBinding<JointEnabledClip>
    {
        internal override void Write(in TlFrame<JointEnabledClip> sample, ref JointCommand input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
