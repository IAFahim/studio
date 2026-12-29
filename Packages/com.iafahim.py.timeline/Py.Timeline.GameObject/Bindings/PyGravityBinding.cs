using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Inputs/Gravity")]
    public sealed class PyGravityBinding : PySceneBinding<GravityClip>
    {
        internal override void Write(in TlFrame<GravityClip> sample, ref PhysicsInput input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
