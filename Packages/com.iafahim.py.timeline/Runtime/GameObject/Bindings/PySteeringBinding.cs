using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Vehicle/Steering")]
    public sealed class PySteeringBinding : PySceneBinding<SteeringClip>
    {
        internal override void Write(in TlFrame<SteeringClip> sample, ref PhysicsInput input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
