using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Inputs/Platform Move")]
    public sealed class PyPlatformMoveBinding : PySceneBinding<PlatformMoveClip>
    {
        internal override void Write(in TlFrame<PlatformMoveClip> sample, ref PhysicsInput input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
