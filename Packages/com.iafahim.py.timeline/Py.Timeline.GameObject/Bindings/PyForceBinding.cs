using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Inputs/Force")]
    public sealed class PyForceBinding : PySceneBinding<ForceClip>
    {
        internal override void Write(in TlFrame<ForceClip> sample, ref PhysicsInput input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
