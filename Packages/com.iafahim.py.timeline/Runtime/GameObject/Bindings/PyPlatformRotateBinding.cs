using Tl;
using UnityEngine;

namespace Py.Timeline
{
    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Inputs/Platform Rotate")]
    public sealed class PyPlatformRotateBinding : PySceneBinding<PlatformRotateClip>
    {
        internal override void Write(in TlFrame<PlatformRotateClip> sample, ref PhysicsInput input) =>
            PhysicsWindow.Write(in sample, ref input);
    }
}
